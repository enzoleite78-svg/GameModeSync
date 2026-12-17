// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/DetectorLinux.cs
//  ACHAR AS PASTAS DE SAVE NO LINUX (Steam Deck, 0.9). O Detector.cs é do Windows; aqui ficam os lugares do Linux:
//  - EmuDeck: ~/Emulation/saves/<emulador>/<saves|states|GC...> (atalhos para as pastas de verdade: o app usa a pasta real).
//  - Flatpak (~/.var/app/<id>/...), AppImage e Steam (~/.local/share, ~/.config) de cada emulador conhecido.
//  Também diz o nome do programa (para sincronizar ao fechar) e sugere a pasta para um jogo que veio da nuvem
//  ("Cemu (Wii U)" -> as pastas do Cemu deste aparelho). GMS_HOME_TESTE troca a pasta do usuário (testes no Windows).
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GameModeSync
{
    public static class DetectorLinux
    {
        public sealed record Lugar(string Nome, string Pasta, List<string> Processos);

        sealed record Emu(string Nome, string[] Chaves, string[] Processos, string[] Padroes);

        /// <summary>Emuladores do Linux e onde guardam os saves (~ = pasta do usuário; * = qualquer pasta).</summary>
        static readonly Emu[] Emuladores =
        {
            new("RetroArch (saves)", new[] { "retroarch" }, new[] { "retroarch" }, new[] {
                "~/.var/app/org.libretro.RetroArch/config/retroarch/saves", "~/.config/retroarch/saves", "~/.local/share/Steam/steamapps/common/RetroArch/saves" }),
            new("RetroArch (states)", new[] { "retroarch" }, new[] { "retroarch" }, new[] {
                "~/.var/app/org.libretro.RetroArch/config/retroarch/states", "~/.config/retroarch/states", "~/.local/share/Steam/steamapps/common/RetroArch/states" }),
            new("Cemu (Wii U)", new[] { "cemu" }, new[] { "Cemu" }, new[] {
                "~/.local/share/Cemu/mlc01/usr/save", "~/.var/app/info.cemu.Cemu/data/Cemu/mlc01/usr/save", "~/Emulation/storage/cemu/mlc01/usr/save" }),
            new("Dolphin (GameCube)", new[] { "dolphin", "gamecube" }, new[] { "dolphin-emu" }, new[] {
                "~/.var/app/org.DolphinEmu.dolphin-emu/data/dolphin-emu/GC", "~/.local/share/dolphin-emu/GC" }),
            new("Dolphin (Wii)", new[] { "dolphin", "wii" }, new[] { "dolphin-emu" }, new[] {
                "~/.var/app/org.DolphinEmu.dolphin-emu/data/dolphin-emu/Wii/title", "~/.local/share/dolphin-emu/Wii/title" }),
            new("PCSX2 (PS2)", new[] { "pcsx2" }, new[] { "pcsx2-qt" }, new[] { "~/.var/app/net.pcsx2.PCSX2/config/PCSX2/memcards", "~/.config/PCSX2/memcards" }),
            new("DuckStation (PS1)", new[] { "duckstation" }, new[] { "duckstation-qt", "DuckStation" }, new[] {
                "~/.var/app/org.duckstation.DuckStation/config/duckstation/memcards", "~/.local/share/duckstation/memcards" }),
            new("PPSSPP (PSP)", new[] { "ppsspp" }, new[] { "PPSSPPSDL", "PPSSPPQt", "ppsspp" }, new[] {
                "~/.var/app/org.ppsspp.PPSSPP/config/ppsspp/PSP/SAVEDATA", "~/.config/ppsspp/PSP/SAVEDATA" }),
            new("RPCS3 (PS3)", new[] { "rpcs3" }, new[] { "rpcs3" }, new[] {
                "~/.config/rpcs3/dev_hdd0/home/00000001/savedata", "~/.var/app/net.rpcs3.RPCS3/config/rpcs3/dev_hdd0/home/00000001/savedata" }),
            new("Vita3K (PS Vita)", new[] { "vita3k" }, new[] { "Vita3K" }, new[] { "~/.local/share/Vita3K/Vita3K/ux0/user/00/savedata" }),
            new("Azahar (3DS)", new[] { "azahar", "3ds" }, new[] { "azahar" }, new[] {
                "~/.local/share/azahar-emu/sdmc/Nintendo 3DS/*/*/title/00040000", "~/.var/app/org.azahar_emu.Azahar/data/azahar-emu/sdmc/Nintendo 3DS/*/*/title/00040000" }),
            new("Citra (3DS)", new[] { "citra", "3ds" }, new[] { "citra-qt", "citra" }, new[] { "~/.local/share/citra-emu/sdmc/Nintendo 3DS/*/*/title/00040000" }),
            new("Eden (Switch)", new[] { "eden", "switch" }, new[] { "eden" }, new[] { "~/.local/share/eden/nand/user/save", "~/.var/app/dev.eden_emu.eden/data/eden/nand/user/save" }),
            new("Ryujinx (Switch)", new[] { "ryujinx", "switch" }, new[] { "Ryujinx" }, new[] { "~/.config/Ryujinx/bis/user/save", "~/.var/app/org.ryujinx.Ryujinx/config/Ryujinx/bis/user/save" }),
            new("melonDS (DS)", new[] { "melonds", "nds" }, new[] { "melonDS" }, new[] { "~/Emulation/saves/melonds/saves" }),
            new("xemu (Xbox)", new[] { "xemu" }, new[] { "xemu" }, new[] { "~/.var/app/app.xemu.xemu/data/xemu/xemu" }),
        };

        /// <summary>Nome bonito e programa de cada pasta do EmuDeck (~/Emulation/saves/&lt;emulador&gt;).</summary>
        static readonly Dictionary<string, (string nome, string[] procs)> EmuDeck = new(StringComparer.OrdinalIgnoreCase)
        {
            ["retroarch"] = ("RetroArch", new[] { "retroarch" }), ["cemu"] = ("Cemu (Wii U)", new[] { "Cemu" }),
            ["dolphin"] = ("Dolphin", new[] { "dolphin-emu" }), ["primehack"] = ("PrimeHack", new[] { "primehack" }),
            ["pcsx2"] = ("PCSX2 (PS2)", new[] { "pcsx2-qt" }), ["duckstation"] = ("DuckStation (PS1)", new[] { "duckstation-qt", "DuckStation" }),
            ["ppsspp"] = ("PPSSPP (PSP)", new[] { "PPSSPPSDL", "PPSSPPQt", "ppsspp" }), ["rpcs3"] = ("RPCS3 (PS3)", new[] { "rpcs3" }),
            ["vita3k"] = ("Vita3K (PS Vita)", new[] { "Vita3K" }), ["azahar"] = ("Azahar (3DS)", new[] { "azahar" }),
            ["citra"] = ("Citra (3DS)", new[] { "citra-qt", "citra" }), ["lime3ds"] = ("Lime3DS (3DS)", new[] { "lime3ds" }),
            ["eden"] = ("Eden (Switch)", new[] { "eden" }), ["yuzu"] = ("Yuzu (Switch)", new[] { "yuzu" }), ["citron"] = ("Citron (Switch)", new[] { "citron" }),
            ["ryujinx"] = ("Ryujinx (Switch)", new[] { "Ryujinx" }), ["melonds"] = ("melonDS (DS)", new[] { "melonDS" }),
            ["xemu"] = ("xemu (Xbox)", new[] { "xemu" }), ["xenia"] = ("Xenia (Xbox 360)", new[] { "xenia" }), ["scummvm"] = ("ScummVM", new[] { "scummvm" }),
            ["mame"] = ("MAME", new[] { "mame" }), ["flycast"] = ("Flycast (Dreamcast)", new[] { "flycast" }), ["mgba"] = ("mGBA (GBA)", new[] { "mgba", "mgba-qt" }),
            ["shadps4"] = ("shadPS4 (PS4)", new[] { "shadps4" }), ["supermodel"] = ("Supermodel", new[] { "supermodel" }),
        };

        public static bool Corresponde(JogoLocal jogo,string appid,string nome,string exe)
        {
            if (jogo.SteamId is int id) return id.ToString() == appid;
            var tokens = System.Text.RegularExpressions.Regex.Split(string.IsNullOrWhiteSpace(exe) ? nome : exe,@"[^\w-]+")
                .Where(x => x.Length > 0).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var proc in jogo.Processos ?? new())
            {
                var p = proc.EndsWith(".exe",StringComparison.OrdinalIgnoreCase) ? proc[..^4] : proc;
                if (tokens.Contains(p) || EmuDeck.Any(x => tokens.Contains(x.Key) && x.Value.procs.Contains(p,StringComparer.OrdinalIgnoreCase))) return true;
            }
            return false;
        }

        public static List<Achado> JogosSteam(string dados)
        {
            var casa = Casa();
            var raiz = new Raizes { Usuario = casa, NomeUsuario = Path.GetFileName(casa), Steam = Path.Combine(casa,".local/share/Steam") };
            var instalados = Detector.SteamInstalados(raiz).Select(x => x.id).ToHashSet();
            var bibliotecas = Detector.Bibliotecas(raiz);
            var achados = new List<Achado>();
            var vistas = new HashSet<string>();
            var banco = Ludusavi.ArquivoExistente(dados);
            if (banco == null) return achados;
            foreach (var j in Ludusavi.Ler(banco))
            {
                if (j.SteamId is int id && !instalados.Contains(id)) continue;
                void ProcurarPadrao(string padrao,Raizes r,List<string> procs)
                {
                    if (padrao.Contains("..") || padrao.Contains("steamapps/common",StringComparison.OrdinalIgnoreCase)) return;
                    foreach (var pasta in Detector.PastasDe(padrao,r,j.SteamId))
                    {
                        if (Path.GetFileName(pasta) is ".local" or "share" or ".config" or "Steam" or "steamapps" or "common" or "compatdata" or ".var") continue;
                        if (!vistas.Add(pasta)) continue;
                        var dir = new DirectoryInfo(pasta);
                        while (dir != null && dir.FullName != r.Usuario && !dir.Attributes.HasFlag(FileAttributes.ReparsePoint)) dir = dir.Parent;
                        if (dir == null || dir.FullName != r.Usuario) continue;
                        var ret = Pastas.Olhar(pasta);
                        if (!ret.TemSave) continue;
                        achados.Add(new Achado { Tipo = "Steam", Nome = j.Nome, Pasta = pasta, SteamId = j.SteamId,
                            SteamCloud = j.SteamCloud || j.SteamId is int app && Detector.SteamCloudNaPasta(raiz,app),
                            Processos = procs.Distinct().ToList(), Retrato = ret });
                    }
                }
                foreach (var p in j.SavesLinux)
                    ProcurarPadrao(p.Replace("<xdgData>","<home>/.local/share").Replace("<xdgConfig>","<home>/.config"),raiz,j.ExecutaveisLinux);
                if (j.SteamId == null) continue;
                foreach (var b in bibliotecas)
                {
                    var home = Path.GetFullPath(Path.Combine(b,$"steamapps/compatdata/{j.SteamId}/pfx/drive_c/users/steamuser"));
                    if (!Directory.Exists(home)) continue;
                    var proton = new Raizes { Usuario = home, NomeUsuario = "steamuser", AppData = Path.Combine(home,"AppData","Roaming"),
                        LocalAppData = Path.Combine(home,"AppData","Local"), Documentos = Path.Combine(home,"Documents") };
                    foreach (var p in j.Saves) ProcurarPadrao(p,proton,j.Exes);
                }
            }
            return achados;
        }

        public static string SugerirPasta(string tipo)
        {
            string[] padroes=tipo switch
            {
                "3ds"=>["~/Emulation/saves/azahar/saves","~/Emulation/saves/citra/saves",
                    "~/.var/app/org.azahar_emu.Azahar/data/azahar-emu/sdmc/Nintendo 3DS/*/*/title/00040000",
                    "~/.local/share/azahar-emu/sdmc/Nintendo 3DS/*/*/title/00040000",
                    "~/.local/share/citra-emu/sdmc/Nintendo 3DS/*/*/title/00040000"],
                "saves" or "states"=>["~/Emulation/saves/retroarch/"+tipo,"~/.var/app/org.libretro.RetroArch/config/retroarch/"+tipo,"~/.config/retroarch/"+tipo],
                "eden"=>["~/Emulation/saves/eden/saves","~/.local/share/eden","~/.var/app/*/data/eden"],
                "r4"=>["~/Emulation/saves/melonds/saves","~/.var/app/net.kuribo64.melonDS/data/melonDS/saves","~/.var/app/net.kuribo64.melonDS/config/melonDS/saves"],
                _=>[]
            };
            foreach(var padrao in padroes)
                foreach(var caminho in Expandir(padrao,Casa()))
                {
                    var pasta=Real(caminho);
                    if (tipo=="3ds" && !Ponte3ds.Pasta3ds(pasta)) continue;
                    if (tipo=="eden" && Path.GetFileName(pasta)=="save") pasta=Path.Combine(pasta,"0000000000000000");
                    if (Directory.Exists(pasta)) return pasta;
                }
            return "";
        }

        public static string Casa()
        {
            var t = Environment.GetEnvironmentVariable("GMS_HOME_TESTE");
            if (!string.IsNullOrWhiteSpace(t)) return t.Trim();
            return Environment.GetEnvironmentVariable("HOME") ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        /// <summary>A pasta de verdade (o EmuDeck usa atalhos): segue o atalho, se for um.</summary>
        public static string Real(string pasta)
        {
            try
            {
                var di = new DirectoryInfo(pasta);
                if (di.LinkTarget != null && di.ResolveLinkTarget(true) is { } alvo && Directory.Exists(alvo.FullName)) return alvo.FullName;
            }
            catch { }
            return pasta;
        }

        /// <summary>Expande "~" e "*" (cada "*" é uma pasta qualquer naquele nível).</summary>
        static IEnumerable<string> Expandir(string padrao, string casa)
        {
            var partes = padrao.Replace("~", "").Split('/', StringSplitOptions.RemoveEmptyEntries);
            IEnumerable<string> atuais = new[] { casa };
            foreach (var p in partes)
            {
                if (p == "*") atuais = atuais.SelectMany(a => { try { return Directory.Exists(a) ? Directory.GetDirectories(a) : Array.Empty<string>(); } catch { return Array.Empty<string>(); } }).ToList();
                else atuais = atuais.Select(a => Path.Combine(a, p)).ToList();
            }
            return atuais.Where(Directory.Exists);
        }

        /// <summary>Todos os lugares de save que existem neste aparelho (mesma pasta real só uma vez).</summary>
        public static List<Lugar> Procurar()
        {
            var casa = Casa();
            var r = new List<Lugar>();
            var vistas = new HashSet<string>(StringComparer.Ordinal);
            void Por(string nome, string pasta, IEnumerable<string> procs)
            {
                var real = Real(pasta);
                if (!vistas.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(real)))) return;
                r.Add(new Lugar(nome, real, procs.ToList()));
            }
            // EmuDeck primeiro (é o mais comum no Deck)
            var emudeck = Path.Combine(casa, "Emulation", "saves");
            if (Directory.Exists(emudeck))
                foreach (var emu in SafeDirs(emudeck).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                {
                    var chave = Path.GetFileName(emu);
                    var (nome, procs) = EmuDeck.TryGetValue(chave, out var c) ? c : (chave, new[] { chave });
                    foreach (var tipo in SafeDirs(emu).OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
                        Por($"{nome} ({Path.GetFileName(tipo)}) · EmuDeck", tipo, procs);
                }
            foreach (var e in Emuladores)
                foreach (var p in e.Padroes)
                    foreach (var pasta in Expandir(p, casa))
                        Por(e.Nome, pasta, e.Processos);
            return r;
        }

        static IEnumerable<string> SafeDirs(string p) { try { return Directory.GetDirectories(p); } catch { return Array.Empty<string>(); } }

        /// <summary>
        /// Pastas deste aparelho que combinam com um jogo da nuvem (pelo nome: "Cemu (Wii U)" -> Cemu; "RetroArch - States"
        /// -> states do RetroArch). As melhores primeiro.
        /// </summary>
        public static List<Lugar> SugestoesPara(string nomeJogo, List<Lugar> lugares = null)
        {
            lugares ??= Procurar();
            var n = (nomeJogo ?? "").ToLowerInvariant();
            int Nota(Lugar l)
            {
                var ln = l.Nome.ToLowerInvariant();
                var primeira = ln.Split(' ', '(')[0];
                int nota = 0;
                if (primeira.Length > 2 && n.Contains(primeira)) nota += 10;
                foreach (var e in Emuladores.Where(e => e.Nome == l.Nome)) nota += e.Chaves.Count(k => n.Contains(k));
                foreach (var tipo in new[] { "saves", "states", "save", "state", "gc", "wii", "memcards" })
                    if (n.Contains(tipo) && ln.Contains(tipo)) nota += 3;
                if (n.Contains("state") && !ln.Contains("state") && ln.Contains("retroarch")) nota -= 5;
                if (!n.Contains("state") && ln.Contains("(states)")) nota -= 5;
                return nota;
            }
            return lugares.Select(l => (l, nota: Nota(l))).Where(x => x.nota >= 10).OrderByDescending(x => x.nota).Select(x => x.l).ToList();
        }
    }
}
