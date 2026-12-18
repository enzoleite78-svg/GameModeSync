// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/LoginGoogle.cs
//  Login no Google do jeito oficial para app de computador: abre o NAVEGADOR na página do Google (a senha é digitada lá,
//  nunca no app), o Google devolve um código para http://127.0.0.1:<porta aleatória> (PKCE + state), e o app troca o
//  código por um token. Só o refresh token fica guardado, CIFRADO, pelo ICofre (no Windows: DPAPI, ver Ui/CofreWindows.cs).
//  Permissão pedida: só drive.file (o app enxerga apenas os arquivos que ele mesmo criou). Nunca escrever token no registro.
//  A chave do app (client_id/secret) vem do JSON baixado do Google Cloud; NUNCA vai para o GitHub (docs/MOTOR-PROPRIO.md).
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    /// <summary>Guarda o refresh token cifrado (cada sistema tem o seu jeito).</summary>
    public interface ICofre
    {
        byte[] Ler();
        void Gravar(byte[] dados);
        void Apagar();
    }

    public sealed class ChaveGoogle
    {
        public string ClientId { get; init; }
        public string ClientSecret { get; init; }

        /// <summary>Lê o JSON baixado do Google Cloud ({"installed":{"client_id":..,"client_secret":..}}). null se não servir.</summary>
        public static ChaveGoogle Ler(byte[] json)
        {
            try
            {
                using var d = JsonDocument.Parse(json);
                var r = d.RootElement;
                if (r.TryGetProperty("installed", out var i)) r = i;
                var id = r.TryGetProperty("client_id", out var a) ? a.GetString() : null;
                var segredo = r.TryGetProperty("client_secret", out var b) ? b.GetString() : null;
                return string.IsNullOrWhiteSpace(id) ? null : new ChaveGoogle { ClientId = id, ClientSecret = segredo };
            }
            catch { return null; }
        }
    }

    /// <summary>O login venceu ou foi retirado: precisa entrar de novo.</summary>
    public sealed class LoginVencidoException : Exception
    {
        public LoginVencidoException() : base(L.T("O login do Google venceu. Clique em \"Entrar no Google\" de novo.")) { }
    }

    public sealed class LoginGoogle
    {
        public const string Escopo = "https://www.googleapis.com/auth/drive.file";
        const string UrlLogin = "https://accounts.google.com/o/oauth2/v2/auth";
        const string UrlToken = "https://oauth2.googleapis.com/token";

        readonly ChaveGoogle _chave;
        readonly ICofre _cofre;
        readonly HttpClient _http;
        readonly SemaphoreSlim _trava = new(1, 1);
        string _acesso;
        DateTime _venceUtc;

        public LoginGoogle(ChaveGoogle chave, ICofre cofre, HttpClient http)
        {
            _chave = chave; _cofre = cofre; _http = http;
        }

        public bool Conectado { get { try { return _cofre.Ler() is { Length: > 0 }; } catch { return false; } } }

        public void Sair()
        {
            _acesso = null;
            try { _cofre.Apagar(); } catch { }
        }

        /// <summary>
        /// Abre o navegador (abrirNavegador recebe o endereço) e espera o Google voltar, por até 5 minutos.
        /// null = conectado; senão, o motivo de não ter dado certo.
        /// </summary>
        public async Task<string> EntrarAsync(Action<string> abrirNavegador, CancellationToken ct = default)
        {
            var verificador = Base64Url(RandomNumberGenerator.GetBytes(32));
            var desafio = Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verificador)));
            var estado = Base64Url(RandomNumberGenerator.GetBytes(16));
            var ouvinte = new TcpListener(IPAddress.Loopback, 0);
            ouvinte.Start();
            try
            {
                int porta = ((IPEndPoint)ouvinte.LocalEndpoint).Port;
                var volta = $"http://127.0.0.1:{porta}";
                var url = UrlLogin + "?" + Form(new()
                {
                    ["client_id"] = _chave.ClientId, ["redirect_uri"] = volta, ["response_type"] = "code", ["scope"] = Escopo,
                    ["code_challenge"] = desafio, ["code_challenge_method"] = "S256", ["state"] = estado,
                    ["access_type"] = "offline", ["prompt"] = "consent",
                });
                abrirNavegador(url);

                using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
                limite.CancelAfter(TimeSpan.FromMinutes(5));
                while (true)
                {
                    TcpClient cli;
                    try { cli = await ouvinte.AcceptTcpClientAsync(limite.Token); }
                    catch (OperationCanceledException) { return L.T("O Google não respondeu em 5 minutos. Tente de novo."); }
                    using (cli)
                    {
                        var s = cli.GetStream();
                        var pedido = await LerLinha(s, limite.Token);
                        // "GET /?state=...&code=... HTTP/1.1"
                        var partes = pedido?.Split(' ');
                        if (partes == null || partes.Length < 2 || !partes[1].StartsWith("/?")) { await Responder(s, 404, L.T("Nada aqui.")); continue; }
                        var q = Query(partes[1][2..]);
                        if (!q.TryGetValue("state", out var st) || st != estado) { await Responder(s, 400, L.T("Pedido estranho: ignorado.")); continue; }
                        if (q.TryGetValue("error", out var erro))
                        {
                            await Responder(s, 200, L.T("Você não autorizou. Pode fechar esta aba."));
                            return erro == "access_denied" ? L.T("Você não autorizou o GameModeSync no Google.") : L.F("O Google recusou: {0}", erro);
                        }
                        if (!q.TryGetValue("code", out var codigo)) { await Responder(s, 400, L.T("Faltou o código.")); continue; }
                        if (q.TryGetValue("scope", out var esc) && !esc.Contains(Escopo))
                        {
                            await Responder(s, 200, L.T("Falta a permissão do Google Drive. Volte ao GameModeSync e tente de novo, marcando a caixinha."));
                            return L.T("Você não marcou a permissão do Google Drive. Tente de novo e marque a caixinha.");
                        }
                        await Responder(s, 200, L.T("Pronto! O GameModeSync está conectado ao seu Google Drive. Pode fechar esta aba e voltar ao app."));
                        return await TrocarCodigo(codigo, verificador, volta, ct);
                    }
                }
            }
            finally { ouvinte.Stop(); }
        }

        async Task<string> TrocarCodigo(string codigo, string verificador, string volta, CancellationToken ct)
        {
            var campos = new Dictionary<string, string>
            {
                ["client_id"] = _chave.ClientId, ["code"] = codigo, ["code_verifier"] = verificador,
                ["grant_type"] = "authorization_code", ["redirect_uri"] = volta,
            };
            if (!string.IsNullOrEmpty(_chave.ClientSecret)) campos["client_secret"] = _chave.ClientSecret;
            // No Android 15+ o app fica sem internet enquanto o navegador está na frente: tenta de novo até a pessoa
            // voltar ao app (o código do Google vale alguns minutos).
            HttpResponseMessage resp = null;
            for (var ate = DateTime.UtcNow.AddMinutes(3); ; await Task.Delay(TimeSpan.FromSeconds(2), ct))
            {
                try { resp = await _http.PostAsync(UrlToken, new FormUrlEncodedContent(campos), ct); break; }
                catch (HttpRequestException) when (DateTime.UtcNow < ate) { }
            }
            using var _resp = resp;
            var corpo = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode) return L.F("O Google recusou o login ({0}).", (int)resp.StatusCode + " " + ErroGoogle(corpo));
            using var d = JsonDocument.Parse(corpo);
            var r = d.RootElement;
            if (!r.TryGetProperty("refresh_token", out var rt)) return L.T("O Google não mandou o token de longa duração. Tente de novo.");
            _cofre.Gravar(Encoding.UTF8.GetBytes(rt.GetString()));
            _acesso = r.GetProperty("access_token").GetString();
            _venceUtc = DateTime.UtcNow.AddSeconds(r.TryGetProperty("expires_in", out var e) ? e.GetInt32() : 3000);
            return null;
        }

        /// <summary>Token de acesso válido (renova sozinho). forcar = renova mesmo parecendo válido (o Google disse 401).</summary>
        public async Task<string> TokenAsync(bool forcar = false, CancellationToken ct = default)
        {
            await _trava.WaitAsync(ct);
            try
            {
                if (!forcar && _acesso != null && DateTime.UtcNow < _venceUtc.AddMinutes(-2)) return _acesso;
                byte[] guardado;
                try { guardado = _cofre.Ler(); } catch { guardado = null; }
                if (guardado is not { Length: > 0 }) throw new LoginVencidoException();
                var campos = new Dictionary<string, string>
                {
                    ["client_id"] = _chave.ClientId, ["refresh_token"] = Encoding.UTF8.GetString(guardado), ["grant_type"] = "refresh_token",
                };
                if (!string.IsNullOrEmpty(_chave.ClientSecret)) campos["client_secret"] = _chave.ClientSecret;
                using var resp = await _http.PostAsync(UrlToken, new FormUrlEncodedContent(campos), ct);
                var corpo = await resp.Content.ReadAsStringAsync(ct);
                if (!resp.IsSuccessStatusCode)
                {
                    if (corpo.Contains("invalid_grant")) { _cofre.Apagar(); _acesso = null; throw new LoginVencidoException(); }
                    throw new HttpRequestException(L.F("O Google não renovou o login ({0}).", (int)resp.StatusCode + " " + ErroGoogle(corpo)));
                }
                using var d = JsonDocument.Parse(corpo);
                _acesso = d.RootElement.GetProperty("access_token").GetString();
                _venceUtc = DateTime.UtcNow.AddSeconds(d.RootElement.TryGetProperty("expires_in", out var e) ? e.GetInt32() : 3000);
                return _acesso;
            }
            finally { _trava.Release(); }
        }

        // ---------------- ajudantes ----------------
        static string ErroGoogle(string corpo)
        {
            try
            {
                using var d = JsonDocument.Parse(corpo);
                if (d.RootElement.TryGetProperty("error_description", out var x)) return x.GetString();
                if (d.RootElement.TryGetProperty("error", out var e)) return e.ValueKind == JsonValueKind.String ? e.GetString() : e.ToString();
            }
            catch { }
            return corpo.Length > 200 ? corpo[..200] : corpo;
        }

        static async Task<string> LerLinha(NetworkStream s, CancellationToken ct)
        {
            var buf = new byte[8192]; int total = 0;
            while (total < buf.Length)
            {
                int n = await s.ReadAsync(buf.AsMemory(total), ct);
                if (n == 0) break;
                total += n;
                var t = Encoding.ASCII.GetString(buf, 0, total);
                int fim = t.IndexOf("\r\n", StringComparison.Ordinal);
                if (fim >= 0) return t[..fim];
            }
            return null;
        }

        static async Task Responder(NetworkStream s, int codigo, string texto)
        {
            var html = "<!DOCTYPE html><html lang=\"" + L.Cultura.Name + "\"><head><meta charset=\"utf-8\"><title>GameModeSync</title></head>" +
                       "<body style=\"font-family:Segoe UI,sans-serif;background:#121418;color:#E8EAED;text-align:center;padding-top:15vh\">" +
                       "<h1>GameModeSync</h1><p style=\"font-size:18px\">" + WebUtility.HtmlEncode(texto) + "</p></body></html>";
            var corpo = Encoding.UTF8.GetBytes(html);
            var cab = Encoding.ASCII.GetBytes($"HTTP/1.1 {codigo} OK\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {corpo.Length}\r\nConnection: close\r\n\r\n");
            // O navegador pode já ter fechado a conexão (aba fechada, pré-carregamento): a resposta é só cortesia.
            try { await s.WriteAsync(cab); await s.WriteAsync(corpo); await s.FlushAsync(); } catch (IOException) { }
        }

        static Dictionary<string, string> Query(string q)
        {
            var d = new Dictionary<string, string>();
            foreach (var par in q.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var i = par.IndexOf('=');
                if (i > 0) d[Uri.UnescapeDataString(par[..i])] = Uri.UnescapeDataString(par[(i + 1)..].Replace('+', ' '));
            }
            return d;
        }

        static string Form(Dictionary<string, string> d)
        {
            var sb = new StringBuilder();
            foreach (var kv in d) { if (sb.Length > 0) sb.Append('&'); sb.Append(Uri.EscapeDataString(kv.Key)).Append('=').Append(Uri.EscapeDataString(kv.Value)); }
            return sb.ToString();
        }

        static string Base64Url(byte[] b) => Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }
}
