// ======================================================================================================
//  ARQUIVO: GameModeSync/Testes/HubSimulado.cs
//  Atualizar pelo GameModeHub (Core/AtualizarPeloHub.cs) com GitHub, Hub e %LOCALAPPDATA% de mentira: nada vai à internet
//  e nenhum programa é aberto.
// ======================================================================================================
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using GameModeSync;

static class HubSimulado
{
    sealed class GitHub : HttpMessageHandler
    {
        public HttpStatusCode Codigo = HttpStatusCode.OK; public string Corpo = "", Pedido;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage m, CancellationToken c)
        { Pedido = m.RequestUri.ToString(); return Task.FromResult(new HttpResponseMessage(Codigo) { Content = new StringContent(Corpo) }); }
    }

    public static async Task Rodar(string raiz, Action<bool, string> conferir)
    {
        Console.WriteLine("\n[Hub] Windows: atualizar pelo GameModeHub");
        // ---- versão nova ----
        string Rel(string tag, string arq = "GameModeSync.exe", bool previa = false) => "{\"tag_name\":\"" + tag + "\",\"draft\":false,\"prerelease\":" + (previa ? "true" : "false") +
            ",\"html_url\":\"h\",\"assets\":[{\"name\":\"" + arq + "\",\"browser_download_url\":\"https://x/" + arq + "\"}]}";
        var git = new GitHub(); using var http = new HttpClient(git); var atual = new Version(0, 16, 1);
        async Task<NovaVersao> Ver(string corpo) { git.Codigo = HttpStatusCode.OK; git.Corpo = corpo; return await AtualizarPeloHub.ProcurarAsync(http, atual); }
        var n = await Ver(Rel("v0.17.0-beta"));
        conferir(n?.Numero == new Version(0, 17, 0) && n.Nome == "0.17.0 beta" && git.Pedido.EndsWith("/repos/enzoleite78-svg/GameModeSync-Arquivos/releases/latest"),
            "Acha a versão nova em GameModeSync-Arquivos, sem precisar do SHA256SUMS.txt");
        conferir((await Ver(Rel("v1.0.0")))?.Nome == "1.0.0", "Aceita tag sem -beta");
        conferir(await Ver(Rel("v0.16.1-beta")) == null && await Ver(Rel("v0.16.0-beta")) == null, "Mesma versão ou mais velha: nada novo");
        conferir(await Ver(Rel("v0.17.0-beta", previa: true)) == null && await Ver(Rel("v0.17.0-rc1")) == null && await Ver(Rel("v0.17.0-beta", "Outro.exe")) == null,
            "Não oferece o que o Hub não instalaria (prévia, tag estranha, sem o .exe)");
        git.Codigo = HttpStatusCode.NotFound; git.Corpo = "{}";
        conferir(await AtualizarPeloHub.ProcurarAsync(http, atual) == null, "Repositório ou release não existe (404): nada novo, sem erro");
        git.Codigo = HttpStatusCode.InternalServerError; bool deuErro = false;
        try { await AtualizarPeloHub.ProcurarAsync(http, atual); } catch (HttpRequestException) { deuErro = true; }
        conferir(deuErro, "Outro erro do GitHub não vira \"você está em dia\"");
        if (!OperatingSystem.IsWindows()) return;

        // ---- achar o Hub ----
        var local = Path.Combine(raiz, "hub", "local"); var nota = Path.Combine(local, "GameModeHubCentral", "hub.txt"); var progs = Path.Combine(raiz, "hub", "Meus programas");
        Directory.CreateDirectory(Path.GetDirectoryName(nota)); Directory.CreateDirectory(progs);
        string Exe(string nome, bool certo = true)
        {
            var b = new byte[256]; if (certo) { b[0] = 0x4D; b[1] = 0x5A; b[60] = 128; b[128] = 0x50; b[129] = 0x45; }
            var arq = Path.Combine(progs, nome); File.WriteAllBytes(arq, b); return arq;
        }
        string Com(string texto) { File.WriteAllText(nota, texto); return AtualizarPeloHub.Achar(local); }
        var hub = Exe("GameModeHub 1.3.exe");
        conferir(AtualizarPeloHub.Achar(local) == null, "hub.txt ausente: sem Hub");
        conferir(Com(hub) == hub && Com(hub + "\r\n") == hub, "hub.txt certo: acha o Hub (com espaço no caminho)");
        conferir(Com(Exe("Outro.exe")) == null && Com(Exe("GameModeHub-falso.exe", false)) == null && Com(Path.Combine(progs, "GameModeHub-sumiu.exe")) == null,
            "hub.txt apontando para outro programa, arquivo que não é .exe de verdade ou que sumiu: sem Hub");
        conferir(Com("GameModeHub.exe") == null && Com(@"\\servidor\x\GameModeHub.exe") == null && Com("") == null && Com(hub + "\nlixo") == null, "Caminho relativo, de rede, vazio ou com lixo: sem Hub");

        // ---- o botão ----
        var amb = new Ambiente(Path.Combine(raiz, "hub", "dados"), "teste");
        ProcessStartInfo aberto = null; string pagina = null; int fechou = 0; bool ocupado = false, abre = true, travado = false;
        Task<FimHub> Botao(double s = 5) { aberto = null; pagina = null; fechou = 0;
            return AtualizarPeloHub.Rodar(local, amb, () => ocupado, i => { aberto = i; using var t = amb.PegarTrava(TimeSpan.Zero); travado = t == null; return abre; }, u => pagina = u, () => fechou++, TimeSpan.FromSeconds(s)); }

        Com(hub);
        conferir(await Botao() == FimHub.Fechou && fechou == 1 && pagina == null && aberto.FileName == hub && !aberto.UseShellExecute && aberto.ArgumentList.SequenceEqual(new[] { "--programa", "GameModeSync" }),
            "Com o Hub: abre com --programa GameModeSync, sem shell, e só então fecha o app");
        conferir(travado, "Nenhuma sincronização começa enquanto o app fecha");
        using (var t = amb.PegarTrava(TimeSpan.Zero)) conferir(t != null, "A trava é solta no fim");

        ocupado = true; var tarefa = Botao(); await Task.Delay(700);
        conferir(!tarefa.IsCompleted && aberto == null && fechou == 0, "Sincronizando: espera, sem abrir o Hub nem fechar");
        ocupado = false;
        conferir(await tarefa == FimHub.Fechou && fechou == 1, "Terminou de sincronizar: abre o Hub e fecha");

        var outra = amb.PegarTrava(TimeSpan.Zero); tarefa = Botao(); await Task.Delay(700);
        conferir(!tarefa.IsCompleted && fechou == 0, "Sincronização pedida pela rede (3DS, Switch, RetroArch) também é esperada");
        outra.Dispose();
        conferir(await tarefa == FimHub.Fechou && fechou == 1, "Terminou a da rede: abre o Hub e fecha");

        ocupado = true;
        conferir(await Botao(0.5) == FimHub.Ocupado && aberto == null && fechou == 0, "Sincronização que não termina: desiste e o app continua aberto");
        ocupado = false; abre = false;
        conferir(await Botao() == FimHub.NaoAbriu && fechou == 0, "O Hub não abriu: o app continua aberto");
        abre = true; File.Delete(nota);
        conferir(await Botao() == FimHub.AbriuPagina && pagina == AtualizarPeloHub.PaginaHub && aberto == null && fechou == 0, "Sem o Hub: abre a página dele e o app continua aberto");
    }
}
