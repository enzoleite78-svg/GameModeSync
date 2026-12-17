// ARQUIVO: GameModeSync/Core/Importar.cs
// Não extrai caminhos arbitrários. Valida o manifesto inteiro e só materializa a versão escolhida.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync;

public static class Importador
{
    public static ManifestoZip Conferir(string caminho) => Ler(caminho,null,0,null);

    static ManifestoZip Ler(string caminho,string id,int numero,string destino)
    {
        using var zip = ZipFile.OpenRead(caminho);
        var entrada = zip.GetEntry("manifesto.json");
        if (entrada == null || entrada.Length > 64L << 20) throw new InvalidDataException("manifesto.json");
        using var f = entrada.Open();
        var plano = System.Text.Json.JsonSerializer.Deserialize<ManifestoZip>(f,Json.Opcoes);
        var ids = new HashSet<string>();
        var nomes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in zip.Entries)
            if (!nomes.Add(e.FullName)) throw new InvalidDataException(e.FullName);
        foreach (var j in plano.Jogos)
        {
            if (j.Erro != null) continue;
            if (!Regex.IsMatch(j.Id,@"\A[a-zA-Z0-9_-]{6,64}\z") || !ids.Add(j.Id) ||
                j.Pasta is "." or ".." || string.IsNullOrWhiteSpace(j.Pasta) || j.Pasta.IndexOfAny(['/', '\\', ':']) >= 0)
                throw new InvalidDataException("manifesto.json");
            var numeros = new HashSet<int>();
            foreach (var v in j.Versoes)
            {
                if (!numeros.Add(v.Numero) || v.Arquivos.Count > Pastas.MaxArquivos || v.Arquivos.Sum(a => a.Tamanho) > Pastas.MaxBytes)
                    throw new InvalidDataException(j.Nome);
                var arquivos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var a in v.Arquivos)
                {
                    var alvo = Pastas.Dentro(destino ?? Path.GetTempPath(),a.Caminho);
                    var item = zip.GetEntry(Exportador.Prefixo(j,v) + a.Caminho);
                    if (item == null || item.Length != a.Tamanho || !arquivos.Add(alvo) || Pastas.Ignorado(a.Caminho)
                        || a.Caminho.Split('/','\\').Any(x => x.EndsWith('.') || x.EndsWith(' ')))
                        throw new InvalidDataException(a.Caminho);
                    using var de = item.Open();
                    bool extrair = j.Id == id && v.Numero == numero;
                    if (extrair) Directory.CreateDirectory(Path.GetDirectoryName(alvo));
                    using var para = extrair ? new FileStream(alvo, FileMode.CreateNew, FileAccess.Write) : null;
                    if (Pastas.Hash(de,item.Length,para).sha != a.Sha256) throw new InvalidDataException("SHA-256: " + a.Caminho);
                }
            }
        }
        return plano;
    }

    public static async Task<Resultado> VoltarAsync(Motor m,string arquivo,JogoZip escolhido,int numero,CancellationToken ct = default)
    {
        var tmp = Path.Combine(m.Ambiente.PastaTemp,Guid.NewGuid().ToString("N"));
        try
        {
            var plano = await Task.Run(() => Ler(arquivo,escolhido.Id,numero,tmp),ct);
            var j = plano.Jogos.Single(j => j.Id == escolhido.Id && j.Erro == null);
            var v = j.Versoes.Single(v => v.Numero == numero);
            var r = Pastas.Olhar(tmp);
            if (j.Nome != escolhido.Nome || !r.TemSave || !Pastas.Iguais(r.Arquivos,escolhido.Versoes.Single(x => x.Numero == numero).Arquivos))
                throw new InvalidDataException(j.Nome);
            if (m.Ambiente.Jogo(j.Id) != null) return await m.RestaurarPastaAsync(j.Id,tmp,true,ct);
            if (await m.BloqueioAsync() is string erro) return new(false,erro);
            var id = (await m.JogoAsync(j.Id))?.Id ?? await m.CriarJogoSoNaNuvemAsync(j.Nome);
            var envio = await m.MudarNaNuvemAsync(id,tmp,v.Arquivos.Select(a => a.Caminho).ToArray(),null,m.Ambiente.Estado.NomeAparelho,"voltou-zip",ct);
            return new(envio.erro == null,envio.erro ?? $"{j.Nome} ✓ v{envio.versao}");
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { return new(false,ex.Message); }
        finally { if (Directory.Exists(tmp)) Directory.Delete(tmp,true); }
    }
}
