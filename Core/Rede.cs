// ARQUIVO: GameModeSync/Core/Rede.cs
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync;

public sealed partial class Motor
{
    readonly ConcurrentDictionary<string,byte> esperando = new();
    readonly SemaphoreSlim sondagem = new(1,1);
    public bool SemRede => !esperando.IsEmpty;
    public int EnviadosAoReconectar { get; private set; }
    public long UltimaReconexao { get; private set; }

    internal static bool RedeFalhou(Exception ex) =>
        ex is SocketException or TimeoutException ||
        ex is HttpRequestException { StatusCode: null, HttpRequestError: HttpRequestError.NameResolutionError or HttpRequestError.ConnectionError } ||
        ex is IOException && ex.InnerException is SocketException ||
        ex is TaskCanceledException { InnerException: TimeoutException };

    internal Resultado EsperarInternet(string id)
    {
        if (esperando.TryAdd(id,0)) Reg.Info(L.T("Esperando internet"));
        _falhas.TryRemove(id,out _);
        return new(false,L.T("Esperando internet"));
    }

    EstadoJogo Pendente(JogoLocal l) => new()
    {
        Local = l, Id = l.Id, Nome = l.NomeConhecido ?? Path.GetFileName(l.Pasta),
        Situacao = Situacao.EsperandoInternet, Detalhe = L.T("Esperando internet")
    };

    public async Task<bool> TentarReconectarAsync(CancellationToken ct = default)
    {
        if (!SemRede || !await sondagem.WaitAsync(0,ct)) return false;
        try
        {
            try { await Provedor.LerAsync(Bilhete,ct); }
            catch (Exception ex) when (RedeFalhou(ex)) { return false; }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                esperando.Clear();
                Reg.Erro(ex.Message);
                return false;
            }
            esperando.Clear();
            int enviados = 0;
            await CicloAutomaticoAsync(ct, () => enviados++);
            if (enviados > 0)
            {
                EnviadosAoReconectar = enviados;
                UltimaReconexao = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                Reg.Info(L.F("{0} save(s) enviado(s) depois que a internet voltou.",enviados));
            }
            return true;
        }
        finally { sondagem.Release(); }
    }

    public async Task AntesDeDormirAsync(CancellationToken ct)
    {
        if (!Ambiente.Estado.AutomaticoLigado || SemRede) return;
        foreach (var l in Ambiente.Estado.Jogos.ToArray())
        {
            ct.ThrowIfCancellationRequested();
            if (l.Processos is not { Count: > 0 } || EmuladorAberto(l) != null) continue;
            var local = Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa);
            if (!local.TemSave || l.BaseArquivos != null && Pastas.Iguais(local.Arquivos,FiltrarBase(l,l.BaseArquivos))) continue;
            await SincronizarAsync(l.Id,Escolha.Dormir,ct,true);
            if (SemRede) break;
        }
    }
}
