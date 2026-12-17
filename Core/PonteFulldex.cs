// ARQUIVO: GameModeSync/Core/PonteFulldex.cs
// WebDAV do FullDex na rede local. Só o .sav é versionado. O JSON descreve os bytes efetivos.
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync;

public sealed class PonteFulldex : Servidor.IRotaPropria
{
    public const string Usuario = "fulldex";
    public string Prefixo => "/fulldex";
    readonly Ambiente amb;
    readonly Func<Motor> motor;
    readonly LoginWebDav login;
    readonly SemaphoreSlim fila = new(1,1);
    public PonteFulldex(Ambiente a,Func<Motor> m)
    {
        amb=a; motor=m;
        login=new(a,Usuario,"GameModeSync FullDex",() => Senha);
    }
    public string Senha
    {
        get
        {
            if (string.IsNullOrEmpty(amb.Estado.FulldexSenha))
                amb.Mudar(e => e.FulldexSenha ??= Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(12)));
            return amb.Estado.FulldexSenha;
        }
    }
    public bool Autorizado(Servidor.Pedido p) => amb.Estado.FulldexLigado && login.Autorizado(p);

    async Task<string> Jogo(Motor m)
    {
        if (amb.Estado.FulldexJogo is string id && await m.JogoAsync(id) != null) return id;
        const string nome="Pokémon Fulldex";
        var jogo=(await m.JogosDaNuvemAsync()).SingleOrDefault(j => nome.Equals(j.Nome,StringComparison.OrdinalIgnoreCase));
        var chave=jogo?.Id ?? await m.CriarJogoSoNaNuvemAsync(nome);
        amb.Mudar(e => e.FulldexJogo=chave);
        return chave;
    }

    static string Identificador(byte[] dados)
    {
        // Variante FNV-1a do protocolo FullDex, com valor inicial próprio.
        ulong valor=1469598103934665603UL;
        foreach (var b in dados) valor=unchecked((valor ^ b)*1099511628211UL);
        return $"fnv64-{valor:x16}-{dados.Length}";
    }

    public async Task<Servidor.Resposta> Responder(Servidor.Pedido p)
    {
        if (!amb.Estado.FulldexLigado) return Servidor.Erro("off",404);
        if (!Autorizado(p)) return login.PedirLogin(p);
        if (p.Metodo is not ("GET" or "PUT")) return Servidor.Erro("GET/PUT",405);
        var nome=Uri.UnescapeDataString(p.Bruto);
        if (!nome.StartsWith(Prefixo+"/",StringComparison.OrdinalIgnoreCase)) return Servidor.Erro("path");
        nome=nome[(Prefixo.Length+1)..];
        bool meta=nome.EndsWith(".json",StringComparison.OrdinalIgnoreCase);
        if (meta) nome=nome[..^5];
        if (nome.Length>180 || nome.Length<=4 || nome.Contains("..") || nome.Contains('/') || nome.Contains('\\') ||
            nome.Contains(':') || nome.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || !nome.EndsWith(".sav",StringComparison.OrdinalIgnoreCase))
            return Servidor.Erro("path");
        var m=motor();
        if (m==null) return Servidor.Erro("offline",503);
        await fila.WaitAsync();
        try
        {
            if (p.Metodo=="PUT" && (p.ArquivoCorpo==null || Pastas.Hash(p.ArquivoCorpo).emBranco))
                return Servidor.Erro(L.T("este save está em branco, não guardei"),409);
            var id=await Jogo(m);
            if (p.Metodo=="PUT" && !meta)
            {
                var dir=Path.Combine(amb.Pasta,"ponte-fulldex");
                Directory.CreateDirectory(dir);
                File.Move(p.ArquivoCorpo,Pastas.Dentro(dir,nome),true);
                p.ArquivoCorpo=null;
                var r=await m.MudarNaNuvemAsync(id,dir,[nome],[],"FullDex","fulldex");
                if (r.erro!=null) return Servidor.Erro(r.erro,409);
                return new(201,Array.Empty<byte>());
            }
            var dados=await m.LerArquivoDaNuvemAsync(id,nome);
            if (dados==null) return Servidor.Erro("missing",404);
            if (!meta) return new(200,dados,"application/octet-stream");
            var hash=Identificador(dados);
            if (p.Metodo=="PUT")
            {
                if (new FileInfo(p.ArquivoCorpo).Length>65536) return Servidor.Erro("metadata");
                using var doc=JsonDocument.Parse(await File.ReadAllBytesAsync(p.ArquivoCorpo));
                if (!doc.RootElement.TryGetProperty("hash",out var h) || h.ToString()!=hash ||
                    !doc.RootElement.TryGetProperty("size",out var tam) || tam.ToString()!=dados.Length.ToString())
                    return Servidor.Erro("metadata",409);
                return new(204,Array.Empty<byte>());
            }
            var v=(await m.JogoAsync(id)).Atual;
            return Servidor.Json(new { hash, size=dados.Length.ToString(), device="GameModeSync",
                savedAt=new DateTimeOffset(v.QuandoUtc).ToUnixTimeSeconds().ToString() });
        }
        catch (JsonException) { return Servidor.Erro("metadata"); }
        finally { fila.Release(); }
    }
}
