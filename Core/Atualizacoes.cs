// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Atualizacoes.cs
//  ATUALIZAR PELO PRÓPRIO APP (0.12.2, usado pelo app do Linux/Steam Deck; o Windows tem o App/Atualizador.cs).
//  Procura no GitHub (repo GameModeSync) a release mais nova que esta ("vX.Y.Z-beta"; pré-lançamentos contam), com o
//  arquivo pedido e o SHA256SUMS.txt. Baixa, confere o SHA-256 e só então entrega o arquivo. Nada é trocado se a
//  conferência falhar. GMS_VERSAO_TESTE=0.1 finge versão antiga (para testar).
// ======================================================================================================
using System;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;

namespace GameModeSync
{
    /// <summary>Uma versão nova achada no GitHub.</summary>
    public sealed record NovaVersao(Version Numero, string Nome, string UrlArquivo, string UrlSomas, string Pagina);

    public static class Atualizacoes
    {
        public const string Repo = "enzoleite78-svg/GameModeSync";
        const string Prefixo = "gamemodesync-v";

        static Version Normal(Version v) => new(v.Major, v.Minor, Math.Max(0, v.Build));

        /// <summary>A versão do app (ou a de GMS_VERSAO_TESTE, para testar o atualizador).</summary>
        public static Version Atual(Version doApp)
        {
            var t = Environment.GetEnvironmentVariable("GMS_VERSAO_TESTE");
            return Version.TryParse(t, out var v) ? Normal(v) : Normal(doApp);
        }

        /// <summary>"v0.12.2-beta" ou "gamemodesync-v0.3.0-beta" -> 0.12.2 / 0.3.0 (null se não for do GameModeSync).</summary>
        public static Version DaTag(string tag)
        {
            if (tag == null) return null;
            string s;
            if (tag.StartsWith(Prefixo, StringComparison.OrdinalIgnoreCase)) s = tag[Prefixo.Length..];
            else if (tag.Length > 1 && (tag[0] == 'v' || tag[0] == 'V') && char.IsDigit(tag[1])) s = tag[1..];
            else return null;
            var fim = s.IndexOfAny(new[] { '-', '+' });
            if (fim >= 0) s = s[..fim];
            return Version.TryParse(s, out var v) ? Normal(v) : null;
        }

        /// <summary>Da lista de releases do GitHub (JSON), a mais nova que "atual" que tem "arquivo" e o SHA256SUMS.txt.</summary>
        public static NovaVersao Escolher(string json, Version atual, string arquivo)
        {
            using var d = JsonDocument.Parse(json);
            NovaVersao melhor = null; var vm = atual;
            foreach (var rel in d.RootElement.EnumerateArray())
            {
                if (rel.TryGetProperty("draft", out var dr) && dr.ValueKind == JsonValueKind.True) continue;
                var v = DaTag(rel.TryGetProperty("tag_name", out var tg) ? tg.GetString() : null);
                if (v == null || v <= vm) continue;
                string url = null, somas = null;
                if (rel.TryGetProperty("assets", out var assets))
                    foreach (var a in assets.EnumerateArray())
                    {
                        var nome = a.GetProperty("name").GetString();
                        var u = a.GetProperty("browser_download_url").GetString();
                        if (nome == arquivo) url = u; else if (nome == "SHA256SUMS.txt") somas = u;
                    }
                if (url == null || somas == null) continue;
                var nomeV = rel.TryGetProperty("name", out var n) && n.GetString() is { Length: > 0 } t ? t.Replace("GameModeSync ", "") : v.ToString(3);
                melhor = new NovaVersao(v, nomeV, url, somas, rel.TryGetProperty("html_url", out var h) ? h.GetString() : null);
                vm = v;
            }
            return melhor;
        }

        public static async Task<NovaVersao> ProcurarAsync(HttpClient http, Version atual, string arquivo)
        {
            using var r = await http.GetAsync($"https://api.github.com/repos/{Repo}/releases?per_page=40");
            r.EnsureSuccessStatusCode();
            return Escolher(await r.Content.ReadAsStringAsync(), atual, arquivo);
        }

        /// <summary>O SHA-256 esperado de "arquivo" na lista SHA256SUMS.txt (null se não estiver lá direito).</summary>
        public static string Esperado(string somas, string arquivo)
        {
            foreach (var l in (somas ?? "").Split('\n').Select(x => x.Trim()))
            {
                var partes = l.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
                if (partes.Length == 2 && partes[1].TrimStart('*', ' ') == arquivo && partes[0].Length == 64) return partes[0].ToLowerInvariant();
            }
            return null;
        }

        /// <summary>Baixa o arquivo da versão nova para "destino" e confere o SHA-256. Devolve o erro (e apaga o que baixou) ou null.</summary>
        public static async Task<string> BaixarConferidoAsync(HttpClient http, NovaVersao n, string arquivo, string destino)
        {
            try
            {
                var esperado = Esperado(await http.GetStringAsync(n.UrlSomas), arquivo);
                if (esperado == null) return L.T("A lista de conferência (SHA256SUMS.txt) da versão nova está estranha. Nada foi trocado.");
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destino)));
                using (var r = await http.GetAsync(n.UrlArquivo, HttpCompletionOption.ResponseHeadersRead))
                {
                    r.EnsureSuccessStatusCode();
                    using var f = new FileStream(destino, FileMode.Create, FileAccess.Write);
                    await r.Content.CopyToAsync(f);
                }
                string sha;
                using (var f = File.OpenRead(destino)) sha = Convert.ToHexString(await SHA256.HashDataAsync(f)).ToLowerInvariant();
                if (sha == esperado) return null;
                File.Delete(destino);
                return L.T("O arquivo baixado não bate com a conferência (SHA-256). Nada foi trocado; tente de novo mais tarde.");
            }
            catch (Exception ex)
            {
                try { if (File.Exists(destino)) File.Delete(destino); } catch { }
                return L.F("Não consegui atualizar: {0}. O GameModeSync de agora continua.", ex.Message);
            }
        }

        /// <summary>Tira um arquivo de dentro de um .tar.gz (ex.: "GameModeSync/GameModeSync") e grava em "destino". false = não achou.</summary>
        public static bool ExtrairDoTarGz(string tgz, string dentro, string destino)
        {
            using var f = File.OpenRead(tgz);
            using var gz = new GZipStream(f, CompressionMode.Decompress);
            using var tar = new TarReader(gz);
            for (TarEntry e; (e = tar.GetNextEntry()) != null;)
            {
                if (e.EntryType is not (TarEntryType.RegularFile or TarEntryType.V7RegularFile)) continue;
                if (!string.Equals(e.Name.TrimStart('.', '/'), dentro, StringComparison.Ordinal) || e.DataStream == null) continue;
                using var saida = new FileStream(destino, FileMode.Create, FileAccess.Write);
                e.DataStream.CopyTo(saida);
                return true;
            }
            return false;
        }
    }
}
