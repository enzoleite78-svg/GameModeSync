// ======================================================================================================
//  ARQUIVO: GameModeSync/Testes/TesteGoogle.cs
//  Teste com o GOOGLE DRIVE DE VERDADE: "dotnet run -- google <pasta de dados de uma cópia já logada> <pasta de trabalho>".
//  Faz o papel de um SEGUNDO aparelho ("Aparelho de teste") usando o login da cópia de teste (google.bin, DPAPI do mesmo
//  usuário do Windows). Só escreve na pasta de trabalho e na nuvem, num jogo próprio de teste. Nos jogos que já existem
//  ele só BAIXA para a pasta de trabalho (nunca envia), então o aparelho de verdade nunca recebe nada deste teste.
//  No fim solta o aparelho de teste dos jogos existentes.
// ======================================================================================================
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using GameModeSync;

static class TesteGoogle
{
    public static int Falhas, Certos;
    static void Conferir(bool c, string o) { if (c) { Certos++; Console.WriteLine("  ok   " + o); } else { Falhas++; Console.WriteLine("  FALHOU " + o); } }

    sealed class CofreCopia : ICofre
    {
        static readonly byte[] Extra = Encoding.UTF8.GetBytes("GameModeSync.google.v1");
        readonly string _f; public CofreCopia(string f) => _f = f;
        public byte[] Ler() => File.Exists(_f) ? ProtectedData.Unprotect(File.ReadAllBytes(_f), Extra, DataProtectionScope.CurrentUser) : null;
        public void Gravar(byte[] d) => File.WriteAllBytes(_f, ProtectedData.Protect(d, Extra, DataProtectionScope.CurrentUser));
        public void Apagar() { }   // nunca apaga o login da cópia de teste
    }

    public static async Task Rodar(string dadosLogado, string trabalho)
    {
        var chave = ChaveGoogle.Ler(File.ReadAllBytes(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "gmhb", "google-oauth.json")));
        Directory.CreateDirectory(trabalho);
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var login = new LoginGoogle(chave, new CofreCopia(Path.Combine(dadosLogado, "google.bin")), http);
        var g = new ProvedorGoogle(login, http);
        var amb = new Ambiente(Path.Combine(trabalho, "dados"), "Testes");
        amb.Estado.NomeAparelho = "Aparelho de teste";
        var m = new Motor(amb, g);

        Console.WriteLine("\n[G1] Ler o Google Drive");
        Console.WriteLine("  conta: " + (await g.LerContaAsync() != null ? "lida" : "não lida"));
        var jogos = await m.JogosDaNuvemAsync();
        Console.WriteLine("  jogos na nuvem: " + string.Join(" | ", jogos.Select(j => $"{j.Nome} (v{j.Atual?.Numero}, {j.Atual?.Arquivos.Count} arq.)")));
        Conferir(jogos.Count > 0, "Achou os jogos enviados pela cópia de teste");
        await m.AnunciarAparelhoAsync();

        Console.WriteLine("\n[G2] Baixar um jogo existente para uma pasta de teste (só baixa)");
        var alvo = jogos.FirstOrDefault(j => j.Atual != null);
        if (alvo != null)
        {
            var pasta = Path.Combine(trabalho, "baixado");
            Directory.CreateDirectory(pasta);
            Conferir(await m.LigarAsync(alvo.Id, pasta) == null, $"Ligar \"{alvo.Nome}\" a uma pasta de teste vazia");
            var sit = (await m.VerTodosAsync()).First(e => e.Id == alvo.Id).Situacao;
            Conferir(sit == Situacao.Baixar, "Situação: vai baixar");
            var r = await m.SincronizarAsync(alvo.Id);
            Conferir(r.Ok, "Baixou do Google Drive: " + r.Mensagem);
            var ret = Pastas.Olhar(pasta);
            Conferir(Pastas.Iguais(ret.Arquivos, alvo.Atual.Arquivos), "Arquivos baixados batem com a lista da nuvem (SHA-256)");
            var local = amb.Jogo(alvo.Id);
            await m.DesligarAsync(alvo.Id);
            Conferir(amb.Jogo(alvo.Id) == null, "Aparelho de teste soltou o jogo (nada enviado)");
        }

        Console.WriteLine("\n[G3] Jogo de teste próprio: enviar, mudar, versões, voltar");
        var fake = Path.Combine(trabalho, "save-teste");
        Directory.CreateDirectory(fake);
        File.WriteAllText(Path.Combine(fake, "teste.sav"), "versão 1 " + DateTime.Now.ToString("O"));
        var (id, erro) = await m.CriarJogoAsync("Teste automático do GameModeSync (pode excluir)", fake);
        Conferir(erro == null, "Criar jogo de teste");
        Conferir((await m.SincronizarAsync(id)).Ok, "Enviar versão 1");
        File.WriteAllText(Path.Combine(fake, "teste.sav"), "versão 2 " + DateTime.Now.ToString("O"));
        File.WriteAllBytes(Path.Combine(fake, "grande.bin"), RandomNumberGenerator.GetBytes(3 * 1024 * 1024));
        Conferir((await m.SincronizarAsync(id)).Ok, "Enviar versão 2 (com arquivo de 3 MB)");
        var j2 = (await m.JogosDaNuvemAsync()).First(x => x.Id == id);
        Conferir(j2.Atual.Numero == 2 && j2.Anteriores.Count == 1, "Nuvem tem a versão 2 e guarda a 1");
        var rr = await m.RestaurarAsync(id, 1);
        Conferir(rr.Ok && File.ReadAllText(Path.Combine(fake, "teste.sav")).StartsWith("versão 1"), "Voltar para a versão 1");
        Conferir(File.Exists(Path.Combine(fake, "grande.bin")), "Arquivo que só existe aqui não foi apagado");

        Console.WriteLine("\n[G4] Dois aparelhos ao mesmo tempo (etiqueta no Drive)");
        var lido = await g.LerAsync($"jogos/{id}/jogo.json");
        Conferir((await g.ListarComTamanhoAsync($"jogos/{id}")).Single(x => x.Nome == "jogo.json").Bytes == lido.Dados.Length, "Drive informa tamanho exato");
        await g.GravarAsync($"jogos/{id}/jogo.json", lido.Dados, lido.Etiqueta);
        var mudado = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(lido.Dados).Replace("\"automatico\": true", "\"automatico\": false"));
        await g.GravarAsync($"jogos/{id}/jogo.json", mudado, lido.Etiqueta);
        bool conflito = false;
        try { await g.GravarAsync($"jogos/{id}/jogo.json", lido.Dados, lido.Etiqueta); } catch (ConflitoNaNuvemException) { conflito = true; }
        Conferir(conflito, "Gravar com etiqueta velha no Drive dá conflito");

        Console.WriteLine("\n[G5] Só o que mudou (0.7) no Google Drive");
        for (int i = 0; i < 8; i++) File.WriteAllText(Path.Combine(fake, $"jogo{i}.sav"), new string((char)('a' + i), 30_000) + i);
        Conferir((await m.SincronizarAsync(id, Escolha.FicarComEste)).Ok, "Enviar 8 arquivos");
        File.WriteAllText(Path.Combine(fake, "jogo3.sav"), "mudou só o 3");
        Conferir((await m.SincronizarAsync(id)).Ok, "Enviar com 1 arquivo mudado");
        var j5 = (await m.JogosDaNuvemAsync()).First(x => x.Id == id);
        Conferir(j5.Atual.Arquivos.Count(a => a.Pacote == j5.Atual.Arquivos.First(b => b.Caminho == "jogo3.sav").Pacote) == 1, "A versão nova leva só o arquivo que mudou");
        var outra = Path.Combine(trabalho, "outra-pasta"); Directory.CreateDirectory(outra);
        await m.DesligarAsync(id); await m.LigarAsync(id, outra);
        Conferir((await m.SincronizarAsync(id)).Ok && File.ReadAllText(Path.Combine(outra, "jogo3.sav")) == "mudou só o 3" && File.Exists(Path.Combine(outra, "jogo7.sav")), "Baixa juntando pacotes novos e antigos do Drive");
        Conferir(await m.ConferirNaNuvemAsync(j5) == null, "Vistoria no Drive: os pacotes estão lá");
        Conferir(await m.ExcluirDaNuvemAsync(id) == null, "Jogo de teste foi para a lixeira do Drive");
        Console.WriteLine($"\nGoogle: {Certos} certos, {Falhas} errados. Jogo de teste na nuvem: {id}");
    }
}
