// ======================================================================================================
//  ARQUIVO: GameModeSync/Ui/Google.cs
//  Peças do Google Drive que dependem do Windows:
//  - CofreWindows: guarda o token do Google em <dados>\google.bin CIFRADO com DPAPI (só este usuário do Windows abre).
//  - ChaveDoApp: a chave do app no Google (client_id/secret). Vem embutida no .exe na compilação (arquivo
//    %LOCALAPPDATA%\gmhb\google-oauth.json, que NUNCA vai para o GitHub) ou, em testes, de GMS_GOOGLE_CHAVE=<arquivo>.
//    Compilação sem o arquivo (ex.: a do GitHub) = sem Google Drive; a tela avisa.
// ======================================================================================================
using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace GameModeSync.Ui
{
    public sealed class CofreWindows : ICofre
    {
        static readonly byte[] Extra = System.Text.Encoding.UTF8.GetBytes("GameModeSync.google.v1");
        readonly string _arquivo;
        public CofreWindows(string arquivo) => _arquivo = arquivo;

        public byte[] Ler() => File.Exists(_arquivo) ? ProtectedData.Unprotect(File.ReadAllBytes(_arquivo), Extra, DataProtectionScope.CurrentUser) : null;

        public void Gravar(byte[] dados)
        {
            var tmp = _arquivo + ".gms-tmp";
            File.WriteAllBytes(tmp, ProtectedData.Protect(dados, Extra, DataProtectionScope.CurrentUser));
            File.Move(tmp, _arquivo, true);
        }

        public void Apagar() { if (File.Exists(_arquivo)) File.Delete(_arquivo); }
    }

    public static class ChaveDoApp
    {
        public static ChaveGoogle Ler()
        {
            try
            {
                var teste = Environment.GetEnvironmentVariable("GMS_GOOGLE_CHAVE");
                if (!string.IsNullOrWhiteSpace(teste) && File.Exists(teste)) return ChaveGoogle.Ler(File.ReadAllBytes(teste));
                foreach (var a in new[] { Assembly.GetEntryAssembly(), typeof(ChaveDoApp).Assembly })
                {
                    using var s = a?.GetManifestResourceStream("google-oauth.json");
                    if (s == null) continue;
                    using var ms = new MemoryStream(); s.CopyTo(ms);
                    var c = ChaveGoogle.Ler(ms.ToArray());
                    if (c != null) return c;
                }
            }
            catch { }
            return null;
        }
    }
}
