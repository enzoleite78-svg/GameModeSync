// ARQUIVO: GameModeSync/Core/Saude.cs
// Conferência somente de leitura. A rotação automática limita os downloads a um jogo por ciclo.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.RegularExpressions;

namespace GameModeSync;

public sealed partial class Motor
{
    readonly SemaphoreSlim conferindo = new(1,1);
    public event Action<string> ProblemaSaude;

    public string ResumoSaude()
    {
        var e = Ambiente.Estado;
        return L.F("Última conferência: {0} • {1}", e.SaudeVerificadaUtc?.ToLocalTime().ToString("g") ?? "—",
            e.SaudeProblemas.Count > 0 ? L.F("{0} problema(s)",e.SaudeProblemas.Count) :
            e.SaudeVerificadaUtc == null ? "—" : L.T("Tudo certo"));
    }

    public async Task ConferirSaudeAsync(CancellationToken ct = default, bool manual = true)
    {
        await conferindo.WaitAsync(ct);
        try
        {
            var e = Ambiente.Estado;
            var agora = DateTime.UtcNow;
            if (!manual && e.SaudeTentarUtc > agora) return;
            bool leve = manual || !(e.SaudeUltimaLeveUtc > agora.AddDays(-1));
            bool completa = manual || !(e.SaudeUltimaCompletaUtc > agora.AddDays(-30));
            bool zips = manual || !(e.SaudeUltimoZipUtc > agora.AddDays(-7));
            if (!leve && !completa && !zips) return;
            var problemas = new Dictionary<string,string>(e.SaudePorGrupo);
            var ids = leve || completa ? (await Provedor.ListarAsync("jogos",ct)).OrderBy(x => x,StringComparer.Ordinal).ToArray() : [];
            int inicio = manual ? 0 : Math.Clamp(e.SaudeProximoJogo,0,Math.Max(0,ids.Length-1));
            if (manual || (completa && inicio == 0))
                foreach (var k in problemas.Keys.Where(k => (k.StartsWith("sha/") && !ids.Contains(k[4..])) || (k.StartsWith("lista/") && !ids.Contains(k[6..]))).ToArray()) problemas.Remove(k);
            for (int i=0; i<ids.Length; i++)
            {
                ct.ThrowIfCancellationRequested();
                bool baixar = completa && (manual || i == inicio);
                if (!leve && !baixar) continue;
                var id = ids[i];
                var n = await JogoAsync(id);
                if (n == null) continue;   // pasta sem jogo.json (outro aparelho criando agora): não é defeito
                var vs = Versoes(n).Where(v => v == n.Atual || v.ParaSempre).ToArray();
                if (leve)
                {
                    var pasta = "jogos/" + id;
                    var nomes = (await Provedor.ListarComTamanhoAsync(pasta,ct)).Select(x => x.Nome).ToHashSet(StringComparer.OrdinalIgnoreCase);
                    if (Pacotes(vs).Any(x => x.StartsWith("p/")))
                        nomes.UnionWith((await Provedor.ListarComTamanhoAsync(pasta+"/p",ct)).Select(x => "p/"+x.Nome));
                    problemas.Remove("lista/"+id);
                    foreach (var v in vs)
                        if (v.Arquivos.Any(a => !nomes.Contains(a.Pacote ?? v.Zip)))
                            problemas["lista/"+id] = L.F("Falta um pacote de {0} na nuvem (versão {1}).", n.Nome,v.Numero);
                }
                if (!baixar) continue;
                problemas.Remove("sha/"+id);
                foreach (var v in vs.Where(v => v.ParaSempre))
                {
                    var temp = Path.Combine(Ambiente.PastaTemp,Guid.NewGuid().ToString("N"));
                    try
                    {
                        var r = await MontarVersaoAsync(n,v,temp,null,ct);
                        if (r.erro != null) throw new InvalidDataException(r.erro);
                    }
                    catch (Exception ex) when (ex is InvalidDataException or FileNotFoundException)
                    {
                        problemas["sha/"+id] = L.F("A versão {0} para sempre de {1} falhou na conferência: {2}",v.Numero,n.Nome,ex.Message);
                    }
                    finally { if (Directory.Exists(temp)) Directory.Delete(temp,true); }
                }
            }
            if (leve)
            {
                problemas.Remove("local");
                foreach (var j in e.Jogos.ToArray())
                {
                    var raiz = PastaDeBackups(j.Id);
                    if (raiz == null) continue;
                    var op = new EnumerationOptions { RecurseSubdirectories=true, IgnoreInaccessible=false, AttributesToSkip=FileAttributes.ReparsePoint };
                    try
                    {
                        foreach (var f in Directory.EnumerateFiles(raiz,"*",op))
                        {
                            ct.ThrowIfCancellationRequested();
                            using var s = File.OpenRead(f);
                            s.ReadByte();
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // uma cópia que não abre vira aviso; o resto da conferência continua
                        problemas["local"] = L.F("Falha ao conferir cópias: {0}", ex.Message);
                    }
                }
            }
            if (zips)
            {
                foreach (var k in problemas.Keys.Where(k => k.StartsWith("zip/")).ToArray()) problemas.Remove(k);
                if (!string.IsNullOrWhiteSpace(e.ExportarPasta))
                    foreach (var f in Directory.EnumerateFiles(e.ExportarPasta,"GameModeSync-*.zip"))
                    {
                        ct.ThrowIfCancellationRequested();
                        if (!Regex.IsMatch(Path.GetFileName(f),@"^GameModeSync-\d{4}-\d\d-\d\d\.zip$")) continue;
                        try { await Task.Run(() => Importador.Conferir(f),ct); }
                        catch (Exception ex) when (ex is not OperationCanceledException) { problemas["zip/"+Path.GetFileName(f)] = Path.GetFileName(f)+": "+ex.Message; }
                    }
            }
            problemas.Remove("erro");
            int proximo = manual || inicio+1 >= ids.Length ? 0 : inicio+1;
            Ambiente.Mudar(s =>
            {
                if (leve) s.SaudeUltimaLeveUtc = agora;
                if (zips) s.SaudeUltimoZipUtc = agora;
                if (completa)
                {
                    s.SaudeProximoJogo = proximo;
                    if (proximo == 0) s.SaudeUltimaCompletaUtc = agora;
                }
                s.SaudeVerificadaUtc = agora;
                s.SaudeTentarUtc = null;
                Guardar(s,problemas);
            });
        }
        catch (Exception ex) when (RedeFalhou(ex))
        {
            EsperarInternet("");
            Ambiente.Mudar(s => s.SaudeTentarUtc = DateTime.UtcNow.AddHours(6));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            Ambiente.Mudar(s =>
            {
                s.SaudeTentarUtc = DateTime.UtcNow.AddHours(6);
                var p = new Dictionary<string,string>(s.SaudePorGrupo) { ["erro"] = L.F("Falha ao conferir cópias: {0}",ex.Message) };
                Guardar(s,p);
            });
        }
        finally { conferindo.Release(); }
    }

    void Guardar(EstadoLocal s,Dictionary<string,string> p)
    {
        s.SaudePorGrupo = p;
        var lista = p.Values.Distinct().Take(20).ToList();
        foreach (var aviso in lista.Except(s.SaudeProblemas))
        {
            Reg.Erro(aviso);
            ProblemaSaude?.Invoke(aviso);
        }
        s.SaudeProblemas = lista;
    }
}
