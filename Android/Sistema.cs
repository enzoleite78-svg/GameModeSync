using System;
using System.IO;
using Android.App;
using Android.Content;
using Android.OS;
using Android.Security.Keystore;
using Java.Security;
using Javax.Crypto;
using Javax.Crypto.Spec;

namespace GameModeSync.Celular;

static class ChaveDoApp
{
    public static ChaveGoogle Ler()
    {
        using var s = typeof(ChaveDoApp).Assembly.GetManifestResourceStream("oauth");
        if (s == null) return null;
        using var b = new MemoryStream();
        s.CopyTo(b);
        return ChaveGoogle.Ler(b.ToArray());
    }
}

static class Navegador
{
    public static void Abrir(string url) => Application.Context.StartActivity(
        new Intent(Intent.ActionView, Android.Net.Uri.Parse(url)).AddFlags(ActivityFlags.NewTask));
}

sealed class CofreAndroid(string arquivo) : ICofre
{
    const string Alias = "gms-cofre";

    static IKey Chave(bool criar)
    {
        using var store = KeyStore.GetInstance("AndroidKeyStore");
        store.Load(null);
        if (store.GetKey(Alias, null) is IKey chave) return chave;
        if (!criar) throw new System.Security.Cryptography.CryptographicException();
        using var gerador = KeyGenerator.GetInstance("AES", "AndroidKeyStore");
        using var spec = new KeyGenParameterSpec.Builder(Alias, KeyStorePurpose.Encrypt | KeyStorePurpose.Decrypt)
            .SetBlockModes("GCM").SetEncryptionPaddings("NoPadding").SetKeySize(256).Build();
        gerador.Init(spec);
        return gerador.GenerateKey();
    }

    public byte[] Ler()
    {
        if (!File.Exists(arquivo)) return null;
        byte[] bloco = File.ReadAllBytes(arquivo);
        using var c = Cipher.GetInstance("AES/GCM/NoPadding");
        c.Init(CipherMode.DecryptMode, Chave(false), new GCMParameterSpec(128, bloco[..12]));
        c.UpdateAAD(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(arquivo)));
        return c.DoFinal(bloco[12..]);
    }

    public void Gravar(byte[] dados)
    {
        using var c = Cipher.GetInstance("AES/GCM/NoPadding");
        c.Init(CipherMode.EncryptMode, Chave(true));
        c.UpdateAAD(System.Text.Encoding.UTF8.GetBytes(Path.GetFileName(arquivo)));
        File.WriteAllBytes(arquivo + ".tmp", [..c.GetIV(), ..c.DoFinal(dados)]);
        File.Move(arquivo + ".tmp", arquivo, true);
    }

    public void Apagar() => File.Delete(arquivo);
}

static partial class Sistema
{
    public const string Versao = "0.16.0";
    public static Nucleo App { get; private set; }
    public static CofreAndroid Dav { get; private set; }
    public static void Iniciar()
    {
        lock (typeof(Sistema))
        {
            if (App != null) return;
            string dir = Path.Combine(Application.Context.FilesDir.AbsolutePath, "GameModeSync");
            var amb = new Ambiente(dir, "android") { VersaoApp = new Version(Versao) };
            if (!File.Exists(Path.Combine(dir, "estado.json")))
                amb.Mudar(e =>
                {
                    e.NomeAparelho = $"{Build.Manufacturer} {Build.Model}";
                    e.AutomaticoLigado = false;
                    e.MinutosAutomatico = 15;
                });
            Dav = new(Path.Combine(dir, "webdav.bin"));
            App = new(amb, ChaveDoApp.Ler, new CofreAndroid(Path.Combine(dir, "google.bin"))) { Versao = Versao, CofreWebDav = Dav };
            L.Usar(amb.Estado.Idioma);
            Motor.EmuladorAbertoExtra = Uso.Aberto;
            App.MontarMotor();
        }
    }
}
