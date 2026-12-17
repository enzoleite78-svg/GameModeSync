// ARQUIVO: GameModeSync/Core/LoginWebDav.cs
using System;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;

namespace GameModeSync;

internal sealed class LoginWebDav(Ambiente _amb,string Usuario,string Realm,Func<string> senhaAtual)
{
        readonly byte[] _segredo = RandomNumberGenerator.GetBytes(32);
        readonly object _lockFalhas = new();
        int _falhas; DateTime _janela = DateTime.UtcNow, _bloqueadoAte;
        // ================= LOGIN (Basic ou Digest) =================
        public bool Autorizado(Servidor.Pedido p)
        {
            if (DateTime.UtcNow < _bloqueadoAte) return false;
            if (!p.Cabecalhos.TryGetValue("Authorization", out var a) || string.IsNullOrWhiteSpace(a)) return false;
            var senha = senhaAtual();
            if (a.StartsWith("Basic ", StringComparison.OrdinalIgnoreCase))
            {
                string dec;
                try { dec = Encoding.UTF8.GetString(Convert.FromBase64String(a[6..].Trim())); } catch { return false; }
                int i = dec.IndexOf(':'); if (i < 0) return false;
                return Igual(dec[..i], Usuario) & Igual(dec[(i + 1)..], senha);
            }
            if (a.StartsWith("Digest ", StringComparison.OrdinalIgnoreCase))
            {
                var d = ParamsDigest(a[7..]);
                string V(string k) => d.TryGetValue(k, out var v) ? v : "";
                if (!Igual(V("username"), Usuario) || V("realm") != Realm || !NonceValido(V("nonce"))) return false;
                var ha1 = Md5Txt($"{Usuario}:{Realm}:{senha}");
                if (V("algorithm").Equals("MD5-sess", StringComparison.OrdinalIgnoreCase)) ha1 = Md5Txt($"{ha1}:{V("nonce")}:{V("cnonce")}");
                var ha2 = Md5Txt($"{p.Metodo}:{V("uri")}");
                var qop = V("qop");
                var esperado = qop.Length > 0 ? Md5Txt($"{ha1}:{V("nonce")}:{V("nc")}:{V("cnonce")}:{qop}:{ha2}") : Md5Txt($"{ha1}:{V("nonce")}:{ha2}");
                return Igual(esperado, V("response").ToLowerInvariant());
            }
            return false;
        }

        public Servidor.Resposta PedirLogin(Servidor.Pedido p)
        {
            if (p.Cabecalhos.ContainsKey("Authorization"))
                lock (_lockFalhas)
                {
                    if (DateTime.UtcNow - _janela > TimeSpan.FromMinutes(10)) { _falhas = 0; _janela = DateTime.UtcNow; }
                    if (++_falhas >= 20)
                    {
                        _bloqueadoAte = DateTime.UtcNow.AddMinutes(5); _falhas = 0;
                        _amb.Registro.Erro(L.F("{0}: muitas senhas erradas. Aguarde 5 minutos.",Usuario));
                    }
                    else if (_falhas == 1) _amb.Registro.Erro(L.F("{0}: confira o usuário e a senha.",Usuario));
                }
            if (DateTime.UtcNow < _bloqueadoAte) return Txt(429, "too many attempts");
            var nonce = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString("x");
            return new(401, Encoding.UTF8.GetBytes("login"), "text/plain; charset=utf-8", new()
            {
                ["WWW-Authenticate"] = $"Digest realm=\"{Realm}\", qop=\"auth\", algorithm=MD5, nonce=\"{nonce + Assinar(nonce)}\", opaque=\"gms\"",
                ["WWW-Authenticate#2"] = $"Basic realm=\"{Realm}\", charset=\"UTF-8\"",
            });
        }

        bool NonceValido(string n)
        {
            if (n.Length <= 16) return false;
            var ts = n[..^16];
            if (!Igual(Assinar(ts), n[^16..])) return false;
            try { return DateTimeOffset.UtcNow.ToUnixTimeSeconds() - Convert.ToInt64(ts, 16) < 24 * 3600; } catch { return false; }
        }
        string Assinar(string s) => Convert.ToHexString(HMACSHA256.HashData(_segredo, Encoding.ASCII.GetBytes(s)))[..16].ToLowerInvariant();
        static string Md5Txt(string s) => Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
        static bool Igual(string a, string b) => CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(a ?? ""), Encoding.UTF8.GetBytes(b ?? ""));
        static Dictionary<string, string> ParamsDigest(string s)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int i = 0;
            while (i < s.Length)
            {
                while (i < s.Length && (s[i] == ' ' || s[i] == ',')) i++;
                int eq = s.IndexOf('=', i); if (eq < 0) break;
                var k = s[i..eq].Trim(); i = eq + 1;
                string v;
                if (i < s.Length && s[i] == '"') { int fim = s.IndexOf('"', i + 1); if (fim < 0) fim = s.Length; v = s[(i + 1)..fim]; i = fim + 1; }
                else { int fim = s.IndexOf(',', i); if (fim < 0) fim = s.Length; v = s[i..fim].Trim(); i = fim; }
                d[k] = v;
            }
            return d;
        }

        static Servidor.Resposta Txt(int st, string t, Dictionary<string, string> cab = null) => new(st, Encoding.UTF8.GetBytes(t ?? ""), "text/plain; charset=utf-8", cab);


}
