// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/PonteRetroArch.cs
//  PONTE DO RETROARCH (0.8): a "Sincronização na nuvem" do RetroArch (Switch, celular, Deck...) com o servidor WebDAV
//  apontando para o GameModeSync. Endereço http://<PC>:<porta>/retroarch/, usuário "retroarch" + a senha mostrada em
//  Configurações (no retroarch.cfg: webdav_url, webdav_username, webdav_password).
//
//  Como funciona:
//  - "saves/" e "states/" do RetroArch são dois jogos da NUVEM (por padrão "RetroArch - Saves" e "RetroArch - States", ou
//    os que já existirem com esses nomes; dá para escolher outros em Configurações). O GameModeSync guarda uma cópia de
//    trabalho deles em <dados>\ponte-retroarch\saves e \states (pastas DELE, nunca a do RetroArch deste PC).
//  - Começo de cada sincronização (o RetroArch pede o manifest.server): o que ficou pendente vai para a nuvem e a cópia
//    de trabalho fica igual à nuvem (EspelharAsync). O manifesto é montado na hora (MD5 de cada arquivo).
//  - PUT/DELETE/MOVE mudam a cópia de trabalho e ficam anotados; no fim (o RetroArch grava o manifest.server) ou 60 s
//    depois da última mudança, vira UMA versão nova na nuvem só com o que mudou (Motor.MudarNaNuvemAsync). Os PCs
//    ligados a esses jogos baixam pelo caminho normal.
//  - Segurança: usuário e senha (Basic ou Digest; 20 erros = 5 min de bloqueio), nada de pedido de navegador, caminho
//    com ".." recusado, save em branco por cima de save com conteúdo recusado (409), e uma sincronização que tenta apagar
//    mais da metade dos saves não apaga nada na nuvem (aviso no Registro). As versões antigas ficam na nuvem.
//  - O resto (config/, system/, deleted/ — as cópias que o próprio RetroArch faz) fica só neste PC, em "outros".
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    public sealed class PonteRetroArch : Servidor.IRotaPropria
    {
        public const string Usuario = "retroarch";
        public string Prefixo => "/retroarch";
        public static readonly string[] Topos = { "saves", "states" };
        const string Realm = "GameModeSync RetroArch";
        static readonly char[] Proibidos = Path.GetInvalidFileNameChars().Concat(new[] { ':', '*', '?', '"', '<', '>', '|' }).Distinct().ToArray();
        static readonly HashSet<string> Protegidos = new(StringComparer.OrdinalIgnoreCase) { "steam_autocloud.vdf", "desktop.ini", "thumbs.db", ".ds_store" };

        readonly Ambiente _amb;
        readonly Func<Motor> _motor;
        readonly SemaphoreSlim _uma = new(1, 1);
        readonly LoginWebDav _login;
        Timer _timer;
        /// <summary>Depois da última mudança, quanto esperar para mandar à nuvem (se o RetroArch não avisar o fim antes).</summary>
        public TimeSpan Espera { get; set; } = TimeSpan.FromSeconds(60);

        /// <summary>(jogo, resumo) quando algo foi para a nuvem; (null, aviso) quando algo foi recusado.</summary>
        public event Action<string, string> Recebido;

        public PonteRetroArch(Ambiente amb, Func<Motor> motor) { _amb = amb; _motor = motor; _login = new(amb,Usuario,Realm,() => Senha); }

        string Base => Path.Combine(_amb.Pasta, "ponte-retroarch");
        string PastaDe(string topo) => Path.Combine(Base, topo);
        string Outros => Path.Combine(Base, "outros");
        string ArqEstado => Path.Combine(Base, "estado.json");

        // ---------------- estado (o que falta mandar e de que versão a cópia veio) ----------------
        sealed class EstadoPonte
        {
            public Dictionary<string, int> Base { get; set; } = new();
            /// <summary>topo -> (arquivo -> true = apagar, false = enviar)</summary>
            public Dictionary<string, Dictionary<string, bool>> Pendentes { get; set; } = new();
        }
        EstadoPonte _est;
        EstadoPonte Est
        {
            get
            {
                if (_est != null) return _est;
                try { _est = File.Exists(ArqEstado) ? Json.Ler<EstadoPonte>(File.ReadAllBytes(ArqEstado)) : null; } catch { }
                _est ??= new EstadoPonte();
                foreach (var t in Topos) if (!_est.Pendentes.ContainsKey(t)) _est.Pendentes[t] = new(StringComparer.OrdinalIgnoreCase);
                foreach (var t in Topos) _est.Pendentes[t] = new Dictionary<string, bool>(_est.Pendentes[t], StringComparer.OrdinalIgnoreCase);
                return _est;
            }
        }
        void SalvarEstado() { Directory.CreateDirectory(Base); File.WriteAllBytes(ArqEstado, Json.Bytes(Est)); }
        public int Pendentes => Topos.Sum(t => Est.Pendentes[t].Count);

        public string Senha
        {
            get
            {
                if (string.IsNullOrEmpty(_amb.Estado.RetroArchSenha)) NovaSenha();
                return _amb.Estado.RetroArchSenha;
            }
        }
        /// <summary>Senha curta e fácil de digitar no teclado da tela (sem 0/o, 1/l/i).</summary>
        public void NovaSenha()
        {
            const string letras = "abcdefghjkmnpqrstuvwxyz23456789";
            var s = new char[10];
            for (int i = 0; i < s.Length; i++) s[i] = letras[RandomNumberGenerator.GetInt32(letras.Length)];
            _amb.Mudar(e => e.RetroArchSenha = new string(s));
        }

        /// <summary>Id do jogo da nuvem de "saves" ou "states" (acha pelo nome ou cria na primeira vez).</summary>
        public static bool OrganizacaoDiferente(string pasta,Versao versao)
        {
            if (versao==null || versao.Arquivos.Count==0) return false;
            var locais=Directory.EnumerateFiles(pasta,"*",new EnumerationOptions {
                RecurseSubdirectories=true, MaxRecursionDepth=2, IgnoreInaccessible=false, AttributesToSkip=FileAttributes.ReparsePoint
            }).Select(f=>Path.GetRelativePath(pasta,f).Replace('\\','/')).Where(f=>!Pastas.Ignorado(f)).ToList();
            return locais.Count>0 && locais.Any(f=>f.Contains('/'))!=versao.Arquivos.Any(a=>a.Caminho.Contains('/'));
        }

        /// <param name="lista">Lista da nuvem já lida (só para mostrar, com criar=false): sem ela, lê a nuvem de novo.</param>
        public async Task<string> JogoId(Motor m, string topo,bool criar=true,List<JogoNuvem> lista=null)
        {
            var id = topo == "saves" ? _amb.Estado.RetroArchSaves : _amb.Estado.RetroArchStates;
            if (!string.IsNullOrEmpty(id) && (lista != null && !criar ? lista.Any(j => j.Id == id) : await m.JogoAsync(id) != null)) return id;
            var palavra = topo == "saves" ? "save" : "state";
            var jogos = (lista != null && !criar ? lista : await m.JogosDaNuvemAsync()).Where(j=>j.PerfilDe==null);
            var nome = topo == "saves" ? "RetroArch - Saves" : "RetroArch - States";
            var existente = jogos.FirstOrDefault(j => j.Nome == nome)
                ?? jogos.FirstOrDefault(j => j.Nome.Contains("retroarch", StringComparison.OrdinalIgnoreCase) && j.Nome.Contains(palavra, StringComparison.OrdinalIgnoreCase));
            if (!criar) return existente?.Id;
            id = existente?.Id ?? await m.CriarJogoSoNaNuvemAsync(nome);
            _amb.Mudar(s => { if (topo == "saves") s.RetroArchSaves = id; else s.RetroArchStates = id; });
            return id;
        }

        /// <summary>Troca o jogo da nuvem de um topo (só sem nada pendente). Devolve o erro ou null.</summary>
        public async Task<string> TrocarJogo(string topo, string id)
        {
            await _uma.WaitAsync();
            try
            {
                if (Est.Pendentes[topo].Count > 0) return L.T("Ainda há mudanças do RetroArch esperando ir para a nuvem. Tente daqui a pouco.");
                _amb.Mudar(s => { if (topo == "saves") s.RetroArchSaves = id; else s.RetroArchStates = id; });
                Est.Base.Remove(topo); SalvarEstado();
                return null;
            }
            finally { _uma.Release(); }
        }

        public bool Autorizado(Servidor.Pedido p) => _login.Autorizado(p);
        Servidor.Resposta PedirLogin(Servidor.Pedido p) => _login.PedirLogin(p);
        static Servidor.Resposta Txt(int st, string t, Dictionary<string,string> cab = null) => new(st,Encoding.UTF8.GetBytes(t ?? ""),"text/plain; charset=utf-8",cab);

        // ================= CAMINHOS =================
        /// <summary>Um lugar do WebDAV: topo ("saves", "states" ou null = outros), caminho dentro dele e o arquivo de verdade.</summary>
        sealed record Lugar(string Rel, string Topo, string Dentro, string Local);

        /// <summary>"/retroarch/saves/Jogo%20X.srm" -> saves, "Jogo X.srm". Recusa "..", nomes estranhos e o que sair da pasta.</summary>
        Lugar Mapear(string bruto)
        {
            if (bruto.Length < Prefixo.Length || !bruto.StartsWith(Prefixo, StringComparison.OrdinalIgnoreCase)) return null;
            var partes = new List<string>();
            foreach (var pedaco in bruto[Prefixo.Length..].Split('/', StringSplitOptions.RemoveEmptyEntries))
            {
                string s;
                try { s = Uri.UnescapeDataString(pedaco); } catch { return null; }
                if (s == "." || s == ".." || s.Length > 200 || s.IndexOfAny(Proibidos) >= 0 || s.Contains('/') || s.Contains('\\')) return null;
                if (s.EndsWith('.') || s.EndsWith(' ') || s.StartsWith(' ')) return null;
                partes.Add(s);
            }
            if (partes.Count > 16) return null;
            var rel = string.Join("/", partes);
            var topo = partes.Count > 0 ? Topos.FirstOrDefault(t => t.Equals(partes[0], StringComparison.OrdinalIgnoreCase)) : null;
            var raiz = topo != null ? PastaDe(topo) : Outros;
            var sub = topo != null ? partes.Skip(1).ToList() : partes;
            var local = sub.Count == 0 ? raiz : Path.GetFullPath(Path.Combine(raiz, Path.Combine(sub.ToArray())));
            if (sub.Count > 0 && !local.StartsWith(raiz.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase)) return null;
            return new Lugar(rel, topo, string.Join("/", sub), local);
        }

        // ================= PEDIDOS =================
        public async Task<Servidor.Resposta> Responder(Servidor.Pedido p)
        {
            if (!_amb.Estado.RetroArchLigado) return Txt(404, "off");
            if (!Autorizado(p)) return PedirLogin(p);
            var lugar = Mapear(p.Bruto);
            if (lugar == null) return Txt(400, "bad path");
            if (p.Metodo is "PUT" or "DELETE" or "MOVE" or "COPY" && Protegidos.Contains(Path.GetFileName(lugar.Local))) return Txt(403, "protected");
            Directory.CreateDirectory(Outros);
            foreach (var t in Topos) Directory.CreateDirectory(PastaDe(t));
            await _uma.WaitAsync();
            try
            {
                switch (p.Metodo)
                {
                    case "OPTIONS":
                        return Txt(200, "", new() { ["DAV"] = "1", ["Allow"] = "OPTIONS, GET, HEAD, PUT, DELETE, MKCOL, COPY, MOVE, PROPFIND", ["MS-Author-Via"] = "DAV" });
                    case "GET":
                    case "HEAD":
                        if (lugar.Rel.Equals("manifest.server", StringComparison.OrdinalIgnoreCase))
                        {
                            await MandarPendentes();
                            await Atualizar();
                            return new(200, Manifesto(), "application/json");
                        }
                        if (lugar.Topo != null && lugar.Dentro.Length > 0 && Protegidos.Contains(Path.GetFileName(lugar.Local))) return Txt(404, "not found");
                        if (!File.Exists(lugar.Local)) return Txt(Directory.Exists(lugar.Local) ? 405 : 404, "not found");
                        return new(200, await File.ReadAllBytesAsync(lugar.Local), "application/octet-stream",
                            new() { ["Last-Modified"] = File.GetLastWriteTimeUtc(lugar.Local).ToString("R") });
                    case "PUT": return await Put(p, lugar);
                    case "MKCOL":
                        if (lugar.Rel.Length == 0 || Directory.Exists(lugar.Local) || File.Exists(lugar.Local)) return Txt(405, "exists");
                        if (!Directory.Exists(Path.GetDirectoryName(lugar.Local))) return Txt(409, "parent missing");
                        Directory.CreateDirectory(lugar.Local);
                        return Txt(201, "");
                    case "DELETE":
                        if (lugar.Rel.Length == 0 || (lugar.Topo != null && lugar.Dentro.Length == 0)) return Txt(403, "no");
                        if (Directory.Exists(lugar.Local)) return Txt(403, "folders are not deleted");
                        if (!File.Exists(lugar.Local)) return Txt(404, "not found");
                        Tirar(lugar);
                        return Txt(204, "");
                    case "COPY":
                    case "MOVE": return CopiarOuMover(p, lugar, p.Metodo == "MOVE");
                    case "PROPFIND": return Propfind(p, lugar);
                    default: return Txt(405, "method not allowed");
                }
            }
            finally { _uma.Release(); }
        }

        async Task<Servidor.Resposta> Put(Servidor.Pedido p, Lugar l)
        {
            if (l.Rel.Length == 0 || Directory.Exists(l.Local)) return Txt(405, "folder");
            var temp = p.ArquivoCorpo;
            if (temp == null) { Directory.CreateDirectory(_amb.PastaTemp); temp = Path.Combine(_amb.PastaTemp, "ra-" + Guid.NewGuid().ToString("N")); File.WriteAllBytes(temp, Array.Empty<byte>()); }
            else p.ArquivoCorpo = null;   // fica com a gente
            try
            {
                // o fim de uma sincronização: o RetroArch grava o manifesto dele -> o que mudou vai para a nuvem
                if (l.Topo == null && l.Rel.Equals("manifest.server", StringComparison.OrdinalIgnoreCase))
                {
                    File.Move(temp, l.Local, true); temp = null;
                    await MandarPendentes();
                    return Txt(201, "");
                }
                if (!Directory.Exists(Path.GetDirectoryName(l.Local)))
                {
                    if (l.Topo == null) return Txt(409, "parent missing (use MKCOL)");
                    Directory.CreateDirectory(Path.GetDirectoryName(l.Local));   // pastas dentro de saves/states: cria sozinho
                }
                if (l.Topo != null && SavePokemon.Corrompido(temp)) { _amb.Registro.Erro(SavePokemon.Alerta); return Txt(409,SavePokemon.Alerta); }
                bool existia = File.Exists(l.Local);
                if (existia && l.Topo != null && Pastas.Hash(temp).emBranco && !Pastas.Hash(l.Local).emBranco)
                {
                    _amb.Registro.Erro(L.F("RetroArch: RECUSEI um save em branco por cima de um save com conteúdo: {0} (o save bom continua na nuvem).", l.Rel));
                    Recebido?.Invoke(null, L.F("RetroArch: recusei um save em branco ({0}).", l.Rel));
                    return Txt(409, "refused: blank file over a save with content");
                }
                if (existia && l.Topo != null && Reducao(l, temp) is string erro) return Txt(409, erro);
                if (existia && Pastas.Hash(temp).sha == Pastas.Hash(l.Local).sha) return Txt(204, "");
                File.Move(temp, l.Local, true); temp = null;
                if (l.Topo != null) Anotar(l.Topo, l.Dentro, false);
                return Txt(existia ? 204 : 201, "");
            }
            finally { if (temp != null) try { File.Delete(temp); } catch { } }
        }

        string Reducao(Lugar l, string fonte) => _motor()?.ConferirPonte(
            l.Topo == "saves" ? _amb.Estado.RetroArchSaves : _amb.Estado.RetroArchStates,
            "RetroArch", new FileInfo(l.Local).Length, new FileInfo(fonte).Length);

        void Tirar(Lugar l)
        {
            File.Delete(l.Local);
            if (l.Topo != null) Anotar(l.Topo, l.Dentro, true);
        }

        Servidor.Resposta CopiarOuMover(Servidor.Pedido p, Lugar de, bool mover)
        {
            if (!p.Cabecalhos.TryGetValue("Destination", out var dest) || string.IsNullOrWhiteSpace(dest)) return Txt(400, "Destination missing");
            var caminho = Uri.TryCreate(dest, UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https") ? u.AbsolutePath : dest;
            var para = Mapear(caminho);
            if (para == null || para.Rel.Length == 0 || (para.Topo != null && para.Dentro.Length == 0)) return Txt(400, "bad destination");
            if (Protegidos.Contains(Path.GetFileName(para.Local))) return Txt(403, "protected");
            if (Directory.Exists(de.Local)) return Txt(403, "folders are not copied");
            if (!File.Exists(de.Local)) return Txt(404, "not found");
            if (!Directory.Exists(Path.GetDirectoryName(para.Local))) return Txt(409, "destination folder missing");
            if (Directory.Exists(para.Local)) return Txt(403, "destination is a folder");
            bool sobrescrever = !(p.Cabecalhos.TryGetValue("Overwrite", out var ow) && ow.Trim().Equals("F", StringComparison.OrdinalIgnoreCase));
            if (para.Topo != null && SavePokemon.Corrompido(de.Local)) { _amb.Registro.Erro(SavePokemon.Alerta); return Txt(409,SavePokemon.Alerta); }
            bool existia = File.Exists(para.Local);
            if (existia && !sobrescrever) return Txt(412, "destination exists");
            if (string.Equals(de.Local, para.Local, StringComparison.OrdinalIgnoreCase)) return Txt(403, "same file");
            if (existia && para.Topo != null && Reducao(para, de.Local) is string erro) return Txt(409, erro);
            File.Copy(de.Local, para.Local, true);
            if (para.Topo != null) Anotar(para.Topo, para.Dentro, false);
            if (mover) Tirar(de);
            return Txt(existia ? 204 : 201, "");
        }

        Servidor.Resposta Propfind(Servidor.Pedido p, Lugar l)
        {
            bool pasta = Directory.Exists(l.Local);
            if (!pasta && !File.Exists(l.Local)) return Txt(404, "not found");
            var depth = p.Cabecalhos.TryGetValue("Depth", out var d) ? d.Trim() : "1";
            var sb = new StringBuilder("<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<D:multistatus xmlns:D=\"DAV:\">\n");
            void Item(string rel, FileSystemInfo fi)
            {
                bool ehPasta = fi is DirectoryInfo;
                var href = Prefixo + "/" + string.Join("/", rel.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.EscapeDataString)) + (ehPasta && rel.Length > 0 ? "/" : "");
                sb.Append("<D:response><D:href>").Append(WebUtility.HtmlEncode(href)).Append("</D:href><D:propstat><D:prop>");
                sb.Append("<D:displayname>").Append(WebUtility.HtmlEncode(rel.Length == 0 ? "retroarch" : rel.Split('/')[^1])).Append("</D:displayname>");
                sb.Append("<D:getlastmodified>").Append(fi.LastWriteTimeUtc.ToString("R")).Append("</D:getlastmodified>");
                if (ehPasta) sb.Append("<D:resourcetype><D:collection/></D:resourcetype>");
                else sb.Append("<D:resourcetype/><D:getcontentlength>").Append(((FileInfo)fi).Length).Append("</D:getcontentlength>");
                sb.Append("</D:prop><D:status>HTTP/1.1 200 OK</D:status></D:propstat></D:response>\n");
            }
            if (pasta)
            {
                var di = new DirectoryInfo(l.Local);
                Item(l.Rel, di);
                if (depth != "0")
                {
                    var filhos = di.EnumerateFileSystemInfos().Where(f => !Protegidos.Contains(f.Name)).Take(5000).ToList();
                    if (l.Rel.Length == 0) filhos = filhos.Where(f => !f.Name.Equals("manifest.server", StringComparison.OrdinalIgnoreCase)).Concat(Topos.Select(t => (FileSystemInfo)new DirectoryInfo(PastaDe(t)))).ToList();
                    foreach (var f in filhos) Item(l.Rel.Length == 0 ? f.Name : l.Rel + "/" + f.Name, f);
                }
            }
            else Item(l.Rel, new FileInfo(l.Local));
            sb.Append("</D:multistatus>");
            return new(207, Encoding.UTF8.GetBytes(sb.ToString()), "application/xml; charset=utf-8");
        }

        // ================= MANIFESTO =================
        /// <summary>
        /// manifest.server montado na hora: saves/ e states/ pelos arquivos da cópia de trabalho (MD5 de cada um), o resto pelo
        /// manifesto que o RetroArch gravou. Um save que sumiu continua na lista com o MD5 antigo: assim o RetroArch nunca
        /// apaga um save do aparelho só porque outro aparelho apagou.
        /// </summary>
        byte[] Manifesto()
        {
            var itens = new SortedDictionary<string, JsonNode>(StringComparer.Ordinal);
            var guardado = Path.Combine(Outros, "manifest.server");
            try
            {
                if (File.Exists(guardado) && JsonNode.Parse(File.ReadAllBytes(guardado)) is JsonArray arr)
                    foreach (var n in arr)
                        if (n?["path"]?.GetValue<string>() is { Length: > 0 } c && !itens.ContainsKey(c)) itens[c] = n.DeepClone();
            }
            catch (Exception ex) { _amb.Registro.Info("RetroArch: manifest.server " + ex.Message); }
            foreach (var t in Topos)
            {
                var raiz = PastaDe(t);
                if (!Directory.Exists(raiz)) continue;
                foreach (var f in Directory.EnumerateFiles(raiz, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
                {
                    var rel = Path.GetRelativePath(raiz, f).Replace('\\', '/');
                    if (Protegidos.Contains(Path.GetFileName(f)) || Pastas.Ignorado(rel)) continue;
                    string md5;
                    try { using var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); md5 = Convert.ToHexString(MD5.HashData(fs)).ToLowerInvariant(); }
                    catch { continue; }
                    itens[t + "/" + rel] = new JsonObject { ["path"] = t + "/" + rel, ["hash"] = md5 };
                }
            }
            var saida = new JsonArray();
            foreach (var n in itens.Values) saida.Add(n);
            return Encoding.UTF8.GetBytes(saida.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }

        // ================= NUVEM =================
        void Anotar(string topo, string dentro, bool apagar)
        {
            Est.Pendentes[topo][dentro] = apagar;
            SalvarEstado();
            _timer ??= new Timer(_ => _ = MandarSozinho());
            _timer.Change(Espera, Timeout.InfiniteTimeSpan);
        }

        async Task MandarSozinho()
        {
            await _uma.WaitAsync();
            try { await MandarPendentes(); }
            catch (Exception ex) { _amb.Registro.Erro("RetroArch: " + ex.Message); }
            finally { _uma.Release(); }
        }

        /// <summary>Manda à nuvem o que está pendente agora (para testes e para o botão; sem esperar o minuto).</summary>
        public async Task MandarAgora() => await MandarSozinho();

        /// <summary>O que mudou vira UMA versão nova em cada jogo da nuvem. Falhou (sem internet...) = fica para a próxima.</summary>
        async Task MandarPendentes()
        {
            var m = _motor();
            if (m == null) return;
            foreach (var t in Topos)
            {
                var pend = Est.Pendentes[t];
                if (pend.Count == 0) continue;
                var id = await JogoId(m, t);
                var enviar = pend.Where(x => !x.Value).Select(x => x.Key).ToList();
                var apagar = pend.Where(x => x.Value).Select(x => x.Key).ToList();
                // muita coisa apagada de uma vez (cartão formatado? pasta trocada?): não apaga nada na nuvem
                var jogo = await m.JogoAsync(id);
                int naNuvem = jogo?.Atual?.Arquivos?.Count ?? 0;
                if (apagar.Count >= 3 && apagar.Count * 2 > naNuvem)
                {
                    _amb.Registro.Erro(L.F("RetroArch: o aparelho pediu para apagar {0} de {1} arquivos de \"{2}\" de uma vez. Não apaguei nada na nuvem (por segurança).", apagar.Count, naNuvem, jogo?.Nome ?? t));
                    Recebido?.Invoke(null, L.F("RetroArch: pedido para apagar {0} saves de uma vez foi ignorado (por segurança).", apagar.Count));
                    apagar.Clear();
                }
                var (erro, versao, mudados) = await m.MudarNaNuvemAsync(id, PastaDe(t), enviar, apagar, "RetroArch", "retroarch");
                if (erro != null) { _amb.Registro.Erro(L.F("RetroArch: não consegui mandar para a nuvem ({0}). Tento de novo depois.", erro)); continue; }
                pend.Clear();
                Est.Base.Remove(t);   // na próxima sincronização a cópia fica igual à nuvem (com o que os outros mandaram)
                SalvarEstado();
                if (mudados > 0) Recebido?.Invoke(jogo?.Nome ?? t, L.F("RetroArch: {0} arquivo(s) foram para a nuvem (versão {1}).", mudados, versao));
            }
        }

        /// <summary>Deixa a cópia de trabalho de cada topo igual à nuvem (só quando não há nada pendente nele).</summary>
        async Task Atualizar()
        {
            var m = _motor();
            if (m == null) return;
            foreach (var t in Topos)
            {
                if (Est.Pendentes[t].Count > 0) continue;
                try
                {
                    var id = await JogoId(m, t);
                    var n = await m.JogoAsync(id);
                    int num = n?.Atual?.Numero ?? 0;
                    if (Est.Base.TryGetValue(t, out var b) && b == num) continue;
                    var erro = await m.EspelharAsync(id, PastaDe(t));
                    if (erro != null) { _amb.Registro.Erro("RetroArch: " + erro); continue; }
                    Est.Base[t] = num; SalvarEstado();
                }
                catch (Exception ex) { _amb.Registro.Erro(L.F("RetroArch: não consegui olhar a nuvem ({0}).", ex.Message)); }
            }
        }
    }
}
