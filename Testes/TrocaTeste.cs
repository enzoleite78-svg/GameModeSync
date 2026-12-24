// ======================================================================================================
//  ARQUIVO: GameModeSync/Testes/TrocaTeste.cs
//  Trocar o registro de uma pasta a pedido do GameModeLauncher (Core/TrocarRegistro.cs e Core/PedidosTroca.cs), com
//  pastas e nuvem de mentira.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GameModeSync;

static class TrocaTeste
{
    /// <summary>Nuvem que falha quando "falhar" diz sim (operação, caminho).</summary>
    sealed class Nuvem(IProvedor p) : IProvedor
    {
        public Func<string, string, bool> Falhar = (_, _) => false;
        void Ver(string op, string c) { if (Falhar(op, c)) throw new IOException(@"falha de teste em C:\segredo\" + c); }
        public string Nome => p.Nome;
        public Task<Lido> LerAsync(string c, CancellationToken ct = default) { Ver("ler", c); return p.LerAsync(c, ct); }
        public async Task<string> GravarAsync(string c, byte[] d, string et, CancellationToken ct = default) { var r = await p.GravarAsync(c, d, et, ct); Ver("gravar", c); return r; }
        public Task EnviarArquivoAsync(string c, string a, CancellationToken ct = default) { Ver("enviar", c); return p.EnviarArquivoAsync(c, a, ct); }
        public Task BaixarArquivoAsync(string c, string a, CancellationToken ct = default) => p.BaixarArquivoAsync(c, a, ct);
        public Task<List<(string Nome, long Bytes)>> ListarComTamanhoAsync(string c, CancellationToken ct = default) => p.ListarComTamanhoAsync(c, ct);
        public Task<List<string>> ListarAsync(string c, CancellationToken ct = default) { Ver("listar", c); return p.ListarAsync(c, ct); }
        public Task ApagarAsync(string c, CancellationToken ct = default) => p.ApagarAsync(c, ct);
        public Task ApagarPastaAsync(string c, CancellationToken ct = default) => p.ApagarPastaAsync(c, ct);
    }

    public static async Task Rodar(string raiz, Action<bool, string> conferir)
    {
        Console.WriteLine("\n[Troca] Passar a pasta de um registro para outro (GameModeLauncher)");
        var b = Path.Combine(raiz, "troca"); int n = 0;
        (Motor m, Nuvem nuvem, string saves) Novo(string nome = "PC", string pastaNuvem = null)
        {
            var c = Path.Combine(b, (++n).ToString());
            var amb = new Ambiente(Path.Combine(c, "dados"), "Testes"); amb.Estado.NomeAparelho = nome; amb.Salvar();
            var saves = Path.Combine(c, "saves"); Directory.CreateDirectory(saves);
            var nuvem = new Nuvem(new ProvedorPasta(pastaNuvem ?? Path.Combine(c, "nuvem")));
            return (new Motor(amb, nuvem), nuvem, saves);
        }
        static void Escrever(string p, string t) { Directory.CreateDirectory(Path.GetDirectoryName(p)); File.WriteAllText(p, t); }
        static string Disco(Motor m) => File.ReadAllText(Path.Combine(m.Ambiente.Pasta, "estado.json"));

        // ---- para um registro que já existe, com saves diferentes: pergunta ----
        var (pc, nuvem, saves) = Novo();
        var save = Path.Combine(saves, "a.sav"); Escrever(save, "save do PC");
        var (a, _) = await pc.CriarJogoAsync("Cemu", saves, new[] { "cemu-de-mentira" }); await pc.SincronizarAsync(a);
        pc.TrocarModo(a, "soEnviar"); pc.Ambiente.Mudar(s => { var j = s.Jogos.Single(); j.Copias = 7; j.IgnorarStates = true; j.IgnorarReducao = true; });
        var outra = Path.Combine(b, "outra"); Escrever(Path.Combine(outra, "a.sav"), "save do Deck");
        var (cId, _) = await pc.CriarJogoAsync("Wii U do Deck", outra); await pc.SincronizarAsync(cId); await pc.DesligarAsync(cId);
        var r = await pc.TrocarRegistroAsync(a, cId);
        var l = pc.Ambiente.Jogo(cId);
        conferir(r.Fim == FimTroca.Conflito && r.Id == cId && pc.Ambiente.Jogo(a) == null && pc.Ambiente.Estado.Jogos.Count == 1, "Saves diferentes: troca e avisa que precisa escolher");
        conferir(File.ReadAllText(save) == "save do PC" && (await pc.JogoAsync(cId)).Atual.Numero == 1 && (await pc.JogoAsync(a)).Atual.Numero == 1, "Nenhum save foi mexido e o registro antigo continua na nuvem com a versão");
        conferir(l.BaseNumero == null && l.BaseArquivos == null && !l.IgnorarReducao && l.Principal == cId && l.Processos.Single() == "cemu-de-mentira" && l.Modo == "soEnviar" && l.Copias == 7 && l.IgnorarStates,
            "O registro novo começa sem base e fica com o programa, o modo e as cópias");
        conferir((await pc.LocaisAsync(cId)).Count == 1 && (await pc.LocaisAsync(a)).Count == 0, "A anotação da pasta na nuvem acompanha a troca");
        conferir(new Ambiente(pc.Ambiente.Pasta, "Testes").Estado.Jogos.Single().Id == cId, "A troca está gravada no disco");

        // ---- voltar para o antigo: igual, em dia ----
        r = await pc.TrocarRegistroAsync(cId, a);
        conferir(r.Fim == FimTroca.Ok && pc.Ambiente.Jogo(a)?.BaseNumero == 1 && File.ReadAllText(save) == "save do PC", "Voltar para o registro com o mesmo save: em dia, sem perguntar");

        // ---- registro novo ----
        r = await pc.TrocarRegistroAsync(a, null, "  Zelda  "); var z = r.Id;
        conferir(r.Fim == FimTroca.Ok && (await pc.JogoAsync(z)) is { Nome: "Zelda", Atual.Numero: 1 } && pc.Ambiente.Jogo(z)?.BaseNumero == 1, "Registro novo: cria, passa a pasta e envia o save");
        r = await pc.TrocarRegistroAsync(z, null, "cemu");
        conferir(r.Fim == FimTroca.Recusado && pc.Ambiente.Jogo(z) != null, "Nome que já existe na nuvem: recusa");

        // ---- recusas: nada muda ----
        async Task Recusa(Func<Task<ResultadoTroca>> f, string oque)
        {
            var antes = Disco(pc); int total = (await pc.JogosDaNuvemAsync()).Count;
            var x = await f();
            conferir(x.Fim == FimTroca.Recusado && x.Id == null && !string.IsNullOrEmpty(x.Texto) && Disco(pc) == antes && (await pc.JogosDaNuvemAsync()).Count == total, "Recusa: " + oque);
        }
        await Recusa(() => pc.TrocarRegistroAsync(z, "../../fora"), "id torto");
        await Recusa(() => pc.TrocarRegistroAsync(z, z), "o mesmo registro");
        await Recusa(() => pc.TrocarRegistroAsync(z, null, "a\nb"), "nome com quebra de linha");
        await Recusa(() => pc.TrocarRegistroAsync(z, "abcdef123456"), "registro que não existe");
        await Recusa(() => pc.TrocarRegistroAsync(a, cId), "o atual não está ligado aqui");
        await pc.LigarAsync(cId, outra);
        await Recusa(() => pc.TrocarRegistroAsync(z, cId), "o novo já está ligado a outra pasta");
        await pc.DesligarAsync(cId);
        Motor.EmuladorAbertoExtra = j => "Cemu";
        try { await Recusa(() => pc.TrocarRegistroAsync(z, a), "emulador aberto"); await Recusa(() => pc.TrocarRegistroAsync(z, null, "Outro"), "emulador aberto, com registro novo"); }
        finally { Motor.EmuladorAbertoExtra = null; }
        int vez = 0; Motor.EmuladorAbertoExtra = j => ++vez > 1 ? "Cemu" : null;
        try { await Recusa(() => pc.TrocarRegistroAsync(z, null, "No meio"), "emulador que abriu no meio (o registro criado é desfeito)"); }
        finally { Motor.EmuladorAbertoExtra = null; }
        var (perfil, erroPerfil) = await pc.CriarPerfilAsync(z, "Nuzlocke");
        conferir(erroPerfil == null, "Perfil de teste criado");
        await Recusa(() => pc.TrocarRegistroAsync(z, a), "o atual tem perfis");
        await pc.TirarPerfilAsync(perfil);
        pc.Ambiente.Mudar(s => s.Ponte3dsJogo = a); await Recusa(() => pc.TrocarRegistroAsync(z, a), "registro usado pelo 3DS"); pc.Ambiente.Mudar(s => s.Ponte3dsJogo = null);
        pc.Ambiente.Mudar(s => s.R4Destino = saves); await Recusa(() => pc.TrocarRegistroAsync(z, a), "pasta usada pelo cartão R4"); pc.Ambiente.Mudar(s => s.R4Destino = null);
        var sw = await pc.CriarJogoSoNaNuvemAsync("Saves do Switch"); await Recusa(() => pc.TrocarRegistroAsync(z, sw), "registro do Switch");
        pc.Ambiente.Mudar(s => s.Jogos.Single().Mapa = "switch-usuario:Alex"); await Recusa(() => pc.TrocarRegistroAsync(z, a), "pasta com mapa do Eden"); pc.Ambiente.Mudar(s => s.Jogos.Single().Mapa = null);

        // ---- falhas: tudo ou nada ----
        async Task Falha(string oque, string novo, string nome)
        {
            var antes = Disco(pc); int total = Directory.GetDirectories(Path.Combine(b, "1", "nuvem", "GameModeSync", "jogos")).Length;
            var x = await pc.TrocarRegistroAsync(z, novo, nome);
            nuvem.Falhar = (_, _) => false;
            conferir(x.Fim == FimTroca.Erro && !x.Texto.Contains("segredo") && Disco(pc) == antes && pc.Ambiente.Jogo(z)?.BaseNumero == 1 && pc.Ambiente.Estado.Jogos.Count == 1
                && Directory.GetDirectories(Path.Combine(b, "1", "nuvem", "GameModeSync", "jogos")).Length == total && (await pc.SincronizarAsync(z)).Ok, oque);
        }
        nuvem.Falhar = (op, c) => op == "listar" && c == "jogos";
        await Falha("Nuvem fora do ar: o registro atual continua ligado, com a mesma base", a, null);
        nuvem.Falhar = (op, c) => op == "gravar" && c.EndsWith("/jogo.json");
        await Falha("Nuvem caiu ao criar o registro novo: desfaz e nada muda", null, "Quebrado");
        using (new FileStream(Path.Combine(pc.Ambiente.Pasta, "estado.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var x = await pc.TrocarRegistroAsync(z, null, "Sem disco");
            conferir(x.Fim == FimTroca.Erro && pc.Ambiente.Jogo(z)?.BaseNumero == 1 && pc.Ambiente.Estado.Jogos.Count == 1 && !(await pc.JogosDaNuvemAsync()).Any(j => j.Nome == "Sem disco"),
                "Não deu para gravar o estado.json: memória e nuvem voltam ao que era");
        }
        nuvem.Falhar = (op, c) => op == "gravar" && c.Contains("/locais/");
        r = await pc.TrocarRegistroAsync(z, a); nuvem.Falhar = (_, _) => false;
        conferir(r.Fim == FimTroca.Ok && pc.Ambiente.Jogo(a) != null, "Só a anotação da pasta falhou: a troca continua valendo");

        // ---- pasta vazia ----
        File.Delete(save); await pc.DesligarAsync(a); await pc.LigarAsync(a, saves);
        r = await pc.TrocarRegistroAsync(a, cId);
        conferir(r.Fim == FimTroca.Ok && File.ReadAllText(save) == "save do Deck", "Pasta vazia: recebe o save do registro escolhido");

        // ---- espera a sincronização ----
        var trava = pc.Ambiente.PegarTrava(TimeSpan.Zero); var t = pc.TrocarRegistroAsync(cId, a); await Task.Delay(700);
        conferir(!t.IsCompleted && pc.Ambiente.Jogo(cId) != null, "Sincronização rodando: espera"); trava.Dispose();
        conferir((await t).Fim == FimTroca.Conflito, "Terminou: aí sim troca");

        // ---- linha de comando ----
        var ok = PedidosTroca.DaLinha(new[] { "--trocar-pasta", "abcdef123456", "fedcba654321", "--pedido", "Codigo123" });
        conferir(ok.codigo == "Codigo123" && ok.pedido is { Atual: "abcdef123456", Novo: "fedcba654321", Nome: null }, "Linha de comando: registro que existe");
        ok = PedidosTroca.DaLinha(new[] { "--pedido", "Codigo123", "--trocar-pasta", "abcdef123456", "--nova", "Zelda: o jogo" });
        conferir(ok.pedido is { Atual: "abcdef123456", Novo: null, Nome: "Zelda: o jogo" }, "Linha de comando: registro novo");
        conferir(PedidosTroca.DaLinha(new[] { "--trocar-pasta", "abcdef123456", "fedcba654321", "--pedido", "..\\..\\x" }).codigo == null
            && PedidosTroca.DaLinha(new[] { "--trocar-pasta", "abcdef123456", "fedcba654321" }).codigo == null, "Código torto ou ausente: não grava nada");
        conferir(PedidosTroca.DaLinha(new[] { "--trocar-pasta", "abcdef123456", "--pedido", "Codigo123" }) is { codigo: "Codigo123", pedido: null }
            && PedidosTroca.DaLinha(new[] { "--trocar-pasta", "abcdef123456", "--nova", "--pedido", "Codigo123" }).pedido == null, "Pedido incompleto: dá para responder \"recusado\"");

        // ---- pedidos e respostas ----
        var amb2 = new Ambiente(Path.Combine(b, "caixa"), "Testes"); int trocas = 0;
        Func<PedidoTroca, Task<ResultadoTroca>> faz = p => { trocas++; return Task.FromResult(new ResultadoTroca(FimTroca.Conflito, "texto", "fedcba654321")); };
        JsonElement Resposta(string c) => JsonDocument.Parse(File.ReadAllText(Path.Combine(amb2.Pasta, "respostas", "troca-" + c + ".json"))).RootElement;
        PedidoTroca Ped(string c, double min = 0) => new() { Pedido = c, Atual = "abcdef123456", Novo = "fedcba654321", QuandoUtc = DateTime.UtcNow.AddMinutes(-min) };
        PedidosTroca.Deixar(amb2, Ped("Codigo001")); await PedidosTroca.AtenderAsync(amb2, faz);
        var res = Resposta("Codigo001");
        conferir(trocas == 1 && res.GetProperty("situacao").GetString() == "conflito" && res.GetProperty("pedido").GetString() == "Codigo001" && res.GetProperty("id").GetString() == "fedcba654321" && res.GetProperty("texto").GetString() == "texto",
            "Resposta com pedido, situação, texto e id");
        PedidosTroca.Deixar(amb2, Ped("Codigo001")); await PedidosTroca.AtenderAsync(amb2, faz);
        conferir(trocas == 1 && Directory.GetFiles(Path.Combine(amb2.Pasta, "pedidos")).Length == 0, "O mesmo código não troca duas vezes");
        PedidosTroca.Deixar(amb2, Ped("Codigo002", 6)); await PedidosTroca.AtenderAsync(amb2, faz);
        conferir(trocas == 1 && Resposta("Codigo002").GetProperty("situacao").GetString() == "recusado", "Pedido velho não é atendido");
        File.WriteAllText(Path.Combine(amb2.Pasta, "pedidos", "troca-Codigo003.json"), "{lixo"); await PedidosTroca.AtenderAsync(amb2, faz);
        conferir(trocas == 1 && Resposta("Codigo003").GetProperty("situacao").GetString() == "recusado", "Pedido ilegível: recusado");
        PedidosTroca.Deixar(amb2, Ped("Codigo004")); await PedidosTroca.AtenderAsync(amb2, _ => throw new IOException(@"C:\segredo"));
        conferir(Resposta("Codigo004") is var q && q.GetProperty("situacao").GetString() == "erro" && !q.GetProperty("texto").GetString().Contains("segredo"), "Erro inesperado: responde sem mostrar o caminho");
        PedidosTroca.Anunciar(amb2, new Version(0, 16, 2));
        var rec = JsonDocument.Parse(File.ReadAllText(Path.Combine(amb2.Pasta, "recursos.json"))).RootElement;
        conferir(rec.GetProperty("versao").GetString() == "0.16.2" && rec.GetProperty("trocarPasta").GetInt32() == 1, "recursos.json diz a versão e que ela aceita a troca");
    }
}
