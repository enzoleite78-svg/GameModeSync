// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Detector.cs
//  ACHAR OS SAVES SOZINHO ("Procurar jogos neste PC"). Três fontes:
//   1. EMULADORES: pastas conhecidas (AppData/Documentos) e instalações portáteis (procura o .exe em Documentos\emuladores,
//      Arquivos de Programas e afins) de Cemu, Dolphin, PCSX2, DuckStation, PPSSPP, RPCS3, Vita3K, Azahar/Lime3DS/Citra,
//      RetroArch, Eden/Ryujinx.
//   2. STEAM: jogos instalados (libraryfolders.vdf + appmanifest_*.acf) e se usam o Steam Cloud (o banco diz, ou existe
//      userdata\<usuário>\<appid>\remote): aí a tela avisa que pode dar conflito.
//   3. LUDUSAVI MANIFEST (de Matthew T. Kennerly / mtkennerly, licença MIT, https://github.com/mtkennerly/ludusavi-manifest):
//      banco aberto com onde milhares de jogos de PC guardam o save. Baixado do GitHub dele (~18 MB) e guardado em
//      <dados>\ludusavi; atualizado a cada 7 dias. Lido aqui com um leitor de YAML pequeno, só do jeito que o banco é escrito.
//  Regras de segurança: só sugere PASTAS que existem, nunca a pasta de instalação do jogo (<base>/<root>), nunca pastas
//  largas (Documentos, AppData, "My Games"...) nem as recusadas por Pastas.Proibida. Nada é adicionado sem você escolher.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    /// <summary>As pastas do Windows onde procurar (trocáveis nos testes).</summary>
    public sealed class Raizes
    {
        public string Usuario, AppData, LocalAppData, Documentos, ProgramData, Publico, Windows, NomeUsuario;
        /// <summary>Onde procurar emuladores portáteis (o .exe), até 3 níveis para dentro.</summary>
        public List<string> Programas = new();
        /// <summary>Pasta da Steam (null = não instalada).</summary>
        public string Steam;

        /// <summary>
        /// Para TESTE: um "PC de mentira" dentro de uma pasta (Usuario, AppData\Roaming, AppData\Local, Documents, ProgramData,
        /// Public, emuladores, Steam). Usado com a variável GMS_RAIZES_TESTE.
        /// </summary>
        public static Raizes DeTeste(string p) => new()
        {
            Usuario = p, AppData = Path.Combine(p, "AppData", "Roaming"), LocalAppData = Path.Combine(p, "AppData", "Local"),
            Documentos = Path.Combine(p, "Documents"), ProgramData = Path.Combine(p, "ProgramData"), Publico = Path.Combine(p, "Public"),
            Windows = Path.Combine(p, "Windows"), NomeUsuario = "teste",
            Programas = new() { Path.Combine(p, "emuladores") },
            Steam = Directory.Exists(Path.Combine(p, "Steam")) ? Path.Combine(p, "Steam") : null,
        };

        /// <summary>As do Windows, ou as de teste se GMS_RAIZES_TESTE estiver definida.</summary>
        public static Raizes Atuais()
        {
            var t = Environment.GetEnvironmentVariable("GMS_RAIZES_TESTE");
            return string.IsNullOrWhiteSpace(t) ? DoWindows() : DeTeste(t.Trim());
        }

        public static Raizes DoWindows()
        {
            string P(Environment.SpecialFolder f) { try { return Environment.GetFolderPath(f); } catch { return null; } }
            var r = new Raizes
            {
                Usuario = P(Environment.SpecialFolder.UserProfile), AppData = P(Environment.SpecialFolder.ApplicationData),
                LocalAppData = P(Environment.SpecialFolder.LocalApplicationData), Documentos = P(Environment.SpecialFolder.MyDocuments),
                ProgramData = P(Environment.SpecialFolder.CommonApplicationData), Windows = P(Environment.SpecialFolder.Windows),
                Publico = Environment.GetEnvironmentVariable("PUBLIC"), NomeUsuario = Environment.UserName,
            };
            foreach (var p in new[]
            {
                Path.Combine(r.Documentos ?? "", "emuladores"), Path.Combine(r.Documentos ?? "", "Emulators"), Path.Combine(r.Usuario ?? "", "emuladores"),
                Path.Combine(r.Usuario ?? "", "Emulators"), Path.Combine(r.LocalAppData ?? "", "Programs"), P(Environment.SpecialFolder.ProgramFiles),
                P(Environment.SpecialFolder.ProgramFilesX86), Path.Combine(r.Usuario ?? "", "Desktop"), Path.Combine(r.Usuario ?? "", "Downloads"),
            })
                if (!string.IsNullOrEmpty(p) && Directory.Exists(p) && !r.Programas.Contains(p, StringComparer.OrdinalIgnoreCase)) r.Programas.Add(p);
            try
            {
                if (!OperatingSystem.IsWindows()) return r;
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
                var s = (k?.GetValue("SteamPath") as string)?.Replace('/', '\\');
                if (!string.IsNullOrEmpty(s) && Directory.Exists(s)) r.Steam = s;
            }
            catch { }
            return r;
        }
    }

    /// <summary>Um save achado: o que é, a pasta e o que tem dentro.</summary>
    public sealed class Achado
    {
        /// <summary>"emulador", "steam" ou "pc".</summary>
        public string Tipo { get; init; }
        public string Nome { get; init; }
        public string Pasta { get; init; }
        public List<string> Processos { get; init; } = new();
        public int? SteamId { get; init; }
        /// <summary>O jogo usa o Steam Cloud: GameModeSync + Steam Cloud ao mesmo tempo podem dar conflito.</summary>
        public bool SteamCloud { get; init; }
        public Retrato Retrato { get; init; }
    }

    // =============================== LUDUSAVI ===============================
    public static class Ludusavi
    {
        public const string Url = "https://raw.githubusercontent.com/mtkennerly/ludusavi-manifest/master/data/manifest.yaml";
        public const string Pagina = "https://github.com/mtkennerly/ludusavi-manifest";

        public sealed class Jogo
        {
            public string Nome;
            public int? SteamId;
            public bool SteamCloud;
            /// <summary>Caminhos de SAVE que valem no Windows (com as marcas &lt;winAppData&gt; etc.).</summary>
            public List<string> Saves = new();
            public List<string> SavesLinux = new();
            public List<string> ExecutaveisLinux = new();
            /// <summary>Nomes dos programas do jogo no Windows (sem ".exe"), da parte "launch" do banco.</summary>
            public List<string> Exes = new();
        }

        public static string Arquivo(string pastaDados) => Path.Combine(pastaDados, "ludusavi", "manifest.yaml");

        /// <summary>O banco já baixado (ou o de teste), sem baixar nada. null = ainda não tem.</summary>
        public static string ArquivoExistente(string pastaDados)
        {
            var teste = Environment.GetEnvironmentVariable("GMS_LUDUSAVI_TESTE");
            if (!string.IsNullOrWhiteSpace(teste)) return File.Exists(teste) ? teste : null;
            var a = Arquivo(pastaDados);
            return File.Exists(a) ? a : null;
        }

        /// <summary>Baixa (ou atualiza, se tiver mais de 7 dias) o banco. Sem internet, usa o que já tem. Devolve (arquivo, erro).</summary>
        public static async Task<(string arquivo, string erro)> BaixarAsync(string pastaDados, HttpClient http, bool forcar = false, CancellationToken ct = default)
        {
            var teste = Environment.GetEnvironmentVariable("GMS_LUDUSAVI_TESTE");   // teste: banco pequeno de mentira, sem internet
            if (!string.IsNullOrWhiteSpace(teste)) return File.Exists(teste) ? (teste, null) : (null, "GMS_LUDUSAVI_TESTE: " + teste);
            var arq = Arquivo(pastaDados);
            var etq = arq + ".etag";
            if (!forcar && File.Exists(arq) && DateTime.UtcNow - File.GetLastWriteTimeUtc(arq) < TimeSpan.FromDays(7)) return (arq, null);
            Directory.CreateDirectory(Path.GetDirectoryName(arq));
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, Url);
                req.Headers.UserAgent.ParseAdd("GameModeSync");
                if (File.Exists(arq) && File.Exists(etq)) req.Headers.TryAddWithoutValidation("If-None-Match", File.ReadAllText(etq).Trim());
                using var r = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
                if (r.StatusCode == System.Net.HttpStatusCode.NotModified) { File.SetLastWriteTimeUtc(arq, DateTime.UtcNow); return (arq, null); }
                r.EnsureSuccessStatusCode();
                var tmp = arq + ".baixando";
                using (var f = new FileStream(tmp, FileMode.Create, FileAccess.Write)) await r.Content.CopyToAsync(f, ct);
                if (new FileInfo(tmp).Length < 1024 * 1024) { File.Delete(tmp); throw new IOException(L.T("o banco de jogos veio incompleto")); }
                File.Move(tmp, arq, true);
                if (r.Headers.ETag != null) File.WriteAllText(etq, r.Headers.ETag.ToString());
                return (arq, null);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                return File.Exists(arq) ? (arq, null) : (null, L.F("Não consegui baixar o banco de jogos do Ludusavi: {0}", ex.Message));
            }
        }

        public static List<Jogo> Ler(string arquivo)
        {
            using var r = new StreamReader(arquivo, Encoding.UTF8);
            return Ler(r);
        }

        /// <summary>Leitor de YAML pequeno, só para o formato do banco (blocos com 2 espaços, chaves entre aspas ou não).</summary>
        public static List<Jogo> Ler(TextReader r)
        {
            var lista = new List<Jogo>();
            Jogo j = null; string secao = null, caminho = null, sub = null;
            var tags = new List<string>(); var quando = new List<Dictionary<string, string>>();

            void FecharCaminho()
            {
                if (j != null && caminho != null && tags.Contains("save"))
                {
                    bool windows = quando.Count == 0 || quando.Any(q => !q.TryGetValue("os", out var os) || os == "windows");
                    if (windows) j.Saves.Add(caminho);
                    if (quando.Count == 0 || quando.Any(q => !q.TryGetValue("os", out var os) || os == "linux")) j.SavesLinux.Add(caminho);
                }
                caminho = null; sub = null; tags.Clear(); quando = new();
            }

            string linha;
            while ((linha = r.ReadLine()) != null)
            {
                if (linha.Length == 0 || linha.StartsWith("---") || linha.TrimStart().StartsWith("#")) continue;
                int ind = 0; while (ind < linha.Length && linha[ind] == ' ') ind++;
                var c = linha[ind..];
                if (ind == 0)
                {
                    FecharCaminho();
                    var (k, _) = Chave(c);
                    if (k == null) { j = null; continue; }
                    j = new Jogo { Nome = k }; lista.Add(j); secao = null;
                    continue;
                }
                if (j == null) continue;
                if (ind == 2) { FecharCaminho(); secao = Chave(c).chave; continue; }
                switch (secao)
                {
                    case "files":
                        if (ind == 4) { FecharCaminho(); caminho = Chave(c).chave; }
                        else if (ind == 6) sub = Chave(c).chave;
                        else if (ind == 8 && c.StartsWith("- "))
                        {
                            var item = c[2..];
                            if (sub == "tags") tags.Add(Valor(item));
                            else if (sub == "when") { var d = new Dictionary<string, string>(); var (k, v) = Chave(item); if (k != null) d[k] = Valor(v); quando.Add(d); }
                        }
                        else if (ind == 10 && sub == "when" && quando.Count > 0) { var (k, v) = Chave(c); if (k != null) quando[^1][k] = Valor(v); }
                        break;
                    case "launch":
                        if (ind == 4)
                        {
                            var k = Chave(c).chave;
                            var nome = k == null ? null : Path.GetFileName(k.Replace('\\', '/'));
                            if (!string.IsNullOrEmpty(nome) && !nome.Contains('<') && !nome.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))
                                j.ExecutaveisLinux.Add(nome);
                            if (nome != null && nome.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            {
                                var semExe = nome[..^4];
                                if (!Regex.IsMatch(semExe, "launcher|unins|setup|crash|redist|vcredist|dxsetup", RegexOptions.IgnoreCase) && !j.Exes.Contains(semExe, StringComparer.OrdinalIgnoreCase))
                                    j.Exes.Add(semExe);
                            }
                        }
                        break;
                    case "steam":
                        if (ind == 4) { var (k, v) = Chave(c); if (k == "id" && int.TryParse(Valor(v), out var id)) j.SteamId = id; }
                        break;
                    case "cloud":
                        if (ind == 4) { var (k, v) = Chave(c); if (k == "steam" && Valor(v) == "true") j.SteamCloud = true; }
                        break;
                }
            }
            FecharCaminho();
            return lista;
        }

        /// <summary>"chave: resto" (a chave pode estar entre aspas). Devolve (null, null) se não for chave.</summary>
        static (string chave, string resto) Chave(string s)
        {
            if (s.Length == 0) return (null, null);
            if (s[0] == '"' || s[0] == '\'')
            {
                var aspa = s[0]; var sb = new StringBuilder(); int i = 1;
                for (; i < s.Length; i++)
                {
                    var ch = s[i];
                    if (aspa == '"' && ch == '\\' && i + 1 < s.Length)
                    {
                        var n = s[++i];
                        switch (n)
                        {
                            case 'n': sb.Append('\n'); break;
                            case 't': sb.Append('\t'); break;
                            case 'u' when i + 4 < s.Length: sb.Append((char)Convert.ToInt32(s.Substring(i + 1, 4), 16)); i += 4; break;
                            default: sb.Append(n); break;
                        }
                    }
                    else if (ch == aspa)
                    {
                        if (aspa == '\'' && i + 1 < s.Length && s[i + 1] == '\'') { sb.Append('\''); i++; }
                        else break;
                    }
                    else sb.Append(ch);
                }
                var depois = i + 1 < s.Length ? s[(i + 1)..].TrimStart() : "";
                return depois.StartsWith(":") ? (sb.ToString(), depois[1..].Trim()) : (null, null);
            }
            var p = s.IndexOf(": ", StringComparison.Ordinal);
            if (p > 0) return (s[..p], s[(p + 2)..].Trim());
            return s.EndsWith(":") ? (s[..^1], "") : (null, null);
        }

        static string Valor(string v)
        {
            v = (v ?? "").Trim();
            if (v.Length >= 2 && (v[0] == '"' && v[^1] == '"' || v[0] == '\'' && v[^1] == '\'')) v = v[1..^1];
            return v;
        }
    }

    // =============================== DETECTOR ===============================
    public static class Detector
    {
        /// <summary>Pastas largas demais para serem "a pasta de saves de um jogo".</summary>
        static readonly HashSet<string> Largas = new(StringComparer.OrdinalIgnoreCase)
        { "My Games", "Saved Games", "SavedGames", "Games", "Documents", "Documentos", "AppData", "Local", "LocalLow", "Roaming", "Temp", "Programs", "Common Files" };

        /// <summary>
        /// Resolve um caminho do banco (ou de emulador) para PASTAS que existem neste PC. &lt;storeUserId&gt; vira cada pasta que
        /// existir; com estrela = true, um "*" sozinho também (emuladores). Para no primeiro curinga e usa a pasta até ali.
        /// </summary>
        public static List<string> PastasDe(string padrao, Raizes r, int? steamId = null, string pastaExe = null, bool estrela = false)
        {
            var achadas = new List<string>();
            if (string.IsNullOrWhiteSpace(padrao) || padrao.Contains("<base>") || padrao.Contains("<root>") || padrao.Contains("<game>") || padrao.Contains("<xdg")) return achadas;
            string raiz = null;
            string Trocar(string marca, string valor) { if (padrao.StartsWith(marca)) raiz = valor; return valor; }
            var s = padrao;
            foreach (var (marca, valor) in new[]
            {
                ("<winAppData>", r.AppData), ("<winLocalAppData>", r.LocalAppData), ("<winDocuments>", r.Documentos), ("<winPublic>", r.Publico),
                ("<winProgramData>", r.ProgramData), ("<winDir>", r.Windows), ("<home>", r.Usuario), ("<exe>", pastaExe),
            })
            {
                if (!s.Contains(marca)) continue;
                if (string.IsNullOrEmpty(valor)) return achadas;
                s = s.Replace(marca, Trocar(marca, valor).Replace('\\', '/'));
            }
            if (s.Contains("<osUserName>")) s = s.Replace("<osUserName>", r.NomeUsuario ?? "");
            if (s.Contains("<storeGameId>")) { if (steamId == null) return achadas; s = s.Replace("<storeGameId>", steamId.ToString()); }
            if (s.Replace("<storeUserId>", "").Contains('<')) return achadas;   // marca que não conhecemos
            if (raiz == null) return achadas;      // só caminhos que começam numa pasta conhecida

            var partes = s.Replace('\\', '/').Split('/', StringSplitOptions.RemoveEmptyEntries);
            var atuais = new List<string> { s.StartsWith('/') ? "/" + partes[0] : partes[0].EndsWith(":") ? partes[0] + "\\" : partes[0] };
            int i = 1;
            for (; i < partes.Length && atuais.Count > 0; i++)
            {
                var p = partes[i];
                bool curinga = p.IndexOfAny(new[] { '*', '?', '[', '{' }) >= 0;
                bool expandir = p == "<storeUserId>" || estrela && p == "*";
                if (curinga && !expandir) break;
                if (expandir)
                {
                    atuais = atuais.SelectMany(a => { try { return Directory.GetDirectories(a); } catch { return Array.Empty<string>(); } }).ToList();
                    continue;
                }
                atuais = atuais.Select(a => Path.Combine(a, p)).ToList();
            }
            bool parouNoCuringa = i < partes.Length;
            foreach (var a in atuais)
            {
                string pasta = Directory.Exists(a) ? a : !parouNoCuringa && File.Exists(a) ? Path.GetDirectoryName(a) : null;
                if (pasta == null) continue;
                pasta = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pasta));
                if (!Boa(pasta, raiz)) continue;
                if (!achadas.Contains(pasta, StringComparer.OrdinalIgnoreCase)) achadas.Add(pasta);
            }
            return achadas;
        }

        /// <summary>A pasta serve de "pasta de saves de um jogo"? (abaixo da raiz, sem nome largo, não proibida)</summary>
        static bool Boa(string pasta, string raiz)
        {
            var r = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raiz.Replace('/', Path.DirectorySeparatorChar)));
            if (!pasta.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return false;
            if (Largas.Contains(Path.GetFileName(pasta))) return false;
            return Pastas.Proibida(pasta) == null;
        }

        // ---------------- emuladores ----------------
        sealed record Emu(string Nome, string[] Exes, string[] Processos, string[] Padroes);

        /// <summary>Emuladores e onde cada um guarda os saves. &lt;exe&gt; = pasta do .exe (instalação portátil).</summary>
        static readonly Emu[] Emuladores =
        {
            new("Cemu (Wii U)", new[] { "Cemu.exe" }, new[] { "Cemu" }, new[] { "<winAppData>/Cemu/mlc01/usr/save", "<exe>/mlc01/usr/save", "<exe>/portable/mlc01/usr/save" }),
            new("Dolphin (GameCube)", new[] { "Dolphin.exe" }, new[] { "Dolphin" }, new[] { "<winDocuments>/Dolphin Emulator/GC", "<winAppData>/Dolphin Emulator/GC", "<exe>/User/GC" }),
            new("Dolphin (Wii)", new[] { "Dolphin.exe" }, new[] { "Dolphin" }, new[] { "<winDocuments>/Dolphin Emulator/Wii/title", "<winAppData>/Dolphin Emulator/Wii/title", "<exe>/User/Wii/title" }),
            new("PCSX2 (PS2)", new[] { "pcsx2-qt.exe", "pcsx2.exe", "pcsx2x64.exe" }, new[] { "pcsx2-qt", "pcsx2", "pcsx2x64" }, new[] { "<winDocuments>/PCSX2/memcards", "<exe>/memcards" }),
            new("DuckStation (PS1)", new[] { "duckstation-qt-x64-ReleaseLTCG.exe", "duckstation-qt.exe" }, new[] { "duckstation-qt-x64-ReleaseLTCG", "duckstation-qt" }, new[] { "<winDocuments>/DuckStation/memcards", "<winLocalAppData>/DuckStation/memcards", "<exe>/memcards" }),
            new("PPSSPP (PSP)", new[] { "PPSSPPWindows64.exe", "PPSSPPWindows.exe" }, new[] { "PPSSPPWindows64", "PPSSPPWindows" }, new[] { "<winDocuments>/PPSSPP/PSP/SAVEDATA", "<exe>/memstick/PSP/SAVEDATA" }),
            new("RPCS3 (PS3)", new[] { "rpcs3.exe" }, new[] { "rpcs3" }, new[] { "<exe>/dev_hdd0/home/00000001/savedata", "<winAppData>/rpcs3/dev_hdd0/home/00000001/savedata" }),
            new("Vita3K (PS Vita)", new[] { "Vita3K.exe" }, new[] { "Vita3K" }, new[] { "<winAppData>/Vita3K/Vita3K/ux0/user/00/savedata", "<exe>/ux0/user/00/savedata" }),
            new("Azahar (3DS)", new[] { "azahar.exe" }, new[] { "azahar" }, new[] { "<winAppData>/Azahar/sdmc/Nintendo 3DS/*/*/title/00040000", "<exe>/user/sdmc/Nintendo 3DS/*/*/title/00040000" }),
            new("Lime3DS (3DS)", new[] { "lime3ds.exe", "lime3ds-gui.exe" }, new[] { "lime3ds", "lime3ds-gui" }, new[] { "<winAppData>/Lime3DS/sdmc/Nintendo 3DS/*/*/title/00040000", "<exe>/user/sdmc/Nintendo 3DS/*/*/title/00040000" }),
            new("Citra (3DS)", new[] { "citra-qt.exe" }, new[] { "citra-qt" }, new[] { "<winAppData>/Citra/sdmc/Nintendo 3DS/*/*/title/00040000", "<exe>/user/sdmc/Nintendo 3DS/*/*/title/00040000" }),
            new("RetroArch", new[] { "retroarch.exe" }, new[] { "retroarch" }, new[] { "<winAppData>/RetroArch/saves", "<exe>/saves" }),
            new("Eden (Switch)", new[] { "eden.exe" }, new[] { "eden" }, new[] { "<winAppData>/eden/nand/user/save", "<exe>/user/nand/user/save" }),
            new("Ryujinx (Switch)", new[] { "Ryujinx.exe" }, new[] { "Ryujinx" }, new[] { "<winAppData>/Ryujinx/bis/user/save", "<exe>/portable/bis/user/save" }),
        };

        /// <summary>Acha os .exe dos emuladores nas pastas de programas (até 3 níveis). Devolve nome do .exe -> pastas.</summary>
        static Dictionary<string, List<string>> AcharExes(Raizes r, CancellationToken ct)
        {
            var nomes = new HashSet<string>(Emuladores.SelectMany(e => e.Exes), StringComparer.OrdinalIgnoreCase);
            var d = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var op = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true, AttributesToSkip = FileAttributes.ReparsePoint | FileAttributes.System };
            foreach (var raiz in r.Programas)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    foreach (var f in Directory.EnumerateFiles(raiz, "*.exe", op))
                    {
                        var n = Path.GetFileName(f);
                        if (!nomes.Contains(n)) continue;
                        if (!d.TryGetValue(n, out var l)) d[n] = l = new();
                        var pasta = Path.GetDirectoryName(f);
                        if (!l.Contains(pasta, StringComparer.OrdinalIgnoreCase)) l.Add(pasta);
                    }
                }
                catch { }
            }
            return d;
        }

        public static List<Achado> ProcurarEmuladores(Raizes r, CancellationToken ct = default)
        {
            var exes = AcharExes(r, ct);
            var achados = new List<Achado>();
            foreach (var e in Emuladores)
            {
                var pastasExe = e.Exes.SelectMany(x => exes.TryGetValue(x, out var l) ? l : new List<string>()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                var pastas = new List<string>();
                foreach (var p in e.Padroes)
                {
                    if (p.Contains("<exe>")) foreach (var px in pastasExe) pastas.AddRange(PastasDe(p, r, pastaExe: px, estrela: true));
                    else pastas.AddRange(PastasDe(p, r, estrela: true));
                }
                foreach (var pasta in pastas.Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    var ret = Pastas.Olhar(pasta);
                    if (ret.Erro != null) continue;
                    achados.Add(new Achado { Tipo = "emulador", Nome = e.Nome, Pasta = pasta, Processos = e.Processos.ToList(), Retrato = ret });
                }
            }
            return achados;
        }

        // ---------------- Steam ----------------
        /// <summary>Jogos instalados na Steam: (appid, nome).</summary>
        public static List<(int id, string nome)> SteamInstalados(Raizes r)
        {
            var lista = new List<(int, string)>();
            if (r.Steam == null) return lista;
            foreach (var b in Bibliotecas(r))
            {
                try
                {
                    foreach (var acf in Directory.EnumerateFiles(Path.Combine(b, "steamapps"), "appmanifest_*.acf"))
                    {
                        var t = File.ReadAllText(acf);
                        var id = Regex.Match(t, "\"appid\"\\s+\"(\\d+)\"");
                        var nome = Regex.Match(t, "\"name\"\\s+\"([^\"]*)\"");
                        if (id.Success && int.TryParse(id.Groups[1].Value, out var n) && !lista.Any(x => x.Item1 == n))
                            lista.Add((n, nome.Success ? nome.Groups[1].Value : "Steam " + n));
                    }
                }
                catch { }
            }
            return lista;
        }

        internal static List<string> Bibliotecas(Raizes r)
        {
            var bibliotecas = new List<string> { r.Steam };
            try
            {
                var vdf = Path.Combine(r.Steam, "steamapps", "libraryfolders.vdf");
                if (File.Exists(vdf))
                    foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s+\"([^\"]+)\""))
                    {
                        var p = m.Groups[1].Value.Replace("\\\\", "\\");
                        if (!bibliotecas.Contains(p, StringComparer.OrdinalIgnoreCase)) bibliotecas.Add(p);
                    }
            }
            catch { }
            return bibliotecas;
        }

        /// <summary>A Steam guarda o save deste jogo na nuvem dela? (pasta userdata\*\appid\remote com arquivo)</summary>
        public static bool SteamCloudNaPasta(Raizes r, int appId)
        {
            if (r.Steam == null) return false;
            try
            {
                var ud = Path.Combine(r.Steam, "userdata");
                if (!Directory.Exists(ud)) return false;
                foreach (var u in Directory.GetDirectories(ud))
                {
                    var remoto = Path.Combine(u, appId.ToString(), "remote");
                    if (Directory.Exists(remoto) && Directory.EnumerateFileSystemEntries(remoto).Any()) return true;
                }
            }
            catch { }
            return false;
        }

        // ---------------- tudo junto ----------------
        /// <summary>
        /// Procura TUDO: emuladores, jogos da Steam e jogos de PC do banco Ludusavi (banco = null: só emuladores e Steam).
        /// Só devolve pastas que existem; jogos de PC só se a pasta tiver save de verdade.
        /// </summary>
        public static List<Achado> Procurar(Raizes r, List<Ludusavi.Jogo> banco, IProgress<string> progresso = null, CancellationToken ct = default)
        {
            var achados = new List<Achado>();
            progresso?.Report(L.T("Procurando emuladores…"));
            achados.AddRange(ProcurarEmuladores(r, ct));

            progresso?.Report(L.T("Procurando jogos da Steam…"));
            var steam = SteamInstalados(r);
            var porSteam = banco?.Where(j => j.SteamId != null).GroupBy(j => j.SteamId.Value).ToDictionary(g => g.Key, g => g.First()) ?? new();
            var usados = new HashSet<Ludusavi.Jogo>();
            foreach (var (id, nome) in steam.OrderBy(x => x.nome, StringComparer.CurrentCultureIgnoreCase))
            {
                ct.ThrowIfCancellationRequested();
                if (!porSteam.TryGetValue(id, out var j)) continue;
                usados.Add(j);
                bool nuvem = j.SteamCloud || SteamCloudNaPasta(r, id);
                foreach (var pasta in j.Saves.SelectMany(s => PastasDe(s, r, id)).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    if (Lixo(pasta)) continue;
                    var ret = Pastas.Olhar(pasta);
                    if (!ret.TemSave) continue;   // jogo: só pasta com save de verdade (emulador pode vir vazio)
                    achados.Add(new Achado { Tipo = "steam", Nome = nome, Pasta = pasta, SteamId = id, SteamCloud = nuvem, Retrato = ret, Processos = j.Exes.ToList() });
                }
            }

            if (banco != null)
            {
                progresso?.Report(L.F("Procurando saves de {0} jogos de PC (banco Ludusavi)…", banco.Count));
                foreach (var j in banco)
                {
                    ct.ThrowIfCancellationRequested();
                    if (j.Saves.Count == 0 || usados.Contains(j)) continue;
                    foreach (var pasta in j.Saves.SelectMany(s => PastasDe(s, r, j.SteamId)).Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        if (Lixo(pasta) || achados.Any(a => a.Pasta.Equals(pasta, StringComparison.OrdinalIgnoreCase))) continue;
                        var ret = Pastas.Olhar(pasta);
                        if (!ret.TemSave) continue;
                        bool nuvem = j.SteamCloud || j.SteamId is { } sid && SteamCloudNaPasta(r, sid);
                        achados.Add(new Achado { Tipo = "pc", Nome = j.Nome, Pasta = pasta, SteamId = j.SteamId, SteamCloud = nuvem, Retrato = ret, Processos = j.Exes.ToList() });
                    }
                }
            }
            // a mesma pasta achada duas vezes (ou uma dentro da outra): fica a primeira
            var final = new List<Achado>();
            foreach (var a in achados)
                if (!final.Any(f => Dentro(a.Pasta, f.Pasta) || Dentro(f.Pasta, a.Pasta))) final.Add(a);
            return final;
        }

        /// <summary>Pastas que o banco às vezes marca mas não são save: escondidas (.algo), cache do Unity e de relatórios de erro.</summary>
        static bool Lixo(string pasta)
        {
            var n = Path.GetFileName(pasta);
            return n.StartsWith('.') || n.Equals("Unity", StringComparison.OrdinalIgnoreCase) || n.Equals("Crashes", StringComparison.OrdinalIgnoreCase) || n.Equals("Logs", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Palavras no caminho da pasta que entregam o emulador (para quando não dá para achar o .exe).</summary>
        static readonly (string palavra, string emulador)[] PistasNoCaminho =
        {
            ("cemu", "Cemu (Wii U)"), ("dolphin", "Dolphin (Wii)"), ("pcsx2", "PCSX2 (PS2)"), ("duckstation", "DuckStation (PS1)"), ("ppsspp", "PPSSPP (PSP)"),
            ("rpcs3", "RPCS3 (PS3)"), ("dev_hdd0", "RPCS3 (PS3)"), ("vita3k", "Vita3K (PS Vita)"), ("azahar", "Azahar (3DS)"), ("lime3ds", "Lime3DS (3DS)"),
            ("citra", "Citra (3DS)"), ("retroarch", "RetroArch"), ("eden", "Eden (Switch)"), ("ryujinx", "Ryujinx (Switch)"),
        };

        /// <summary>
        /// Descobre SOZINHO qual programa usa esta pasta de saves (sem ".exe"), para o app não trocar o save com ele aberto e
        /// sincronizar quando ele fechar. 1) um .exe de emulador conhecido numa pasta acima (instalação portátil); 2) o nome do
        /// emulador no caminho (ex.: ...\Cemu\mlc01\...); 3) o banco Ludusavi (jogos de PC). Nada achado = lista vazia.
        /// </summary>
        public static List<string> ProcessosPara(string pasta, Raizes r, List<Ludusavi.Jogo> banco = null)
        {
            if (string.IsNullOrWhiteSpace(pasta)) return new();
            string cheia;
            try { cheia = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pasta)); } catch { return new(); }
            // 1) .exe de emulador numa pasta acima (até 6 níveis)
            var d = new DirectoryInfo(cheia);
            for (int i = 0; i < 6 && d != null; i++, d = d.Parent)
                foreach (var e in Emuladores)
                    if (e.Exes.Any(x => File.Exists(Path.Combine(d.FullName, x)))) return e.Processos.ToList();
            // 2) nome do emulador no caminho
            var partes = cheia.ToLowerInvariant().Split('\\', '/');
            foreach (var (palavra, emu) in PistasNoCaminho)
                if (partes.Any(p => p == palavra || p.StartsWith(palavra + " ") || p.StartsWith(palavra + "-") || p.StartsWith(palavra + "_")))
                    return Emuladores.First(x => x.Nome == emu).Processos.ToList();
            // 3) banco Ludusavi: o jogo cuja pasta de save é esta (ou está dentro dela)
            if (banco != null)
                foreach (var j in banco)
                {
                    if (j.Exes.Count == 0 || j.Saves.Count == 0) continue;
                    foreach (var s in j.Saves)
                        foreach (var p in PastasDe(s, r, j.SteamId))
                            if (Dentro(cheia, p) || Dentro(p, cheia)) return j.Exes.ToList();
                }
            return new();
        }

        static bool Dentro(string a, string b) =>
            a.Equals(b, StringComparison.OrdinalIgnoreCase) || a.StartsWith(b + "\\", StringComparison.OrdinalIgnoreCase);
    }
}
