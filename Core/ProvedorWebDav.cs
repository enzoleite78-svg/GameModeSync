// ARQUIVO: GameModeSync/Core/ProvedorWebDav.cs
// WebDAV como provedor da nuvem. Credenciais separadas do OAuth, redirecionamentos desativados.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Linq;

namespace GameModeSync;

public sealed class ProvedorWebDav : IProvedor
{
    public sealed record Conta(string Url,string Usuario,string Senha);
    static readonly HttpClient cliente = new(new HttpClientHandler { AllowAutoRedirect=false, UseCookies=false });
    readonly HttpClient http;
    readonly Uri raiz;
    readonly AuthenticationHeaderValue login;
    public string Nome => "WebDAV · "+raiz.Host;
    static string SemTrava => L.T("O servidor WebDAV precisa de ETag forte e gravação condicional para proteger seus saves.");

    public static async Task<bool> ConfigurarAsync(Ambiente ambiente,ICofre cofre,Conta conta,Func<Task<bool>> confirmar)
    {
        var dav = new ProvedorWebDav(conta);
        await dav.ValidarAsync();
        bool mesma=false;
        if (ambiente.Estado.Provedor=="webdav" && cofre.Ler() is byte[] anterior)
        {
            var antiga=Json.Ler<Conta>(anterior);
            mesma=antiga.Url==conta.Url && antiga.Usuario==conta.Usuario;
        }
        if (!mesma && ambiente.Estado.Jogos.Count>0 && !await confirmar()) return false;
        using var trava=await Task.Run(()=>ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
        if (trava==null) throw new IOException(L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."));
        cofre.Gravar(Json.Bytes(conta));
        ambiente.Mudar(e=>
        {
            if (!mesma) e.Jogos.Clear();
            e.Provedor="webdav";
            e.SaudeUltimaLeveUtc=e.SaudeUltimaCompletaUtc=e.SaudeTentarUtc=null;
            e.SaudeProximoJogo=0;
        });
        return true;
    }

    public static ProvedorWebDav Abrir(ICofre cofre) =>
        new(Json.Ler<Conta>(cofre.Ler() ?? throw new IOException(L.T("Configure o WebDAV novamente."))));

    public ProvedorWebDav(Conta conta,HttpMessageHandler teste=null)
    {
        if (!Uri.TryCreate(conta.Url,UriKind.Absolute,out var url) || url.Scheme!="https" || url.UserInfo!="" ||
            url.Query!="" || url.Fragment!="" || string.IsNullOrWhiteSpace(conta.Usuario) || conta.Usuario.Contains(':') ||
            string.IsNullOrEmpty(conta.Senha)) throw new ArgumentException(L.T("Informe o endereço HTTPS, usuário e senha de app."));
        raiz=new Uri(url.AbsoluteUri.TrimEnd('/')+"/GameModeSync/");
        login=new("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes(conta.Usuario+":"+conta.Senha)));
        http=teste==null ? cliente : new HttpClient(teste);
    }

    Uri Endereco(string caminho,bool pasta=false)
    {
        if (string.IsNullOrEmpty(caminho)) return raiz;
        var partes=caminho.Split('/');
        if (partes.Any(x=>x is "" or "." or ".." || x.Contains('\\') || x.Any(char.IsControl))) throw new InvalidDataException();
        return new Uri(raiz,string.Join("/",partes.Select(Uri.EscapeDataString))+(pasta?"/":""));
    }

    async Task<HttpResponseMessage> Pedido(string metodo,string caminho,CancellationToken ct,HttpContent conteudo=null,
        string et=null,string destino=null)
    {
        using var req=new HttpRequestMessage(new HttpMethod(metodo),Endereco(caminho,metodo is "MKCOL" or "PROPFIND" or "MOVE"));
        req.Headers.Authorization=login;
        if (et=="") req.Headers.IfNoneMatch.Add(EntityTagHeaderValue.Any);
        else if (et!=null)
        {
            if (!EntityTagHeaderValue.TryParse(et,out var tag) || tag.IsWeak || tag.Tag=="*") throw new IOException(SemTrava);
            req.Headers.IfMatch.Add(tag);
        }
        if (metodo=="PROPFIND") req.Headers.Add("Depth","1");
        if (destino!=null)
        {
            req.Headers.Add("Destination",Endereco(destino,true).AbsoluteUri);
            req.Headers.Add("Overwrite","F");
        }
        req.Content=conteudo;
        var r=await http.SendAsync(req,HttpCompletionOption.ResponseHeadersRead,ct);
        if ((r.IsSuccessStatusCode && (int)r.StatusCode!=207) || (int)r.StatusCode==207 && metodo=="PROPFIND" ||
            r.StatusCode==HttpStatusCode.NotFound && metodo is "GET" or "PROPFIND" or "DELETE" ||
            r.StatusCode==HttpStatusCode.MethodNotAllowed && metodo=="MKCOL") return r;
        var status=r.StatusCode;
        r.Dispose();
        if (status==HttpStatusCode.PreconditionFailed) throw new ConflitoNaNuvemException(caminho);
        throw new HttpRequestException("WebDAV HTTP "+(int)status,null,status);
    }

    async Task Preparar(string arquivo,CancellationToken ct)
    {
        Endereco(arquivo);
        using var principal=await Pedido("MKCOL","",ct);
        string pasta="";
        foreach(string parte in arquivo.Split('/').SkipLast(1))
        {
            pasta=pasta=="" ? parte : pasta+"/"+parte;
            using var r=await Pedido("MKCOL",pasta,ct);
        }
    }

    public async Task ValidarAsync(CancellationToken ct=default)
    {
        string teste="verificacao-"+Guid.NewGuid().ToString("N");
        await Preparar(teste,ct);
        using var inicio=await Pedido("PUT",teste,ct,new ByteArrayContent([1]),"");
        try
        {
            var l=await LerAsync(teste,ct) ?? throw new IOException(SemTrava);
            foreach (var condicao in new[]{"", "\""+Guid.NewGuid().ToString("N")+"\""})
            {
                try { using var r=await Pedido("PUT",teste,ct,new ByteArrayContent([2]),condicao); }
                catch (ConflitoNaNuvemException) { continue; }
                throw new IOException(SemTrava);
            }
            await GravarAsync(teste,[3],l.Etiqueta,ct);
            var depois=await LerAsync(teste,ct);
            if (depois?.Dados is not [3] || depois.Etiqueta==l.Etiqueta) throw new IOException(SemTrava);
            await ListarAsync("",ct);
        }
        finally { await ApagarAsync(teste,ct); }
    }

    public async Task<Lido> LerAsync(string caminho,CancellationToken ct=default)
    {
        using var r=await Pedido("GET",caminho,ct);
        if (r.StatusCode==HttpStatusCode.NotFound) return null;
        if (r.Headers.ETag is not { IsWeak:false } et || et.Tag=="*") throw new IOException(SemTrava);
        return new(await r.Content.ReadAsByteArrayAsync(ct),et.ToString());
    }

    public async Task<string> GravarAsync(string caminho,byte[] dados,string etiquetaEsperada,CancellationToken ct=default)
    {
        await Preparar(caminho,ct);
        using var r=await Pedido("PUT",caminho,ct,new ByteArrayContent(dados),etiquetaEsperada);
        if (r.Headers.ETag is { IsWeak:false } tag) return tag.ToString();
        var l=await LerAsync(caminho,ct);
        if (l==null || !l.Dados.SequenceEqual(dados)) throw new ConflitoNaNuvemException(caminho);
        return l.Etiqueta;
    }

    public async Task EnviarArquivoAsync(string caminho,string arquivoLocal,CancellationToken ct=default)
    {
        await Preparar(caminho,ct);
        using var corpo=new StreamContent(File.OpenRead(arquivoLocal));
        using var r=await Pedido("PUT",caminho,ct,corpo);
    }

    public async Task BaixarArquivoAsync(string caminho,string destinoLocal,CancellationToken ct=default)
    {
        using var r=await Pedido("GET",caminho,ct);
        if (r.StatusCode==HttpStatusCode.NotFound) throw new FileNotFoundException(caminho);
        using var f=new FileStream(destinoLocal,FileMode.CreateNew,FileAccess.Write);
        await r.Content.CopyToAsync(f,ct);
    }

    public async Task<List<(string Nome,long Bytes)>> ListarComTamanhoAsync(string pasta,CancellationToken ct=default)
    {
        const string xml="<propfind xmlns='DAV:'><prop><getcontentlength/><resourcetype/></prop></propfind>";
        using var r=await Pedido("PROPFIND",pasta,ct,new StringContent(xml,Encoding.UTF8,"application/xml"));
        if (r.StatusCode==HttpStatusCode.NotFound) return [];
        using var stream=await r.Content.ReadAsStreamAsync(ct);
        using var reader=XmlReader.Create(stream,new XmlReaderSettings { Async=true,DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=16_000_000 });
        var doc=await XDocument.LoadAsync(reader,LoadOptions.None,ct);
        XNamespace dav="DAV:";
        if (doc.Root?.Name!=dav+"multistatus") throw new InvalidDataException("WebDAV");
        var dir=Endereco(pasta,true);
        var resultado=new List<(string,long)>();
        foreach(var entrada in doc.Root.Elements(dav+"response"))
        {
            var href=(string)entrada.Element(dav+"href");
            if (href==null || !Uri.TryCreate(dir,href,out var url) || !dir.IsBaseOf(url)) continue;
            var nome=Uri.UnescapeDataString(dir.MakeRelativeUri(url).OriginalString.TrimEnd('/'));
            if (nome is "" or "." or ".." || nome.IndexOfAny(['/','\\'])>=0) continue;
            var props=entrada.Elements(dav+"propstat").Where(x=>((string)x.Element(dav+"status"))?.Contains(" 200 ")==true)
                .Select(x=>x.Element(dav+"prop")).Where(x=>x!=null).ToList();
            if (props.Count==0) throw new IOException("WebDAV PROPFIND");
            long.TryParse((string)props.Select(x=>x.Element(dav+"getcontentlength")).FirstOrDefault(x=>x!=null),out long tamanho);
            resultado.Add((nome,tamanho));
        }
        return resultado;
    }

    public async Task<List<string>> ListarAsync(string pasta,CancellationToken ct=default) =>
        (await ListarComTamanhoAsync(pasta,ct)).Select(x=>x.Nome).ToList();

    public async Task ApagarAsync(string caminho,CancellationToken ct=default)
    {
        using var r=await Pedido("DELETE",caminho,ct);
    }

    public async Task ApagarPastaAsync(string pasta,CancellationToken ct=default)
    {
        string destino="lixeira/"+DateTime.UtcNow.ToString("yyyy-MM-dd")+"/"+Guid.NewGuid().ToString("N")+"-"+pasta.Split('/').Last();
        await Preparar(destino,ct);
        using var r=await Pedido("MOVE",pasta,ct,destino:destino);
    }
}
