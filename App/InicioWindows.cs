// ======================================================================================================
//  ARQUIVO: GameModeSync/App/InicioWindows.cs
//  "Abrir junto com o Windows": um valor "GameModeSync" em HKCU\Software\Microsoft\Windows\CurrentVersion\Run com
//  "<caminho do .exe>" --minimizado (só do usuário, sem pedir administrador). Desligar apaga só esse valor.
//  Teste: GMS_RUN_TESTE=1 usa HKCU\Software\GameModeSync-Teste\Run no lugar (nunca mexe no Run de verdade).
// ======================================================================================================
using System;
using Microsoft.Win32;

namespace GameModeSync.App
{
    public static class InicioWindows
    {
        const string Nome = "GameModeSync";

        static string Chave => Environment.GetEnvironmentVariable("GMS_RUN_TESTE") == "1"
            ? @"Software\GameModeSync-Teste\Run"
            : @"Software\Microsoft\Windows\CurrentVersion\Run";

        static string Comando => "\"" + Environment.ProcessPath + "\" --minimizado";

        /// <summary>Está ligado E apontando para ESTE .exe?</summary>
        public static bool Ligado()
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(Chave);
                return k?.GetValue(Nome) is string v && string.Equals(v, Comando, StringComparison.OrdinalIgnoreCase);
            }
            catch { return false; }
        }

        /// <summary>Liga ou desliga. Devolve null ou o erro.</summary>
        public static string Mudar(bool ligar)
        {
            try
            {
                using var k = Registry.CurrentUser.CreateSubKey(Chave, true);
                if (ligar) k.SetValue(Nome, Comando, RegistryValueKind.String);
                else if (k.GetValue(Nome) != null) k.DeleteValue(Nome, false);
                return null;
            }
            catch (Exception ex) { return L.F("Não consegui mudar o início com o Windows: {0}", ex.Message); }
        }

        /// <summary>
        /// O .exe ligado ao Windows SUMIU (foi movido)? Então aponta para este. Se o outro .exe ainda existe (ex.: uma cópia
        /// de teste aberta), NÃO mexe: quem abre com o Windows continua sendo o que você escolheu.
        /// </summary>
        public static void ConferirCaminho()
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(Chave);
                if (k?.GetValue(Nome) is not string v || string.Equals(v, Comando, StringComparison.OrdinalIgnoreCase)) return;
                var outro = v.StartsWith("\"") && v.IndexOf('"', 1) > 1 ? v[1..v.IndexOf('"', 1)] : v.Split(' ')[0];
                if (!System.IO.File.Exists(outro)) Mudar(true);
            }
            catch { }
        }
    }
}
