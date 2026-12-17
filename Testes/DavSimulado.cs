// ARQUIVO: GameModeSync/Testes/DavSimulado.cs
// Servidor de teste em memória, sem credenciais reais nem acesso à rede.
using GameModeSync;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Xml.Linq;

sealed class DavSimulado : HttpMessageHandler
{
    bool semEtiqueta, ignoraCondicao;
    readonly Dictionary<string,byte[]> arquivos=new();
    readonly HashSet<string> pastas=new();
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req,CancellationToken ct)
    {
        var key=req.RequestUri.AbsolutePath;
        if (req.RequestUri.Host!="teste.invalid" || !key.StartsWith("/dav/GameModeSync/") || req.Headers.Authorization?.Scheme!="Basic")
            throw new InvalidOperationException();
        var existe=arquivos.TryGetValue(key,out var dados);
        string Tag() => "\""+Convert.ToHexString(dados)+"\"";
        HttpResponseMessage Resposta(int codigo)
        {
            var r=new HttpResponseMessage((HttpStatusCode)codigo);
            if (!semEtiqueta && dados!=null) r.Headers.ETag=new(Tag());
            return r;
        }
        switch(req.Method.Method)
        {
            case "MKCOL": return Resposta(pastas.Add(key)?201:405);
            case "PUT":
                if (!ignoraCondicao && ((req.Headers.IfNoneMatch.Any() && existe) ||
                    (req.Headers.IfMatch.Any() && (!existe || req.Headers.IfMatch.Single().Tag!=Tag())))) return Resposta(412);
                arquivos[key]=dados=await req.Content.ReadAsByteArrayAsync(ct);
                return Resposta(201);
            case "GET":
                if (!existe) return Resposta(404);
                var get=Resposta(200);
                get.Content=new ByteArrayContent(dados);
                return get;
            case "DELETE": return Resposta(arquivos.Remove(key)?204:404);
            case "MOVE":
                var destino=new Uri(req.Headers.GetValues("Destination").Single()).AbsolutePath;
                foreach(var a in arquivos.Where(x=>x.Key.StartsWith(key)).ToList())
                {
                    arquivos.Add(destino+a.Key[key.Length..],a.Value);
                    arquivos.Remove(a.Key);
                }
                return Resposta(201);
            case "PROPFIND":
                if (!pastas.Contains(key)) return Resposta(404);
                XNamespace ns="DAV:";
                var xml=new XElement(ns+"multistatus");
                foreach(string nome in pastas.Concat(arquivos.Keys).Where(x=>x.StartsWith(key) && !x[key.Length..].TrimEnd('/').Contains('/')))
                    xml.Add(new XElement(ns+"response",new XElement(ns+"href",nome),
                        new XElement(ns+"propstat",new XElement(ns+"status","HTTP/1.1 200 OK"),
                        new XElement(ns+"prop",new XElement(ns+"getcontentlength",arquivos.GetValueOrDefault(nome)?.Length ?? 0)))));
                var resposta=Resposta(207);
                resposta.Content=new StringContent(xml.ToString());
                return resposta;
            default: throw new NotSupportedException();
        }
    }

    public static async Task Testar(Action<bool,string> conferir)
    {
        var servidor=new DavSimulado();
        var conta=new ProvedorWebDav.Conta("https://teste.invalid/dav/","teste","ficticia");
        var dav=new ProvedorWebDav(conta,servidor);
        await dav.ValidarAsync();
        const string arquivo="jogos/abc/ação 1.json";
        string et=await dav.GravarAsync(arquivo,[1,2],"");
        var l=await dav.LerAsync(arquivo);
        conferir(l.Dados is [1,2] && l.Etiqueta==et,"WebDAV leitura e ETag");
        await dav.GravarAsync(arquivo,[3,4,5],et);
        try { await dav.GravarAsync(arquivo,[4],et); conferir(false,"WebDAV colisão"); }
        catch (ConflitoNaNuvemException) { conferir(true,"WebDAV recusa etiqueta antiga"); }
        conferir((await dav.ListarComTamanhoAsync("jogos/abc")).Single()==("ação 1.json",3),"WebDAV PROPFIND com tamanho e acentos");
        await dav.ApagarPastaAsync("jogos/abc");
        conferir(await dav.LerAsync(arquivo)==null && servidor.arquivos.Keys.Any(x=>x.Contains("/lixeira/")),"WebDAV MOVE para lixeira");
        servidor.semEtiqueta=true;
        try { await dav.ValidarAsync(); conferir(false,"WebDAV sem ETag"); }
        catch(IOException ex) { conferir(ex.Message.Contains("ETag"),"WebDAV recusa servidor sem ETag"); }
        servidor.semEtiqueta=false;
        servidor.ignoraCondicao=true;
        try { await dav.ValidarAsync(); conferir(false,"WebDAV ignora condição"); }
        catch(IOException ex) { conferir(ex.Message.Contains("ETag"),"WebDAV recusa servidor que ignora condição"); }
        try { _=new ProvedorWebDav(conta with { Url="http://teste.invalid" }); conferir(false,"WebDAV HTTP"); }
        catch(ArgumentException) { conferir(true,"WebDAV exige HTTPS"); }
    }
}
