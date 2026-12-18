using System;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Android.Graphics;

namespace GameModeSync.Celular;

public sealed partial class MainActivity
{
    async Task Manual(Func<Task<Resultado>> fazer, bool abrirJogos = false)
    {
        if (File.Exists(Sistema.Marcador) && !await Perguntar(Sistema.Interrompido)) return;
        bool perguntar = !Uso.Permitido;
        if (perguntar && !await Perguntar(L.T("Feche o RetroArch e o melonDS antes. Estão fechados?"))) return;
        Uso.Confirmado.Value = perguntar;
        try
        {
            File.WriteAllText(Sistema.Marcador, "");
            var r = await Task.Run(fazer);
            File.Delete(Sistema.Marcador);
            Aviso(r.Mensagem);
            if (abrirJogos) aba = 0;
        }
        finally { Uso.Confirmado.Value = false; }
        await Desenhar();
    }

    Color Selo(string cor) => cor switch
    {
        "verde" => Cor("#117444","#74E3B0"),
        "vermelho" => Cor("#AE263E","#FF8D99"),
        "amarelo" => Cor("#915800","#FFD073"),
        "azul" => Cor("#115BA3","#84CCFF"),
        _ => Cor("#526368","#BCC9C9")
    };

    Task Todos() => Manual(async () =>
    {
        var (ok, problemas) = await App.SincronizarTodos();
        return new Resultado(problemas == 0, L.F("{0} em dia · {1} para conferir", ok, problemas));
    });

    async Task Jogos()
    {
        Cartao(L.T("Jogos"));
        Botao(L.T("Sincronizar tudo"), Todos, true);
        if (File.Exists(Sistema.Marcador)) Texto(Sistema.Interrompido, 15, Selo("vermelho"));
        if (!E.Jogos.Any()) Texto(L.T("Vincule suas pastas na aba Emuladores."));
        if (M.SemRede) await Task.Run(App.MontarMotor);
        if (M == null) { Nuvem(); return; }
        if (await Task.Run(() => M.BloqueioAsync()) is string bloqueio)
        {
            Texto(L.T("App desatualizado"), 16, Selo("vermelho"));
            Texto(bloqueio);
            Atualizacao();
        }
        var jogos = await Task.Run(() => M.VerTodosAsync());
        foreach (var j in jogos.OrderByDescending(j => j.Id == foco).ThenBy(j => j.Grupo).ThenBy(j => j.Nome))
        {
            Cartao(j.Nome);
            var (cor, selo) = App.Selo(j);
            Texto("●  " + selo, 15, Selo(cor));
            Texto(j.Detalhe);
            if (j.Local == null) continue;
            if (j.Nuvem?.Atual != null && j.Situacao is Situacao.Conflito or Situacao.Estranho or Situacao.PastaVazia)
                await Comparar(j);
            else Botao(L.T("Sincronizar agora"), () => Manual(() => App.Sincronizar(j.Id)));
            if (j.Nuvem?.Anteriores.Count > 0)
                Botao(L.T("Versões"), () =>
                {
                    corpo.RemoveAllViews();
                    Cartao(j.Nome);
                    Botao(L.T("Fechar"), Desenhar);
                    foreach (var v in j.Nuvem.Anteriores)
                    {
                        Cartao($"#{v.Numero} · {v.NomeAparelho}");
                        Texto(L.Data(v.QuandoUtc.ToLocalTime()) + " · " + Pastas.Tamanho(v.Bytes));
                        Texto(v.Nota);
                        Botao(L.T("Voltar para esta"), async () =>
                        {
                            if (await Perguntar(L.F("Voltar para a versão {0} ({1}, de {2})?\n\nO save atual deste aparelho vai para as cópias de segurança e a versão {0} vira a mais nova em todos os aparelhos.",
                                v.Numero, L.Data(v.QuandoUtc.ToLocalTime()), v.NomeAparelho)))
                                await Manual(() => M.RestaurarAsync(j.Id, v.Numero));
                        });
                    }
                    return Task.CompletedTask;
                });
        }
        foco = null;
    }

    async Task Comparar(EstadoJogo j)
    {
        var r = j.Retrato;
        var v = j.Nuvem.Atual;
        string local = L.T("Neste aparelho") + " · " + Pastas.Tamanho(r.Bytes) + " · " +
            (r.MaisNovoUtc is DateTime data ? L.Data(data.ToLocalTime()) : "—") + "\n" + r.Pokemon;
        string nuvem = L.T("Na nuvem") + " · " + v.NomeAparelho + " · " + Pastas.Tamanho(v.Bytes) +
            " · " + L.Data(v.QuandoUtc.ToLocalTime()) + "\n" + await Task.Run(() => M.ResumoPokemonAsync(j.Nuvem,v));
        Texto(local, 15, Destaque);
        Texto(nuvem, 15, Selo("azul"));
        void Opcao(Escolha escolha, string texto, string aviso) => Botao(texto, async () =>
        {
            if (await Perguntar(aviso + "\n\n" + local + "\n" + nuvem + "\n" + L.T("Continuar?")))
                await Manual(() => App.Sincronizar(j.Id, escolha));
        });
        if (r.TemSave && !r.PokemonRuim) Opcao(Escolha.FicarComEste, L.T("Ficar com o deste aparelho"),
            L.T("O save DESTE aparelho vai para a nuvem e para os outros aparelhos.\nO da nuvem não se perde: continua em \"Versões\"."));
        Opcao(Escolha.FicarComNuvem, L.T("Ficar com o da nuvem"),
            L.T("O save da NUVEM vem para este aparelho.\nAntes, o deste aparelho é copiado para as cópias de segurança."));
        Opcao(Escolha.GuardarOsDois, L.T("Guardar os dois"),
            L.T("O save da NUVEM vem para este aparelho, e o deste aparelho fica guardado numa cópia separada que nunca é apagada sozinha (pasta \"Cópias de segurança\")."));
    }
}
