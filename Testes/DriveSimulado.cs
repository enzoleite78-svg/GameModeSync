// ARQUIVO: GameModeSync/Testes/DriveSimulado.cs
// Google Drive de mentira, em memória: sem conta, sem internet. Confere onde os saves ficam e a mudança da pasta antiga.
using GameModeSync;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

sealed class DriveSimulado : HttpMessageHandler
{
    sealed class Item { public string Id, Nome, Tipo, Pai; public byte[] Dados; public int Ordem; }
    readonly Dictionary<string, Item> itens = new();
    int contador;
    public bool RecusarMudanca;

    sealed class CofreFalso : ICofre
    {
        public byte[] Ler() => Encoding.UTF8.GetBytes("falso");
        public void Gravar(byte[] d) { }
        public void Apagar() { }
    }
    public ProvedorGoogle Aparelho(string id)
    {
        var http = new HttpClient(this, false);
        var chave = ChaveGoogle.Ler(Encoding.UTF8.GetBytes("{\"installed\":{\"client_id\":\"teste.apps.googleusercontent.com\",\"client_secret\":\"x\"}}"));
        return new ProvedorGoogle(new LoginGoogle(chave, new CofreFalso(), http), http) { Aparelho = id };
    }
    public string Id(string caminho)
    {
        var pai = "raiz";
        foreach (var parte in caminho.Split('/')) { pai = itens.Values.Where(i => i.Pai == pai && i.Nome == parte).OrderBy(i => i.Ordem).FirstOrDefault()?.Id; if (pai == null) return null; }
        return pai;
    }
    string Caminho(Item i) => i.Pai == "raiz" ? i.Nome : Caminho(itens[i.Pai]) + "/" + i.Nome;
    public string[] Tudo { get { lock (itens) return itens.Values.Select(Caminho).OrderBy(x => x, StringComparer.Ordinal).ToArray(); } }

    static HttpResponseMessage Resposta(object corpo, int codigo = 200) => new((HttpStatusCode)codigo) { Content = new StringContent(JsonSerializer.Serialize(corpo), Encoding.UTF8, "application/json") };

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage req, CancellationToken ct)
    {
        var url = req.RequestUri;
        var corpo = req.Content == null ? null : await req.Content.ReadAsByteArrayAsync(ct);
        await Task.Delay(1, ct);   // deixa dois aparelhos se cruzarem
        if (url.Host == "oauth2.googleapis.com") return Resposta(new { access_token = "falso", expires_in = 3600 });
        var q = url.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries).Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => Uri.UnescapeDataString(p.Length > 1 ? p[1] : ""));
        var id = Regex.Match(url.AbsolutePath, "/files/([^/]+)$").Groups[1].Value;
        lock (itens)
        {
            if (url.Host == "envio.invalid")
            {
                itens[url.AbsolutePath[1..]].Dados = corpo;
                return Resposta(new { id = url.AbsolutePath[1..] });
            }
            if (url.Host != "www.googleapis.com") throw new InvalidOperationException(url.Host);
            Item Novo(byte[] json)
            {
                var d = JsonDocument.Parse(json).RootElement;
                var pai = d.GetProperty("parents")[0].GetString();
                var n = new Item { Id = "id" + ++contador, Ordem = contador, Nome = d.GetProperty("name").GetString(), Pai = pai == "root" ? "raiz" : pai,
                    Tipo = d.TryGetProperty("mimeType", out var t) ? t.GetString() : "application/octet-stream", Dados = Array.Empty<byte>() };
                return itens[n.Id] = n;
            }
            if (url.AbsolutePath.StartsWith("/upload/"))
            {
                var alvo = id == "" ? Novo(corpo) : itens[id];
                var r = Resposta(new { });
                r.Headers.Location = new Uri("https://envio.invalid/" + alvo.Id);
                return r;
            }
            if (id == "" && req.Method == HttpMethod.Post) return Resposta(new { id = Novo(corpo).Id });
            if (id == "")
            {
                var pai = Regex.Match(q["q"], "^'([^']+)' in parents").Groups[1].Value;
                var nome = Regex.Match(q["q"], "name = '([^']+)'") is { Success: true } m ? m.Groups[1].Value : null;
                if (pai == "root") pai = "raiz";
                return Resposta(new { files = itens.Values.Where(i => i.Pai == pai && (nome == null || i.Nome == nome)).OrderBy(i => i.Ordem)
                    .Select(i => new { id = i.Id, name = i.Nome, mimeType = i.Tipo, size = i.Dados.Length.ToString(), md5Checksum = Convert.ToHexString(MD5.HashData(i.Dados)).ToLowerInvariant() }).ToArray() });
            }
            if (!itens.TryGetValue(id, out var item)) return Resposta(new { error = new { message = "não achei" } }, 404);
            if (req.Method == HttpMethod.Get)
                return q.GetValueOrDefault("alt") == "media" ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(item.Dados) } : Resposta(new { parents = new[] { item.Pai } });
            var mudanca = JsonDocument.Parse(corpo).RootElement;
            if (q.TryGetValue("addParents", out var novoPai))
            {
                if (RecusarMudanca) return Resposta(new { error = new { message = "recusado" } }, 403);
                if (q.GetValueOrDefault("removeParents") is { } sai && sai != item.Pai) return Resposta(new { error = new { message = "pai errado" } }, 400);
                item.Pai = novoPai;
            }
            if (mudanca.TryGetProperty("name", out var nm)) item.Nome = nm.GetString();
            if (mudanca.TryGetProperty("trashed", out _)) itens.Remove(id);
            return Resposta(new { id });
        }
    }

    static byte[] B(string s) => Encoding.UTF8.GetBytes(s);
    static byte[] Info(string id, string nome, string versao, DateTime visto, string programa = "GameModeSync") =>
        JsonSerializer.SerializeToUtf8Bytes(new { id, nome, versao, programa, vistoUtc = visto });
    /// <summary>Uma nuvem como a 0.15 deixava: "GameModeSync" direto no Drive.</summary>
    static DriveSimulado Antiga(params byte[][] aparelhos)
    {
        var d = new DriveSimulado();
        string Cria(string pai, string nome, byte[] dados = null)
        {
            var i = new Item { Id = "id" + ++d.contador, Ordem = d.contador, Nome = nome, Pai = pai, Tipo = dados == null ? "application/vnd.google-apps.folder" : "x", Dados = dados ?? Array.Empty<byte>() };
            d.itens[i.Id] = i; return i.Id;
        }
        var raiz = Cria("raiz", "GameModeSync");
        var ap = Cria(raiz, "aparelhos");
        foreach (var a in aparelhos) Cria(ap, JsonDocument.Parse(a).RootElement.GetProperty("id").GetString() + ".json", a);
        Cria(Cria(Cria(raiz, "jogos"), "zelda"), "jogo.json", B("save"));
        return d;
    }

    public static async Task Testar(Action<bool, string> conferir)
    {
        Console.WriteLine("\n[Drive] Pasta GameModeHub/Saves");
        var hoje = DateTime.UtcNow;

        var novo = new DriveSimulado();
        var g = novo.Aparelho("pc");
        conferir((await g.ListarAsync("jogos")).Count == 0 && novo.Tudo.Length == 0, "Só olhar não cria pasta");
        await Task.WhenAll(g.GravarAsync("jogos/a/jogo.json", B("1"), ""), g.GravarAsync("aparelhos/pc.json", B("2"), null));
        conferir(novo.Tudo.SequenceEqual(new[] { "GameModeHub", "GameModeHub/Saves", "GameModeHub/Saves/aparelhos", "GameModeHub/Saves/aparelhos/pc.json", "GameModeHub/Saves/jogos", "GameModeHub/Saves/jogos/a", "GameModeHub/Saves/jogos/a/jogo.json" }), "Nuvem nova nasce em GameModeHub/Saves");
        conferir(g.Nome.Contains("GameModeHub/Saves"), "A tela mostra a pasta nova");

        var espera = Antiga(Info("pc", "PC", "0.15.3", hoje), Info("deck", "Steam Deck", "0.15.3", hoje.AddDays(-3)));
        g = espera.Aparelho("pc");
        await g.GravarAsync("jogos/zelda/novo.zip", B("2"), "");
        conferir(espera.Id("GameModeSync/jogos/zelda/novo.zip") != null && espera.Id("GameModeHub") == null, "Com um aparelho desatualizado, a pasta fica onde está");
        conferir(g.Esperando.SequenceEqual(new[] { "Steam Deck" }) && g.Nome.Contains("Steam Deck"), "Diz qual aparelho falta atualizar (e não espera por si mesmo)");

        var pronta = Antiga(Info("pc", "PC", "0.15.3", hoje), Info("deck", "Steam Deck", "0.16.0", hoje), Info("velho", "Notebook velho", "0.14.0", hoje.AddDays(-90)), Info("launcher", "PC", null, hoje, "GameModeLauncher"));
        var antes = pronta.Id("GameModeSync"); var total = pronta.Tudo.Length;
        g = pronta.Aparelho("pc");
        conferir(Encoding.UTF8.GetString((await g.LerAsync("jogos/zelda/jogo.json")).Dados) == "save", "Lê o save durante a mudança");
        conferir(pronta.Id("GameModeSync") == null && pronta.Id("GameModeHub/Saves") == antes && pronta.Tudo.Length == total + 1, "Todos atualizados: a pasta inteira mudou de lugar, sem cópia e com o mesmo id");
        conferir(g.Esperando.Count == 0 && g.Nome.Contains("GameModeHub/Saves"), "A tela passa a mostrar a pasta nova");
        var outro = pronta.Aparelho("deck");
        await outro.GravarAsync("jogos/zelda/jogo.json", B("save 2"), (await outro.LerAsync("jogos/zelda/jogo.json")).Etiqueta);
        conferir(Encoding.UTF8.GetString((await g.LerAsync("jogos/zelda/jogo.json")).Dados) == "save 2", "Os dois aparelhos usam a mesma pasta");

        var recusa = Antiga(Info("pc", "PC", "0.16.0", hoje));
        recusa.RecusarMudanca = true;
        g = recusa.Aparelho("pc");
        await g.GravarAsync("jogos/zelda/novo.zip", B("2"), "");
        conferir(recusa.Id("GameModeSync/jogos/zelda/novo.zip") != null, "Drive recusou a mudança: continua na pasta antiga");

        var estranho = Antiga(Info("pc", "PC", "0.16.0", hoje), JsonSerializer.SerializeToUtf8Bytes(new { id = "sem-versao" }));
        await estranho.Aparelho("pc").LerAsync("jogos/zelda/jogo.json");
        conferir(estranho.Id("GameModeSync") == null || estranho.Id("GameModeHub") == null, "Aparelho sem data nem versão não quebra nada");

        for (int volta = 0; volta < 10; volta++)
        {
            var dois = Antiga(Info("a", "A", "0.16.0", hoje), Info("b", "B", "0.16.0", hoje));
            await Task.WhenAll(dois.Aparelho("a").GravarAsync("jogos/zelda/a.zip", B("a"), ""), dois.Aparelho("b").GravarAsync("jogos/zelda/b.zip", B("b"), ""));
            if (dois.Id("GameModeHub/Saves/jogos/zelda/a.zip") != null && dois.Id("GameModeHub/Saves/jogos/zelda/b.zip") != null && dois.Tudo.Count(x => x.EndsWith("/Saves")) == 1) continue;
            conferir(false, "Dois aparelhos mudando juntos: " + string.Join(" | ", dois.Tudo)); return;
        }
        conferir(true, "Dois aparelhos mudando juntos (10 vezes): uma pasta só, nada perdido");
    }
}
