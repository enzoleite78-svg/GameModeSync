// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/AtualizarPeloHub.cs
//  ATUALIZAR NO WINDOWS (0.16.1): quem baixa e troca o .exe é o GameModeHub. Este app só avisa que saiu versão nova,
//  espera a sincronização em andamento terminar, abre o Hub ("--programa GameModeSync") e fecha.
//  - O Hub anota o próprio caminho em %LOCALAPPDATA%\GameModeHubCentral\hub.txt toda vez que abre (1.3 ou mais novo).
//  - Sem o Hub no PC: abre a página dele no navegador e este app continua aberto.
//  Fica no Core para os testes rodarem o caminho inteiro sem tela, sem rede e sem abrir programa nenhum.
//  Deck: Atualizacoes.cs. Android: Android/Atualizacao.cs.
// ======================================================================================================
using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GameModeSync
{
    public enum FimHub { Fechou, AbriuPagina, Ocupado, NaoAbriu }

    public static class AtualizarPeloHub
    {
        /// <summary>De onde o Hub baixa o .exe de Windows (só arquivos; o código fica em Atualizacoes.Repo).</summary>
        public const string Repo = "enzoleite78-svg/GameModeSync-Arquivos";
        public const string Arquivo = "GameModeSync.exe";
        public const string PaginaHub = "https://github.com/enzoleite78-svg/GameModeHub/releases/latest";

        // ---------------- versão nova ----------------
        /// <summary>Da resposta de "releases/latest": a versão, se for mais nova que "atual" e o Hub conseguir instalar (mesma regra de tag dele).</summary>
        public static NovaVersao Escolher(string json, Version atual)
        {
            using var d = JsonDocument.Parse(json);
            var rel = d.RootElement;
            bool Sim(string campo) => rel.TryGetProperty(campo, out var x) && x.ValueKind == JsonValueKind.True;
            if (Sim("draft") || Sim("prerelease")) return null;
            var tag = rel.TryGetProperty("tag_name", out var tg) ? tg.GetString() : null;
            if (tag == null || !Regex.IsMatch(tag, @"^v\d+\.\d+\.\d+(-beta)?$")) return null;
            var v = Atualizacoes.DaTag(tag);
            if (v == null || v <= atual || !rel.TryGetProperty("assets", out var assets)) return null;
            foreach (var a in assets.EnumerateArray())
                if (a.GetProperty("name").GetString() == Arquivo)
                    return new NovaVersao(v, tag[1..].Replace("-", " "), a.GetProperty("browser_download_url").GetString(), null,
                        rel.TryGetProperty("html_url", out var h) ? h.GetString() : null);
            return null;
        }

        /// <summary>null = nada novo. O repositório ou a release ainda não existir (404) também é "nada novo".</summary>
        public static async Task<NovaVersao> ProcurarAsync(HttpClient http, Version atual)
        {
            using var r = await http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
            if (r.StatusCode == HttpStatusCode.NotFound) return null;
            r.EnsureSuccessStatusCode();
            return Escolher(await r.Content.ReadAsStringAsync(), atual);
        }

        // ---------------- o Hub ----------------
        /// <summary>O .exe do GameModeHub deste PC ("local" = %LOCALAPPDATA%). null = não tem, ou o hub.txt aponta para outra coisa.</summary>
        public static string Achar(string local)
        {
            try
            {
                var nota = new FileInfo(Path.Combine(local, "GameModeHubCentral", "hub.txt"));
                if (!nota.Exists || nota.Length > 4096) return null;
                var exe = File.ReadAllText(nota.FullName).Trim();
                // só disco deste PC (C:\...): nem caminho relativo, nem de rede
                if (!Regex.IsMatch(exe, @"^[A-Za-z]:[\\/][^\r\n]*$") || !Regex.IsMatch(Path.GetFileName(exe), @"^GameModeHub.*\.exe$", RegexOptions.IgnoreCase)) return null;
                return EhExecutavel(exe) ? exe : null;
            }
            catch { return null; }
        }

        /// <summary>Confere o cabeçalho (MZ + PE), sem abrir o programa. Atalho do sistema de arquivos (link) não vale.</summary>
        static bool EhExecutavel(string exe)
        {
            if (!File.Exists(exe) || (File.GetAttributes(exe) & FileAttributes.ReparsePoint) != 0) return false;
            using var f = new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var l = new BinaryReader(f);
            if (f.Length < 68 || l.ReadUInt16() != 0x5A4D) return false;
            f.Position = 60;
            long pe = l.ReadUInt32();
            if (pe < 64 || pe > 1024 * 1024 || pe + 4 > f.Length) return false;
            f.Position = pe;
            return l.ReadUInt32() == 0x4550;
        }

        public static ProcessStartInfo Comando(string hub)
        {
            var i = new ProcessStartInfo(hub) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(hub) };
            i.ArgumentList.Add("--programa"); i.ArgumentList.Add("GameModeSync");
            return i;
        }

        // ---------------- o botão Atualizar ----------------
        /// <summary>
        /// Espera ninguém estar sincronizando e segura a trava do motor (a mesma de toda sincronização, inclusive as pedidas
        /// pelo 3DS, Switch e RetroArch), para nenhuma começar enquanto o app fecha. null = passou do limite.
        /// </summary>
        static async Task<IDisposable> EsperarLivre(Ambiente amb, Func<bool> ocupado, TimeSpan limite)
        {
            var fim = DateTime.UtcNow + limite;
            while (true)
            {
                if (!ocupado())
                {
                    var trava = await Task.Run(() => amb.PegarTrava(TimeSpan.Zero));
                    if (trava != null && !ocupado()) return trava;
                    trava?.Dispose();
                }
                if (DateTime.UtcNow >= fim) return null;
                await Task.Delay(200);
            }
        }

        /// <summary>O caminho inteiro. "abrir" devolve false se o Hub não abriu; "fechar" só é chamado depois de ele abrir.</summary>
        public static async Task<FimHub> Rodar(string local, Ambiente amb, Func<bool> ocupado, Func<ProcessStartInfo, bool> abrir,
            Action<string> abrirPagina, Action fechar, TimeSpan limite)
        {
            if (Achar(local) == null) { abrirPagina(PaginaHub); return FimHub.AbriuPagina; }
            using var trava = await EsperarLivre(amb, ocupado, limite);
            if (trava == null) return FimHub.Ocupado;
            var hub = Achar(local);   // de novo: a espera pode ter sido longa
            if (hub == null || !abrir(Comando(hub))) return FimHub.NaoAbriu;
            fechar();
            return FimHub.Fechou;
        }
    }
}
