// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Servidor.cs
//  SERVIDOR DA REDE DE CASA do GameModeSync: é por ele que o 3DS (e, depois, outros aparelhos) conversa com o PC.
//  HTTP simples sobre TcpListener (não precisa de administrador; o Windows pergunta uma vez se libera no firewall).
//  - GET /ping (sem senha): diz que é o GameModeSync.
//  - POST /pair: código de 6 dígitos (vale 10 min, aparece em Configurações) -> devolve um token. 5 erros = espera 1 min.
//  - Todo o resto exige o token (cabeçalho X-GMH-Token, "Authorization: Bearer" ou ?t=). Pedido com "Origin" (site
//    aberto num navegador) é recusado.
//  - Corpo grande (arquivo de save) vai direto para um arquivo temporário (até 64 MB). Rotas: as da Ponte3ds (/3ds/*),
//    com o MESMO formato que o app do 3DS já usa com o GameModeHub (o app do 3DS não precisa mudar: é só parear de novo).
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    public sealed class Servidor : IDisposable
    {
        public sealed class Pedido
        {
            public string Metodo, Caminho;
            /// <summary>O caminho como veio (sem decodificar nem trocar maiúsculas): o RetroArch precisa do nome exato.</summary>
            public string Bruto = "";
            public Dictionary<string, string> Query = new(StringComparer.OrdinalIgnoreCase);
            public Dictionary<string, string> Cabecalhos = new(StringComparer.OrdinalIgnoreCase);
            public string Corpo = "";
            /// <summary>Corpo grande salvo em arquivo (rotas de upload). Quem usar e quiser ficar com ele põe null.</summary>
            public string ArquivoCorpo;
            /// <summary>Tinha corpo, mas o login falhou: o corpo não foi lido.</summary>
            public bool CorpoRecusado;
            public string Q(string k) => Query.TryGetValue(k, out var v) ? v : "";
        }

        public sealed record Resposta(int Status, byte[] Corpo, string Tipo = "application/json; charset=utf-8", Dictionary<string, string> Cabecalhos = null);

        /// <summary>Rotas com login próprio (o WebDAV do RetroArch usa usuário e senha, não o token do pareamento).</summary>
        public interface IRotaPropria
        {
            string Prefixo { get; }
            bool Autorizado(Pedido p);
            Task<Resposta> Responder(Pedido p);
        }

        /// <summary>Opcional: quem atende Prefixo (ex.: "/retroarch") com o login dele.</summary>
        public IRotaPropria Propria { get; set; }
        public IRotaPropria Fulldex { get; set; }
        IRotaPropria Rota(Pedido p) => new[] { Propria,Fulldex }.FirstOrDefault(r => r != null && (p.Caminho == r.Prefixo || p.Caminho.StartsWith(r.Prefixo + "/")));

        static string Frase(int s) => s switch
        {
            200 => "OK", 201 => "Created", 204 => "No Content", 207 => "Multi-Status", 400 => "Bad Request", 401 => "Unauthorized", 403 => "Forbidden",
            404 => "Not Found", 405 => "Method Not Allowed", 409 => "Conflict", 412 => "Precondition Failed", 413 => "Payload Too Large",
            415 => "Unsupported Media Type", 429 => "Too Many Requests", 500 => "Internal Server Error", _ => "Error"
        };

        static readonly JsonSerializerOptions JsonOpc = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        public static Resposta Json(object o, int status = 200) => new(status, JsonSerializer.SerializeToUtf8Bytes(o, JsonOpc));
        public static Resposta Erro(string msg, int status = 400) => Json(new { ok = false, erro = msg }, status);

        readonly Ambiente _amb;
        readonly Func<Pedido, Task<Resposta>> _rotas;
        readonly HashSet<string> _uploads;
        TcpListener _escuta;
        CancellationTokenSource _cts;
        public int Porta { get; private set; }
        public bool Rodando => _escuta != null;
        public event Action<string> AoParear;

        /// <param name="rotas">Quem responde as rotas com token (devolve null = "não existe").</param>
        /// <param name="uploads">Rotas cujo corpo é arquivo (vai para disco).</param>
        public Servidor(Ambiente amb, Func<Pedido, Task<Resposta>> rotas, IEnumerable<string> uploads)
        {
            _amb = amb; _rotas = rotas;
            _uploads = new HashSet<string>(uploads, StringComparer.OrdinalIgnoreCase);
        }

        // ---------------- código de pareamento ----------------
        readonly object _lockCodigo = new();
        string _codigo = NovoCodigo();
        DateTime _codigoEm = DateTime.UtcNow, _bloqueadoAte;
        int _falhas;
        static string NovoCodigo() => RandomNumberGenerator.GetInt32(0, 1000000).ToString("D6");
        public string Codigo
        {
            get
            {
                lock (_lockCodigo)
                {
                    if (DateTime.UtcNow - _codigoEm > TimeSpan.FromMinutes(10)) { _codigo = NovoCodigo(); _codigoEm = DateTime.UtcNow; }
                    return _codigo;
                }
            }
        }
        public void NovoCodigoAgora() { lock (_lockCodigo) { _codigo = NovoCodigo(); _codigoEm = DateTime.UtcNow; } }

        /// <summary>Os endereços deste PC na rede de casa (para digitar no aparelho).</summary>
        public static List<string> Enderecos()
        {
            var r = new List<string>();
            try
            {
                foreach (var ni in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != System.Net.NetworkInformation.OperationalStatus.Up || ni.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Loopback) continue;
                    var desc = (ni.Description + " " + ni.Name).ToLowerInvariant();
                    if (desc.Contains("virtual") || desc.Contains("vmware") || desc.Contains("hyper-v") || desc.Contains("vethernet") || desc.Contains("tailscale") || desc.Contains("zerotier") || desc.Contains("radmin") || desc.Contains("hamachi")) continue;
                    foreach (var a in ni.GetIPProperties().UnicastAddresses)
                        if (a.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a.Address) && !a.Address.ToString().StartsWith("169.254."))
                            r.Add(a.Address.ToString());
                }
            }
            catch { }
            // só os da rede de casa (192.168.x, 10.x, 172.16-31.x), se houver: VPNs (Radmin 26.x, Hamachi 25.x...) confundem
            static bool Casa(string ip) => ip.StartsWith("192.168.") || ip.StartsWith("10.") || System.Text.RegularExpressions.Regex.IsMatch(ip, @"^172\.(1[6-9]|2\d|3[01])\.");
            var casa = r.Where(Casa).Distinct().ToList();
            return casa.Count > 0 ? casa : r.Distinct().ToList();
        }

        // ---------------- ligar / desligar ----------------
        /// <summary>Começa a escutar. Devolve o erro ou null.</summary>
        public string Ligar(int porta, bool soEstePC = false)
        {
            Desligar();
            // teste (GMS_SERVIDOR_LOCAL=1) ou soEstePC: escuta só dentro do PC (o Windows não pergunta do firewall)
            soEstePC |= Environment.GetEnvironmentVariable("GMS_SERVIDOR_LOCAL") == "1";
            try
            {
                _escuta = new TcpListener(soEstePC ? IPAddress.Loopback : IPAddress.Any, porta);
                _escuta.Start();
                Porta = porta;
                _cts = new CancellationTokenSource();
                _ = Task.Run(() => Aceitar(_cts.Token));
                if (!soEstePC) _ = Task.Run(() => Anunciar(_cts.Token));
                _amb.Registro.Info(L.F("Servidor da rede de casa ligado na porta {0}", porta));
                return null;
            }
            catch (Exception ex)
            {
                _escuta = null;
                return L.F("Não consegui abrir a porta {0} ({1}). Outra coisa pode estar usando: troque a porta.", porta, ex.Message);
            }
        }

        /// <summary>
        /// "Estou aqui" na rede (UDP 5051, a cada 2,5 s), no formato que o app do Switch procura: GMH_SERVER|ip|porta|nome|mac.
        /// Assim o Switch acha o PC sozinho na hora de parear.
        /// </summary>
        async Task Anunciar(CancellationToken ct)
        {
            try
            {
                using var u = new UdpClient { EnableBroadcast = true };
                var nome = Environment.MachineName + " (GameModeSync)";
                while (!ct.IsCancellationRequested)
                {
                    foreach (var ip in Enderecos())
                    {
                        var msg = Encoding.ASCII.GetBytes($"GMH_SERVER|{ip}|{Porta}|{nome}|");
                        try { await u.SendAsync(msg, msg.Length, new IPEndPoint(IPAddress.Broadcast, 5051)); } catch { }
                    }
                    await Task.Delay(2500, ct);
                }
            }
            catch { }
        }

        public void Desligar()
        {
            try { _cts?.Cancel(); } catch { }
            try { _escuta?.Stop(); } catch { }
            _escuta = null;
        }

        public void Dispose() => Desligar();

        async Task Aceitar(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient c;
                try { c = await _escuta.AcceptTcpClientAsync(ct); } catch { break; }
                _ = Task.Run(() => Atender(c, ct));
            }
        }

        async Task Atender(TcpClient c, CancellationToken ct)
        {
            using (c)
            {
                Pedido p = null;
                try
                {
                    c.ReceiveTimeout = 30000; c.SendTimeout = 30000;
                    var ns = c.GetStream();
                    p = await Ler(ns, ct);
                    var resp = p == null ? Erro(L.T("pedido inválido"), 400) : await Responder(p);
                    var corpo = resp.Status == 204 ? Array.Empty<byte>() : resp.Corpo ?? Array.Empty<byte>();
                    var sb = new StringBuilder($"HTTP/1.1 {resp.Status} {Frase(resp.Status)}\r\n");
                    if (resp.Status != 204) sb.Append($"Content-Type: {resp.Tipo}\r\nContent-Length: {corpo.Length}\r\n");
                    sb.Append("Connection: close\r\nCache-Control: no-store\r\n");
                    if (resp.Cabecalhos != null) foreach (var kv in resp.Cabecalhos) { var k = kv.Key; int h = k.IndexOf('#'); if (h > 0) k = k[..h]; sb.Append(k).Append(": ").Append(kv.Value).Append("\r\n"); }
                    sb.Append("\r\n");
                    await ns.WriteAsync(Encoding.UTF8.GetBytes(sb.ToString()), ct);
                    if (p?.Metodo != "HEAD") await ns.WriteAsync(corpo, ct);
                    await ns.FlushAsync(ct);
                }
                catch { }
                finally { if (p?.ArquivoCorpo != null) { try { File.Delete(p.ArquivoCorpo); } catch { } } }
            }
        }

        async Task<Pedido> Ler(NetworkStream ns, CancellationToken ct)
        {
            var pend = new List<byte>();
            var buf = new byte[65536];
            int fim;
            while ((fim = IndiceFim(pend)) < 0)
            {
                if (pend.Count > 16384) return null;
                using var to = CancellationTokenSource.CreateLinkedTokenSource(ct); to.CancelAfter(TimeSpan.FromSeconds(30));
                int n = await ns.ReadAsync(buf, to.Token);
                if (n <= 0) return null;
                pend.AddRange(buf.AsSpan(0, n).ToArray());
            }
            var linhas = Encoding.ASCII.GetString(pend.GetRange(0, fim).ToArray()).Split("\r\n");
            pend.RemoveRange(0, fim + 4);
            var pr = linhas[0].Split(' ');
            if (pr.Length < 2) return null;
            var p = new Pedido { Metodo = pr[0].ToUpperInvariant() };
            var alvo = pr[1]; int q = alvo.IndexOf('?');
            p.Bruto = q >= 0 ? alvo[..q] : alvo;
            p.Caminho = Uri.UnescapeDataString(q >= 0 ? alvo[..q] : alvo).TrimEnd('/').ToLowerInvariant();
            if (q >= 0) Preencher(p.Query, alvo[(q + 1)..]);
            for (int i = 1; i < linhas.Length; i++) { int d = linhas[i].IndexOf(':'); if (d > 0) p.Cabecalhos[linhas[i][..d].Trim()] = linhas[i][(d + 1)..].Trim(); }
            long tam = p.Cabecalhos.TryGetValue("Content-Length", out var cl) && long.TryParse(cl, out var v) ? v : 0;
            if (p.Cabecalhos.TryGetValue("Transfer-Encoding", out var te) && te.Contains("chunked", StringComparison.OrdinalIgnoreCase)) return null;
            if (tam <= 0) return p;
            var rota = Rota(p);
            bool propria = rota != null;
            if (_uploads.Contains(p.Caminho) || propria)
            {
                if (tam > 300L * 1024 * 1024) return null;
                if (propria ? !rota.Autorizado(p) : !TokenValido(p)) { p.CorpoRecusado = true; return p; }   // responde 401 sem ler o corpo
                if (p.Cabecalhos.TryGetValue("Expect", out var expect) && expect.Contains("100-continue", StringComparison.OrdinalIgnoreCase))
                    await ns.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 100 Continue\r\n\r\n"), ct);
                Directory.CreateDirectory(_amb.PastaTemp);
                p.ArquivoCorpo = Path.Combine(_amb.PastaTemp, "rede-" + Guid.NewGuid().ToString("N"));
                using var fs = File.Create(p.ArquivoCorpo);
                long falta = tam;
                int doBuffer = (int)Math.Min(pend.Count, falta);
                if (doBuffer > 0) { await fs.WriteAsync(pend.GetRange(0, doBuffer).ToArray(), ct); falta -= doBuffer; }
                while (falta > 0)
                {
                    using var to = CancellationTokenSource.CreateLinkedTokenSource(ct); to.CancelAfter(TimeSpan.FromSeconds(30));
                    int n = await ns.ReadAsync(buf.AsMemory(0, (int)Math.Min(buf.Length, falta)), to.Token);
                    if (n <= 0) return null;
                    await fs.WriteAsync(buf.AsMemory(0, n), ct); falta -= n;
                }
                return p;
            }
            if (tam > 65536) return null;
            while (pend.Count < tam)
            {
                using var to = CancellationTokenSource.CreateLinkedTokenSource(ct); to.CancelAfter(TimeSpan.FromSeconds(30));
                int n = await ns.ReadAsync(buf, to.Token);
                if (n <= 0) return null;
                pend.AddRange(buf.AsSpan(0, n).ToArray());
            }
            p.Corpo = Encoding.UTF8.GetString(pend.GetRange(0, (int)tam).ToArray());
            if (p.Corpo.Contains('=') && !p.Corpo.TrimStart().StartsWith("{")) Preencher(p.Query, p.Corpo);
            return p;
        }

        static int IndiceFim(List<byte> b)
        {
            for (int i = 0; i + 3 < b.Count; i++) if (b[i] == 13 && b[i + 1] == 10 && b[i + 2] == 13 && b[i + 3] == 10) return i;
            return -1;
        }

        static void Preencher(Dictionary<string, string> d, string q)
        {
            foreach (var par in q.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var i = par.IndexOf('=');
                var k = Uri.UnescapeDataString((i > 0 ? par[..i] : par).Replace('+', ' '));
                var v = i > 0 ? Uri.UnescapeDataString(par[(i + 1)..].Replace('+', ' ')) : "";
                d[k] = v;
            }
        }

        bool TokenValido(Pedido p)
        {
            string t = p.Cabecalhos.TryGetValue("X-GMH-Token", out var h) ? h
                : p.Cabecalhos.TryGetValue("Authorization", out var a) && a.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase) ? a[7..].Trim()
                : p.Q("t");
            if (string.IsNullOrEmpty(t)) return false;
            var b = Encoding.UTF8.GetBytes(t);
            return _amb.Estado.Pareados.ToList().Any(x => x.Token != null && CryptographicOperations.FixedTimeEquals(b, Encoding.UTF8.GetBytes(x.Token)));
        }

        async Task<Resposta> Responder(Pedido p)
        {
            if (p.Cabecalhos.ContainsKey("Origin")) return Erro(L.T("origem bloqueada"), 403);
            if (p.Caminho == "/ping") return Json(new { ok = true, app = "GameModeSync", pc = Environment.MachineName, porta = Porta });
            if (p.Caminho == "/pair") return Parear(p);
            if (Rota(p) is { } rota)
            {
                try { return await rota.Responder(p); }
                catch (Exception ex) { _amb.Registro.Erro(L.F("Rede: {0}", ex.Message)); return Erro(ex.Message, 500); }
            }
            if (p.CorpoRecusado) return Erro(L.T("não autorizado: pareie de novo"), 401);
            if (!TokenValido(p)) return Erro(L.T("não autorizado: pareie de novo"), 401);
            try { return await _rotas(p) ?? Erro(L.T("rota não existe"), 404); }
            catch (Exception ex) { _amb.Registro.Erro(L.F("Rede: {0}", ex.Message)); return Erro(ex.Message, 500); }
        }

        Resposta Parear(Pedido p)
        {
            lock (_lockCodigo) if (DateTime.UtcNow < _bloqueadoAte) return Erro(L.T("muitas tentativas, espere 1 minuto"), 429);
            var dado = (p.Query.TryGetValue("code", out var c1) ? c1 : p.Q("codigo")).Replace(" ", "");
            if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(dado), Encoding.UTF8.GetBytes(Codigo)))
            {
                lock (_lockCodigo) if (++_falhas >= 5) { _bloqueadoAte = DateTime.UtcNow.AddMinutes(1); _falhas = 0; }
                return Erro(L.T("código incorreto"), 401);
            }
            _falhas = 0;
            var nome = (p.Query.TryGetValue("nome", out var n1) ? n1 : p.Q("name")).Trim();
            if (nome.Length == 0) nome = "Aparelho";
            if (nome.Length > 40) nome = nome[..40];
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
            _amb.Mudar(s => s.Pareados.Add(new Pareado { Nome = nome, Token = token, QuandoUtc = DateTime.UtcNow }));
            NovoCodigoAgora();
            _amb.Registro.Info(L.F("Aparelho pareado: {0}", nome));
            AoParear?.Invoke(nome);
            return Json(new { ok = true, token, pc = Environment.MachineName });
        }
    }
}
