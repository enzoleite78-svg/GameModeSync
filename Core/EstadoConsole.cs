// ARQUIVO: GameModeSync/Core/EstadoConsole.cs
// Uma linha TAB por título/usuário. Assinatura = SHA256 dos SHA256(caminho UTF-8 + NUL + hash binário), ordenados.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace GameModeSync;

public record UltimoConsole(string Hash,long Bytes);
internal static class EstadoConsole
{
    static Pareado Pareamento(Ambiente a,Servidor.Pedido p) =>
        p.Cabecalhos.TryGetValue("X-GMH-Token",out var t) ? a.Estado.Pareados.FirstOrDefault(x => x.Token == t) : null;

    static string Hash(IEnumerable<ArquivoInfo> arquivos,int inicio)
    {
        var blocos = arquivos.Select(a => SHA256.HashData([..Encoding.UTF8.GetBytes(a.Caminho[inicio..]),0,..Convert.FromHexString(a.Sha256)]))
            .OrderBy(x => Convert.ToHexString(x),StringComparer.Ordinal);
        return Convert.ToHexStringLower(SHA256.HashData(blocos.SelectMany(b => b).ToArray()));
    }

    internal static void Registrar(Motor m,Servidor.Pedido p,string chave,string dir)
    {
        var par = Pareamento(m.Ambiente,p);
        if (par == null) return;
        var r = Pastas.Olhar(dir);
        if (!r.TemSave) return;
        var ultimo = new UltimoConsole(Hash(r.Arquivos,0),r.Bytes);
        m.Ambiente.Mudar(s => { var x = s.Pareados.FirstOrDefault(y => y.Token == par.Token); if (x != null) x.Envios[chave] = ultimo; });
    }

    internal static async Task<Servidor.Resposta> Ler(Motor m,string id,Servidor.Pedido p,bool ds)
    {
        var n = await m.JogoAsync(id);
        var s = new StringBuilder();
        if (n?.Atual == null) return new(200,Array.Empty<byte>(),"text/plain");
        var par = Pareamento(m.Ambiente,p);
        string Chave(string caminho)
        {
            var partes = caminho.Split('/');
            if (ds) return partes.Length >= 4 && partes[1] == "data" && partes[2] == "00000001" ? partes[0] : null;
            return partes.Length >= 3 ? partes[0] + "/" + partes[1] : null;
        }
        foreach (var g in n.Atual.Arquivos.GroupBy(a => Chave(a.Caminho)).Where(x => x.Key != null))
        {
            var prefixo = g.Key + (ds ? "/data/00000001/" : "/");
            var hash = Hash(g,prefixo.Length);
            var v = n.Atual;
            foreach (var anterior in n.Anteriores.OrderByDescending(x => x.Numero))
            {
                var xs = anterior.Arquivos.Where(a => a.Caminho.StartsWith(prefixo,StringComparison.Ordinal));
                if (Hash(xs,prefixo.Length) != hash) break;
                v = anterior;
            }
            UltimoConsole envio = null;
            par?.Envios.TryGetValue(g.Key,out envio);
            static string Campo(string x) => (x ?? "-").Replace('\t',' ').Replace('\n',' ').Replace('\r',' ');
            s.Append($"{Campo(g.Key)}\t{hash}\t{envio?.Hash ?? "-"}\t{v.Numero}\t{v.QuandoUtc:yyyy-MM-dd HH:mm}\t{g.Sum(a => a.Tamanho)}\t{envio?.Bytes ?? 0}\t{Campo(v.NomeAparelho)}\n");
        }
        return new(200,Encoding.UTF8.GetBytes(s.ToString()),"text/plain; charset=utf-8");
    }
}
