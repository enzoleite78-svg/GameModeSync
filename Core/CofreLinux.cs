// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/CofreLinux.cs
//  Guarda o login do Google (refresh token) no Linux/Steam Deck: cifrado com AES-GCM, chave em outro arquivo, os dois
//  só o usuário lê (permissão 600). O SteamOS não tem um "cofre" garantido para apps de fora (no Windows é o DPAPI).
// ======================================================================================================
using System;
using System.IO;
using System.Security.Cryptography;

namespace GameModeSync
{
    public sealed class CofreLinux : ICofre
    {
        readonly string _arquivo, _chave;
        public CofreLinux(string pasta,bool webdav=false)
        {
            string nome=webdav ? "webdav" : "google";
            _arquivo=Path.Combine(pasta,nome+".bin");
            _chave=Path.Combine(pasta,nome+".chave");
        }

        static void SoEu(string f) { if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(f, UnixFileMode.UserRead | UnixFileMode.UserWrite); }

        byte[] Chave()
        {
            if (File.Exists(_chave)) { var k = File.ReadAllBytes(_chave); if (k.Length == 32) return k; }
            var nova = RandomNumberGenerator.GetBytes(32);
            File.WriteAllBytes(_chave, nova); SoEu(_chave);
            return nova;
        }

        public byte[] Ler()
        {
            if (!File.Exists(_arquivo) || !File.Exists(_chave)) return null;
            var t = File.ReadAllBytes(_arquivo);
            if (t.Length < 12 + 16) return null;
            var nonce = t[..12]; var tag = t[^16..]; var cifra = t[12..^16];
            var claro = new byte[cifra.Length];
            using var aes = new AesGcm(Chave(), 16);
            aes.Decrypt(nonce, cifra, tag, claro);
            return claro;
        }

        public void Gravar(byte[] dados)
        {
            var nonce = RandomNumberGenerator.GetBytes(12);
            var cifra = new byte[dados.Length]; var tag = new byte[16];
            using (var aes = new AesGcm(Chave(), 16)) aes.Encrypt(nonce, dados, cifra, tag);
            var tmp = _arquivo + ".gms-tmp";
            using (var f = File.Create(tmp)) { f.Write(nonce); f.Write(cifra); f.Write(tag); }
            SoEu(tmp);
            File.Move(tmp, _arquivo, true);
        }

        public void Apagar() { if (File.Exists(_arquivo)) File.Delete(_arquivo); }
    }
}
