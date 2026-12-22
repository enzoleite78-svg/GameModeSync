// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/ProvedorGoogle.cs
//  A nuvem no GOOGLE DRIVE (API REST v3, sem biblioteca do Google). Tudo fica em "GameModeHub/Saves" no Drive do usuário,
//  VISÍVEL no navegador (permissão drive.file: o app só enxerga o que ele mesmo criou; o resto do Drive fica de fora).
//  - Caminhos ("jogos/abc/jogo.json") viram pastas do Drive; os ids das pastas ficam guardados na memória.
//  - Etiqueta = MD5 do conteúdo (o Drive informa md5Checksum): gravar com etiqueta velha dá ConflitoNaNuvem.
//  - Apagar = mandar para a LIXEIRA do Drive (dá para recuperar por 30 dias), nunca apagar de vez.
//  - Envio "resumable" (serve para arquivo grande); repete sozinho em erro passageiro (429/5xx) e renova o login no 401.
//  - Até a 0.15 a pasta era "GameModeSync", solta no Drive. Ela é MUDADA de lugar inteira (mesmos ids, nada é copiado nem
//    apagado) quando todos os aparelhos ativos já conhecem o lugar novo; até lá, continua valendo onde está.
//  - Se houver duas pastas/arquivos com o mesmo nome (dois aparelhos criando ao mesmo tempo), vale o mais antigo.
// ======================================================================================================
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    public sealed class ProvedorGoogle : IProvedor
    {
        const string Api = "https://www.googleapis.com/drive/v3";
        const string ApiEnvio = "https://www.googleapis.com/upload/drive/v3";
        const string TipoPasta = "application/vnd.google-apps.folder";
        public const string PastaMae = "GameModeHub";          // a pasta de todos os apps (o launcher usa GameModeHub/Configs)
        public const string PastaRaiz = "Saves";
        public const string PastaAntiga = "GameModeSync";      // até a 0.15, direto no Drive
        /// <summary>A partir desta versão o GameModeSync acha os saves em GameModeHub/Saves.</summary>
        static readonly Version ConheceNova = new(0, 16, 0);
        static readonly TimeSpan TentarMudarDeNovo = TimeSpan.FromMinutes(10);

        readonly LoginGoogle _login;
        readonly HttpClient _http;
        readonly ConcurrentDictionary<string, string> _pastas = new(StringComparer.Ordinal);   // caminho -> id
        readonly SemaphoreSlim _criando = new(1, 1);

        public ProvedorGoogle(LoginGoogle login, HttpClient http) { _login = login; _http = http; }

        /// <summary>O id deste aparelho: na hora de mudar a pasta ele não espera por si mesmo.</summary>
        public string Aparelho { get; init; }
        public string Conta { get; private set; }
        volatile bool _naAntiga;
        DateTime _conferiuUtc;
        /// <summary>Aparelhos que precisam atualizar antes de a pasta mudar de lugar.</summary>
        public IReadOnlyList<string> Esperando { get; private set; } = Array.Empty<string>();
        public string Nome => "Google Drive" + (string.IsNullOrEmpty(Conta) ? "" : " (" + Conta + ")") + ", " + L.F("pasta \"{0}\"", _naAntiga ? PastaAntiga : PastaMae + "/" + PastaRaiz) +
            (_naAntiga && Esperando.Count > 0 ? " · " + L.F("muda para {0} quando atualizar: {1}", PastaMae + "/" + PastaRaiz, string.Join(", ", Esperando)) : "");

        /// <summary>Pergunta ao Drive de quem é a conta (só para mostrar na tela).</summary>
        public async Task<string> LerContaAsync(CancellationToken ct = default)
        {
            try
            {
                using var d = await Json(() => new HttpRequestMessage(HttpMethod.Get, Api + "/about?fields=user(emailAddress,displayName)"), ct);
                var u = d.RootElement.GetProperty("user");
                Conta = u.TryGetProperty("emailAddress", out var e) ? e.GetString() : u.TryGetProperty("displayName", out var n) ? n.GetString() : null;
            }
            catch (LoginVencidoException) { throw; }
            catch { }
            return Conta;
        }

        // =============================== IProvedor ===============================
        public async Task<Lido> LerAsync(string caminho, CancellationToken ct = default)
        {
            var f = await AcharArquivoAsync(caminho, ct);
            if (f == null) return null;
            using var resp = await Enviar(() => new HttpRequestMessage(HttpMethod.Get, $"{Api}/files/{f.Id}?alt=media"), ct, HttpCompletionOption.ResponseContentRead);
            var dados = await resp.Content.ReadAsByteArrayAsync(ct);
            return new Lido(dados, Md5(dados));
        }

        public async Task<string> GravarAsync(string caminho, byte[] dados, string etiquetaEsperada, CancellationToken ct = default)
        {
            var (pasta, nome) = Separar(caminho);
            var pai = await PastaAsync(pasta, true, ct);
            var f = await AcharAsync(pai, nome, false, ct);
            if (etiquetaEsperada != null)
            {
                var atual = f == null ? "" : (f.Md5 ?? "");
                if (!string.Equals(atual, etiquetaEsperada, StringComparison.OrdinalIgnoreCase)) throw new ConflitoNaNuvemException(caminho);
            }
            await EnviarConteudoAsync(pai, nome, f?.Id, () => new ByteArrayContent(dados), dados.Length, ct);
            return Md5(dados);
        }

        public async Task EnviarArquivoAsync(string caminho, string arquivoLocal, CancellationToken ct = default)
        {
            var (pasta, nome) = Separar(caminho);
            var pai = await PastaAsync(pasta, true, ct);
            var f = await AcharAsync(pai, nome, false, ct);
            await EnviarConteudoAsync(pai, nome, f?.Id, () => new StreamContent(File.OpenRead(arquivoLocal)), new FileInfo(arquivoLocal).Length, ct);
        }

        public async Task BaixarArquivoAsync(string caminho, string destinoLocal, CancellationToken ct = default)
        {
            var f = await AcharArquivoAsync(caminho, ct) ?? throw new FileNotFoundException(L.F("Não achei no Google Drive: {0}", caminho));
            using var resp = await Enviar(() => new HttpRequestMessage(HttpMethod.Get, $"{Api}/files/{f.Id}?alt=media"), ct, HttpCompletionOption.ResponseHeadersRead);
            await using var para = new FileStream(destinoLocal, FileMode.Create, FileAccess.Write);
            await (await resp.Content.ReadAsStreamAsync(ct)).CopyToAsync(para, ct);
        }

        public async Task<long?> LivreAsync(CancellationToken ct = default)
        {
            try
            {
                using var doc = await Json(() => new HttpRequestMessage(HttpMethod.Get,Api + "/about?fields=storageQuota"),ct);
                var quota = doc.RootElement.GetProperty("storageQuota");
                if (long.TryParse(quota.GetProperty("limit").GetString(),out var limite) &&
                    long.TryParse(quota.GetProperty("usage").GetString(),out var uso)) return Math.Max(0,limite-uso);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { }
            return null;
        }

        public async Task<List<(string Nome,long Bytes)>> ListarComTamanhoAsync(string pasta, CancellationToken ct = default)
        {
            var id = await PastaAsync(pasta,false,ct);
            if (id == null) return new();
            return (await FilhosAsync(id,null,ct)).Where(x => x.Tipo != TipoPasta).Select(x => (x.Nome,x.Bytes)).ToList();
        }

        public async Task<List<string>> ListarAsync(string pasta, CancellationToken ct = default)
        {
            var id = await PastaAsync(pasta, false, ct);
            if (id == null) return new List<string>();
            return (await FilhosAsync(id, null, ct)).Select(x => x.Nome).Distinct(StringComparer.Ordinal).ToList();
        }

        public async Task ApagarAsync(string caminho, CancellationToken ct = default)
        {
            var f = await AcharArquivoAsync(caminho, ct);
            if (f == null) return;
            using var r = await Enviar(() => new HttpRequestMessage(HttpMethod.Patch, $"{Api}/files/{f.Id}")
            { Content = new StringContent("{\"trashed\":true}", Encoding.UTF8, "application/json") }, ct);
        }

        public async Task ApagarPastaAsync(string pasta, CancellationToken ct = default)
        {
            var id = await PastaAsync(pasta, false, ct);
            if (id == null) return;
            using var r = await Enviar(() => new HttpRequestMessage(HttpMethod.Patch, $"{Api}/files/{id}")
            { Content = new StringContent("{\"trashed\":true}", Encoding.UTF8, "application/json") }, ct);
            var prefixo = "/" + pasta.Trim('/');
            foreach (var k in _pastas.Keys.Where(k => k == prefixo || k.StartsWith(prefixo + "/")).ToList()) _pastas.TryRemove(k, out _);
        }

        // =============================== pastas e arquivos ===============================
        sealed record Item(string Id, string Nome, string Tipo, string Md5, long Bytes = 0);

        static (string pasta, string nome) Separar(string caminho)
        {
            var partes = caminho.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (partes.Length == 0 || partes.Any(p => p == "." || p == "..")) throw new InvalidDataException(L.F("Caminho inválido: {0}", caminho));
            return (string.Join("/", partes[..^1]), partes[^1]);
        }

        async Task<Item> AcharArquivoAsync(string caminho, CancellationToken ct)
        {
            var (pasta, nome) = Separar(caminho);
            var pai = await PastaAsync(pasta, false, ct);
            return pai == null ? null : await AcharAsync(pai, nome, false, ct);
        }

        /// <summary>Id da pasta (dentro de "GameModeHub/Saves" no Drive). criar=false: null se não existe.</summary>
        async Task<string> PastaAsync(string caminho, bool criar, CancellationToken ct)
        {
            var chave = "/" + caminho;
            if (_pastas.TryGetValue(chave, out var id) && !HoraDeMudar) return id;
            var atual = await RaizAsync(criar, ct);
            if (atual == null) return null;
            var feito = "";
            foreach (var parte in caminho.Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                feito += "/" + parte;
                if (_pastas.TryGetValue(feito, out var conhecido)) { atual = conhecido; continue; }
                var achado = await AcharAsync(atual, parte, true, ct);
                if (achado == null)
                {
                    if (!criar) return null;
                    achado = await CriarPastaAsync(atual, parte, ct);
                }
                _pastas[feito] = atual = achado.Id;
            }
            _pastas[chave] = atual;
            return atual;
        }

        async Task<string> RaizAsync(bool criar, CancellationToken ct)
        {
            if (_pastas.TryGetValue("/", out var id) && !HoraDeMudar) return id;
            await _mudando.WaitAsync(ct);
            try
            {
                if (_pastas.TryGetValue("/", out id) && !HoraDeMudar) return id;
                var mae = await AcharAsync("root", PastaMae, true, ct);
                var r = mae == null ? null : await AcharAsync(mae.Id, PastaRaiz, true, ct);
                if (r == null && await AcharAsync("root", PastaAntiga, true, ct) is { } antiga)
                {
                    // o id não muda com a pasta: quem já estava com ela aberta continua gravando no lugar certo
                    _conferiuUtc = DateTime.UtcNow;
                    _naAntiga = !await MudarAsync(antiga.Id, ct);
                    return _pastas["/"] = antiga.Id;
                }
                if (r == null)
                {
                    if (!criar) return null;
                    mae = await CriarPastaAsync("root", PastaMae, ct);
                    r = await CriarPastaAsync(mae.Id, PastaRaiz, ct);
                }
                if (_pastas.TryGetValue("/", out var era) && era != r.Id) _pastas.Clear();
                _naAntiga = false; Esperando = Array.Empty<string>();
                return _pastas["/"] = r.Id;
            }
            finally { _mudando.Release(); }
        }

        readonly SemaphoreSlim _mudando = new(1, 1);
        bool HoraDeMudar => _naAntiga && DateTime.UtcNow - _conferiuUtc > TentarMudarDeNovo;

        /// <summary>
        /// Leva a pasta antiga inteira para GameModeHub/Saves, num pedido só. false = ainda não (algum aparelho dos últimos
        /// 60 dias não conhece o lugar novo, ou o Drive recusou): tudo continua funcionando na antiga.
        /// </summary>
        async Task<bool> MudarAsync(string antiga, CancellationToken ct)
        {
            try
            {
                Esperando = await AtrasadosAsync(antiga, ct);
                if (Esperando.Count > 0) return false;
                var mae = await CriarPastaAsync("root", PastaMae, ct);
                if (await AcharAsync(mae.Id, PastaRaiz, true, ct) is { } ja) return ja.Id == antiga;   // outro aparelho chegou antes
                string pais = "";
                using (var d = await Json(() => new HttpRequestMessage(HttpMethod.Get, $"{Api}/files/{antiga}?fields=parents"), ct))
                    if (d.RootElement.TryGetProperty("parents", out var p)) pais = string.Join(",", p.EnumerateArray().Select(x => x.GetString()).Where(x => x != mae.Id));
                var url = $"{Api}/files/{antiga}?fields=id&addParents={Uri.EscapeDataString(mae.Id)}" + (pais == "" ? "" : "&removeParents=" + Uri.EscapeDataString(pais));
                using var r = await Enviar(() => new HttpRequestMessage(HttpMethod.Patch, url)
                { Content = new StringContent(JsonSerializer.Serialize(new { name = PastaRaiz }), Encoding.UTF8, "application/json") }, ct);
                return true;
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException) { return false; }
        }

        /// <summary>Quem ainda procura a pasta no lugar antigo. O que não dá para ler conta como atrasado.</summary>
        async Task<List<string>> AtrasadosAsync(string antiga, CancellationToken ct)
        {
            var r = new List<string>();
            if (await AcharAsync(antiga, "aparelhos", true, ct) is not { } pasta) return r;
            foreach (var f in (await FilhosAsync(pasta.Id, null, ct)).Where(f => f.Nome.EndsWith(".json") && f.Nome != Aparelho + ".json"))
            {
                AparelhoInfo a = null;
                using (var resp = await Enviar(() => new HttpRequestMessage(HttpMethod.Get, $"{Api}/files/{f.Id}?alt=media"), ct))
                    try { a = GameModeSync.Json.Ler<AparelhoInfo>(await resp.Content.ReadAsByteArrayAsync(ct)); } catch (JsonException) { }
                if (a != null && DateTime.UtcNow - a.VistoUtc > TimeSpan.FromDays(60)) continue;
                // o launcher não diz a versão: a primeira que usa esta nuvem já conhece os dois lugares
                if (a?.Programa == "GameModeLauncher" || Version.TryParse(a?.Versao, out var v) && v >= ConheceNova) continue;
                r.Add(string.IsNullOrWhiteSpace(a?.Nome) ? f.Nome[..Math.Min(8, f.Nome.Length)] : a.Nome);
            }
            return r;
        }

        async Task<Item> CriarPastaAsync(string pai, string nome, CancellationToken ct)
        {
            await _criando.WaitAsync(ct);
            try
            {
                var ja = await AcharAsync(pai, nome, true, ct);   // outro pedido pode ter criado enquanto esperava
                if (ja != null) return ja;
                var corpo = JsonSerializer.Serialize(new { name = nome, mimeType = TipoPasta, parents = new[] { pai } });
                using var d = await Json(() => new HttpRequestMessage(HttpMethod.Post, Api + "/files?fields=id")
                { Content = new StringContent(corpo, Encoding.UTF8, "application/json") }, ct);
                // dois aparelhos podem criar ao mesmo tempo: vale a mais antiga para os dois
                return await AcharAsync(pai, nome, true, ct) ?? new Item(d.RootElement.GetProperty("id").GetString(), nome, TipoPasta, null);
            }
            finally { _criando.Release(); }
        }

        async Task<Item> AcharAsync(string pai, string nome, bool pasta, CancellationToken ct)
        {
            var lista = await FilhosAsync(pai, nome, ct);
            return lista.FirstOrDefault(x => (x.Tipo == TipoPasta) == pasta);
        }

        /// <summary>Filhos de uma pasta (nome = só os com esse nome), do mais antigo para o mais novo.</summary>
        async Task<List<Item>> FilhosAsync(string pai, string nome, CancellationToken ct)
        {
            var q = $"'{Esc(pai)}' in parents and trashed = false" + (nome != null ? $" and name = '{Esc(nome)}'" : "");
            var r = new List<Item>();
            string pagina = null;
            do
            {
                var url = $"{Api}/files?q={Uri.EscapeDataString(q)}&orderBy=createdTime&pageSize=1000&spaces=drive" +
                          "&fields=" + Uri.EscapeDataString("nextPageToken,files(id,name,mimeType,md5Checksum,size)") +
                          (pagina != null ? "&pageToken=" + Uri.EscapeDataString(pagina) : "");
                using var d = await Json(() => new HttpRequestMessage(HttpMethod.Get, url), ct);
                foreach (var f in d.RootElement.GetProperty("files").EnumerateArray())
                    r.Add(new Item(f.GetProperty("id").GetString(), f.GetProperty("name").GetString(),
                        f.TryGetProperty("mimeType", out var t) ? t.GetString() : null,
                        f.TryGetProperty("md5Checksum", out var m) ? m.GetString() : null,
                        f.TryGetProperty("size", out var sz) && long.TryParse(sz.GetString(), out var bytes) ? bytes : 0));
                pagina = d.RootElement.TryGetProperty("nextPageToken", out var p) ? p.GetString() : null;
            } while (pagina != null);
            return r;
        }

        static string Esc(string s) => s.Replace("\\", "\\\\").Replace("'", "\\'");

        /// <summary>Envio "resumable": cria (idExistente null) ou substitui o conteúdo de um arquivo.</summary>
        async Task EnviarConteudoAsync(string pai, string nome, string idExistente, Func<HttpContent> conteudo, long tamanho, CancellationToken ct)
        {
            for (int tentativa = 0; ; tentativa++)
            {
                HttpRequestMessage Inicio()
                {
                    var m = idExistente == null
                        ? new HttpRequestMessage(HttpMethod.Post, ApiEnvio + "/files?uploadType=resumable&fields=id")
                        { Content = new StringContent(JsonSerializer.Serialize(new { name = nome, parents = new[] { pai } }), Encoding.UTF8, "application/json") }
                        : new HttpRequestMessage(HttpMethod.Patch, $"{ApiEnvio}/files/{idExistente}?uploadType=resumable&fields=id")
                        { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
                    m.Headers.Add("X-Upload-Content-Type", "application/octet-stream");
                    m.Headers.Add("X-Upload-Content-Length", tamanho.ToString());
                    return m;
                }
                Uri sessao;
                using (var r = await Enviar(Inicio, ct)) sessao = r.Headers.Location ?? throw new HttpRequestException(L.T("O Google não abriu o envio."));
                using var put = new HttpRequestMessage(HttpMethod.Put, sessao) { Content = conteudo() };
                put.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                using var resp = await _http.SendAsync(put, ct);
                if (resp.IsSuccessStatusCode) return;
                if (tentativa < 3 && Passageiro(resp.StatusCode)) { await Task.Delay(Espera(tentativa), ct); continue; }
                throw new HttpRequestException(await Descrever(resp, ct),null,resp.StatusCode);
            }
        }

        // =============================== HTTP ===============================
        async Task<JsonDocument> Json(Func<HttpRequestMessage> pedido, CancellationToken ct)
        {
            using var r = await Enviar(pedido, ct);
            return JsonDocument.Parse(await r.Content.ReadAsStringAsync(ct));
        }

        /// <summary>Manda o pedido com o token; renova no 401 e repete em erro passageiro. Erro de verdade vira exceção.</summary>
        async Task<HttpResponseMessage> Enviar(Func<HttpRequestMessage> pedido, CancellationToken ct, HttpCompletionOption op = HttpCompletionOption.ResponseContentRead)
        {
            bool renovou = false;
            for (int tentativa = 0; ; tentativa++)
            {
                var token = await _login.TokenAsync(false, ct);
                using var m = pedido();
                m.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                var resp = await _http.SendAsync(m, op, ct);
                if (resp.IsSuccessStatusCode) return resp;
                if (resp.StatusCode == HttpStatusCode.Unauthorized && !renovou)
                {
                    resp.Dispose(); renovou = true;
                    await _login.TokenAsync(true, ct);
                    continue;
                }
                bool limite = resp.StatusCode == HttpStatusCode.Forbidden && (await resp.Content.ReadAsStringAsync(ct)).Contains("ateLimitExceeded");
                if (tentativa < 4 && (Passageiro(resp.StatusCode) || limite)) { resp.Dispose(); await Task.Delay(Espera(tentativa), ct); continue; }
                var msg = await Descrever(resp, ct);
                resp.Dispose();
                if (resp.StatusCode == HttpStatusCode.NotFound) _pastas.Clear();   // pasta apagada no navegador: procura de novo da próxima vez
                throw new HttpRequestException(msg,null,resp.StatusCode);
            }
        }

        static bool Passageiro(HttpStatusCode c) => c == HttpStatusCode.TooManyRequests || (int)c >= 500;
        static TimeSpan Espera(int tentativa) => TimeSpan.FromMilliseconds(600 * Math.Pow(2, tentativa) + Random.Shared.Next(300));

        static async Task<string> Descrever(HttpResponseMessage r, CancellationToken ct)
        {
            string corpo = "";
            try { corpo = await r.Content.ReadAsStringAsync(ct); } catch { }
            try
            {
                using var d = JsonDocument.Parse(corpo);
                if (d.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.Object && e.TryGetProperty("message", out var m)) corpo = m.GetString();
            }
            catch { }
            if (corpo.Length > 300) corpo = corpo[..300];
            return L.F("O Google Drive respondeu {0}: {1}", (int)r.StatusCode, corpo).Trim();
        }

        static string Md5(byte[] d) => Convert.ToHexString(MD5.HashData(d)).ToLowerInvariant();
    }
}
