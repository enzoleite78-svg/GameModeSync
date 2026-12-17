// ARQUIVO: GameModeSync/Core/Espaco.cs
// Um pacote compartilhado pertence à atual, depois às fixadas e por último às antigas.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace GameModeSync;

public record EspacoJogo(string Id,string Nome,long Atual,long Fixas,long Antigas,long Outros,long Local,long Copias,
    string Etiqueta,int[] Remover,long Liberar)
{
    public long Nuvem => Atual + Fixas + Antigas + Outros;
    public string Resumo => L.F("Nuvem {0} • atual {1} • antigas {2} • para sempre {3} • outros {4} • aparelho {5} • cópias {6}",
        Pastas.Tamanho(Nuvem),Pastas.Tamanho(Atual),Pastas.Tamanho(Antigas),Pastas.Tamanho(Fixas),
        Pastas.Tamanho(Outros),Pastas.Tamanho(Local),Pastas.Tamanho(Copias));
}
public record EspacoTotal(List<EspacoJogo> Jogos,long? Livre)
{
    public long Total => Jogos.Sum(j => j.Nuvem);
}

public sealed partial class Motor
{
    (DateTime Hora,EspacoTotal Total) cacheEspaco;
    static HashSet<string> Pacotes(IEnumerable<Versao> vs) =>
        vs.SelectMany(v => v.Arquivos.Select(a => a.Pacote ?? v.Zip)).Where(p => p != null).ToHashSet(StringComparer.OrdinalIgnoreCase);

    public async Task<EspacoJogo> EspacoDoJogoAsync(string id)
    {
        var (n,et) = await LerJogoAsync(id);
        if (n == null || id != n.Id) throw new InvalidDataException(id);
        var atual = Pacotes(n.Atual == null ? [] : [n.Atual]);
        var fixas = Pacotes(n.Anteriores.Where(v => v.ParaSempre));
        var antigas = Pacotes(n.Anteriores.Where(v => !v.ParaSempre));
        var pasta = $"jogos/{id}";
        var itens = await Provedor.ListarComTamanhoAsync(pasta);
        itens.AddRange((await Provedor.ListarComTamanhoAsync(pasta + "/p")).Select(a => ("p/" + a.Nome,a.Bytes)));
        long a = 0, f = 0, b = 0, outros = 0, liberar = 0;
        foreach (var (nome,bytes) in itens)
        {
            if (atual.Contains(nome)) a += bytes;
            else if (fixas.Contains(nome)) f += bytes;
            else
            {
                if (antigas.Contains(nome)) b += bytes; else outros += bytes;
                if (antigas.Contains(nome) && PacoteRemovivel(nome,n)) liberar += bytes;
            }
        }
        var local = Ambiente.Jogo(id)?.Pasta;
        var copias = PastaDeBackups(id);
        var op = new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint };
        var backup = copias == null ? 0 : new DirectoryInfo(copias).EnumerateFiles("*",op).Sum(x => x.Length);
        return new(id,n.Nome,a,f,b,outros,local == null ? 0 : Pastas.Olhar(local).Bytes,backup,et,
            n.Anteriores.Where(v => !v.ParaSempre).Select(v => v.Numero).ToArray(),liberar);
    }

    public async Task<EspacoTotal> EspacoTotalAsync(bool atualizar = false)
    {
        if (!atualizar && cacheEspaco.Hora > DateTime.UtcNow.AddMinutes(-10)) return cacheEspaco.Total;
        var lista = new List<EspacoJogo>();
        foreach (var id in await Provedor.ListarAsync("jogos")) lista.Add(await EspacoDoJogoAsync(id));
        var total = new EspacoTotal(lista.OrderByDescending(j => j.Nuvem).ToList(),Provedor is ProvedorGoogle g ? await g.LivreAsync() : null);
        cacheEspaco = (DateTime.UtcNow,total);
        return total;
    }

    static bool PacoteRemovivel(string nome,JogoNuvem n)
    {
        var match = System.Text.RegularExpressions.Regex.Match(nome,@"^(?:p/)?[pv](\d+)(?:-[^/\\]+)?\.zip$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        return match.Success && int.TryParse(match.Groups[1].Value,out var v) && v <= (n.Atual?.Numero ?? 0);
    }

    public async Task LimparAntigasAsync(EspacoJogo previa)
    {
        if (await BloqueioAsync() is string motivo) throw new IOException(motivo);
        using var trava = await Task.Run(() => Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
        if (trava == null) throw new IOException(L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."));
        var (n,et) = await LerJogoAsync(previa.Id);
        if (n == null || n.Id != previa.Id || et != previa.Etiqueta || string.IsNullOrEmpty(et))
            throw new IOException(L.T("Outro aparelho está mexendo neste jogo agora. Tente de novo."));
        var candidatos = Pacotes(n.Anteriores.Where(v => !v.ParaSempre && previa.Remover.Contains(v.Numero)));
        if (n.Anteriores.RemoveAll(v => !v.ParaSempre && previa.Remover.Contains(v.Numero)) == 0) return;
        await Provedor.GravarAsync(CJogo(n.Id),Json.Bytes(n),et);
        cacheEspaco = default;
        await LimparPacotesAsync(n,candidatos);
        Reg.Info(L.F("Versões antigas removidas de {0}.",n.Nome));
    }
}
