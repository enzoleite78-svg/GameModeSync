// ARQUIVO: Core/MapaPastas.cs — a base e as comparações usam caminhos locais.
// Só o manifesto da nuvem inclui o usuário do Switch. Entrada identifica o arquivo no ZIP.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace GameModeSync;

public sealed class MapaPastas
{
    public const string Prefixo="switch-usuario:";
    public string Usuario { get; }
    public MapaPastas(string mapa)
    {
        if (mapa==null) return;
        if (!mapa.StartsWith(Prefixo,StringComparison.Ordinal) || !Valido(mapa[Prefixo.Length..]))
            throw new InvalidDataException(L.T("Usuário do Switch inválido."));
        Usuario=mapa[Prefixo.Length..];
    }

    static bool Valido(string s) => !string.IsNullOrWhiteSpace(s) && s is not "." and not ".." &&
        !s.Any(c=>char.IsControl(c) || "/\\:".Contains(c));
    static bool Titulo(string s) => s.Length==16 && s.All(Uri.IsHexDigit);
    static bool Perfil(string s) => s.Length==32 && s.All(Uri.IsHexDigit);

    public string ParaNuvem(string rel)
    {
        if (Usuario==null) return rel;
        int i=rel.IndexOf('/');
        if (i!=16 || !Titulo(rel[..i]) || i+1==rel.Length) return null;
        return rel[..i].ToUpperInvariant()+"/"+Usuario+rel[i..];
    }

    public string ParaLocal(string rel)
    {
        if (Usuario==null) return rel;
        var p=rel.Split('/',3);
        return p.Length==3 && Titulo(p[0]) && p[1]==Usuario && p[2].Length>0 ? p[0]+"/"+p[2] : null;
    }

    public static string[] Usuarios(Versao v) => (v?.Arquivos ?? []).Select(a=>a.Caminho.Split('/',3))
        .Where(p=>p.Length==3 && Titulo(p[0]) && Valido(p[1])).Select(p=>p[1]).Distinct().Order().ToArray();

    public static string[] Perfis(string raiz)
    {
        raiz=Path.TrimEndingDirectorySeparator(Path.GetFullPath(raiz));
        if (!Directory.Exists(raiz)) return [];
        if (Perfil(Path.GetFileName(raiz))) return [raiz];
        foreach(var sub in new[]{"","user/save/0000000000000000","nand/user/save/0000000000000000","user/nand/user/save/0000000000000000"})
        {
            var d=Path.GetFullPath(Path.Combine(raiz,sub));
            if (!Directory.Exists(d) || Path.GetFileName(Path.TrimEndingDirectorySeparator(d))!="0000000000000000") continue;
            return Directory.GetDirectories(d).Where(p=>Perfil(Path.GetFileName(p)))
                .OrderByDescending(p=>Directory.EnumerateDirectories(p).Count(t=>Titulo(Path.GetFileName(t))))
                .ThenBy(p=>p).ToArray();
        }
        return [];
    }

    public string Resumo(string pasta,Versao v)
    {
        var local=Directory.GetDirectories(pasta).Select(Path.GetFileName).Where(Titulo).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var nuvem=(v?.Arquivos ?? []).Where(a=>ParaLocal(a.Caminho)!=null).Select(a=>a.Caminho[..16]).ToHashSet(StringComparer.OrdinalIgnoreCase);
        int aparelhos=(v?.Arquivos ?? []).Select(a=>a.Caminho.Split('/')[0]).Where(s=>s.EndsWith("-aparelho") && Titulo(s[..^9])).Distinct().Count();
        int comuns=local.Count(nuvem.Contains);
        return L.F("{0} nos dois  ·  {1} só no Switch  ·  {2} só no Eden",comuns,nuvem.Count-comuns,local.Count-comuns)
            +(aparelhos==0?"":"\n"+L.F("{0} jogo(s) com save do aparelho ficaram só na nuvem.",aparelhos));
    }
}
