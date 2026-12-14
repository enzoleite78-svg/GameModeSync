// ======================================================================================================
//  ARQUIVO: GameModeSync/App/Atualizador.cs
//  Botão ATUALIZAR do app separado: procura no GitHub (repo próprio GameModeSync, desde a 0.9.1) a release mais nova com tag
//  "vX.Y.Z..." (ou a antiga "gamemodesync-vX.Y.Z..."; pré-lançamentos contam), baixa GameModeSync.exe + SHA256SUMS.txt, confere o SHA-256,
//  renomeia o .exe que está rodando para GameModeSync.exe.anterior (backup), põe o novo no lugar e abre de novo.
//  Se algo der errado no meio, desfaz e o .exe antigo continua. Teste: GMS_VERSAO_TESTE=0.1 finge versão antiga.
// ======================================================================================================
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using GameModeSync.Ui;

namespace GameModeSync.App
{
    public static class Atualizador
    {
        const string Repo = "enzoleite78-svg/GameModeSync";
        const string Prefixo = "gamemodesync-v";
        static readonly HttpClient Http = Criar();

        static HttpClient Criar()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("GameModeSync-atualizador");
            return h;
        }

        /// <summary>A versão deste .exe (ou a de GMS_VERSAO_TESTE, para testar).</summary>
        public static Version VersaoAtual()
        {
            var t = Environment.GetEnvironmentVariable("GMS_VERSAO_TESTE");
            return Version.TryParse(t, out var v) ? Normal(v) : Normal(Programa.VersaoNumero);
        }

        static Version Normal(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

        /// <summary>"gamemodesync-v0.3.0-beta" -> 0.3.0 (null se não for do GameModeSync).</summary>
        public static Version DaTag(string tag)
        {
            if (tag == null) return null;
            string s;
            if (tag.StartsWith(Prefixo, StringComparison.OrdinalIgnoreCase)) s = tag[Prefixo.Length..];
            else if (tag.Length > 1 && (tag[0] == 'v' || tag[0] == 'V') && char.IsDigit(tag[1])) s = tag[1..];   // repo próprio: "v0.9.1-beta"
            else return null;
            var fim = s.IndexOfAny(new[] { '-', '+' });
            if (fim >= 0) s = s[..fim];
            return Version.TryParse(s, out var v) ? Normal(v) : null;
        }

        public static async Task<Atualizacao> Procurar()
        {
            using var r = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases?per_page=40");
            r.EnsureSuccessStatusCode();
            using var d = JsonDocument.Parse(await r.Content.ReadAsStringAsync());
            Atualizacao melhor = null; Version vm = VersaoAtual();
            foreach (var rel in d.RootElement.EnumerateArray())
            {
                if (rel.TryGetProperty("draft", out var dr) && dr.GetBoolean()) continue;
                var v = DaTag(rel.GetProperty("tag_name").GetString());
                if (v == null || v <= vm) continue;
                string exe = null, somas = null;
                foreach (var a in rel.GetProperty("assets").EnumerateArray())
                {
                    var nome = a.GetProperty("name").GetString();
                    var url = a.GetProperty("browser_download_url").GetString();
                    if (nome == "GameModeSync.exe") exe = url;
                    else if (nome == "SHA256SUMS.txt") somas = url;
                }
                if (exe == null || somas == null) continue;
                var nomeVersao = rel.TryGetProperty("name", out var n) && n.GetString() is { Length: > 0 } t ? t.Replace("GameModeSync ", "") : v.ToString(3);
                melhor = new Atualizacao(nomeVersao, exe, somas, rel.GetProperty("html_url").GetString());
                vm = v;
            }
            return melhor;
        }

        /// <summary>Baixa, confere e troca o .exe. Se der certo, abre o novo e fecha este (não volta). Devolve o erro.</summary>
        public static async Task<string> Instalar(Atualizacao a, Action fecharEste)
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exe) || !exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return L.T("Não achei o .exe deste programa para trocar.");
            var pasta = Path.GetDirectoryName(exe);
            var novo = exe + ".novo";
            var anterior = exe + ".anterior";
            try
            {
                var somas = await Http.GetStringAsync(a.UrlSomas);
                var linha = somas.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.EndsWith(" GameModeSync.exe") || l.EndsWith("*GameModeSync.exe"));
                var esperado = linha?.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0].ToLowerInvariant();
                if (esperado == null || esperado.Length != 64) return L.T("A lista de conferência (SHA256SUMS.txt) da versão nova está estranha. Nada foi trocado.");

                using (var r = await Http.GetAsync(a.UrlExe, HttpCompletionOption.ResponseHeadersRead))
                {
                    r.EnsureSuccessStatusCode();
                    using var arq = new FileStream(novo, FileMode.Create, FileAccess.Write);
                    await r.Content.CopyToAsync(arq);
                }
                string sha;
                using (var f = File.OpenRead(novo)) sha = Convert.ToHexString(await SHA256.HashDataAsync(f)).ToLowerInvariant();
                if (sha != esperado) { File.Delete(novo); return L.T("O arquivo baixado não bate com a conferência (SHA-256). Nada foi trocado; tente de novo mais tarde."); }

                if (File.Exists(anterior)) File.Delete(anterior);
                File.Move(exe, anterior);           // o Windows deixa renomear o .exe que está rodando
                try { File.Move(novo, exe); }
                catch { File.Move(anterior, exe); throw; }
            }
            catch (Exception ex)
            {
                try { if (File.Exists(novo)) File.Delete(novo); } catch { }
                return L.F("Não consegui atualizar: {0}. O GameModeSync de agora continua.", ex.Message);
            }
            Process.Start(new ProcessStartInfo(exe, "--reaberto") { UseShellExecute = false, WorkingDirectory = pasta });
            fecharEste();
            return null;
        }
    }
}
