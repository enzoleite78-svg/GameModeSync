// ARQUIVO: GameModeSync/Core/EstadoRapido.cs
// Dados de exibição do Decky. Nenhuma ação sobre saves consulta este retrato.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync;

public sealed partial class Nucleo
{
    record PerfilPainel(string id, string nome);
    record JogoPainel(string id, string nome, string situacao, string cor, string texto,
        string detalhe, string ultimo, PerfilPainel[] perfis, bool ocupado = false);
    record Origem(Motor Motor, long Revisao, long Mudancas);
    record Painel(Origem Origem, long Quando, JogoPainel[] Jogos);

    readonly SemaphoreSlim _coordenador = new(1, 1);
    long _mudancas;
    volatile Painel _painel;
    Task _consulta;
    bool _forcar, _forcando;

    void InvalidarPainel() => Interlocked.Increment(ref _mudancas);
    Origem Fonte(Motor m) => new(m, m?.Revisao ?? 0, Interlocked.Read(ref _mudancas));

    JogoPainel MontarLinha(EstadoJogo j)
    {
        var (cor, texto) = SeloBase(j);
        var v = j.Nuvem?.Atual;
        var ultimo = v == null ? null : L.F("Versão {0} · {1} · {2}", v.Numero, v.NomeAparelho, L.Ha(v.QuandoUtc));
        var perfis = j.Perfis.Where(x => x.Id != j.Id).Select(x => new PerfilPainel(x.Id, Motor.Rotulo(x))).ToArray();
        return new(j.Id, j.Nome, j.Situacao.ToString(), cor, texto, j.Detalhe, ultimo, perfis);
    }

    // A trava só protege o agendamento. Nunca aguardar rede, disco ou a própria tarefa com ela.
    Task ConsultarPainel(bool forcar)
    {
        _coordenador.Wait();
        try
        {
            var m = Motor;
            if (_painel?.Origem.Motor != m) _painel = null;
            if (m == null || m.SemRede) return Task.CompletedTask;
            if (forcar && !_forcando) _forcar = true;
            if (_consulta != null) return _consulta;
            if (!forcar && _painel is { } p && p.Origem == Fonte(m) &&
                Stopwatch.GetElapsedTime(p.Quando) <= TimeSpan.FromSeconds(10)) return Task.CompletedTask;

            return _consulta = Task.Run(AtualizarPainelAsync);
        }
        finally { _coordenador.Release(); }
    }

    async Task AtualizarPainelAsync()
    {
        while (true)
        {
            Origem origem;
            _coordenador.Wait();
            try
            {
                origem = Fonte(Motor);
                _forcando = _forcar;
                _forcar = false;
            }
            finally { _coordenador.Release(); }

            Painel novo = null;
            try
            {
                if (origem.Motor is { SemRede: false } m)
                {
                    var jogos = await m.VerTodosAsync(semCache: _forcando);
                    var linhas = jogos.Where(j => j.Local != null).OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase)
                        .Select(MontarLinha).ToArray();
                    if (!m.SemRede) novo = new(origem, Stopwatch.GetTimestamp(), linhas);
                }
            }
            catch (Exception ex) { Ambiente.Registro.Erro("Decky /api/estado: " + ex.Message); }

            _coordenador.Wait();
            try
            {
                _forcando = false;
                // Uma ação terminou enquanto líamos. Descartar o resultado anterior à mudança.
                if (origem != Fonte(Motor) || _forcar) continue;
                if (novo != null) _painel = novo;
                _consulta = null;
                return;
            }
            finally { _coordenador.Release(); }
        }
    }

    async Task<Servidor.Resposta> EstadoPainelAsync(bool forcar)
    {
        var leitura = ConsultarPainel(forcar);
        if (forcar)
            try { await leitura.WaitAsync(TimeSpan.FromSeconds(60)); }
            catch (TimeoutException) { /* A consulta continua em segundo plano. */ }

        var m = Motor;
        var p = _painel;
        if (p?.Origem.Motor != m) p = null;
        var estado = Ambiente.Estado;
        var semRede = m?.SemRede == true;
        var linhas = p?.Jogos ?? estado.Jogos.ToArray().Select(j => new JogoPainel(j.Id,
            j.NomeConhecido ?? Path.GetFileName(j.Pasta) ?? j.Id, "Atualizando", "cinza", L.T("Atualizando…"),
            null, null, [])).OrderBy(j => j.nome, StringComparer.CurrentCultureIgnoreCase).ToArray();

        JogoPainel AoVivo(JogoPainel j)
        {
            if (Ocupado(j.id)) return j with { ocupado = true, cor = "azul", texto = L.T("Sincronizando…") };
            if (semRede) return j with { situacao = "EsperandoInternet", cor = "amarelo", texto = L.T("Esperando internet") };
            if (j.situacao == "Baixar" && _avisos.TryGetValue(j.id, out var aviso))
                return j with { cor = "amarelo", texto = aviso };
            return j;
        }

        return Servidor.Json(new
        {
            ok = true, versao = Versao, aparelho = estado.NomeAparelho,
            nuvem = m?.Provedor.Nome ?? AvisoNuvem ?? L.T("Nuvem: ainda não escolhida."),
            baixarAoAbrir = estado.BaixarAoAbrir, avisos = _avisos.Values.ToArray(),
            automatico = estado.AutomaticoLigado, rodando = CicloRodando,
            proximo = Math.Max(0, (int)(ProximoCiclo - DateTime.Now).TotalSeconds),
            atualizadoHa = p == null ? 0 : (int)Stopwatch.GetElapsedTime(p.Quando).TotalSeconds,
            atualizando = !semRede && m != null && (p == null || !leitura.IsCompleted),
            jogos = linhas.Select(AoVivo).ToArray()
        });
    }
}
