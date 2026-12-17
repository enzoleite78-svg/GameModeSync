// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/PonteSwitch.cs
//  PONTE DO SWITCH: o app GameModeHub-Switch (o mesmo de sempre) conversa com o GameModeSync pela rede de casa, com as
//  MESMAS rotas e respostas em texto (TAB) que ele usa com o GameModeHub — não precisa de versão nova no Switch.
//  - SWITCH -> NUVEM: /switch/comecar (quantos arquivos e bytes), /switch/pasta, /switch/enviar (cada arquivo, conferido
//    pelo SHA-256 calculado no Switch) e /switch/confirmar: confere se chegou tudo, recusa save em branco e manda DIRETO
//    PARA A NUVEM, no jogo "Saves do Switch", na pasta "<código do jogo>/<usuário do Switch>/" (Motor.SubstituirNaNuvemAsync).
//    As versões antigas ficam na nuvem (10 + as "para sempre").
//  - NUVEM -> SWITCH (manual): /switch/jogos (o que a nuvem tem), /switch/versoes (a versão mais nova e as anteriores de
//    cada usuário), /switch/arquivos e /switch/baixar: o app do Switch baixa conferindo o SHA-256 e grava um backup do
//    JKSV; você restaura pelo JKSV.
//  - O jogo "Saves do Switch" é criado sozinho na nuvem (sem pasta neste PC) na primeira vez.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    public sealed class PonteSwitch
    {
        public static readonly string[] Uploads = { "/switch/enviar" };
        static readonly Regex ChaveValida = new("^[0-9A-F]{16}(-aparelho)?$", RegexOptions.Compiled);
        const int MaxArquivos = 20000;

        readonly Func<Motor> _motor;
        readonly Ambiente _amb;
        readonly SemaphoreSlim _uma = new(1, 1);
        readonly object _trava = new();
        sealed class Envio { public string Jogo, Usuario; public int Arquivos; public long Bytes; }
        readonly Dictionary<string, Envio> _envios = new();

        public PonteSwitch(Ambiente amb, Func<Motor> motor) { _amb = amb; _motor = motor; }

        string Base => Path.Combine(_amb.Pasta, "ponte-switch");
        string Recebendo(string chave) => Path.Combine(Base, "recebendo", chave);
        string Baixando => Path.Combine(Base, "baixando");

        public event Action<string, string> Recebido;

        static Servidor.Resposta Txt(bool ok, string texto) =>
            new(ok ? 200 : 400, Encoding.UTF8.GetBytes((ok ? "OK\t" : "ERRO\t") + texto), "text/plain; charset=utf-8");
        static Servidor.Resposta Texto(string s) => new(200, Encoding.UTF8.GetBytes(s), "text/plain; charset=utf-8");
        static string Campo(string s) => (s ?? "").Replace('\t', ' ').Replace('\n', ' ').Replace('\r', ' ');

        /// <summary>O jogo "Saves do Switch" da nuvem (cria na primeira vez).</summary>
        public async Task<string> JogoId(Motor m,bool criar=true)
        {
            var id = _amb.Estado.PonteSwitchJogo;
            if (!string.IsNullOrEmpty(id) && await m.JogoAsync(id) != null) return id;
            var existente = (await m.JogosDaNuvemAsync()).FirstOrDefault(j => j.PerfilDe==null && j.Nome == "Saves do Switch");
            if (!criar) return existente?.Id;
            id = existente?.Id ?? await m.CriarJogoSoNaNuvemAsync("Saves do Switch");
            _amb.Mudar(s => s.PonteSwitchJogo = id);
            return id;
        }

        /// <summary>Nome de usuário do Switch como nome de pasta (tira o que o Windows não aceita).</summary>
        static string PastaDoUsuario(string u)
        {
            u = new string((u ?? "").Where(c => !char.IsControl(c) && !Path.GetInvalidFileNameChars().Contains(c)).ToArray()).Trim().TrimEnd('.');
            if (u.Length == 0) u = "Switch";
            return u.Length > 40 ? u[..40] : u;
        }

        static string Hex(string s) => Convert.ToHexString(Encoding.UTF8.GetBytes(s));
        static string DeHex(string h) { try { return Encoding.UTF8.GetString(Convert.FromHexString(h)); } catch { return null; } }

        public async Task<Servidor.Resposta> Responder(Servidor.Pedido p)
        {
            var m = _motor();
            if (m == null) return Txt(false, L.T("Escolha primeiro onde guardar os saves no GameModeSync."));
            await _uma.WaitAsync();
            try
            {
                var id = await JogoId(m);
                switch (p.Caminho)
                {
                    case "/switch/estado" when p.Metodo == "GET": return await EstadoConsole.Ler(m,id,p,false);
                    case "/switch/jogos": return await Jogos(m, id);
                    case "/switch/versoes": return await VersoesTexto(m, id, p.Q("id"));
                    case "/switch/arquivos": return await Arquivos(m, id, p.Q("id"), p.Q("v"));
                    case "/switch/baixar": return Baixar(p.Q("id"), p.Q("v"), p.Q("nome"));
                    case "/switch/comecar": return Comecar(p.Q("id"), p.Q("jogo"), p.Q("usuario"), int.TryParse(p.Q("n"), out var n) ? n : 0, long.TryParse(p.Q("bytes"), out var b) ? b : 0);
                    case "/switch/pasta": return CriarPasta(p.Q("id"), p.Q("nome"));
                    case "/switch/enviar": return ReceberArquivo(p);
                    case "/switch/confirmar": return await Confirmar(m, id, p.Q("id"),p);
                    case "/switch/aplicar": return Txt(true, "guardado\t" + L.T("Não há emulador aqui: o save está na nuvem."));
                    default: return null;
                }
            }
            finally { _uma.Release(); }
        }

        // ---------------- Switch -> nuvem ----------------
        Servidor.Resposta Comecar(string chave, string jogo, string usuario, int arquivos, long bytes)
        {
            if (!ChaveValida.IsMatch(chave ?? "")) return Txt(false, L.T("código de jogo inválido"));
            if (arquivos <= 0) return Txt(false, L.T("este save está vazio"));
            if (arquivos > MaxArquivos) return Txt(false, L.T("arquivos demais neste save"));
            lock (_trava)
            {
                try
                {
                    var disco = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(_amb.Pasta)));
                    if (disco.AvailableFreeSpace < bytes * 3 + 200L * 1024 * 1024) return Txt(false, L.T("o PC está sem espaço no disco"));
                }
                catch { }
                var st = Recebendo(chave);
                if (Directory.Exists(st)) Directory.Delete(st, true);
                Directory.CreateDirectory(st);
                _envios[chave] = new Envio { Jogo = Limpo(jogo, 120), Usuario = Limpo(usuario, 40), Arquivos = arquivos, Bytes = bytes };
            }
            return Txt(true, "");
        }

        static string Limpo(string s, int max)
        {
            s = new string((s ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
            return s.Length > max ? s[..max] : s;
        }

        /// <summary>Saves do Switch podem ter espaço, acento e muitas pastas: recusa só o que o Windows não grava e o que sai da pasta.</summary>
        static string CaminhoSeguro(string baseDir, string nome)
        {
            if (string.IsNullOrEmpty(nome) || nome.Length > 700) return null;
            var partes = nome.Split('/');
            if (partes.Length > 16) return null;
            foreach (var p in partes)
            {
                if (p.Length == 0 || p.Length > 200 || p.EndsWith('.') || p.EndsWith(' ') || p.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
                if (Regex.IsMatch(p, @"^(con|prn|aux|nul|com\d|lpt\d)(\..*)?$", RegexOptions.IgnoreCase)) return null;
            }
            var raiz = Path.GetFullPath(baseDir) + Path.DirectorySeparatorChar;
            var full = Path.GetFullPath(Path.Combine(raiz, Path.Combine(partes)));
            return full.StartsWith(raiz, StringComparison.OrdinalIgnoreCase) ? full : null;
        }

        Servidor.Resposta CriarPasta(string chave, string nome)
        {
            lock (_trava)
            {
                if (!_envios.ContainsKey(chave ?? "")) return Txt(false, L.T("envio não começado"));
                var d = CaminhoSeguro(Recebendo(chave), nome);
                if (d == null) return Txt(false, L.F("nome que o Windows não aceita: {0}", nome));
                Directory.CreateDirectory(d);
                return Txt(true, "");
            }
        }

        static string Sha(string arquivo) { using var f = File.OpenRead(arquivo); return Convert.ToHexString(SHA256.HashData(f)); }

        Servidor.Resposta ReceberArquivo(Servidor.Pedido p)
        {
            var chave = p.Q("id"); var nome = p.Q("nome");
            lock (_trava)
            {
                if (!_envios.ContainsKey(chave)) return Txt(false, L.T("envio não começado"));
                var d = CaminhoSeguro(Recebendo(chave), nome);
                if (d == null) return Txt(false, L.F("nome que o Windows não aceita: {0}", nome));
                if (File.Exists(d)) return Txt(false, L.F("arquivo repetido: {0}", nome));
                Directory.CreateDirectory(Path.GetDirectoryName(d));
                if (p.ArquivoCorpo == null) { File.WriteAllBytes(d, Array.Empty<byte>()); return Txt(true, ""); }
                if (!string.Equals(Sha(p.ArquivoCorpo), p.Q("sha"), StringComparison.OrdinalIgnoreCase)) return Txt(false, L.T("o arquivo chegou diferente, tente de novo"));
                File.Move(p.ArquivoCorpo, d);
                p.ArquivoCorpo = null;
                return Txt(true, "");
            }
        }

        async Task<Servidor.Resposta> Confirmar(Motor m, string id, string chave,Servidor.Pedido p)
        {
            Envio envio;
            string st;
            lock (_trava)
            {
                if (!_envios.TryGetValue(chave ?? "", out envio)) return Txt(false, L.T("envio não começado"));
                st = Recebendo(chave);
            }
            var arq = Directory.Exists(st) ? Directory.GetFiles(st, "*", SearchOption.AllDirectories) : Array.Empty<string>();
            long bytes = arq.Sum(a => new FileInfo(a).Length);
            if (arq.Length != envio.Arquivos || bytes != envio.Bytes) return Txt(false, L.T("o save chegou incompleto, tente de novo"));
            var ret = Pastas.Olhar(st);
            if (ret.Arquivos.Count > 0 && ret.EmBranco) return Txt(false, L.T("este save está em branco, não guardei"));
            var usuario = PastaDoUsuario(envio.Usuario);
            var (erro, versao) = await m.SubstituirNaNuvemAsync(id, $"{chave}/{usuario}", st, L.F("Nintendo Switch ({0})", usuario), "switch");
            if (erro != null) return new(409, Encoding.UTF8.GetBytes("ERRO\t" + erro), "text/plain; charset=utf-8");
            EstadoConsole.Registrar(m,p,$"{chave}/{usuario}",st);
            lock (_trava) { _envios.Remove(chave); try { Directory.Delete(st, true); } catch { } }
            var nome = envio.Jogo.Length > 0 ? envio.Jogo : chave;
            GuardarNome(chave, nome);
            var resumo = L.F("{0} foi para a nuvem (versão {1}).", nome, versao);
            Recebido?.Invoke(nome, resumo);
            return Txt(true, "guardado\t" + resumo);
        }

        // ---------------- nuvem -> Switch ----------------
        /// <summary>Para cada "código/usuário" da nuvem, a versão mais nova em que ele mudou (data mostrada no Switch).</summary>
        static Dictionary<string, Versao> UltimaMudanca(JogoNuvem n)
        {
            var r = new Dictionary<string, Versao>(StringComparer.OrdinalIgnoreCase);
            var versoes = (n.Atual != null ? new[] { n.Atual } : Array.Empty<Versao>()).Concat(n.Anteriores).ToList();
            string Assinatura(Versao v, string pref) => string.Join("|", v.Arquivos.Where(a => a.Caminho.StartsWith(pref, StringComparison.OrdinalIgnoreCase)).Select(a => a.Caminho + ":" + a.Sha256));
            foreach (var pref in Prefixos(n.Atual))
            {
                Versao ultima = n.Atual;
                var ass = Assinatura(n.Atual, pref + "/");
                for (int i = 1; i < versoes.Count && Assinatura(versoes[i], pref + "/") == ass; i++) ultima = versoes[i];
                r[pref] = ultima;
            }
            return r;
        }

        /// <summary>"código/usuário" que existem numa versão.</summary>
        static List<string> Prefixos(Versao v) =>
            v == null ? new() : v.Arquivos.Select(a => a.Caminho.Split('/')).Where(p => p.Length >= 3 && ChaveValida.IsMatch(p[0])).Select(p => p[0] + "/" + p[1]).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        async Task<Servidor.Resposta> Jogos(Motor m, string id)
        {
            var n = await m.JogoAsync(id);
            var s = new StringBuilder();
            s.Append($"E\t{Campo(L.T("GameModeSync (nuvem)"))}\t\t\n");
            if (n?.Atual != null)
                foreach (var (pref, v) in UltimaMudanca(n))
                {
                    var partes = pref.Split('/');
                    s.Append($"J\t{partes[0]}\t{v.QuandoUtc.ToLocalTime():dd/MM HH:mm}\t{Campo(partes[1])}\n");
                }
            return Texto(s.ToString());
        }

        /// <summary>O que dá para trazer: cada versão da nuvem em que o save deste jogo mudou (id "n&lt;versão&gt;.&lt;usuário em hex&gt;").</summary>
        async Task<Servidor.Resposta> VersoesTexto(Motor m, string id, string chave)
        {
            if (!ChaveValida.IsMatch(chave ?? "")) return Texto("");
            var n = await m.JogoAsync(id);
            var s = new StringBuilder();
            if (n?.Atual == null) return Texto("");
            var versoes = new[] { n.Atual }.Concat(n.Anteriores).ToList();
            foreach (var usuario in Prefixos(n.Atual).Concat(n.Anteriores.SelectMany(Prefixos)).Where(p => p.StartsWith(chave + "/", StringComparison.OrdinalIgnoreCase)).Select(p => p.Split('/')[1]).Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var pref = $"{chave}/{usuario}/";
                string anterior = null;
                foreach (var v in versoes)
                {
                    var ass = string.Join("|", v.Arquivos.Where(a => a.Caminho.StartsWith(pref, StringComparison.OrdinalIgnoreCase)).Select(a => a.Caminho + ":" + a.Sha256));
                    if (ass.Length == 0 || ass == anterior) continue;
                    anterior = ass;
                    var titulo = v == n.Atual ? L.F("Nuvem, mais novo ({0})", v.QuandoUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm")) : L.F("Nuvem, versão {0} ({1})", v.Numero, v.QuandoUtc.ToLocalTime().ToString("dd/MM/yyyy HH:mm"));
                    s.Append($"n{v.Numero}.{Hex(usuario)}\t{Campo(titulo)}\t{Campo(usuario)}\n");
                }
            }
            return Texto(s.ToString());
        }

        /// <summary>Monta a versão pedida numa pasta do GameModeSync e devolve a lista (D pasta / F tamanho SHA-256 arquivo).</summary>
        async Task<Servidor.Resposta> Arquivos(Motor m, string id, string chave, string v)
        {
            var (num, usuario) = LerVersao(v);
            if (!ChaveValida.IsMatch(chave ?? "") || usuario == null) return Txt(false, L.T("o PC não tem este save"));
            var pasta = PastaBaixando(chave, v);
            var erro = await m.MontarParteAsync(id, num, $"{chave}/{usuario}", pasta);
            if (erro != null || !Directory.Exists(pasta) || Directory.GetFiles(pasta, "*", SearchOption.AllDirectories).Length == 0) return Txt(false, erro ?? L.T("o PC não tem este save"));
            var s = new StringBuilder();
            foreach (var d in Directory.GetDirectories(pasta, "*", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal)) s.Append($"D\t{Path.GetRelativePath(pasta, d).Replace('\\', '/')}\n");
            foreach (var f in Directory.GetFiles(pasta, "*", SearchOption.AllDirectories)) s.Append($"F\t{new FileInfo(f).Length}\t{Sha(f)}\t{Path.GetRelativePath(pasta, f).Replace('\\', '/')}\n");
            return Texto(s.ToString());
        }

        Servidor.Resposta Baixar(string chave, string v, string nome)
        {
            if (!ChaveValida.IsMatch(chave ?? "") || LerVersao(v).usuario == null) return Txt(false, L.T("o PC não achou este arquivo"));
            var f = CaminhoSeguro(PastaBaixando(chave, v), nome);
            if (f == null || !File.Exists(f)) return Txt(false, L.T("o PC não achou este arquivo"));
            return new Servidor.Resposta(200, File.ReadAllBytes(f), "application/octet-stream");
        }

        static (int num, string usuario) LerVersao(string v)
        {
            var mt = Regex.Match(v ?? "", @"^n(\d+)\.([0-9A-F]+)$");
            if (!mt.Success) return (0, null);
            var u = DeHex(mt.Groups[2].Value);
            return u == null || u != PastaDoUsuario(u) ? (0, null) : (int.Parse(mt.Groups[1].Value), u);
        }

        string PastaBaixando(string chave, string v) => Path.Combine(Baixando, chave, v);

        // ---------------- nomes (o Switch manda o nome do jogo) ----------------
        string ArquivoNomes => Path.Combine(Base, "nomes.json");
        public Dictionary<string, string> Nomes()
        {
            try { return System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ArquivoNomes)) ?? new(); } catch { return new(); }
        }
        void GuardarNome(string chave, string nome)
        {
            try { var n = Nomes(); n[chave] = nome; Directory.CreateDirectory(Base); File.WriteAllText(ArquivoNomes, System.Text.Json.JsonSerializer.Serialize(n)); } catch { }
        }
    }
}
