// ======================================================================================================
//  ARQUIVO: GameModeSync/Linux/Sistema.cs
//  O QUE É DO SISTEMA no Linux/Steam Deck:
//  - CofreLinux: guarda o login do Google (refresh token) cifrado com AES-GCM; a chave fica em outro arquivo. Os dois só
//    o usuário lê (permissão 600). O SteamOS não tem um "cofre" garantido para apps de fora, então é o melhor possível.
//  - ChaveDoApp: a chave do app no Google (embutida na compilação, nunca no GitHub).
//  - Navegador: abre links pelo xdg-open (no Modo Desktop).
//  - Instalador: copia o programa para ~/.local/share/GameModeSync, cria o atalho no menu (com ícone) e o serviço do
//    systemd do usuário (gamemodesync.service, --servico), que roda também no Modo Jogo. Desinstalar tira atalho e
//    serviço; NUNCA apaga saves nem os dados (~/.config/GameModeSync).
// ======================================================================================================
using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace GameModeSync.Linux
{
    public static class ChaveDoApp
    {
        public static ChaveGoogle Ler()
        {
            try
            {
                var teste = Environment.GetEnvironmentVariable("GMS_GOOGLE_CHAVE");
                if (!string.IsNullOrWhiteSpace(teste) && File.Exists(teste)) return ChaveGoogle.Ler(File.ReadAllBytes(teste));
                using var s = Assembly.GetEntryAssembly()?.GetManifestResourceStream("google-oauth.json") ?? typeof(ChaveDoApp).Assembly.GetManifestResourceStream("google-oauth.json");
                if (s == null) return null;
                using var ms = new MemoryStream(); s.CopyTo(ms);
                return ChaveGoogle.Ler(ms.ToArray());
            }
            catch { return null; }
        }
    }

    public static class Navegador
    {
        public static void Abrir(string url)
        {
            try
            {
                if (OperatingSystem.IsWindows()) Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
                else Process.Start(new ProcessStartInfo("xdg-open", url) { UseShellExecute = false });
            }
            catch { }
        }
    }

    public static class Instalador
    {
        static string Casa => DetectorLinux.Casa();
        public static string PastaPrograma => Path.Combine(Casa, ".local", "share", "GameModeSync");
        public static string Programa => Path.Combine(PastaPrograma, "GameModeSync");
        public static string Atalho => Path.Combine(Casa, ".local", "share", "applications", "gamemodesync.desktop");
        public static string Icone => Path.Combine(PastaPrograma, "gamemodesync.svg");
        public static string Servico => Path.Combine(Casa, ".config", "systemd", "user", "gamemodesync.service");

        public static bool Instalado => File.Exists(Programa) && File.Exists(Servico);

        /// <summary>Ícone: bolinha verde-azulada com duas setas de sincronizar (o mesmo desenho do Windows).</summary>
        const string Svg = "<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 64 64\"><circle cx=\"32\" cy=\"32\" r=\"30\" fill=\"#14A3A3\"/>" +
            "<path d=\"M20 30a12 12 0 0 1 21-8\" fill=\"none\" stroke=\"#fff\" stroke-width=\"5\" stroke-linecap=\"round\"/><path d=\"M43 14v10H33\" fill=\"none\" stroke=\"#fff\" stroke-width=\"5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>" +
            "<path d=\"M44 34a12 12 0 0 1-21 8\" fill=\"none\" stroke=\"#fff\" stroke-width=\"5\" stroke-linecap=\"round\"/><path d=\"M21 50V40h10\" fill=\"none\" stroke=\"#fff\" stroke-width=\"5\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/></svg>";

        /// <summary>Instala (ou atualiza) atalho + serviço. sistema=false só escreve os arquivos (testes). Devolve o erro ou null.</summary>
        public static string Instalar(bool sistema = true)
        {
            try
            {
                Directory.CreateDirectory(PastaPrograma);
                var eu = Environment.ProcessPath;
                if (eu != null && File.Exists(eu) && !string.Equals(Path.GetFullPath(eu), Path.GetFullPath(Programa), StringComparison.Ordinal))
                {
                    if (sistema) Rodar("systemctl", "--user stop gamemodesync.service");
                    File.Copy(eu, Programa + ".novo", true);
                    File.Move(Programa + ".novo", Programa, true);
                }
                if (!OperatingSystem.IsWindows() && File.Exists(Programa))
                    File.SetUnixFileMode(Programa, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                File.WriteAllText(Icone, Svg);
                Directory.CreateDirectory(Path.GetDirectoryName(Atalho));
                File.WriteAllText(Atalho,
                    "[Desktop Entry]\nType=Application\nName=GameModeSync\nComment=Saves iguais em todos os aparelhos\n" +
                    $"Exec=\"{Programa}\"\nIcon={Icone}\nTerminal=false\nCategories=Utility;Game;\n");
                Directory.CreateDirectory(Path.GetDirectoryName(Servico));
                File.WriteAllText(Servico,
                    "[Unit]\nDescription=GameModeSync (saves iguais em todos os aparelhos)\nAfter=network-online.target\n\n" +
                    $"[Service]\nExecStart=\"{Programa}\" --servico\nRestart=on-failure\nRestartSec=15\n\n" +
                    "[Install]\nWantedBy=default.target\n");
                if (sistema)
                {
                    Rodar("systemctl", "--user daemon-reload");
                    var r = Rodar("systemctl", "--user enable --now gamemodesync.service");
                    if (r != 0) return L.T("Não consegui ligar o serviço do GameModeSync (systemctl). O atalho foi criado.");
                    Rodar("systemctl", "--user restart gamemodesync.service");   // atualização: roda o programa novo
                    Rodar("update-desktop-database", Path.GetDirectoryName(Atalho));
                }
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        /// <summary>Tira o atalho e o serviço. Os dados e os saves ficam.</summary>
        public static string Desinstalar(bool sistema = true)
        {
            try
            {
                if (sistema) Rodar("systemctl", "--user disable --now gamemodesync.service");
                foreach (var f in new[] { Servico, Atalho }) if (File.Exists(f)) File.Delete(f);
                if (sistema) Rodar("systemctl", "--user daemon-reload");
                return null;
            }
            catch (Exception ex) { return ex.Message; }
        }

        public const string ArquivoDeck = "GameModeSync-SteamDeck.tar.gz";

        /// <summary>
        /// 0.12.2: ATUALIZAR PELO APP. Baixa o pacote do Deck da versão nova, confere o SHA-256, tira o programa de dentro,
        /// guarda o atual como ".anterior" e põe o novo no lugar (no Linux dá para trocar o arquivo com ele rodando). Se o
        /// app está instalado, troca o instalado e roda "--instalar" com ele (o serviço reinicia já na versão nova).
        /// Depois abre a janela nova ("--reaberto", que espera esta fechar). Devolve o erro (nada foi trocado) ou null.
        /// </summary>
        public static async System.Threading.Tasks.Task<string> AtualizarAsync(NovaVersao n)
        {
            if (OperatingSystem.IsWindows()) return L.T("Não achei o programa para trocar.");
            var alvo = Instalado ? Programa : Environment.ProcessPath;
            if (string.IsNullOrEmpty(alvo) || !File.Exists(alvo)) return L.T("Não achei o programa para trocar.");
            var temp = Path.Combine(Path.GetDirectoryName(alvo), ".atualizacao");
            var novo = alvo + ".novo";
            try
            {
                Directory.CreateDirectory(temp);
                var tgz = Path.Combine(temp, ArquivoDeck);
                using (var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromMinutes(10) })
                {
                    http.DefaultRequestHeaders.UserAgent.ParseAdd("GameModeSync-atualizador");
                    var erro = await Atualizacoes.BaixarConferidoAsync(http, n, ArquivoDeck, tgz);
                    if (erro != null) return erro;
                }
                if (!Atualizacoes.ExtrairDoTarGz(tgz, "GameModeSync/GameModeSync", novo))
                    return L.T("O pacote da versão nova não tem o programa. Nada foi trocado.");
                File.SetUnixFileMode(novo, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute | UnixFileMode.GroupRead | UnixFileMode.GroupExecute | UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
                File.Copy(alvo, alvo + ".anterior", true);   // dá para voltar à mão se precisar
                bool servico = Instalado;
                if (servico) Rodar("systemctl", "--user stop gamemodesync.service");
                File.Move(novo, alvo, true);
                if (servico)
                {
                    using var p = Process.Start(new ProcessStartInfo(alvo, "--instalar") { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
                    p?.WaitForExit(90000);
                }
                Process.Start(new ProcessStartInfo(alvo, "--reaberto") { UseShellExecute = false });
                return null;
            }
            catch (Exception ex)
            {
                try { if (File.Exists(novo)) File.Delete(novo); } catch { }
                if (Instalado) Rodar("systemctl", "--user start gamemodesync.service");
                return L.F("Não consegui atualizar: {0}. O GameModeSync de agora continua.", ex.Message);
            }
            finally { try { Directory.Delete(temp, true); } catch { } }
        }

        /// <summary>O serviço está rodando agora?</summary>
        public static bool ServicoRodando() => !OperatingSystem.IsWindows() && Rodar("systemctl", "--user is-active --quiet gamemodesync.service") == 0;

        static int Rodar(string prog, string args)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo(prog, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true });
                if (p == null) return -1;
                p.WaitForExit(20000);
                return p.HasExited ? p.ExitCode : -1;
            }
            catch { return -1; }
        }
    }
}
