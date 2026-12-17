// ARQUIVO: GameModeSync/Core/Exportar.cs
// Só lê os pacotes da nuvem. A pasta local de cada jogo é usada apenas para vetar destinos.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync;

public enum VersoesZip { SoAtual, ParaSempre, Todas }
public record OpcoesExportar(VersoesZip Versoes = VersoesZip.SoAtual);
public record JogoZip(string Id, string Nome, string Pasta, List<Versao> Versoes, string Erro = null);
public record ManifestoZip(DateTime DataUtc, string Aparelho, string VersaoApp, List<JogoZip> Jogos)
{
    public string Relatorio(long bytes) => L.F("{0} jogos • {1} • {2} erros", Jogos.Count(x => x.Erro == null),
        Pastas.Tamanho(bytes), Jogos.Count(x => x.Erro != null)) +
        string.Concat(Jogos.Where(x => x.Erro != null).Select(x => "\n" + x.Nome + " — " + x.Erro));
}

public static class Exportador
{
    public static string Nome => $"GameModeSync-{DateTime.Now:yyyy-MM-dd}.zip";
    public static string Destino(Motor m, string arquivo)
    {
        var limpo = Pastas.Limpar(arquivo);
        var dir = Path.GetDirectoryName(limpo);
        if (Pastas.Proibida(dir) is string erro) throw new IOException(erro);
        var alvo = Path.GetFullPath(limpo);
        var vetos = m.Ambiente.Estado.Jogos.Select(j => j.Pasta).Append(m.Ambiente.Pasta);
        if (m.Provedor is ProvedorPasta p) vetos = vetos.Append(Path.Combine(p.PastaEscolhida, "GameModeSync"));
        foreach (var raiz in vetos.Where(x => !string.IsNullOrWhiteSpace(x)))
            if (alvo.StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(raiz)) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new IOException(L.T("Escolha uma pasta fora dos saves e dos dados do aplicativo."));
        for (var d = new DirectoryInfo(dir); d != null; d = d.Parent)
            if (d.Exists && d.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException(L.T("Caminho inválido."));
        if (!alvo.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) throw new IOException(L.T("Caminho inválido."));
        return alvo;
    }

    public static async Task<ManifestoZip> ExportarAsync(Motor m, string destinoZip, OpcoesExportar o,
        IProgress<(int feito,int total,string jogo)> p = null, CancellationToken ct = default, bool automatico = false)
    {
        var destino = Destino(m, destinoZip);
        var dir = Path.GetDirectoryName(destino);
        var amb = m.Ambiente;
        var plano = new ManifestoZip(DateTime.UtcNow, amb.Estado.NomeAparelho, amb.VersaoApp?.ToString() ?? "?", new());
        var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in await m.Provedor.ListarAsync("jogos"))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var n = await m.JogoAsync(id);
                if (n == null) continue;
                if (n.Id != id) throw new InvalidDataException(id);
                var nome = Regex.Replace(n.Nome, @"[\\/:*?""<>|\x00-\x1f]", "_").Trim(' ', '.');
                if (nome.Length > 80) nome = nome[..80].TrimEnd(' ', '.');
                if (nome == "" || Regex.IsMatch(nome, @"(?i)^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)")) nome = "_" + nome;
                var unico = nome;
                for (int i = 2; !nomes.Add(unico); i++) unico = nome + " (" + i + ")";
                var vs = new List<Versao>();
                if (n.Atual != null) vs.Add(n.Atual);
                vs.AddRange(n.Anteriores.Where(v => o.Versoes == VersoesZip.Todas || o.Versoes == VersoesZip.ParaSempre && v.ParaSempre));
                plano.Jogos.Add(new(id, n.Nome, unico, vs));
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { plano.Jogos.Add(new(id,id,null,new(),ex.Message)); }
        }
        long bytes = plano.Jogos.SelectMany(j => j.Versoes).SelectMany(v => v.Arquivos).Sum(a => a.Tamanho);
        Directory.CreateDirectory(dir);
        var disco = DriveInfo.GetDrives().Where(d => destino.StartsWith(d.Name, StringComparison.OrdinalIgnoreCase)).MaxBy(d => d.Name.Length);
        if (disco != null && disco.AvailableFreeSpace < bytes * 1.1) throw new IOException(L.T("Espaço livre insuficiente."));
        var parcial = destino + ".parcial";
        bool criou = false;
        try
        {
            using (var f = new FileStream(parcial, FileMode.CreateNew, FileAccess.Write))
            {
                criou = true;
                using var z = new ZipArchive(f, ZipArchiveMode.Create);
                for (int i = 0; i < plano.Jogos.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var j = plano.Jogos[i];
                    p?.Report((i, plano.Jogos.Count, j.Nome));
                    if (j.Erro != null) continue;
                    foreach (var v in j.Versoes)
                    {
                        var tmp = Path.Combine(amb.PastaTemp, Guid.NewGuid().ToString("N"));
                        try
                        {
                            try
                            {
                                var r = await m.MontarVersaoAsync(new JogoNuvem { Id = j.Id }, v, tmp, null, ct);
                                if (r.erro != null) throw new InvalidDataException(r.erro);
                            }
                            catch (Exception ex) when (ex is not OperationCanceledException)
                            {
                                plano.Jogos[i] = j with { Erro = ex.Message };
                                break;
                            }
                            foreach (var a in v.Arquivos)
                            {
                                using var de = File.OpenRead(Pastas.Dentro(tmp,a.Caminho));
                                using var para = z.CreateEntry(Prefixo(j,v) + a.Caminho).Open();
                                await de.CopyToAsync(para, ct);
                            }
                        }
                        finally { if (Directory.Exists(tmp)) Directory.Delete(tmp,true); }
                    }
                }
                using (var leia = new StreamWriter(z.CreateEntry("LEIA-ME.txt").Open()))
                    leia.Write(L.T("Feche o emulador, faça backup e copie o conteúdo de jogos/<jogo>/atual ou vN para a pasta de saves. Confira os hashes no manifesto.json."));
                using var json = z.CreateEntry("manifesto.json").Open();
                json.Write(Json.Bytes(plano));
            }
            ct.ThrowIfCancellationRequested();
            if ((automatico || File.Exists(destino)) && plano.Jogos.Any(j => j.Erro != null)) throw new IOException(plano.Relatorio(TamanhoArquivo(parcial)));
            File.Move(parcial, destino, !automatico);
            criou = false;
            amb.Mudar(e => { e.ExportarUltimo = destino; e.ExportarBytes = TamanhoArquivo(destino); e.ExportarUltimoUtc = DateTime.UtcNow; });
            p?.Report((plano.Jogos.Count, plano.Jogos.Count, ""));
            return plano;
        }
        finally { if (criou) File.Delete(parcial); }
        static long TamanhoArquivo(string path) => new FileInfo(path).Length;
    }

    internal static string Prefixo(JogoZip j, Versao v) => $"jogos/{j.Pasta}/" + (v == j.Versoes[0] ? "atual/" : $"v{v.Numero}/");

    static DateTime _tentarDeNovo = DateTime.MinValue;

    public static async Task AutomaticoAsync(Motor m, CancellationToken ct = default)
    {
        var e = m.Ambiente.Estado;
        if (!e.ExportarAuto || e.ExportarUltimoUtc > DateTime.UtcNow.AddDays(-Math.Clamp(e.ExportarCadaDias,1,3650))) return;
        // falhou há pouco (HD desligado, jogo com erro)? espera: senão baixaria a nuvem inteira a cada ciclo
        if (DateTime.UtcNow < _tentarDeNovo) return;
        string arquivo;
        try
        {
            if (string.IsNullOrWhiteSpace(e.ExportarPasta)) throw new IOException(L.T("Caminho inválido."));
            arquivo = Destino(m, Path.Combine(e.ExportarPasta, Nome));
            if (File.Exists(arquivo)) return;
            await ExportarAsync(m, arquivo, new(e.ExportarVersoes), null, ct, true);
            _tentarDeNovo = DateTime.MinValue;
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { _tentarDeNovo = DateTime.UtcNow.AddHours(6); throw; }
        foreach (var velho in Directory.EnumerateFiles(Path.GetDirectoryName(arquivo))
            .Where(f => Regex.IsMatch(Path.GetFileName(f), @"^GameModeSync-\d{4}-\d\d-\d\d\.zip$"))
            .OrderByDescending(f => f,StringComparer.Ordinal).Skip(Math.Max(1,e.ExportarGuardar)))
            if (velho != arquivo) File.Delete(velho);
    }
}
