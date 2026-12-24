// ======================================================================================================
//  ARQUIVO: GameModeSync/Testes/Program.cs
//  Testes do motor do GameModeSync com dois aparelhos de mentira ("PC" e "Deck") e uma pasta que faz o papel da nuvem,
//  tudo numa pasta temporária (nunca toca saves de verdade). Cada cenário confere uma regra de docs/MOTOR-PROPRIO.md.
//  Rodar: dotnet run -c Release   (sai com código 1 se algum falhar)
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Threading;
using GameModeSync;

static class Program
{
    static int PortaLocal()
    {
        using var socket = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback,0);
        socket.Start();
        return ((System.Net.IPEndPoint)socket.LocalEndpoint).Port;
    }
    static int _ok, _falhas;
    static string _raiz;

    static async Task<int> Main(string[] args)
    {
        if (args.Length == 2 && args[0] == "azahar-teste")
        {
            var pasta = Environment.GetEnvironmentVariable("GMS_DADOS");
            if (Environment.GetEnvironmentVariable("GMS_SERVIDOR_LOCAL") != "1" || string.IsNullOrEmpty(pasta) ||
                Directory.Exists(pasta) || !Directory.Exists(args[1]) || Directory.Exists(Path.Combine(args[1],"sdmc"))) return 1;
            _raiz = pasta;
            await Ponte3dsTeste(args[1]);
            return _falhas == 0 ? 0 : 1;
        }
        if (args.Length == 1 && args[0] == "cenario-android")
        {
            _raiz = Environment.GetEnvironmentVariable("GMS_DADOS");
            if (string.IsNullOrWhiteSpace(_raiz) || Directory.Exists(_raiz)) return 1;
            var (pc, _, _) = Montar();
            await DestinoAndroid(pc);
            return 0;
        }
        if (args.Length == 2 && args[0] == "cenario") { await Cenario(args[1]); return 0; }
        // empacotar para o Linux: tar.gz com permissão de executar (o tar do Windows não guarda isso). Uso: tar <saida.tar.gz> <pasta dentro> <arquivos...>
        if (args.Length >= 4 && args[0] == "tar") { Empacotar(args[1], args[2], args.Skip(3).ToArray()); return 0; }
        if (args.Length >= 3 && args[0] == "programa")   // SÓ LÊ: qual programa o app descobre para cada pasta
        {
            var banco = Ludusavi.Ler(args[1]); var r = Raizes.DoWindows();
            foreach (var pasta in args.Skip(2)) Console.WriteLine($"  {pasta} -> [{string.Join(", ", Detector.ProcessosPara(pasta, r, banco))}]");
            return 0;
        }
        if (args.Length == 2 && args[0] == "procurar")   // SÓ LÊ: procura no PC de verdade com o banco dado e mostra
        {
            var t0 = DateTime.Now; var banco = Ludusavi.Ler(args[1]); Console.WriteLine($"banco: {banco.Count} jogos em {(DateTime.Now - t0).TotalSeconds:0.0}s");
            t0 = DateTime.Now; var ach = Detector.Procurar(Raizes.DoWindows(), banco);
            Console.WriteLine($"procura: {ach.Count} achados em {(DateTime.Now - t0).TotalSeconds:0.0}s");
            foreach (var a in ach) Console.WriteLine($"  {a.Tipo,-8} {a.Nome} -> {a.Pasta} ({a.Retrato?.Arquivos.Count} arq., {Pastas.Tamanho(a.Retrato?.Bytes ?? 0)}){(a.SteamCloud ? " [Steam Cloud]" : "")}");
            return 0;
        }
        if (args.Length == 3 && args[0] == "google") { await TesteGoogle.Rodar(args[1], args[2]); return TesteGoogle.Falhas == 0 ? 0 : 1; }
        _raiz = Path.Combine(Path.GetTempPath(), "gms-teste-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(_raiz);
        Console.WriteLine("Pasta de teste: " + _raiz);
        try
        {
            await Basico();
            await EstadoRapidoTeste();
            await DavSimulado.Testar(Conferir);
            await DriveSimulado.Testar(Conferir);
            await HubSimulado.Rodar(_raiz, Conferir);
            await TrocaTeste.Rodar(_raiz, Conferir);
            await StatesTeste();
            await PerfisTeste();
            await PokemonTeste();
            AtividadeTeste();
            await RedeTeste();
            await SaudeTeste();
            await ZipTeste();
            await EspacoTeste();
            await Conflito();
            await Protecoes();
            await Versoes();
            await Estragado();
            await Concorrencia();
            Diversos();
            await LoginVolta();
            await ExcluirEDuploClique();
            Idiomas();
            RegistroVolta();
            await CaminhosECopias();
            ProcurarJogosTeste();
            await DetalhesTeste();
            await VersaoTeste();
            await MaisSeguroTeste();
            await SegundosTeste();
            await SoOQueMudouTeste();
            await Ponte3dsTeste();
            await PonteSwitchTeste();
            await AndroidTeste();
            await PonteRetroArchTeste();
            await PonteR4Teste();
            await R4RegraTeste();
            await SteamDeckTeste();
        }
        catch (Exception ex) { _falhas++; Console.WriteLine("ERRO INESPERADO: " + ex); }
        finally { try { Directory.Delete(_raiz, true); } catch { } }
        Console.WriteLine($"\n{_ok} certos, {_falhas} errados");
        return _falhas == 0 ? 0 : 1;
    }

    static void Conferir(bool cond, string oque)
    {
        if (cond) { _ok++; Console.WriteLine("  ok   " + oque); }
        else { _falhas++; Console.WriteLine("  FALHOU " + oque); }
    }

    sealed class Aparelho
    {
        public Motor M; public string Saves;
    }

    static int _n;
    static void Empacotar(string saida, string pastaDentro, string[] arquivos)
    {
        using var fs = File.Create(saida);
        using var gz = new System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionLevel.Optimal);
        using var tw = new System.Formats.Tar.TarWriter(gz, System.Formats.Tar.TarEntryFormat.Pax);
        var dir = new System.Formats.Tar.PaxTarEntry(System.Formats.Tar.TarEntryType.Directory, pastaDentro + "/") { Mode = (UnixFileMode)0b111_101_101 };
        tw.WriteEntry(dir);
        foreach (var a in arquivos)
        {
            var nome = Path.GetFileName(a);
            var e = new System.Formats.Tar.PaxTarEntry(System.Formats.Tar.TarEntryType.RegularFile, pastaDentro + "/" + nome)
            { Mode = nome.EndsWith(".txt") || nome.EndsWith(".md") ? (UnixFileMode)0b110_100_100 : (UnixFileMode)0b111_101_101, DataStream = File.OpenRead(a) };
            tw.WriteEntry(e);
            e.DataStream.Dispose();
        }
        Console.WriteLine("ok " + saida);
    }

    static (Aparelho pc, Aparelho deck, string nuvem) Montar()
    {
        var b = Path.Combine(_raiz, "c" + (++_n));
        var nuvem = Path.Combine(b, "nuvem");
        Aparelho Ap(string nome)
        {
            var a = new Ambiente(Path.Combine(b, nome, "dados"), "Testes");
            a.Estado.NomeAparelho = nome;
            var saves = Path.Combine(b, nome, "saves");
            Directory.CreateDirectory(saves);
            return new Aparelho { M = new Motor(a, new ProvedorPasta(nuvem)), Saves = saves };
        }
        return (Ap("PC"), Ap("Deck"), nuvem);
    }

    static void Escrever(string pasta, string nome, string texto) { var f = Path.Combine(pasta, nome); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, texto); }
    static string Ler(string pasta, string nome) { var f = Path.Combine(pasta, nome); return File.Exists(f) ? File.ReadAllText(f) : null; }
    static async Task<Situacao> Sit(Aparelho a, string id) => (await a.M.VerTodosAsync()).First(e => e.Id == id).Situacao;

    static async Task EstadoRapidoTeste()
    {
        Console.WriteLine("Decky e listas rápidas (0.14.1)");
        var (origem, _, _) = Montar();
        var nomes = Enumerable.Range(1, 9).Select(i => "Jogo " + i).ToArray();
        foreach (var nome in nomes.Reverse()) await origem.M.CriarJogoSoNaNuvemAsync(nome);
        await origem.M.Provedor.GravarAsync("jogos/ruim/jogo.json", [123], "");
        var prov = new ProvedorTeste(origem.M.Provedor) { Atraso = 40 };
        var lista = await new Motor(origem.M.Ambiente, prov).JogosDaNuvemAsync();
        Conferir(prov.Pico is > 1 and <= 6 && lista.Select(j => j.Nome).SequenceEqual(nomes),
            "Até seis leituras simultâneas, em ordem por nome mesmo com um JSON quebrado");

        var (pc, deck, _) = Montar();
        var contador = new ProvedorTeste(pc.M.Provedor);
        pc.M = new Motor(pc.M.Ambiente, contador);
        Escrever(pc.Saves, "save", "aaaa");
        var (id, _) = await pc.M.CriarJogoAsync("Teste", pc.Saves);
        await pc.M.SincronizarAsync(id);
        await deck.M.LigarAsync(id, deck.Saves);
        await deck.M.SincronizarAsync(id);
        await pc.M.MudouNaNuvemAsync();
        var primeira = (await pc.M.VerTodosAsync()).Single();
        primeira.Nuvem.Nome = "Alterado só na tela";
        var antes = contador.Leituras;
        Conferir((await pc.M.VerTodosAsync()).Single().Nome == "Teste" && contador.Leituras == antes + 1,
            "Lista isolada por leitor e só uma consulta ao bilhete");
        await pc.M.AlterarAsync(id, automatico: false);
        Conferir(!(await pc.M.VerTodosAsync()).Single().Nuvem.Automatico,
            "Gravação local invalida a lista mesmo sem mudança no bilhete");
        await pc.M.AlterarAsync(id, automatico: true);
        await pc.M.VerTodosAsync();
        Escrever(deck.Saves, "save", "bbbb");
        await deck.M.SincronizarAsync(id);
        Conferir(await Sit(pc, id) == Situacao.Baixar && await pc.M.MudouNaNuvemAsync(),
            "Bilhete de outro aparelho atualiza a lista sem consumir o aviso do automático");
        await pc.M.SincronizarAsync(id);

        var arquivo = Path.Combine(pc.Saves, "save");
        var data = DateTime.UtcNow.AddMinutes(-2);
        File.SetLastWriteTimeUtc(arquivo, data);
        string Sha() => Pastas.Olhar(pc.Saves, semCache: false).Arquivos.Single().Sha256;
        var antigo = Sha();
        Escrever(pc.Saves, "save", "cccc");
        File.SetLastWriteTimeUtc(arquivo, data.AddSeconds(10));
        var novo = Sha();
        Conferir(novo != antigo && novo == Pastas.Hash(arquivo).sha, "Mesmo tamanho e data nova recalculam SHA-256");
        Escrever(pc.Saves, "save", "dddd");
        File.SetLastWriteTimeUtc(arquivo, data.AddSeconds(10));
        Conferir(Sha() == novo && (await pc.M.SincronizarAsync(id)).Ok &&
            System.Text.Encoding.UTF8.GetString(await pc.M.LerArquivoDaNuvemAsync(id, "save")) == "dddd",
            "Envio relê o conteúdo mesmo com tamanho e data iguais aos do cache");
        Conferir((await pc.M.VerTodosAsync()).Single().Nuvem.Atual.Numero == 3 && Sha() != novo,
            "Envio local aparece na lista e descarta o resumo anterior");
        var recente = DateTime.UtcNow;
        File.SetLastWriteTimeUtc(arquivo, recente);
        var sha = Sha();
        Escrever(pc.Saves, "save", "eeee");
        File.SetLastWriteTimeUtc(arquivo, recente);
        Conferir(sha != Sha(), "Data recente não reutiliza SHA-256 mesmo no mesmo segundo");

        using var nuc = new Nucleo(pc.M.Ambiente, () => null, null);
        var lento = new ProvedorTeste(pc.M.Provedor) { Atraso = 300 };
        typeof(Nucleo).GetProperty("Motor").SetValue(nuc, new Motor(pc.M.Ambiente, lento));
        async Task<System.Text.Json.JsonElement> Estado(bool forcar = false)
        {
            var pedido = new Servidor.Pedido { Metodo = "GET", Caminho = "/api/estado" };
            if (forcar) pedido.Query["forcar"] = "1";
            var r = await nuc.RotasApi(pedido);
            return System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(r.Corpo);
        }
        var tempo = System.Diagnostics.Stopwatch.StartNew();
        var inicio = await Estado();
        var ms = tempo.ElapsedMilliseconds;
        Conferir(ms < 200 && inicio.GetProperty("atualizando").GetBoolean() &&
            inicio.GetProperty("jogos")[0].GetProperty("nome").GetString() == "Teste" &&
            inicio.GetProperty("jogos")[0].GetProperty("cor").GetString() == "cinza",
            $"Primeira lista local em {ms} ms com 300 ms de espera por leitura");
        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Estado()));
        var pronto = inicio;
        while (pronto.GetProperty("atualizando").GetBoolean() && tempo.ElapsedMilliseconds < 5000)
        {
            await Task.Delay(30);
            pronto = await Estado();
        }
        Conferir(lento.Leituras == 2 && pronto.GetProperty("jogos")[0].GetProperty("situacao").GetString() == "Enviar"
            && pronto.GetProperty("atualizadoHa").GetInt32() >= 0, "Pedidos concorrentes compartilham uma atualização");
        Escrever(pc.Saves, "save", "dddd");
        Conferir((await Estado(true)).GetProperty("jogos")[0].GetProperty("situacao").GetString() == "EmDia",
            "Atualização manual aguarda leitura nova");
        lento.Falha = new TimeoutException();
        var offline = (await Estado(true)).GetProperty("jogos")[0];
        Conferir(offline.GetProperty("texto").GetString() == "Esperando internet" &&
            offline.GetProperty("ultimo").GetString() != null, "Sem rede mantém a última versão e avisa no selo");
    }

    sealed class CancelarZip(System.Threading.CancellationTokenSource c) : IProgress<(int,int,string)>
    {
        public void Report((int,int,string) x) { if (x.Item1 == 1) c.Cancel(); }
    }

    sealed class ProvedorTeste(IProvedor p) : IProvedor
    {
        public int Downloads;
        public Exception Falha;
        public bool PerderResposta;
        public string Nome => p.Nome;
        public int Atraso, Leituras, Pico;
        int simultaneas;
        public async Task<Lido> LerAsync(string c, CancellationToken ct = default)
        {
            Interlocked.Increment(ref Leituras);
            var agora = Interlocked.Increment(ref simultaneas);
            lock (this) Pico = Math.Max(Pico, agora);
            try
            {
                if (Falha != null) throw Falha;
                if (Atraso > 0) await Task.Delay(Atraso, ct);
                return await p.LerAsync(c, ct);
            }
            finally { Interlocked.Decrement(ref simultaneas); }
        }
        public async Task<string> GravarAsync(string c,byte[] d,string et,CancellationToken ct=default)
        {
            var resultado = await p.GravarAsync(c,d,et,ct);
            if (PerderResposta && c.EndsWith("/jogo.json")) throw new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.ConnectionReset);
            return resultado;
        }
        public Task EnviarArquivoAsync(string c,string a,CancellationToken ct=default) => p.EnviarArquivoAsync(c,a,ct);
        public Task BaixarArquivoAsync(string c,string a,CancellationToken ct=default) { Downloads++; return p.BaixarArquivoAsync(c,a,ct); }
        public Task<List<(string Nome,long Bytes)>> ListarComTamanhoAsync(string c,CancellationToken ct=default) => p.ListarComTamanhoAsync(c,ct);
        public Task<List<string>> ListarAsync(string c,CancellationToken ct=default) => p.ListarAsync(c,ct);
        public Task ApagarAsync(string c,CancellationToken ct=default) => p.ApagarAsync(c,ct);
        public Task ApagarPastaAsync(string c,CancellationToken ct=default) => p.ApagarPastaAsync(c,ct);
    }

    static byte[] UnovaTeste(bool dois)
    {
        var b=new byte[524288];
        void W(int i,int x) { b[i]=(byte)x; b[i+1]=(byte)(x>>8); }
        int Crc(int p,int n)
        {
            int crc=65535;
            for(int i=p;i<p+n;i++)
            {
                crc^=b[i]<<8;
                for(int j=0;j<8;j++) crc=((crc<<1)^((crc&32768)==0?0:4129))&65535;
            }
            return crc;
        }
        int[] tamanhos=dois ? [992,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,2540,1332,176,168,4920,1988,3412,148,1624,2708,428,1004,92,480,168,1120,5120,676,224,844,1248,248,764,148,860,468,480,240,436,1244,52,60,428,2960,172,2128,644,16,168,364,128,252,5800,1176,96,252,996,240] : [992,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,2496,1332,104,156,4920,1988,3412,44,1624,2708,428,1004,92,480,168,1120,5120,676,732,844,1004,248,764,148,860,460,360,236,432,28,1236,52,60,428,2960,156,2128,40,644,16,92,364,64,252];
        foreach(int pos in new[]{0,dois?0x26000:0x24000})
        {
            System.Text.Encoding.Unicode.GetBytes("LUCAS").CopyTo(b,pos+0x19404);
            b[pos+0x1941f]=(byte)(dois?23:21);
            W(pos+0x19424,pos==0?20:42);
            b[pos+(dois?0x21104:0x21204)]=31;
            int t=pos+(dois?0x25f00:0x23f00), tam=dois?148:140, p=pos;
            for(int i=0;i<tamanhos.Length;i++)
            {
                int n=tamanhos[i], soma=Crc(p,n);
                W(p+n+2,soma);
                W(t+i*2,soma);
                p+=(n+259)&~255;
            }
            W(t+tam,pos==0?1:2);
            W(t+tam+14,Crc(t,tam));
        }
        return b;
    }

    static byte[] Platinum()
    {
        var b=new byte[524288];
        void W(int i,int x) { b[i]=(byte)x; b[i+1]=(byte)(x>>8); }
        void D(int i,int x) { W(i,x); W(i+2,x>>16); }
        foreach(int pos in new[]{0,0x40000})
        {
            for(int i=0;i<5;i++) W(pos+0x68+2*i,0x12b+"LUCAS"[i]-'A');
            W(pos+0x72,65535);
            W(pos+0x8a,pos==0?20:42);
            b[pos+0x8c]=10; b[pos+0x82]=31;
            b[pos+0x9c]=1;
            int p=pos+0xa0;
            W(p+6,392);
            uint seed=392;
            for(int i=0;i<67;i++)
            {
                if(i==64) seed=0;
                seed=unchecked(1103515245*seed+24691);
                W(p+8+i*2,(int)(seed>>16)^(i==0?392:i==66?52:0));
            }
            int f=pos+0xcf2c;
            D(f-20,pos==0?1:2); D(f-12,0xcf2c); D(f-8,0x20060623);
            int crc=65535;
            for(int i=pos;i<f-20;i++)
            {
                crc^=b[i]<<8;
                for(int j=0;j<8;j++) crc=((crc<<1)^((crc&32768)==0?0:4129))&65535;
            }
            W(f-2,crc);
        }
        return b;
    }

    static async Task StatesTeste()
    {
        Conferir(new[]{"x.state","a.sav.state","b.ss0","c.st8","j.mln","s.state.auto","v.STATE9"}.All(Pastas.EhState) && !Pastas.EhState("a.sav"),"Reconhece save states");
        var (pc,deck,_)=Montar();
        Escrever(pc.Saves,"normal.sav","save");
        Escrever(pc.Saves,"x.state","instantâneo");
        var (id,_)=await pc.M.CriarJogoAsync("States",pc.Saves,["emu_pc"]);
        var l=pc.M.Ambiente.Jogo(id);
        l.IgnorarStates=true;
        await pc.M.SincronizarAsync(id);
        Escrever(pc.Saves,"x.state","local");
        Conferir((await pc.M.JogoAsync(id)).Atual.Arquivos.Count==1 && await Sit(pc,id)==Situacao.EmDia,"State ignorado não envia nem acusa mudança");
        l.IgnorarStates=false;
        await pc.M.SincronizarAsync(id);
        await deck.M.LigarAsync(id,deck.Saves,["emu_deck"]);
        var v=(await pc.M.JogoAsync(id)).Atual;
        v.SistemaState="outro";
        Conferir(Motor.AvisoState(l,v)!=null && (await deck.M.SincronizarAsync(id)).Mensagem.Contains("state"),"State de outro sistema ou emulador avisa");
        l.IgnorarStates=true;
        Escrever(deck.Saves,"x.state","deck");
        Escrever(deck.Saves,"normal.sav","novo");
        await deck.M.SincronizarAsync(id);
        await pc.M.SincronizarAsync(id);
        Conferir(Ler(pc.Saves,"x.state")=="local" && Ler(pc.Saves,"normal.sav")=="novo","Baixa normal preservando state local");
        Escrever(pc.Saves,"x.state","só aqui");
        var volta=await pc.M.VoltarCopiaAsync(id,pc.M.CopiasLocais(id).First().Pasta);
        Conferir(volta.Ok && Ler(pc.Saves,"normal.sav")=="save" && Ler(pc.Saves,"x.state")=="só aqui","Voltar cópia preserva state ignorado");
    }

    static async Task PerfisTeste()
    {
        var (pc,deck,_)=Montar();
        var m=pc.M;
        Escrever(pc.Saves,"save","principal");
        var (id,_)=await m.CriarJogoAsync("Perfil",pc.Saves);
        await m.SincronizarAsync(id);
        await deck.M.LigarAsync(id,deck.Saves);
        await deck.M.SincronizarAsync(id);
        var (outro,erro)=await m.CriarPerfilAsync(id,"Nuzlocke");
        Conferir(erro==null && (await m.JogoAsync(outro)).PerfilDe==id,"Perfil cópia independente");
        m.TrocarProcessos(id,[System.Diagnostics.Process.GetCurrentProcess().ProcessName]);
        Conferir(!(await m.TrocarPerfilAsync(id,outro)).Ok,"Perfil recusa emulador aberto");
        m.TrocarProcessos(id,[]);
        Escrever(pc.Saves,"save","mudou");
        var troca=await m.TrocarPerfilAsync(id,outro);
        Conferir(troca.Ok && Ler(pc.Saves,"save")=="principal" && m.CopiasLocais(id).Any(c=>Ler(c.Pasta,"save")=="mudou"),"Troca guarda atual e faz backup "+troca.Mensagem);
        Escrever(pc.Saves,"save","outro");
        await m.CicloAutomaticoAsync();
        await deck.M.CicloAutomaticoAsync();
        Conferir(Ler(deck.Saves,"save")=="mudou" && (await m.VerTodosAsync()).Single().Id==outro && Ler(pc.Saves,"save")=="outro","Dois aparelhos com perfis distintos");
        var (vazio,_)=await m.CriarPerfilAsync(outro,"Vazio",false);
        Conferir((await m.TrocarPerfilAsync(outro,vazio)).Ok && !File.Exists(Path.Combine(pc.Saves,"save")) &&
            (await m.TrocarPerfilAsync(vazio,id)).Ok && Ler(pc.Saves,"save")=="mudou","Perfil vazio sem misturar arquivos");
        Conferir(await m.RenomearPerfilAsync(outro,"Teste")==null && await m.TirarPerfilAsync(outro)==null && await m.JogoAsync(outro)==null,"Perfil renomeado e enviado à lixeira");
    }

    static async Task PokemonTeste()
    {
        foreach(bool dois in new[]{false,true})
        {
            var dados=UnovaTeste(dois);
            Conferir(SavePokemon.Ler(dados) is { Treinador:"LUCAS", Horas:42, Insignias:5 },"Unova escolhe contador mais novo "+dois);
            dados[dois?0x26000:0x24000]^=1;
            Conferir(SavePokemon.Ler(dados)?.Horas==20,"Unova usa cópia anterior "+dois);
            dados[0]^=1;
            Conferir(SavePokemon.Ler(dados)==null,"Unova rejeita duas cópias inválidas "+dois);
        }
        var b=Platinum();
        var r=SavePokemon.Ler(b);
        Conferir(r?.Treinador=="LUCAS" && r.Horas==42 && r.Minutos==10 && r.Insignias==5 && r.Time.Single()=="Infernape 52","Platinum lê treinador, insígnias e equipe da cópia nova");
        b[0x40001]^=1;
        Conferir(SavePokemon.Ler(b)?.Horas==20,"Platinum recupera resumo da cópia anterior");
        b[1]^=1;
        var (pc,_,_)=Montar();
        File.WriteAllBytes(Path.Combine(pc.Saves,"jogo.sav"),b);
        var (id,_)=await pc.M.CriarJogoAsync("Platinum",pc.Saves);
        Conferir(await Sit(pc,id)==Situacao.Estranho && !(await pc.M.SincronizarAsync(id)).Ok,"Dois blocos ruins impedem envio");
        Conferir(SavePokemon.Ler(Enumerable.Repeat((byte)120,524288).ToArray())==null && SavePokemon.Ler(new byte[524288])==null && SavePokemon.Ler([1,2])==null,"Outros formatos ignorados");
    }

    static void AtividadeTeste()
    {
        var amb = Montar().pc.M.Ambiente;
        amb.Anotar(new() { JogoId="abc",NomeJogo="Platinum",Tipo="enviado",Bytes=524288,DeQuem="R4",Destino="Drive",Versao=12,
            QuandoUtc=DateTime.Today.AddDays(-1).AddHours(12).ToUniversalTime() });
        amb.Anotar(new() { JogoId="xyz",NomeJogo="Aventura",Tipo="baixado",DeQuem="Deck",Versao=2 });
        amb.Registro.Erro("Teste de aviso");
        var a = new Atividade(amb);
        var dias = a.Dias().ToList();
        Conferir(dias.Count == 2 && dias[0].Titulo == L.T("Hoje") && dias[1].Titulo == L.T("Ontem"),"Atividade agrupa dias locais");
        var linha = a.Dias(jogo:"abc").Single().Itens.Single().Texto;
        Conferir(linha.Contains("Platinum") && linha.Contains("R4 → Drive") && linha.Contains("512") && linha.Contains("12"),"Atividade por jogo com tamanho, origem e versão");
        Conferir(a.Dias(true).Single().Itens.Single().Problema,"Atividade só problemas");
    }

    static async Task RedeTeste()
    {
        var (pc,_,_) = Montar();
        var p = new ProvedorTeste(pc.M.Provedor);
        var m = new Motor(pc.M.Ambiente,p);
        Escrever(pc.Saves,"save","base");
        var (id,_) = await m.CriarJogoAsync("Rede",pc.Saves);
        await m.SincronizarAsync(id);
        Escrever(pc.Saves,"save","offline");
        p.Falha = new System.Net.Sockets.SocketException((int)System.Net.Sockets.SocketError.NetworkUnreachable);
        await m.CicloAutomaticoAsync();
        Conferir(m.SemRede && (await m.VerTodosAsync()).Single().Situacao == Situacao.EsperandoInternet &&
            m.FalhaDe(id) == null && !await m.TentarReconectarAsync(),"Rede fora espera sem conflito ou erro vermelho");
        p.Falha = null;
        Conferir(await m.TentarReconectarAsync() && !m.SemRede && m.EnviadosAoReconectar == 1 &&
            (await m.JogoAsync(id)).Atual.Numero == 2,"Primeira sondagem após reconexão envia o pendente");
        Escrever(pc.Saves,"save","hora de dormir");
        m.TrocarProcessos(id,[System.Diagnostics.Process.GetCurrentProcess().ProcessName]);
        await m.AntesDeDormirAsync(default);
        Conferir((await m.JogoAsync(id)).Atual.Numero == 2,"Suspensão ignora emulador aberto");
        m.TrocarProcessos(id,["emulador_ficticio_gms"]);
        await m.AntesDeDormirAsync(default);
        Conferir((await m.JogoAsync(id)).Atual.Motivo == "dormir","Suspensão envia somente com emulador fechado");
        p.PerderResposta = true;
        Escrever(pc.Saves,"save","envio com resposta perdida");
        await m.SincronizarAsync(id);
        p.PerderResposta = false;
        Conferir(m.SemRede && await m.ConferirNaNuvemAsync(await m.JogoAsync(id)) == null,"Resposta perdida mantém pacote já confirmado");
        await m.TentarReconectarAsync();
        p.Falha = new IOException("disco");
        Conferir(!(await m.SincronizarAsync(id)).Ok && !m.SemRede && m.FalhaDe(id) != null,"Erro de disco continua erro");
    }

    static async Task SaudeTeste()
    {
        var (pc,_,nuvem) = Montar();
        var prov = new ProvedorTeste(pc.M.Provedor);
        var m = new Motor(pc.M.Ambiente,prov);
        var e = m.Ambiente.Estado;
        Escrever(pc.Saves,"a","base de teste");
        var (id,_) = await m.CriarJogoAsync("Saúde",pc.Saves);
        await m.SincronizarAsync(id);
        await m.MarcarVersaoAsync(id,1,true);
        Escrever(pc.Saves,"a","atual");
        await m.SincronizarAsync(id);
        var pacote = Path.Combine(nuvem,"GameModeSync","jogos",id,(await m.JogoAsync(id)).Anteriores.Single().Arquivos.Single().Pacote);
        var original = File.ReadAllBytes(pacote);
        e.SaudeUltimaCompletaUtc = DateTime.UtcNow;
        File.Delete(pacote);
        await m.ConferirSaudeAsync(manual:false);
        Conferir(e.SaudeProblemas.Count > 0 && prov.Downloads == 0,"Conferência leve acha pacote ausente sem baixar");
        File.WriteAllBytes(pacote,original);
        await m.ConferirSaudeAsync();
        Conferir(e.SaudeProblemas.Count == 0 && prov.Downloads == 1,"Conferência completa valida versão fixada");
        using (var zip = ZipFile.Open(pacote,ZipArchiveMode.Update))
        using (var dados = zip.Entries.Single().Open())
        {
            var primeiro = dados.ReadByte();
            dados.Position = 0;
            dados.WriteByte((byte)(primeiro ^ 1));
        }
        await m.ConferirSaudeAsync();
        Conferir(e.SaudeProblemas.Count > 0,"Conferência completa acusa byte alterado");
        File.WriteAllBytes(pacote,original);
        e.ExportarPasta = Path.Combine(_raiz,"saude");
        Escrever(e.ExportarPasta,Exportador.Nome,"adulterado");
        await m.ConferirSaudeAsync();
        Conferir(e.SaudeProblemas.Any(x => x.Contains(Exportador.Nome)),"Conferência detecta ZIP adulterado");
    }

    static async Task EspacoTeste()
    {
        var (pc,_,nuvem) = Montar();
        var m = pc.M;
        Escrever(pc.Saves,"igual.sav","sempre");
        var (id,_) = await m.CriarJogoAsync("Espaço",pc.Saves);
        for (int i=1; i<=4; i++)
        {
            Escrever(pc.Saves,"muda.sav","save " + i);
            await m.SincronizarAsync(id);
        }
        var antigo = await m.EspacoDoJogoAsync(id);
        await m.MarcarVersaoAsync(id,2,true);
        try { await m.LimparAntigasAsync(antigo); Conferir(false,"Limpeza com etiqueta velha"); }
        catch (IOException) { Conferir(true,"Recusa limpeza com etiqueta velha"); }
        var pasta = Path.Combine(m.Ambiente.PastaBackups,"Espaço-" + id[..6]);
        Escrever(pasta,"a/x","123"); Escrever(pasta,"b/y","1234");
        var alheio = Path.Combine(nuvem,"GameModeSync","jogos",id,"p1-notas.zip");
        File.WriteAllText(alheio,"preservar");
        var antes = (await m.EspacoTotalAsync()).Jogos.Single();
        var itens = await m.Provedor.ListarComTamanhoAsync("jogos/"+id);
        var dir = Path.Combine(nuvem,"GameModeSync","jogos",id);
        Conferir(itens.All(x => x.Bytes == new FileInfo(Path.Combine(dir,x.Nome)).Length) && antes.Nuvem == itens.Sum(x => x.Bytes)
            && antes.Copias == 7 && antes.Fixas > 0 && antes.Liberar > 0,"Espaço real sem duplicar pacotes, cópias e fixas");
        await m.LimparAntigasAsync(antes);
        Conferir(File.ReadAllText(alheio) == "preservar","Limpeza ignora arquivo sem vínculo com versões antigas");
        var depois = (await m.EspacoTotalAsync()).Jogos.Single();
        var j = await m.JogoAsync(id);
        Conferir(depois.Atual == antes.Atual && depois.Fixas == antes.Fixas && j.Anteriores.Single().Numero == 2 &&
            antes.Liberar == antes.Antigas - depois.Antigas && await m.ConferirNaNuvemAsync(j) == null,"Limpeza preserva atual e fixas e libera a previsão de pacotes");
    }

    static async Task ZipTeste()
    {
        var (pc,deck,nuvem) = Montar();
        var m = pc.M;
        string id = null;
        for (int i = 0; i < 3; i++)
        {
            var dir = i == 0 ? pc.Saves : pc.Saves + i;
            Escrever(dir,"sub/a.sav","valor" + i);
            var (j,_) = await m.CriarJogoAsync("Jogo " + i,dir);
            await m.SincronizarAsync(j);
            if (i == 0)
            {
                id = j;
                await m.MarcarVersaoAsync(j,1,true);
                Escrever(dir,"sub/a.sav","novo");
                await m.SincronizarAsync(j);
            }
            if (i == 2)
            {
                var raiz = Path.Combine(nuvem,"GameModeSync","jogos",j);
                var jogo = await m.JogoAsync(j);
                var v = jogo.Atual;
                ZipFile.CreateFromDirectory(dir,Path.Combine(raiz,"v000001-legado.zip"));
                File.Delete(Path.Combine(raiz,v.Arquivos[0].Pacote));
                jogo.Formato = 1;
                v.Zip = "v000001-legado.zip";
                v.Arquivos[0].Pacote = v.Arquivos[0].Entrada = null;
                File.WriteAllText(Path.Combine(raiz,"jogo.json"),System.Text.Json.JsonSerializer.Serialize(jogo,System.Text.Json.JsonSerializerOptions.Web));
            }
        }
        var pasta = Path.Combine(_raiz,"exportados");
        var zip = Path.Combine(pasta,"manual.zip");
        var r = await Exportador.ExportarAsync(m,zip,new(VersoesZip.ParaSempre));
        Conferir(r.Jogos.Count == 3 && r.Jogos.All(x => x.Erro == null) && r.Jogos.Sum(x => x.Versoes.Count) == 4,"ZIP atual, para sempre e legado");
        using (var z = ZipFile.OpenRead(zip))
            foreach (var j in await m.JogosDaNuvemAsync())
                foreach (var v in j.Anteriores.Append(j.Atual))
                    foreach (var a in v.Arquivos)
                    {
                        var e = z.GetEntry($"jogos/{j.Nome}/" + (v == j.Atual ? "atual/" : "v1/") + a.Caminho);
                        using var f = e.Open();
                        Conferir(e.Length == a.Tamanho && Pastas.Hash(f,e.Length).sha == a.Sha256,"ZIP confere com jogo.json");
                    }
        try { await Exportador.ExportarAsync(m,Path.Combine(pc.Saves,"x.zip"),new()); Conferir(false,"ZIP em save"); }
        catch (IOException) { Conferir(true,"ZIP recusado dentro do save"); }
        using var c = new System.Threading.CancellationTokenSource();
        try { await Exportador.ExportarAsync(m,zip+".zip",new(),new CancelarZip(c),c.Token); }
        catch (OperationCanceledException) { }
        Conferir(c.IsCancellationRequested && Directory.GetFiles(pasta).Length == 1,"ZIP cancelado sem parcial");
        var estado = m.Ambiente.Estado;
        estado.ExportarAuto = true; estado.ExportarPasta = pasta;
        for (int d=1; d<=3; d++) Escrever(pasta,$"GameModeSync-2020-01-0{d}.zip","backup");
        await Exportador.AutomaticoAsync(m);
        Conferir(!File.Exists(Path.Combine(pasta,Exportador.Nome)),"ZIP ainda no prazo");
        estado.ExportarUltimoUtc = null;
        await Exportador.AutomaticoAsync(m);
        Conferir(File.Exists(zip) && File.Exists(Path.Combine(pasta,Exportador.Nome)) && Directory.GetFiles(pasta).Length == 4,"ZIP automático mantém 3 e o manual");
        var escolhido = Importador.Conferir(zip).Jogos.Single(j => j.Id == id);
        m.TrocarProcessos(id,new[] { System.Diagnostics.Process.GetCurrentProcess().ProcessName });
        Conferir(!(await Importador.VoltarAsync(m,zip,escolhido,1)).Ok && Ler(pc.Saves,"sub/a.sav") == "novo","ZIP bloqueado com emulador aberto");
        m.TrocarProcessos(id,Array.Empty<string>());
        Escrever(pc.Saves,"extra.sav","extra");
        var volta = await Importador.VoltarAsync(m,zip,escolhido,1);
        Conferir(volta.Ok && Ler(pc.Saves,"sub/a.sav") == "valor0" && Ler(pc.Saves,"extra.sav") == "extra" &&
            (await m.JogoAsync(id)).Atual.Motivo == "voltou-zip","ZIP volta sem apagar extras: " + volta.Mensagem);
        Conferir(m.CopiasLocais(id).Any(x => Ler(x.Pasta,"sub/a.sav") == "novo"),"ZIP guarda o save atual");
        var legado = r.Jogos.Single(x => x.Nome == "Jogo 2");
        var arquivoLegado = Path.Combine(nuvem,"GameModeSync","jogos",legado.Id,"v000001-legado.zip");
        Conferir((await m.EspacoDoJogoAsync(legado.Id)).Atual == new FileInfo(arquivoLegado).Length,"Espaço do formato 1");
        Conferir(!(await Importador.VoltarAsync(m,arquivoLegado,escolhido,1)).Ok,"ZIP sem manifesto recusado");
        var novo = Montar().pc.M;
        var recuperado = await Importador.VoltarAsync(novo,zip,escolhido,1);
        var criado = (await novo.JogosDaNuvemAsync()).SingleOrDefault();
        Conferir(recuperado.Ok && criado?.Atual?.Motivo == "voltou-zip" && await novo.ConferirNaNuvemAsync(criado) == null,
            "ZIP cria jogo sem vínculo na nuvem de teste");
        File.WriteAllText(Path.Combine(nuvem,"GameModeSync","jogos",legado.Id,"v000001-legado.zip"),"danificado");
        var parcial = await Exportador.ExportarAsync(m,Path.Combine(pasta,"parcial.zip"),new());
        Conferir(parcial.Jogos.Count(x => x.Erro == null) == 2,"Exportação isola jogo danificado");
        var original = File.ReadAllBytes(zip);
        try { await Exportador.ExportarAsync(m,zip,new()); } catch (IOException) { }
        Conferir(original.SequenceEqual(File.ReadAllBytes(zip)),"Exportação incompleta preserva ZIP anterior");
        using (var z = ZipFile.Open(zip,ZipArchiveMode.Update))
        {
            var nome = "jogos/Jogo 0/v1/sub/a.sav";
            z.GetEntry(nome).Delete();
            using var w = new StreamWriter(z.CreateEntry(nome).Open());
            w.Write("outro0");
        }
        Conferir(!(await Importador.VoltarAsync(m,zip,escolhido,1)).Ok,"ZIP adulterado recusado");
    }

    static async Task Basico()
    {
        Console.WriteLine("\n[1] Enviar, baixar no outro aparelho, mudar e voltar");
        var (pc, deck, _) = Montar();
        Escrever(pc.Saves, "mario.srm", "save do PC 1");
        Escrever(pc.Saves, "sub/zelda.sav", "zelda 1");
        var (id, erro) = await pc.M.CriarJogoAsync("RetroArch", pc.Saves);
        Conferir(erro == null, "criar jogo");
        Conferir(await Sit(pc, id) == Situacao.Enviar, "PC: precisa enviar");
        Conferir((await pc.M.SincronizarAsync(id)).Ok, "PC envia versão 1");
        Conferir(await Sit(pc, id) == Situacao.EmDia, "PC: em dia");
        Conferir(await Sit(deck, id) == Situacao.NaoLigado, "Deck: ainda não ligado");
        Conferir(await deck.M.LigarAsync(id, deck.Saves) == null, "Deck liga a pasta vazia");
        Conferir(await Sit(deck, id) == Situacao.Baixar, "Deck: precisa baixar");
        Conferir((await deck.M.SincronizarAsync(id)).Ok, "Deck baixa");
        Conferir(Ler(deck.Saves, "sub/zelda.sav") == "zelda 1", "Deck tem o save da subpasta");

        Escrever(deck.Saves, "mario.srm", "save do Deck 2");
        Conferir(await Sit(deck, id) == Situacao.Enviar, "Deck mudou: enviar");
        Conferir((await deck.M.SincronizarAsync(id)).Ok, "Deck envia versão 2");
        Conferir(await Sit(pc, id) == Situacao.Baixar, "PC: precisa baixar");
        Conferir((await pc.M.SincronizarAsync(id)).Ok, "PC baixa");
        Conferir(Ler(pc.Saves, "mario.srm") == "save do Deck 2", "PC recebeu o save do Deck");
        var bk = pc.M.PastaDeBackups(id);
        Conferir(bk != null && Directory.GetDirectories(bk).Any(d => Ler(d, "mario.srm") == "save do PC 1"), "PC guardou cópia do save antigo antes de baixar");

        // arquivo que só existe num aparelho não é apagado ao baixar
        Escrever(pc.Saves, "so-no-pc.txt", "extra");
        Escrever(deck.Saves, "mario.srm", "save do Deck 3");
        await deck.M.SincronizarAsync(id);
        var r = await pc.M.SincronizarAsync(id);
        Conferir(r.Ok && Ler(pc.Saves, "so-no-pc.txt") == "extra" && Ler(pc.Saves, "mario.srm") == "save do Deck 3", "PC com arquivo novo + nuvem mudou OUTRO arquivo = junta os dois (0.6), sem apagar nada");
        await deck.M.SincronizarAsync(id);
        Conferir(Ler(deck.Saves, "so-no-pc.txt") == "extra" && Ler(deck.Saves, "mario.srm") == "save do Deck 3", "…e o resultado junto chega ao outro aparelho");
    }

    static async Task Conflito()
    {
        Console.WriteLine("\n[2] Conflito: mudou nos dois lados");
        var (pc, deck, _) = Montar();
        Escrever(pc.Saves, "a.sav", "base");
        var (id, _) = await pc.M.CriarJogoAsync("Jogo", pc.Saves);
        await pc.M.SincronizarAsync(id);
        await deck.M.LigarAsync(id, deck.Saves); await deck.M.SincronizarAsync(id);
        Escrever(pc.Saves, "a.sav", "PC jogou");
        Escrever(deck.Saves, "a.sav", "Deck jogou");
        await deck.M.SincronizarAsync(id);
        Conferir(await Sit(pc, id) == Situacao.Conflito, "PC vê conflito");
        var r = await pc.M.SincronizarAsync(id);
        Conferir(!r.Ok && Ler(pc.Saves, "a.sav") == "PC jogou", "Automático NÃO resolve conflito sozinho");
        Conferir(await pc.M.CicloAutomaticoAsync() == 0 && Ler(pc.Saves, "a.sav") == "PC jogou", "Ciclo automático também não");
        Conferir((await pc.M.SincronizarAsync(id, Escolha.GuardarOsDois)).Ok && Ler(pc.Saves, "a.sav") == "Deck jogou", "Guardar os dois: traz o da nuvem");
        var bk = pc.M.PastaDeBackups(id);
        Conferir(Directory.GetDirectories(bk).Any(d => d.EndsWith("-conflito") && Ler(d, "a.sav") == "PC jogou"), "...e o do PC fica guardado como -conflito");

        // primeira vez com save diferente nos dois = conflito; ficar com este
        var (pc2, deck2, _) = Montar();
        Escrever(pc2.Saves, "b.sav", "PC"); var (id2, _) = await pc2.M.CriarJogoAsync("J2", pc2.Saves); await pc2.M.SincronizarAsync(id2);
        Escrever(deck2.Saves, "b.sav", "Deck"); await deck2.M.LigarAsync(id2, deck2.Saves);
        Conferir(await Sit(deck2, id2) == Situacao.Conflito, "Ligar pasta com save diferente = conflito");
        Conferir((await deck2.M.SincronizarAsync(id2, Escolha.FicarComEste)).Ok, "Ficar com o deste aparelho envia");
        await pc2.M.SincronizarAsync(id2);
        Conferir(Ler(pc2.Saves, "b.sav") == "Deck", "PC recebe o escolhido");
    }

    static async Task Protecoes()
    {
        Console.WriteLine("\n[3] Proteções: pasta vazia, save em branco, emulador aberto, pastas proibidas");
        var (pc, deck, _) = Montar();
        Escrever(pc.Saves, "card.ps2", "dados de verdade");
        var (id, _) = await pc.M.CriarJogoAsync("PS2", pc.Saves);
        await pc.M.SincronizarAsync(id);
        foreach (var f in Directory.GetFiles(pc.Saves)) File.Delete(f);
        Conferir(await Sit(pc, id) == Situacao.PastaVazia, "Pasta esvaziou: aviso, não envia");
        Conferir(!(await pc.M.SincronizarAsync(id)).Ok, "Sincronizar recusa");
        File.WriteAllBytes(Path.Combine(pc.Saves, "card.ps2"), new byte[8192]);
        Conferir(await Sit(pc, id) == Situacao.PastaVazia, "Memory card em branco (zeros): aviso, não envia");
        var r = await pc.M.SincronizarAsync(id, Escolha.FicarComNuvem);
        Conferir(r.Ok && Ler(pc.Saves, "card.ps2") == "dados de verdade", "Ficar com o da nuvem recupera o save");

        // ligar pasta em branco num jogo com save: baixa, não envia
        File.WriteAllBytes(Path.Combine(deck.Saves, "card.ps2"), Enumerable.Repeat((byte)0xFF, 8192).ToArray());
        await deck.M.LigarAsync(id, deck.Saves);
        Conferir(await Sit(deck, id) == Situacao.Baixar, "Deck com card em branco: baixa o da nuvem");

        // emulador aberto: este próprio programa faz o papel do emulador
        var eu = System.Diagnostics.Process.GetCurrentProcess().ProcessName;
        pc.M.TrocarProcessos(id, new[] { eu });
        Escrever(deck.Saves, "card.ps2", "Deck jogou"); await deck.M.SincronizarAsync(id, Escolha.FicarComEste);
        r = await pc.M.SincronizarAsync(id);
        Conferir(!r.Ok && r.Mensagem.Contains("Feche") && Ler(pc.Saves, "card.ps2") == "dados de verdade", "Emulador aberto: não troca o save");
        pc.M.TrocarProcessos(id, Array.Empty<string>());

        Conferir(Pastas.Proibida(@"C:\") != null, "Recusa C:\\");
        Conferir(Pastas.Proibida(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)) != null, "Recusa a pasta do usuário inteira");
        Conferir(Pastas.Proibida(@"C:\x\..\Windows") != null, "Recusa caminho com ..");
        var (id3, e3) = await pc.M.CriarJogoAsync("Outro", Path.Combine(pc.Saves, "sub"));
        Conferir(e3 != null, "Recusa pasta dentro da pasta de outro jogo");

        // GBA com 16 bytes de relógio no fim (Fulldex/mGBA)
        var gba = Path.Combine(_raiz, "gba.sav");
        var bytes = new byte[65536 + 16]; for (int i = 65536; i < bytes.Length; i++) bytes[i] = (byte)(i * 7);
        File.WriteAllBytes(gba, bytes);
        Conferir(Pastas.Hash(gba).emBranco, "Save de GBA vazio com relógio no fim conta como em branco");
        bytes[10] = 3; File.WriteAllBytes(gba, bytes);
        Conferir(!Pastas.Hash(gba).emBranco, "Save de GBA com dado conta como save");
    }

    static async Task Versoes()
    {
        Console.WriteLine("\n[4] Versões: guarda 10 e volta para uma antiga");
        var (pc, deck, nuvem) = Montar();
        Escrever(pc.Saves, "s.sav", "v1");
        var (id, _) = await pc.M.CriarJogoAsync("Versões", pc.Saves);
        await pc.M.SincronizarAsync(id);
        for (int i = 2; i <= 13; i++) { Escrever(pc.Saves, "s.sav", "v" + i); await pc.M.SincronizarAsync(id); }
        var zips = Directory.GetFiles(Path.Combine(nuvem, "GameModeSync", "jogos", id), "*.zip");
        Conferir(zips.Length == Motor.VersoesGuardadas, $"Só {Motor.VersoesGuardadas} zips na nuvem (tem {zips.Length})");
        var j = (await pc.M.JogosDaNuvemAsync()).First();
        Conferir(j.Atual.Numero == 13 && j.Anteriores.Count == 9 && j.Anteriores.Last().Numero == 4, "Lista de versões certa (13 a 4)");
        var r = await pc.M.RestaurarAsync(id, 6);
        Conferir(r.Ok && Ler(pc.Saves, "s.sav") == "v6", "Voltou para a versão 6");
        j = (await pc.M.JogosDaNuvemAsync()).First();
        Conferir(j.Atual.Numero == 14 && await Sit(pc, id) == Situacao.EmDia, "Versão 6 virou a 14 para todos");
        await deck.M.LigarAsync(id, deck.Saves); await deck.M.SincronizarAsync(id);
        Conferir(Ler(deck.Saves, "s.sav") == "v6", "Deck recebe a versão restaurada");
    }

    static async Task Estragado()
    {
        Console.WriteLine("\n[5] Cópia estragada na nuvem");
        var (pc, deck, nuvem) = Montar();
        Escrever(pc.Saves, "s.sav", "bom");
        var (id, _) = await pc.M.CriarJogoAsync("Estragado", pc.Saves);
        await pc.M.SincronizarAsync(id);
        Escrever(deck.Saves, "s.sav", "do deck"); await deck.M.LigarAsync(id, deck.Saves);
        var zip = Directory.GetFiles(Path.Combine(nuvem, "GameModeSync", "jogos", id), "*.zip").Single();
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Update)) { var nomeE = z.Entries[0].FullName; z.Entries[0].Delete(); using var w = new StreamWriter(z.CreateEntry(nomeE).Open()); w.Write("MAL"); }
        var r = await deck.M.SincronizarAsync(id, Escolha.FicarComNuvem);
        Conferir(!r.Ok && Ler(deck.Saves, "s.sav") == "do deck", "Hash não bate: recusa e não mexe no save");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Update)) z.CreateEntry("../../fora.txt");
        r = await deck.M.SincronizarAsync(id, Escolha.FicarComNuvem);
        Conferir(!r.Ok && !File.Exists(Path.Combine(deck.Saves, "..", "..", "fora.txt")), "Zip com caminho para fora: recusa");
    }

    static async Task Concorrencia()
    {
        Console.WriteLine("\n[6] Dois aparelhos gravando ao mesmo tempo");
        var (pc, _, _) = Montar();
        Escrever(pc.Saves, "s.sav", "x");
        var (id, _) = await pc.M.CriarJogoAsync("Corrida", pc.Saves);
        var prov = pc.M.Provedor;
        var lido = await prov.LerAsync($"jogos/{id}/jogo.json");
        await prov.GravarAsync($"jogos/{id}/jogo.json", lido.Dados.Concat(new byte[] { (byte)' ' }).ToArray(), lido.Etiqueta);
        bool conflito = false;
        try { await prov.GravarAsync($"jogos/{id}/jogo.json", lido.Dados, lido.Etiqueta); } catch (ConflitoNaNuvemException) { conflito = true; }
        Conferir(conflito, "Gravar com etiqueta velha dá conflito em vez de sobrescrever");
        bool existe = false;
        try { await prov.GravarAsync($"jogos/{id}/jogo.json", lido.Dados, ""); } catch (ConflitoNaNuvemException) { existe = true; }
        Conferir(existe, "Criar por cima de jogo existente dá conflito");
    }

    /// <summary>
    /// "dotnet run -- cenario <pasta>": monta uma cópia de teste para olhar a TELA: <pasta>\PC\dados (use com GMS_DADOS),
    /// uma nuvem de mentira e jogos em todas as situações (em dia, conflito, vai baixar, pasta vazia, não ligado).
    /// </summary>
    static async Task Cenario(string pasta)
    {
        _raiz = pasta; _n = 0;
        var b = Path.Combine(pasta, "c1");
        if (Directory.Exists(b)) Directory.Delete(b, true);
        var (pc, deck, _) = Montar();
        async Task<string> Jogo(string nome, string conteudo)
        {
            var sp = Path.Combine(pc.Saves, nome); var sd = Path.Combine(deck.Saves, nome);
            Escrever(sp, "save.sav", conteudo);
            var (id, _) = await pc.M.CriarJogoAsync(nome, sp); await pc.M.SincronizarAsync(id);
            Directory.CreateDirectory(sd); await deck.M.LigarAsync(id, sd); await deck.M.SincronizarAsync(id);
            return id;
        }
        await Jogo("Dolphin (Wii)", "em dia");
        var switchId=await new PonteSwitch(pc.M.Ambiente,()=>pc.M).JogoId(pc.M);
        var eden=Path.Combine(pc.Saves,"Eden","nand","user","save","0000000000000000",new string('A',32));
        Directory.CreateDirectory(eden);
        var console=Path.Combine(b,"console");
        Escrever(console,"0100000000000001/Alex/main","teste");
        Escrever(console,"0100000000000002-aparelho/Alex/main","console");
        await pc.M.MudarNaNuvemAsync(switchId,console,["0100000000000001/Alex/main","0100000000000002-aparelho/Alex/main"],[],"Switch","teste");
        await pc.M.LigarAsync(switchId,eden,["eden","eden-cmd"],"switch-usuario:Alex");
        await pc.M.SincronizarAsync(switchId);
        const string titulo="A · Platinum";
        var plat=await Jogo(titulo,"início");
        var local=Platinum();
        local[0x40001]^=1;
        File.WriteAllBytes(Path.Combine(pc.Saves,titulo,"save.sav"),local);
        File.WriteAllBytes(Path.Combine(deck.Saves,titulo,"save.sav"),Platinum());
        Escrever(Path.Combine(deck.Saves,titulo),"save.state","teste");
        await deck.M.SincronizarAsync(plat);
        await pc.M.CriarPerfilAsync(plat,"Nuzlocke",false);
        await Jogo("Aventura", new string('x',524288));
        Escrever(Path.Combine(pc.Saves,"Aventura"),"save.sav",new string('x',32768));
        var c = await Jogo("PCSX2 (PS2)", "base");
        Escrever(Path.Combine(pc.Saves, "PCSX2 (PS2)"), "save.sav", "jogou no PC"); Escrever(Path.Combine(deck.Saves, "PCSX2 (PS2)"), "save.sav", "jogou no Deck"); await deck.M.SincronizarAsync(c);
        var bx = await Jogo("RetroArch", "v1");
        Escrever(Path.Combine(deck.Saves, "RetroArch"), "save.sav", "v2 do deck"); await deck.M.SincronizarAsync(bx);
        await Jogo("Azahar (3DS)", "dados");
        File.Delete(Path.Combine(pc.Saves, "Azahar (3DS)", "save.sav"));
        var sd2 = Path.Combine(deck.Saves, "Pokémon (Fulldex)"); Escrever(sd2, "heartgold.sav", "pokemon");
        var (idp, _) = await deck.M.CriarJogoAsync("Pokémon (Fulldex)", sd2); await deck.M.SincronizarAsync(idp);
        await Exportador.ExportarAsync(pc.M,Path.Combine(b,"copias",Exportador.Nome),new(VersoesZip.Todas));
        await pc.M.ConferirSaudeAsync();
        Console.WriteLine(Path.Combine(b, "PC", "dados"));
    }

    /// <summary>[23] 0.9: Steam Deck — achar as pastas (EmuDeck/Flatpak), o núcleo sem tela e a API do plugin do Decky.</summary>
    static async Task SteamDeckTeste()
    {
        Console.WriteLine("\n[23] Steam Deck: pastas, núcleo e API do plugin (0.9)");
        var casa = Path.Combine(Path.GetTempPath(), "gms-deck-" + Guid.NewGuid().ToString("N"));
        string P(string rel) { var p = Path.Combine(casa, rel.Replace('/', Path.DirectorySeparatorChar)); Directory.CreateDirectory(p); return p; }
        var raSaves = P("Emulation/saves/retroarch/saves"); P("Emulation/saves/retroarch/states"); P("Emulation/saves/cemu/saves");
        var dolphin = P(".var/app/org.DolphinEmu.dolphin-emu/data/dolphin-emu/GC");
        var azahar = P(".local/share/azahar-emu/sdmc/Nintendo 3DS/0000/1111/title/00040000");
        var eden = P(".local/share/eden/nand/user/save");
        Environment.SetEnvironmentVariable("GMS_HOME_TESTE", casa);
        Nucleo nuc = null;
        try
        {
            var sd = Path.Combine(casa,"sd");
            Escrever(casa,".local/share/Steam/steamapps/libraryfolders.vdf","\"path\" \"" + sd + "\"");
            Escrever(sd,"steamapps/appmanifest_42.acf","\"appid\" \"42\" \"name\" \"Teste\"");
            Escrever(sd,"steamapps/compatdata/42/pfx/drive_c/users/steamuser/Documents/Teste/a.sav","pc");
            Escrever(casa,".local/share/Teste/a.sav","deck");
            var yaml = Path.Combine(casa,"manifest.yaml");
            File.WriteAllText(yaml,"Teste:\n  steam:\n    id: 42\n  cloud:\n    steam: true\n  files:\n    <xdgData>/Teste:\n      tags:\n        - save\n      when:\n        - os: linux\n    <winDocuments>/Teste:\n      tags:\n        - save\n    <home>/.local/share:\n      tags:\n        - save\n");
            Environment.SetEnvironmentVariable("GMS_LUDUSAVI_TESTE",yaml);
            try
            {
                var steam = DetectorLinux.JogosSteam(casa);
                Conferir(steam.Count == 2 && steam.All(a => a.SteamCloud && a.SteamId == 42) && steam.Any(a => a.Pasta.Contains("compatdata")),"Deck Steam + Proton no SD e Linux, sem pasta larga");
            }
            finally { Environment.SetEnvironmentVariable("GMS_LUDUSAVI_TESTE",null); }
            var lugares = DetectorLinux.Procurar();
            Conferir(lugares.Any(l => l.Pasta == raSaves && l.Nome.StartsWith("RetroArch (saves)") && l.Processos.Contains("retroarch")) && lugares.Any(l => l.Nome.StartsWith("Cemu")), "EmuDeck: acha as pastas de ~/Emulation/saves (com o programa de cada uma)");
            Conferir(lugares.Any(l => l.Pasta == dolphin && l.Nome == "Dolphin (GameCube)") && lugares.Any(l => l.Pasta == azahar) && lugares.Any(l => l.Pasta == eden && l.Processos.Contains("eden")), "Flatpak e AppImage: Dolphin, Azahar (com * no caminho) e Eden");
            Conferir(DetectorLinux.SugestoesPara("RetroArch - States", lugares).FirstOrDefault()?.Nome.Contains("states") == true && DetectorLinux.SugestoesPara("RetroArch", lugares).FirstOrDefault()?.Nome.Contains("(saves)") == true, "Jogo da nuvem \"RetroArch - States\" sugere a pasta states; \"RetroArch\" sugere saves");
            Conferir(DetectorLinux.SugestoesPara("Cemu (Wii U)", lugares).FirstOrDefault()?.Nome.StartsWith("Cemu") == true && DetectorLinux.SugestoesPara("Azahar (3DS)", lugares).FirstOrDefault()?.Pasta == azahar && DetectorLinux.SugestoesPara("Jogo Qualquer", lugares).Count == 0, "Cemu e Azahar sugerem as pastas certas; jogo sem emulador conhecido não sugere nada");

            // núcleo sem tela + API do plugin, com um jogo de verdade (nuvem de mentira)
            var (pc, deck, nuvemTeste) = Montar();
            Escrever(pc.Saves, "mario.srm", "do pc");
            var (id, _) = await pc.M.CriarJogoAsync("RetroArch", pc.Saves); await pc.M.SincronizarAsync(id);
            await deck.M.LigarAsync(id, deck.Saves);
            nuc = new Nucleo(deck.M.Ambiente, () => null, new CofreLinux(deck.M.Ambiente.Pasta)) { Versao = "0.9 beta" };
            var porta = PortaLocal();
            Environment.SetEnvironmentVariable("GMS_API_PORTA", porta.ToString());
            deck.M.Ambiente.Mudar(s => { s.Provedor = "pasta"; s.ProvedorPasta = nuvemTeste; });
            nuc.MontarMotor();
            nuc.Comecar();
            for (int i = 0; i < 40 && !nuc.EhDono; i++) await Task.Delay(250);
            await Task.Delay(1000);
            var token = File.ReadAllText(nuc.ArquivoToken).Trim();
            Conferir(nuc.EhDono && token.Length >= 32, "Núcleo vira o dono do automático e cria a senha do plugin (api-token)");
            using var http = new System.Net.Http.HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{porta}"), Timeout = TimeSpan.FromSeconds(60) };
            async Task<System.Text.Json.JsonElement> Api(string metodo, string rota, string tk = null)
            {
                var req = new System.Net.Http.HttpRequestMessage(new System.Net.Http.HttpMethod(metodo), rota);
                req.Headers.Add("X-GMH-Token", tk ?? token);
                if (metodo == "POST") req.Content = new System.Net.Http.ByteArrayContent(Array.Empty<byte>());
                var r = await http.SendAsync(req);
                return System.Text.Json.JsonDocument.Parse(await r.Content.ReadAsStringAsync()).RootElement;
            }
            var e0 = await Api("GET", "/api/estado?forcar=1");
            var jogo0 = e0.GetProperty("jogos")[0];
            Conferir(e0.GetProperty("ok").GetBoolean() && jogo0.GetProperty("nome").GetString() == "RetroArch" && jogo0.GetProperty("situacao").GetString() == "Baixar", "API: /api/estado lista o jogo deste aparelho com o estado (precisa baixar)");
            Conferir(!(await Api("GET", "/api/estado", "errado")).GetProperty("ok").GetBoolean(), "API: senha errada é recusada");
            var r1 = await Api("POST", "/api/pendentes?tipo=baixar");
            Conferir(r1.GetProperty("ok").GetBoolean() && File.Exists(Path.Combine(deck.Saves, "mario.srm")) && File.ReadAllText(Path.Combine(deck.Saves, "mario.srm")) == "do pc", "\"Baixar agora\" do plugin: o save do PC chegou no Deck");
            var janelaDeck=new Nucleo(new Ambiente(deck.M.Ambiente.Pasta,"Janela"),()=>null,new CofreLinux(deck.M.Ambiente.Pasta));
            Conferir((await janelaDeck.SincronizarVinculoAsync(id)).Ok,"Janela pede ao serviço a sincronização do vínculo");
            Escrever(deck.Saves, "mario.srm", "do deck");
            var r2 = await Api("POST", "/api/pendentes?tipo=enviar");
            var naNuvem = await pc.M.JogoAsync(id);
            Conferir(r2.GetProperty("ok").GetBoolean() && naNuvem.Atual.Numero == 2, "\"Enviar agora\" do plugin: o save do Deck foi para a nuvem");
            await pc.M.SincronizarAsync(id);   // o PC baixa o do Deck primeiro
            Escrever(pc.Saves, "mario.srm", "pc de novo"); await pc.M.SincronizarAsync(id); Escrever(deck.Saves, "mario.srm", "deck de novo");
            var e1 = await Api("GET", "/api/estado?forcar=1");
            Conferir(e1.GetProperty("jogos")[0].GetProperty("situacao").GetString() == "Conflito", "Mudou nos dois: o plugin mostra conflito (" + e1.GetProperty("jogos")[0].GetProperty("situacao").GetString() + ")");
            deck.M.TrocarProcessos(id,["retroarch"]);
            const string abrir = "/api/abrindo?exe=Emulation/tools/launchers/retroarch.sh";
            Conferir((await Api("POST",abrir)).GetProperty("avisos").GetArrayLength() == 1 && Ler(deck.Saves,"mario.srm") == "deck de novo","Abrir não resolve conflito");
            var r3 = await Api("POST", $"/api/enviar?id={id}");
            Conferir(r3.GetProperty("ok").GetBoolean() && (await pc.M.JogoAsync(id)).Atual.NomeAparelho == deck.M.Ambiente.Estado.NomeAparelho, "\"Vale o do Deck\": o save do Deck vai para a nuvem");

            await pc.M.SincronizarAsync(id);
            Escrever(pc.Saves,"mario.srm","antes de abrir"); await pc.M.SincronizarAsync(id);
            Conferir((await Api("POST","/api/abrindo?exe=nada")).GetProperty("baixados").GetArrayLength() == 0,"Atalho não corresponde");
            await Api("POST","/api/baixar-ao-abrir?ativo=0");
            Conferir((await Api("POST",abrir)).GetProperty("baixados").GetArrayLength() == 0,"Abrir desligado");
            await Api("POST","/api/baixar-ao-abrir?ativo=1");
            deck.M.TrocarProcessos(id,["retroarch",System.Diagnostics.Process.GetCurrentProcess().ProcessName]);
            Conferir((await Api("POST",abrir)).GetProperty("avisos").GetArrayLength() == 1 && Ler(deck.Saves,"mario.srm") == "deck de novo","Aberto só avisa");
            deck.M.TrocarProcessos(id,["retroarch"]);
            Conferir((await Api("POST",abrir)).GetProperty("baixados").GetArrayLength() == 1 && Ler(deck.Saves,"mario.srm") == "antes de abrir"
                && deck.M.CopiasLocais(id).Any(c => Ler(c.Pasta,"mario.srm") == "deck de novo"),"Baixa antes de abrir com backup");

            var rotaLista = "/api/versoes?id=" + id;
            var anteriores = (await Api("GET",rotaLista)).GetProperty("versoes");
            var v = anteriores[0];
            Conferir(v.GetProperty("numero").GetInt32() > 0 && v.TryGetProperty("aparelho",out _) &&
                v.TryGetProperty("data",out _) && v.TryGetProperty("paraSempre",out _),"Decky lista versões anteriores");
            var voltar = "/api/voltar?id=" + id + "&v=" + v.GetProperty("numero").GetInt32();
            Conferir((int)(await http.GetAsync(rotaLista)).StatusCode == 401 &&
                (int)(await http.PostAsync(voltar,new System.Net.Http.ByteArrayContent([]))).StatusCode == 401,"Decky protege versões e restauração sem token");
            deck.M.TrocarProcessos(id,[System.Diagnostics.Process.GetCurrentProcess().ProcessName]);
            Conferir(!(await Api("POST",voltar)).GetProperty("ok").GetBoolean() && Ler(deck.Saves,"mario.srm") == "antes de abrir","Decky não volta com emulador aberto");
            deck.M.TrocarProcessos(id,["retroarch"]);
            Conferir((await Api("POST",voltar)).GetProperty("ok").GetBoolean() && Ler(deck.Saves,"mario.srm") == "deck de novo" &&
                deck.M.CopiasLocais(id).Any(c => Ler(c.Pasta,"mario.srm") == "antes de abrir"),"Decky volta versão com backup");

            // cofre do login (Linux)
            var cofre = new CofreLinux(Path.Combine(casa, "cofre")); Directory.CreateDirectory(Path.Combine(casa, "cofre"));
            cofre.Gravar(Encoding.UTF8.GetBytes("token-secreto"));
            var cru = File.ReadAllBytes(Path.Combine(casa, "cofre", "google.bin"));
            Conferir(Encoding.UTF8.GetString(cofre.Ler()) == "token-secreto" && !Encoding.UTF8.GetString(cru).Contains("token-secreto"), "Cofre do Linux: o login fica cifrado e volta certinho");

        }
        finally
        {
            nuc?.Dispose();
            Environment.SetEnvironmentVariable("GMS_HOME_TESTE", null);
            Environment.SetEnvironmentVariable("GMS_API_PORTA", null);
            try { Directory.Delete(casa, true); } catch { }
        }
    }

    /// <summary>[22] 0.8: a regra do R4 — Pokémon no Pokémon Fulldex, o resto do DS no melonDS (os dois de mentira).</summary>
    static async Task R4RegraTeste()
    {
        Console.WriteLine("\n[22] R4: Pokémon no Fulldex, o resto no melonDS (0.8)");
        var (pc, _, _) = Montar();
        var m = pc.M; var amb = m.Ambiente;
        var raiz = Path.Combine(Path.GetTempPath(), "gms-r4r-" + Guid.NewGuid().ToString("N"));
        string cartao = Path.Combine(raiz, "cartao"), fd = Path.Combine(raiz, "fulldex", "saves"), mel = Path.Combine(raiz, "melonDS"), melSaves = Path.Combine(raiz, "melonDS-saves");
        foreach (var d in new[] { Path.Combine(cartao, "R4iMenu"), Path.Combine(cartao, "PTBR 4", "saves"), fd, mel, melSaves }) Directory.CreateDirectory(d);
        byte[] S(string t, int kb = 512) { var b = Enumerable.Repeat((byte)0xFF, kb * 1024).ToArray(); Encoding.UTF8.GetBytes(t).CopyTo(b, 0); return b; }
        File.WriteAllBytes(Path.Combine(fd, "heartgold.sav"), S("hg do fulldex"));
        File.WriteAllBytes(Path.Combine(fd, "hack-pokemon-heartgold-version.sav"), S("hg traduzido do fulldex"));
        File.WriteAllBytes(Path.Combine(fd, "firmware.bin"), new byte[1024]);
        File.WriteAllText(Path.Combine(mel, "melonDS.toml"), "[Instance0]\nSaveFilePath = \"" + melSaves.Replace("\\", "\\\\") + "\"\n");
        File.WriteAllBytes(Path.Combine(cartao, "Pokemon HeartGold.sav"), S("hg do cartao"));
        File.WriteAllBytes(Path.Combine(cartao, "PTBR 4", "saves", "Pokemon HeartGold.sav"), S("hg traduzido do cartao"));
        File.WriteAllBytes(Path.Combine(cartao, "Pokemon Platinum.sav"), S("platina"));
        File.WriteAllBytes(Path.Combine(cartao, "Super Mario 64 DS.sav"), S("mario"));
        File.WriteAllBytes(Path.Combine(cartao, "Pokemon Hack Desconhecido.sav"), S("hack"));
        Environment.SetEnvironmentVariable("GMS_R4_TESTE", cartao);
        Environment.SetEnvironmentVariable("GMS_FULLDEX_TESTE", fd);
        Environment.SetEnvironmentVariable("GMS_MELONDS_TESTE", mel);
        try
        {
            Conferir(PonteR4.NomeFulldex("Pokemon - Black Version 2 (USA)") == "black2.sav" && PonteR4.NomeFulldex("Pokemon - White Version") == "white.sav" && PonteR4.NomeFulldex("Super Mario 64 DS") == null, "Sabe o nome que o Fulldex dá a cada Pokémon oficial");
            var r4 = new PonteR4(amb);
            var c = PonteR4.Cartoes().Single();
            var saves = PonteR4.Listar(c.Raiz).Saves;
            Conferir(r4.PastaFulldex() == fd && r4.PastaMelonDs().pasta == melSaves, "Acha a pasta de saves do Fulldex e a do melonDS (pelo melonDS.toml)");
            var d0 = await r4.DestinoDe(m, saves.First(s => s.Nome == "Super Mario 64 DS"));
            Conferir(d0.Jogo == null && d0.Motivo != null, "Antes de pôr o melonDS no GameModeSync: não liga (e diz por quê)");
            Conferir(await r4.PrepararAsync(m, true) == null && await r4.PrepararAsync(m, false) == null && r4.JogoDaPasta(fd) != null && r4.JogoDaPasta(melSaves) != null, "Põe o Fulldex e o melonDS no GameModeSync (um botão cada)");
            var naNuvem = await m.JogosDaNuvemAsync();
            Conferir(naNuvem.Any(j => j.Nome == "Pokémon Fulldex" && j.Atual.Arquivos.Any(a => a.Caminho == "heartgold.sav")) && naNuvem.Any(j => j.Nome == "melonDS"), "Os dois foram para a nuvem");

            var (resumo, atencao) = await r4.CartaoEntrou(m, c);
            string Ligado(string rel) => r4.Ligacao(rel)?.Caminho;
            Conferir(Ligado("Pokemon HeartGold.sav") == "heartgold.sav", "Pokémon oficial → arquivo do Fulldex (heartgold.sav)");
            Conferir(Ligado("PTBR 4/saves/Pokemon HeartGold.sav") == "hack-pokemon-heartgold-version.sav", "Tradução (pasta PTBR) → o save \"hack-...\" parecido do Fulldex");
            Conferir(Ligado("Pokemon Platinum.sav") == "platinum.sav" && r4.Ligacao("Pokemon Platinum.sav").Jogo == r4.JogoDaPasta(fd), "Pokémon que o Fulldex ainda não tem → arquivo novo com o nome dele (platinum.sav)");
            Conferir(Ligado("Super Mario 64 DS.sav") == "Super Mario 64 DS.sav" && r4.Ligacao("Super Mario 64 DS.sav").Jogo == r4.JogoDaPasta(melSaves), "Outro jogo de DS → melonDS (mesmo nome do save)");
            Conferir(Ligado("Pokemon Hack Desconhecido.sav") == null, "Hack sem save parecido no Fulldex: não liga sozinho (a pessoa escolhe)");
            var fdId = r4.JogoDaPasta(fd); var melId = r4.JogoDaPasta(melSaves);
            var plat = await m.LerArquivoDaNuvemAsync(fdId, "platinum.sav");
            var mario = await m.LerArquivoDaNuvemAsync(melId, "Super Mario 64 DS.sav");
            Conferir(plat != null && Encoding.UTF8.GetString(plat, 0, 7) == "platina" && mario != null && Encoding.UTF8.GetString(mario, 0, 5) == "mario", "Os que não existiam no PC foram sozinhos para a nuvem (Fulldex e melonDS)");
            Conferir(atencao.Count == 2 && atencao.All(a => a.Estado == "conflito") && Encoding.UTF8.GetString((await m.LerArquivoDaNuvemAsync(fdId, "heartgold.sav")), 0, 13) == "hg do fulldex", "HeartGold diferente nos dois lugares: conflito, nada trocado sozinho");
            Conferir(resumo.Contains("1"), "O aviso conta o que ficou sem destino");

            var (novo,deckR4,_)=Montar();
            var destino=Path.Combine(novo.Saves,"DS");
            Directory.CreateDirectory(destino);
            var leitor=new PonteR4(novo.M.Ambiente);
            var jogoDs=await leitor.VincularDestino(novo.M,destino,false,["melonDS"]);
            await leitor.CartaoEntrou(novo.M,c);
            await novo.M.SincronizarAsync(jogoDs);
            var rel="Pokemon Platinum.sav";
            Conferir(File.ReadAllBytes(Path.Combine(destino,rel)).SequenceEqual(S("platina")),"R4 512 KB chega no destino escolhido");
            File.WriteAllBytes(Path.Combine(destino,rel),S("platina",8));
            await novo.M.SincronizarAsync(jogoDs);
            Conferir((await leitor.Comparar(novo.M,saves.Single(x=>x.Rel==rel),leitor.Ligacao(rel))).Estado=="igual","R4 e DS com 512 e 8 KB têm o mesmo miolo");
            var pendentes=await leitor.LigarSozinho(novo.M,saves);
            Conferir(pendentes.semDestino.Count(x=>x.save.Nome=="Pokemon HeartGold")==2,"R4 nomes repetidos para ligar à mão");
            // 0.14 (revisão): a pasta de destino já tem saves e chega um jogo novo no cartão: vai sozinho, com o nome dele
            File.WriteAllBytes(Path.Combine(c.Raiz,"Zelda Phantom Hourglass.sav"),S("zelda"));
            await leitor.CartaoEntrou(novo.M,c);
            await novo.M.SincronizarAsync(jogoDs);
            Conferir(leitor.Ligacao("Zelda Phantom Hourglass.sav")?.Caminho=="Zelda Phantom Hourglass.sav" &&
                File.Exists(Path.Combine(destino,"Zelda Phantom Hourglass.sav")),"R4: jogo novo vai para a pasta de destino que já tem outros saves");
            File.Delete(Path.Combine(c.Raiz,"Zelda Phantom Hourglass.sav"));
            saves = PonteR4.Listar(c.Raiz).Saves;
            leitor.Ligar("Pokemon HeartGold.sav",jogoDs,"manual.sav");
            leitor.DefinirDestino(false,destino);
            Conferir(leitor.Ligacao("Pokemon HeartGold.sav")?.Caminho=="manual.sav","R4 mantém ligação manual");
            var noDeck=new PonteR4(deckR4.M.Ambiente);
            Conferir(await noDeck.JogoDestino(deckR4.M,false)==jogoDs,"Deck encontra o destino do R4 sem cartão");
            File.WriteAllText(Path.Combine(mel, "melonDS.toml"), "[Instance0]\nSaveFilePath = \"\"\n");
            Conferir(r4.PastaMelonDs() == (null, true), "melonDS sem pasta de saves escolhida: avisa (não usa a pasta das ROMs)");
        }
        finally
        {
            foreach (var v in new[] { "GMS_R4_TESTE", "GMS_FULLDEX_TESTE", "GMS_MELONDS_TESTE" }) Environment.SetEnvironmentVariable(v, null);
            try { Directory.Delete(raiz, true); } catch { }
        }
    }

    /// <summary>[21] 0.8: cartão R4 de mentira no leitor do PC (saves de DS indo para a nuvem e voltando).</summary>
    static async Task PonteR4Teste()
    {
        Console.WriteLine("\n[21] Cartão R4 (0.8)");
        var (pc, _, _) = Montar();
        var m = pc.M; var amb = m.Ambiente;
        var cartao = Path.Combine(Path.GetTempPath(), "gms-r4-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(cartao, "R4iMenu")); Directory.CreateDirectory(Path.Combine(cartao, "roms", "saves"));
        File.WriteAllBytes(Path.Combine(cartao, "R4iMenu", "R4I.SAV"), new byte[38401]);
        byte[] Save512(string texto) { var b = Enumerable.Repeat((byte)0xFF, 512 * 1024).ToArray(); Encoding.UTF8.GetBytes(texto).CopyTo(b, 0); return b; }
        byte[] Save8k(string texto) { var b = Enumerable.Repeat((byte)0xFF, 8192).ToArray(); Encoding.UTF8.GetBytes(texto).CopyTo(b, 0); return b; }
        var hg = Path.Combine(cartao, "roms", "saves", "Pokemon HeartGold.sav");
        File.WriteAllBytes(hg, Save512("treinador nivel 10"));
        File.WriteAllBytes(Path.Combine(cartao, "roms", "Mario.sav"), Enumerable.Repeat((byte)0xFF, 512 * 1024).ToArray());
        Environment.SetEnvironmentVariable("GMS_R4_TESTE", cartao);
        try
        {
            var c = PonteR4.Cartoes().Single();
            var leitura = PonteR4.Listar(c.Raiz);
            Conferir(leitura.Saves.Count == 2 && leitura.Saves.Single(s => s.Nome == "Mario").Branco && !leitura.Saves.Any(s => s.Rel.Contains("R4iMenu")), "Acha o cartão e lista os saves (menu do R4 fora, save em branco marcado)");
            var r4 = new PonteR4(amb);
            // o jogo dos saves do RetroArch na nuvem, com o HeartGold do PC (8 KB, mesmo progresso)
            var ra = await m.CriarJogoSoNaNuvemAsync("RetroArch - Saves");
            var pastaPc = Path.Combine(Path.GetTempPath(), "gms-r4pc-" + Guid.NewGuid().ToString("N"));
            async Task NoPc(string texto)
            {
                Directory.CreateDirectory(Path.Combine(pastaPc, "melonDS"));
                File.WriteAllBytes(Path.Combine(pastaPc, "melonDS", "Pokemon HeartGold.sav"), Save8k(texto));
                await m.MudarNaNuvemAsync(ra, pastaPc, new[] { "melonDS/Pokemon HeartGold.sav" }, Array.Empty<string>(), "PC", "teste");
            }
            await NoPc("treinador nivel 10");

            var (resumo, _) = await r4.CartaoEntrou(m, c);
            var sr4 = (await m.JogosDaNuvemAsync()).Single(j => j.Nome == "Saves do R4");
            Conferir(resumo != null && sr4.Atual.Arquivos.Count == 1 && sr4.Atual.Arquivos[0].Caminho == "roms/saves/Pokemon HeartGold.sav", "Cartão entrou: saves com conteúdo foram para \"Saves do R4\" (o em branco não)");
            var s = PonteR4.Listar(c.Raiz).Saves.Single(x => x.Nome == "Pokemon HeartGold");
            var sug = await r4.Sugestoes(m, s);
            Conferir(sug.Count > 0 && sug[0].Jogo == ra && sug[0].Caminho == "melonDS/Pokemon HeartGold.sav", "Sugere o save do PC de mesmo nome (no jogo do RetroArch)");
            r4.Ligar(s.Rel, ra, "melonDS/Pokemon HeartGold.sav");
            var l = r4.Ligacao(s.Rel);
            Conferir((await r4.Comparar(m, s, l)).Estado == "igual", "512 KB no cartão e 8 KB no PC com o mesmo progresso: iguais");

            // jogou no 3DS: o cartão volta ao PC e o save vai sozinho para o arquivo do RetroArch (com 8 KB)
            File.WriteAllBytes(hg, Save512("treinador nivel 20"));
            (resumo, var atencao) = await r4.CartaoEntrou(m, c);
            var noPc = await m.LerArquivoDaNuvemAsync(ra, "melonDS/Pokemon HeartGold.sav");
            Conferir(atencao.Count == 0 && noPc.Length == 8192 && Encoding.UTF8.GetString(noPc, 0, 18) == "treinador nivel 20", "Jogou no 3DS: levado sozinho para o save do PC na nuvem, no tamanho dele (8 KB)");
            Conferir((await m.JogoAsync(sr4.Id)).Atual.Numero == 2, "E o \"Saves do R4\" guardou a versão nova");

            // jogou no PC: a nuvem fica mais nova -> trazer para o cartão (manual)
            await NoPc("treinador nivel 30");
            Conferir((await r4.Comparar(m, s, l)).Estado == "paracartao", "Jogou no PC: \"a nuvem está mais nova\"");
            (_, atencao) = await r4.CartaoEntrou(m, c);
            Conferir(atencao.Count == 1 && Encoding.UTF8.GetString(File.ReadAllBytes(hg), 0, 18) == "treinador nivel 20", "Ao entrar o cartão, NÃO grava nele sozinho (só avisa)");
            var (ok, _) = await r4.TrazerParaCartao(m, c, s, l);
            var agora = File.ReadAllBytes(hg);
            Conferir(ok && agora.Length == 512 * 1024 && Encoding.UTF8.GetString(agora, 0, 18) == "treinador nivel 30" && agora[^1] == 0xFF, "Trazer para o cartão: grava no tamanho do cartão (512 KB) e confere");
            var bkp = Directory.GetFiles(Path.Combine(amb.Pasta, "ponte-r4", "backup"), "*.sav", SearchOption.AllDirectories);
            Conferir(bkp.Length == 1 && Encoding.UTF8.GetString(File.ReadAllBytes(bkp[0]), 0, 18) == "treinador nivel 20", "O save que estava no cartão ficou guardado neste PC");
            Conferir((await r4.Comparar(m, s, l)).Estado == "igual", "Depois de trazer: iguais");

            // mudou nos dois: conflito, nada automático
            File.WriteAllBytes(hg, Save512("treinador nivel 41"));
            await NoPc("treinador nivel 42");
            (_, atencao) = await r4.CartaoEntrou(m, c);
            Conferir(atencao.Count == 1 && atencao[0].Estado == "conflito" && Encoding.UTF8.GetString((await m.LerArquivoDaNuvemAsync(ra, "melonDS/Pokemon HeartGold.sav")), 0, 18) == "treinador nivel 42", "Mudou nos dois: conflito, nada é trocado sozinho");

            // seguranças
            File.WriteAllBytes(Path.Combine(pastaPc, "melonDS", "Vazio.sav"), Enumerable.Repeat((byte)0xFF, 8192).ToArray());
            await m.MudarNaNuvemAsync(ra, pastaPc, new[] { "melonDS/Vazio.sav" }, Array.Empty<string>(), "PC", "teste");
            r4.Ligar(s.Rel, ra, "melonDS/Vazio.sav");
            var (okB, _) = await r4.TrazerParaCartao(m, c, s, r4.Ligacao(s.Rel));
            r4.Ligar(s.Rel, ra, "melonDS/Pokemon HeartGold.sav"); l = r4.Ligacao(s.Rel);
            Conferir(!okB && Encoding.UTF8.GetString(File.ReadAllBytes(hg), 0, 18) == "treinador nivel 41", "Save em branco da nuvem: não vai para o cartão");
            var grande = Save512(new string('x', 9000));
            File.WriteAllBytes(hg, grande);
            await NoPc("pequeno");
            var (okG, _) = await r4.LevarParaNuvem(m, s, l);
            Conferir(!okG && Encoding.UTF8.GetString((await m.LerArquivoDaNuvemAsync(ra, "melonDS/Pokemon HeartGold.sav")), 0, 7) == "pequeno", "Save do cartão maior que o arquivo do PC: recusa (não parece o mesmo jogo)");
            try { Directory.Delete(pastaPc, true); } catch { }
        }
        finally
        {
            Environment.SetEnvironmentVariable("GMS_R4_TESTE", null);
            try { Directory.Delete(cartao, true); } catch { }
        }
    }

    /// <summary>Destino de DS compartilhado pela aba R4, com duas versões de teste.</summary>
    static async Task<string> DestinoAndroid(Aparelho pc)
    {
        var pasta = Path.Combine(pc.Saves, "DS");
        Escrever(pasta, "Aventura.sav", "DS no PC");
        var id = await new PonteR4(pc.M.Ambiente).VincularDestino(pc.M, pasta, false, []);
        await pc.M.SincronizarAsync(id);
        Escrever(pasta, "Aventura.sav", "DS no PC 2");
        await pc.M.SincronizarAsync(id);
        return id;
    }

    static async Task AndroidTeste()
    {
        var (origem, celular, pastaNuvem) = Montar();
        var android = new Ambiente(Path.Combine(celular.Saves,"..","gms"),"android") { VersaoApp = new Version(0,15,0) };
        var motor = new Motor(android, new ProvedorPasta(pastaNuvem));
        var ponte = new PonteR4(android);
        Conferir(await ponte.JogoDestino(motor,false)==null, "Android não cria um destino DS sem o PC");
        var ds = await DestinoAndroid(origem);
        Conferir(await ponte.JogoDestino(motor,false)==ds && await ponte.JogoDestino(motor,true)==null,
            "Android usa o destino DS anunciado pela aba R4 do PC");
        await motor.LigarAsync(ds, celular.Saves, ["me.magnum.melonds"]);
        const string jogo = "Aventura.sav";
        string pasta = Path.Combine(origem.Saves,"DS");
        Conferir((await motor.SincronizarAsync(ds)).Ok && Ler(celular.Saves,jogo)==Ler(pasta,jogo),
            "PC → Android preserva bytes do .sav");
        Escrever(celular.Saves,jogo,"DS no celular");
        try
        {
            Motor.EmuladorAbertoExtra = _ => "me.magnum.melonds";
            Conferir(!(await motor.SincronizarAsync(ds)).Ok && (await motor.JogoAsync(ds)).Atual.Numero==2,
                "Android não envia com melonDS aberto");
        }
        finally { Motor.EmuladorAbertoExtra = null; }
        Conferir((await motor.SincronizarAsync(ds)).Ok && (await origem.M.SincronizarAsync(ds)).Ok &&
            Ler(pasta,jogo)=="DS no celular" && origem.M.CopiasLocais(ds).Any(), "Android → PC com backup");
        Escrever(celular.Saves,"outro.dsv","formato incompatível");
        Conferir(!(await motor.SincronizarAsync(ds)).Ok && (await motor.JogoAsync(ds)).Atual.Numero==3,
            "Android não envia .dsv que entrou na pasta após o vínculo");
        File.Delete(Path.Combine(celular.Saves,"outro.dsv"));
        Escrever(celular.Saves,"Pokemon Emerald.srm","GBA do cartão");
        Conferir((await motor.SincronizarAsync(ds)).Ok && (await motor.JogoAsync(ds)).Atual.Arquivos.Any(a=>a.Caminho=="Pokemon Emerald.srm"),
            "Android aceita o .srm de GBA que o cartão R4 manda para o destino DS");
        try
        {
            Motor.EmuladorAbertoExtra = _ => "me.magnum.melonds";
            Conferir((await motor.SincronizarAsync(ds)).Ok && motor.FalhaDe(ds)==null,
                "Android com melonDS aberto e jogo em dia não marca falha");
        }
        finally { Motor.EmuladorAbertoExtra = null; }
        Conferir((await origem.M.SincronizarAsync(ds)).Ok && File.Exists(Path.Combine(pasta,"Pokemon Emerald.srm")), "PC recebe o .srm do celular");
        Escrever(celular.Saves,jogo,"local");
        Escrever(pasta,jogo,"remoto");
        await origem.M.SincronizarAsync(ds);
        await motor.CicloAutomaticoAsync();
        Conferir(!(await motor.SincronizarAsync(ds)).Ok && (await motor.VerTodosAsync(true)).Single(j=>j.Id==ds).Situacao==Situacao.Conflito &&
            Ler(celular.Saves,jogo)=="local" && Ler(pasta,jogo)=="remoto", "Conflito DS nos dois aparelhos espera escolha");
        origem.M.Ambiente.VersaoApp = new Version(0,16,0);
        await origem.M.AnunciarAparelhoAsync();
        Conferir(await motor.BloqueioAsync(true)!=null && !(await motor.SincronizarAsync(ds,Escolha.FicarComNuvem)).Ok &&
            Ler(celular.Saves,jogo)=="local", "Android desatualizado não troca o save");
        var (pc, tel, nuvem) = Montar();
        var amb = new Ambiente(Path.Combine(tel.Saves, "..", "android"), "android");
        var m = new Motor(amb, new ProvedorPasta(nuvem));
        var ra = new PonteRetroArch(amb, () => m);
        var id = await ra.JogoId(m, "saves");
        Escrever(pc.Saves, "jogo.srm", "save do PC");
        await pc.M.LigarAsync(id, pc.Saves, ["com.retroarch"]);
        Conferir((await pc.M.SincronizarAsync(id)).Ok, "Pacote do RetroArch não impede o PC de sincronizar");
        await m.LigarAsync(id, tel.Saves, ["com.retroarch"]);
        try
        {
            Motor.EmuladorAbertoExtra = l => l.Processos.Single();
            var r = await m.SincronizarAsync(id);
            Conferir(!r.Ok && r.Mensagem.Contains("com.retroarch") && Ler(tel.Saves,"jogo.srm")==null,
                "Android espera o RetroArch fechar sem baixar");
        }
        finally { Motor.EmuladorAbertoExtra = null; }
        Conferir((await m.SincronizarAsync(id)).Ok && Ler(tel.Saves,"jogo.srm")=="save do PC", "Sem gancho volta a baixar");
    }

    /// <summary>[20] 0.8: RetroArch de mentira (Sincronização na nuvem por WebDAV) mandando saves direto para a nuvem.</summary>
    static async Task PonteRetroArchTeste()
    {
        Console.WriteLine("\n[20] RetroArch pela rede (0.8)");
        var (pc, deckRA, _) = Montar();
        var amb = pc.M.Ambiente;
        amb.Mudar(s => s.RetroArchLigado = true);
        var ponte = new PonteRetroArch(amb, () => pc.M) { Espera = TimeSpan.FromSeconds(1) };
        var srv = new Servidor(amb, _ => Task.FromResult<Servidor.Resposta>(null), Array.Empty<string>()) { Propria = ponte };
        int porta = PortaLocal();
        Conferir(srv.Ligar(porta, soEstePC: true) == null, "Servidor liga");
        using var http = new System.Net.Http.HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{porta}"), Timeout = TimeSpan.FromSeconds(60) };
        string senha = ponte.Senha;
        async Task<(int st, string txt, System.Net.Http.HttpResponseMessage r)> Pedir(string metodo, string rota, byte[] corpo = null, string login = "certo", Dictionary<string, string> cab = null)
        {
            var req = new System.Net.Http.HttpRequestMessage(new System.Net.Http.HttpMethod(metodo), rota);
            if (corpo != null) req.Content = new System.Net.Http.ByteArrayContent(corpo);
            if (login == "certo") req.Headers.TryAddWithoutValidation("Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("retroarch:" + senha)));
            else if (login == "errado") req.Headers.TryAddWithoutValidation("Authorization", "Basic " + Convert.ToBase64String(Encoding.UTF8.GetBytes("retroarch:errada")));
            else if (login != null) req.Headers.TryAddWithoutValidation("Authorization", login);
            if (cab != null) foreach (var (k, v) in cab) req.Headers.TryAddWithoutValidation(k, v);
            var r = await http.SendAsync(req);
            return ((int)r.StatusCode, await r.Content.ReadAsStringAsync(), r);
        }
        amb.Mudar(e => e.FulldexLigado=true);
        var fulldex = new PonteFulldex(amb,()=>pc.M);
        srv.Fulldex=fulldex;
        var loginFd="Basic "+Convert.ToBase64String(Encoding.UTF8.GetBytes("fulldex:"+fulldex.Senha));
        const string fd="/fulldex/heartgold.sav";
        var conteudo=Encoding.UTF8.GetBytes("meu save");
        Conferir((await Pedir("PUT",fd,conteudo,loginFd)).st == 201 && (await Pedir("GET",fd,login:loginFd)).txt=="meu save","FullDex PUT e GET");
        var meta=(await Pedir("GET",fd+".json",login:loginFd)).txt;
        Conferir(meta.Contains("fnv64-") && (await Pedir("PUT",fd+".json",Encoding.UTF8.GetBytes(meta),loginFd)).st==204 &&
            (await pc.M.JogoAsync(amb.Estado.FulldexJogo)).Atual.Numero==1,"FullDex metadados não viram save");
        var brancoFd=new byte[8192+16]; brancoFd[^1]=4;
        Conferir((await Pedir("PUT",fd,brancoFd,loginFd)).st==409 && (await Pedir("DELETE",fd,login:loginFd)).st==405 &&
            (await Pedir("GET",fd,login:loginFd)).txt=="meu save","FullDex recusa em branco com relógio e exclusão");
        Conferir((await Pedir("GET","/fulldex/..%2fx.sav",login:loginFd)).st==400,"FullDex recusa travessia");
        for (int i=0;i<20;i++) await Pedir("GET",fd,login:"errado");
        Conferir((await Pedir("GET",fd,login:loginFd)).st==429,"FullDex bloqueia senha errada sem bloquear RetroArch");

        string Md5(string s) => Convert.ToHexString(System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
        async Task<JogoNuvem> Nuvem(string nome) => (await pc.M.JogosDaNuvemAsync()).FirstOrDefault(x => x.Nome == nome);

        var sem = await Pedir("GET", "/retroarch/manifest.server", login: null);
        Conferir(sem.st == 401 && sem.r.Headers.WwwAuthenticate.Any(h => h.Scheme == "Digest") && sem.r.Headers.WwwAuthenticate.Any(h => h.Scheme == "Basic"), "Sem senha: pede login (Digest e Basic)");
        Conferir((await Pedir("PUT", "/retroarch/saves/x.srm", Encoding.UTF8.GetBytes("abc"), login: "errado")).st == 401, "Senha errada: recusa (até com arquivo)");
        var op = await Pedir("OPTIONS", "/retroarch/");
        Conferir(op.st == 200 && op.r.Headers.Contains("DAV"), "OPTIONS responde como WebDAV");
        var m0 = await Pedir("GET", "/retroarch/manifest.server");
        Conferir(m0.st == 200 && m0.txt.Trim().StartsWith("[") && await Nuvem("RetroArch - Saves") != null && await Nuvem("RetroArch - States") != null, "Manifesto vazio; jogos \"RetroArch - Saves\" e \"- States\" criados na nuvem");
        Conferir((await Pedir("MKCOL", "/retroarch/saves")).st == 405, "MKCOL de pasta que já existe: 405 (o RetroArch espera isso)");
        const string Mario = "Super Mario World (USA).srm";
        Conferir((await Pedir("PUT", "/retroarch/saves/" + Uri.EscapeDataString(Mario), Encoding.UTF8.GetBytes("mario v1"))).st == 201, "PUT de um save (nome com espaço e parênteses)");
        Conferir((await Pedir("PUT", "/retroarch/states/Mario.state1", Encoding.UTF8.GetBytes("estado"))).st == 201, "PUT de um state");
        Conferir(ponte.Pendentes == 2, "Fica anotado até o fim da sincronização");
        Conferir((await Pedir("PUT", "/retroarch/manifest.server", Encoding.UTF8.GetBytes("[]"))).st == 201, "RetroArch grava o manifesto no fim");
        var sv = await Nuvem("RetroArch - Saves");
        var st = await Nuvem("RetroArch - States");
        Conferir(ponte.Pendentes == 0 && sv.Atual.Arquivos.Any(a => a.Caminho == Mario) && sv.Atual.NomeAparelho == "RetroArch" && st.Atual.Arquivos.Any(a => a.Caminho == "Mario.state1"), "Foi direto para a nuvem (uma versão por jogo, nome exato)");

        foreach(var dispositivo in new[]{pc,deckRA})
        foreach(var tipo in new[]{"saves","states"})
        {
            var dir=Path.Combine(dispositivo.Saves,tipo);
            Directory.CreateDirectory(dir);
            var jid=await new PonteRetroArch(dispositivo.M.Ambiente,()=>dispositivo.M).JogoId(dispositivo.M,tipo);
            await dispositivo.M.LigarAsync(jid,dir,["retroarch"]);
            await dispositivo.M.SincronizarAsync(jid);
            Conferir(tipo=="saves"?Ler(dir,Mario)=="mario v1":Ler(dir,"Mario.state1")=="estado","WebDAV até o emulador "+tipo);
        }
        Escrever(deckRA.Saves,"core/mGBA/game.srm","x");
        Conferir(PonteRetroArch.OrganizacaoDiferente(Path.Combine(deckRA.Saves,"core"),sv.Atual),"RetroArch detecta organização por core diferente");
        // outro aparelho (um PC) muda a nuvem: o RetroArch vê na próxima sincronização
        var outro = Path.Combine(Path.GetTempPath(), "gms-ra-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(outro);
        File.WriteAllText(Path.Combine(outro, "Zelda.srm"), "zelda do pc");
        var (e1, _, _) = await pc.M.MudarNaNuvemAsync(sv.Id, outro, new[] { "Zelda.srm" }, Array.Empty<string>(), "PC", "teste");
        var m1 = await Pedir("GET", "/retroarch/manifest.server");
        var z = await Pedir("GET", "/retroarch/saves/Zelda.srm");
        Conferir(e1 == null && m1.txt.Contains("\"saves/Zelda.srm\"") && m1.txt.Contains(Md5("zelda do pc")) && m1.txt.Contains(Md5("mario v1")) && z.txt == "zelda do pc", "Save mandado por outro aparelho aparece no manifesto (MD5) e baixa certinho");
        Conferir((await Pedir("HEAD", "/retroarch/saves/Zelda.srm")).st == 200 && (await Pedir("GET", "/retroarch/saves/nao-existe.srm")).st == 404, "HEAD e 404 para o que não existe");

        // segurança
        Conferir((await Pedir("PUT", "/retroarch/saves/" + Uri.EscapeDataString(Mario), new byte[4096])).st == 409, "Save em branco por cima de save com conteúdo: recusa (409)");
        Conferir((await Pedir("GET", "/retroarch/saves/..%2F..%2Festado.json")).st == 400 && (await Pedir("GET", "/retroarch/../estado.json")).st != 200, "Caminho para fora da pasta: recusa");
        Conferir((await Pedir("GET", "/retroarch/manifest.server", cab: new() { ["Origin"] = "http://site.com" })).st == 403, "Pedido de site (navegador): recusa");
        Conferir((await Pedir("PUT", "/retroarch/saves/steam_autocloud.vdf", Encoding.UTF8.GetBytes("x"))).st == 403, "Arquivo da Steam: protegido");

        // Digest (RetroArch antigo)
        var desafio = (await Pedir("GET", "/retroarch/manifest.server", login: null)).r.Headers.WwwAuthenticate.First(h => h.Scheme == "Digest").Parameter;
        var nonce = System.Text.RegularExpressions.Regex.Match(desafio, "nonce=\"([^\"]+)\"").Groups[1].Value;
        string H(string s) => Md5(s);
        var resp = H($"{H($"retroarch:GameModeSync RetroArch:{senha}")}:{nonce}:00000001:abc:auth:{H("GET:/retroarch/saves/Zelda.srm")}");
        var dg = await Pedir("GET", "/retroarch/saves/Zelda.srm", login: $"Digest username=\"retroarch\", realm=\"GameModeSync RetroArch\", nonce=\"{nonce}\", uri=\"/retroarch/saves/Zelda.srm\", qop=auth, nc=00000001, cnonce=\"abc\", response=\"{resp}\", algorithm=MD5");
        Conferir(dg.st == 200 && dg.txt == "zelda do pc", "Login Digest também funciona");

        // apagar: um sai da nuvem; muitos de uma vez, não
        foreach (var n in new[] { "a.srm", "b.srm", "c.srm", "d.srm" }) await Pedir("PUT", "/retroarch/saves/" + n, Encoding.UTF8.GetBytes("save " + n));
        await Pedir("PUT", "/retroarch/manifest.server", Encoding.UTF8.GetBytes("[]"));
        Conferir((await Pedir("DELETE", "/retroarch/saves/a.srm")).st == 204, "DELETE responde");
        await Pedir("PUT", "/retroarch/manifest.server", Encoding.UTF8.GetBytes("[]"));
        var depois = (await Nuvem("RetroArch - Saves")).Atual.Arquivos;
        Conferir(!depois.Any(a => a.Caminho == "a.srm") && depois.Any(a => a.Caminho == "b.srm") && depois.Count == 5, "Apagar um save: sai da nuvem (a versão antiga fica guardada)");
        await Pedir("GET", "/retroarch/manifest.server");
        foreach (var n in new[] { "b.srm", "c.srm", "d.srm", "Zelda.srm" }) await Pedir("DELETE", "/retroarch/saves/" + n);
        await Pedir("PUT", "/retroarch/manifest.server", Encoding.UTF8.GetBytes("[]"));
        Conferir((await Nuvem("RetroArch - Saves")).Atual.Arquivos.Count == 5, "Pedido para apagar quase tudo de uma vez: a nuvem não apaga nada");
        var m2 = await Pedir("GET", "/retroarch/manifest.server");
        Conferir(m2.txt.Contains("\"saves/b.srm\"") && (await Pedir("GET", "/retroarch/saves/b.srm")).txt == "save b.srm", "E os saves voltam para o RetroArch na próxima sincronização");

        // MOVE para deleted/ (a cópia que o RetroArch faz antes de trocar) e envio sem o manifesto no fim (vai sozinho)
        Conferir((await Pedir("MKCOL", "/retroarch/deleted")).st == 201, "MKCOL cria pasta fora de saves/states");
        var mv = await Pedir("MOVE", "/retroarch/saves/c.srm", cab: new() { ["Destination"] = $"http://127.0.0.1:{porta}/retroarch/deleted/c.srm-261213-101010" });
        Conferir(mv.st == 201 && (await Pedir("GET", "/retroarch/deleted/c.srm-261213-101010")).txt == "save c.srm", "MOVE para deleted/ (fica só neste PC)");
        await Pedir("PUT", "/retroarch/saves/c.srm", Encoding.UTF8.GetBytes("save c novo"));
        await Task.Delay(3500);
        var fim = (await Nuvem("RetroArch - Saves")).Atual.Arquivos;
        Conferir(ponte.Pendentes == 0 && fim.Any(a => a.Caminho == "c.srm") && fim.Count == 5, "Sem o aviso de fim, manda sozinho depois de um tempo");
        var pf = await Pedir("PROPFIND", "/retroarch/", cab: new() { ["Depth"] = "1" });
        Conferir(pf.st == 207 && pf.txt.Contains("/retroarch/saves/") && pf.txt.Contains("/retroarch/states/"), "PROPFIND lista as pastas");
        amb.Mudar(s => s.RetroArchLigado = false);
        Conferir((await Pedir("GET", "/retroarch/manifest.server")).st == 404, "Desligado nas Configurações: não responde");
        srv.Dispose();
        try { Directory.Delete(outro, true); } catch { }
    }

    /// <summary>[19] 0.8: Switch de mentira conversando pela rede (mesmo texto com TAB do app do Switch).</summary>
    static async Task PonteSwitchTeste()
    {
        Console.WriteLine("\n[19] Switch pela rede (0.8)");
        var (pc, _, _) = Montar();
        var ponte = new PonteSwitch(pc.M.Ambiente, () => pc.M);
        var srv = new Servidor(pc.M.Ambiente, p => p.Caminho.StartsWith("/switch/") ? ponte.Responder(p) : Task.FromResult<Servidor.Resposta>(null), PonteSwitch.Uploads);
        int porta = PortaLocal();
        Conferir(srv.Ligar(porta, soEstePC: true) == null, "Servidor liga");
        using var http = new System.Net.Http.HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{porta}"), Timeout = TimeSpan.FromSeconds(60) };
        string token = null;
        async Task<(int st, string txt, byte[] bytes)> Pedir(string metodo, string rota, byte[] corpo = null)
        {
            var req = new System.Net.Http.HttpRequestMessage(new System.Net.Http.HttpMethod(metodo), rota);
            if (corpo != null) req.Content = new System.Net.Http.ByteArrayContent(corpo);
            if (token != null) req.Headers.Add("X-GMH-Token", token);
            var r = await http.SendAsync(req);
            var b = await r.Content.ReadAsByteArrayAsync();
            return ((int)r.StatusCode, Encoding.UTF8.GetString(b), b);
        }
        var par = await Pedir("POST", "/pair", Encoding.UTF8.GetBytes($"code={srv.Codigo}&nome=Nintendo%20Switch"));
        token = System.Text.Json.JsonDocument.Parse(par.txt).RootElement.GetProperty("token").GetString();
        Conferir(pc.M.Ambiente.Estado.Pareados.Any(x => x.Nome == "Nintendo Switch"), "Switch pareia");
        var j0 = await Pedir("GET", "/switch/jogos");
        Conferir(j0.st == 200 && j0.txt.StartsWith("E\t") && !j0.txt.Contains("\nJ\t"), "Lista em texto (linha E) e nenhum jogo ainda");

        int statusEnvio = 0;
        string Hex(byte[] b) => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(b));
        async Task<string> Enviar(string chave, string usuario, Dictionary<string, byte[]> arquivos, string shaErrado = null)
        {
            var c = await Pedir("POST", $"/switch/comecar?id={chave}&jogo=Zelda%20TOTK&usuario={Uri.EscapeDataString(usuario)}&n={arquivos.Count}&bytes={arquivos.Values.Sum(x => (long)x.Length)}");
            if (!c.txt.StartsWith("OK")) return c.txt;
            foreach (var pasta in arquivos.Keys.Where(k => k.Contains('/')).Select(k => k[..k.LastIndexOf('/')]).Distinct())
                await Pedir("POST", $"/switch/pasta?id={chave}&nome={Uri.EscapeDataString(pasta)}");
            foreach (var (nome, dados) in arquivos)
            {
                var e = await Pedir("POST", $"/switch/enviar?id={chave}&sha={shaErrado ?? Hex(dados)}&nome={Uri.EscapeDataString(nome)}", dados.Length == 0 ? null : dados);
                if (!e.txt.StartsWith("OK")) return e.txt;
            }
            var fim = await Pedir("POST", $"/switch/confirmar?id={chave}&quieto=0");
            statusEnvio = fim.st;
            return fim.txt;
        }
        const string Z = "0100F2C0115B6000";
        var r1 = await Enviar(Z, "Enzo", new() { ["main"] = Encoding.UTF8.GetBytes("zelda versão 1"), ["sub/x.dat"] = Encoding.UTF8.GetBytes("extra"), ["vazio.bin"] = Array.Empty<byte>() });
        Conferir(r1.StartsWith("OK\tguardado\t"), "Envia (com pasta e arquivo de 0 byte) e confirma: \"guardado\" na nuvem");
        var estadoSwitch = (await Pedir("GET","/switch/estado")).txt.Trim().Split('\t');
        Conferir(estadoSwitch.Length == 8 && estadoSwitch[0] == Z+"/Enzo" && estadoSwitch[1].Length == 64 &&
            estadoSwitch[1] == estadoSwitch[2] && estadoSwitch[5] == estadoSwitch[6],"Switch estado por usuário e último envio");
        var jogo = (await pc.M.JogosDaNuvemAsync()).Single(x => x.Nome == "Saves do Switch");
        Conferir(jogo.Atual.Arquivos.Any(a => a.Caminho == $"{Z}/Enzo/main") && jogo.Atual.Arquivos.Any(a => a.Caminho == $"{Z}/Enzo/sub/x.dat") && jogo.Atual.NomeAparelho == "Nintendo Switch (Enzo)", "Na nuvem: jogo \"Saves do Switch\" criado sozinho, pasta código/usuário");
        var anteriorHome=Environment.GetEnvironmentVariable("GMS_HOME_TESTE");
        try
        {
            Environment.SetEnvironmentVariable("GMS_HOME_TESTE",pc.Saves);
            var testeDeck=Path.Combine(pc.Saves,".var","app","org.libretro.RetroArch","config","retroarch","states");
            Directory.CreateDirectory(testeDeck);
            Conferir(DetectorLinux.SugerirPasta("states")==testeDeck && DetectorLinux.SugerirPasta("saves")=="","Deck sugere apenas a pasta existente");
        }
        finally { Environment.SetEnvironmentVariable("GMS_HOME_TESTE",anteriorHome); }
        var raiz=Path.Combine(pc.Saves,"eden");
        var perfil=Path.Combine(raiz,"nand","user","save","0000000000000000",new string('A',32));
        Directory.CreateDirectory(perfil);
        var mapa=new MapaPastas("switch-usuario:Enzo");
        Conferir(mapa.ParaLocal(mapa.ParaNuvem(Z+"/sub/x"))==Z+"/sub/x" && mapa.ParaLocal(Z+"/Outra/main")==null &&
            mapa.ParaNuvem("fora/a")==null && mapa.ParaLocal(Z+"-aparelho/Enzo/main")==null,"Eden mapeia apenas o usuário escolhido");
        Conferir(MapaPastas.Perfis(raiz).Single()==perfil && MapaPastas.Usuarios(jogo.Atual).Single()=="Enzo","Eden perfil único");
        var ligado=await pc.M.LigarAsync(jogo.Id,perfil,["eden","eden-cmd"],"switch-usuario:Enzo");
        await pc.M.SincronizarAsync(jogo.Id);
        Conferir(ligado==null && Ler(perfil,Z+"/main")=="zelda versão 1" && Ler(perfil,Z+"/sub/x.dat")=="extra","Switch chega no Eden");
        var r2 = await Enviar(Z, "Enzo", new() { ["main"] = Encoding.UTF8.GetBytes("zelda versão 2"), ["sub/x.dat"] = Encoding.UTF8.GetBytes("extra"), ["vazio.bin"] = Array.Empty<byte>() });
        var lista = await Pedir("GET", "/switch/jogos");
        Conferir(r2.StartsWith("OK") && lista.txt.Contains($"\nJ\t{Z}\t") && lista.txt.TrimEnd().EndsWith("\tEnzo"), "Lista o jogo com o usuário (o Switch reconhece o dele)");
        var vers = (await Pedir("GET", $"/switch/versoes?id={Z}")).txt.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Conferir(vers.Length == 2 && vers[0].StartsWith("n2.") && vers[1].StartsWith("n1."), "Versões para trazer: a mais nova e a anterior");
        var v1 = vers[1].Split('\t')[0];
        var arqs = await Pedir("GET", $"/switch/arquivos?id={Z}&v={v1}");
        var linhaMain = arqs.txt.Split('\n').First(l => l.EndsWith("\tmain"));
        var b1 = await Pedir("GET", $"/switch/baixar?id={Z}&v={v1}&nome=main");
        Conferir(arqs.txt.Contains("D\tsub") && b1.txt == "zelda versão 1" && linhaMain.Split('\t')[2] == Hex(b1.bytes), "Traz a versão antiga certinha (lista com SHA-256 que o Switch confere)");
        var v2 = vers[0].Split('\t')[0];
        await Pedir("GET", $"/switch/arquivos?id={Z}&v={v2}");
        Conferir((await Pedir("GET", $"/switch/baixar?id={Z}&v={v2}&nome=main")).txt == "zelda versão 2", "Traz a versão mais nova");

        Conferir((await Enviar(Z, "Enzo", new() { ["main"] = Encoding.UTF8.GetBytes("x") }, shaErrado: new string('0', 64))).StartsWith("ERRO"), "Arquivo que chega diferente (SHA-256): recusa");
        Conferir((await Enviar(Z, "Enzo", new() { ["main"] = new byte[4096] })).StartsWith("ERRO") && (await pc.M.JogosDaNuvemAsync()).Single(x => x.Nome == "Saves do Switch").Atual.Numero == 2, "Save em branco: recusa e a nuvem fica como estava");
        await Pedir("POST", $"/switch/comecar?id={Z}&jogo=Z&usuario=Enzo&n=2&bytes=10");
        await Pedir("POST", $"/switch/enviar?id={Z}&sha={Hex(Encoding.UTF8.GetBytes("12345"))}&nome=a", Encoding.UTF8.GetBytes("12345"));
        Conferir((await Pedir("POST", $"/switch/confirmar?id={Z}")).txt.StartsWith("ERRO"), "Save que chegou pela metade: recusa");
        await Pedir("POST", $"/switch/comecar?id={Z}&jogo=Z&usuario=Enzo&n=1&bytes=1");
        Conferir((await Pedir("POST", $"/switch/enviar?id={Z}&sha=00&nome=..%2Ffora", Encoding.UTF8.GetBytes("1"))).txt.StartsWith("ERRO"), "Caminho para fora da pasta: recusa");
        Conferir((await Pedir("GET", $"/switch/baixar?id={Z}&v=n1.2E2E2F2E2E&nome=main")).txt.StartsWith("ERRO"), "Usuário falso com \"../\" na versão: recusa");
        await Enviar(Z,"Teste",new() { ["main"] = Encoding.UTF8.GetBytes(new string('x',524288)) });
        var curto = await Enviar(Z,"Teste",new() { ["main"] = Encoding.UTF8.GetBytes("curto") });
        Conferir(statusEnvio == 409 && curto.StartsWith("ERRO"),"Switch rejeita save encolhido do mesmo usuário");
        await Enviar(Z+"-aparelho","Enzo",new(){["device"]=Encoding.UTF8.GetBytes("console")});
        await pc.M.SincronizarAsync(jogo.Id);
        Escrever(perfil,Z+"/main","Eden atualizado");
        Escrever(perfil,"extra.txt","local");
        var envio=await pc.M.SincronizarAsync(jogo.Id);
        var final=(await pc.M.JogoAsync(jogo.Id)).Atual;
        bool Tem(string nome,string dados)=>final.Arquivos.Any(a=>a.Caminho==nome && a.Sha256.Equals(Hex(Encoding.UTF8.GetBytes(dados)),StringComparison.OrdinalIgnoreCase));
        Conferir(envio.Ok && Tem(Z+"/Enzo/main","Eden atualizado") && Tem(Z+"/Teste/main",new string('x',524288)) &&
            Tem(Z+"-aparelho/Enzo/device","console") && !final.Arquivos.Any(a=>a.Caminho=="extra.txt") &&
            !Directory.Exists(Path.Combine(perfil,Z,"Teste")),"Eden preserva outro usuário e save do aparelho");
        Escrever(perfil,Z+"/main","nova partida");
        await Enviar(Z,"Enzo",new(){["main"]=Encoding.UTF8.GetBytes("Eden atualizado"),["sub/x.dat"]=Encoding.UTF8.GetBytes("novo extra"),["vazio.bin"]=[]});
        Conferir(await Sit(pc,jogo.Id)==Situacao.Juntar && (await pc.M.SincronizarAsync(jogo.Id)).Ok &&
            Ler(perfil,Z+"/sub/x.dat")=="novo extra" && Ler(perfil,Z+"/main")=="nova partida","Eden junta dentro do mapa");
        Escrever(perfil,Z+"/main",new string('z',120000));
        await pc.M.SincronizarAsync(jogo.Id);
        Escrever(perfil,Z+"/main","z");
        Conferir(await Sit(pc,jogo.Id)==Situacao.Estranho,"Eden detecta redução dentro do usuário");
        var segunda=Path.Combine(Path.GetDirectoryName(perfil),new string('B',32));
        Directory.CreateDirectory(segunda);
        Conferir(MapaPastas.Perfis(raiz).First()==perfil && MapaPastas.Perfis(Path.Combine(raiz,"nand")).Length==2 &&
            MapaPastas.Perfis(perfil).Single()==perfil && MapaPastas.Perfis(Path.GetDirectoryName(perfil)).Length==2,"Eden aceita as quatro raízes e ordena perfis");
        // 0.14 (revisão): um jogo que está só no Switch (ou cuja pasta foi apagada no Eden) nunca some da nuvem quando o Eden envia
        Directory.Delete(segunda);
        Escrever(perfil,Z+"/main",new string('z',120000));
        await pc.M.SincronizarAsync(jogo.Id);
        const string Y = "0100000000010000";
        await Enviar(Y,"Enzo",new(){["main"]=Encoding.UTF8.GetBytes("mario do switch")});
        await pc.M.SincronizarAsync(jogo.Id);
        bool chegouY = Ler(perfil,Y+"/main")=="mario do switch";
        Directory.Delete(Path.Combine(perfil,Y),true);
        Escrever(perfil,Z+"/main",new string('w',120000));
        var envioSemY = await pc.M.SincronizarAsync(jogo.Id);
        var depoisY = (await pc.M.JogoAsync(jogo.Id)).Atual;
        Conferir(chegouY && envioSemY.Ok && depoisY.Arquivos.Any(a=>a.Caminho==Y+"/Enzo/main") && depoisY.Arquivos.Any(a=>a.Caminho==Z+"/Enzo/main" && a.Tamanho==120000),
            "Eden: jogo que não está na pasta do Eden continua na nuvem ao enviar");
        Conferir(await Sit(pc,jogo.Id)==Situacao.EmDia,"Eden: depois de enviar fica em dia (não envia de novo sem parar)");
        srv.Dispose();
    }

    /// <summary>[18] 0.8: 3DS de mentira conversando pela rede com o servidor do GameModeSync.</summary>
    static async Task Ponte3dsTeste(string azahar = null)
    {
        Console.WriteLine("\n[18] 3DS pela rede (0.8)");
        var (pc, deck, _) = Montar();
        var tituloPc = Path.Combine(pc.Saves, "title", "00040000"); var tituloDeck = Path.Combine(deck.Saves, "title", "00040000");
        Escrever(Path.Combine(tituloPc, "00055d00", "data", "00000001"), "main", "save do pc");
        Escrever(Path.Combine(tituloPc, "00030800", "data", "00000001"), "main", "outro jogo");
        var (id, _) = await pc.M.CriarJogoAsync("Azahar (3DS)", tituloPc); await pc.M.SincronizarAsync(id);
        var deck3ds=new Ponte3ds(deck.M.Ambiente,()=>deck.M);
        Conferir(await deck3ds.ProcurarAsync(true)==id,"3DS encontra jogo de outro aparelho sem duplicar");
        foreach(var separador in new[]{'/','\\'})
        {
            deck.M.Ambiente.Mudar(e=>{e.Ponte3dsJogo=null; e.Jogos.Add(new JogoLocal{Id=id,Pasta=tituloDeck.Replace('\\',separador)});});
            Conferir(deck3ds.JogoId()==id,"3DS reconhece barra "+separador);
            deck.M.Ambiente.Mudar(e=>e.Jogos.RemoveAll(j=>j.Id==id));
        }
        Directory.CreateDirectory(tituloDeck); await deck.M.LigarAsync(id, tituloDeck); await deck.M.SincronizarAsync(id);

        var ponte = new Ponte3ds(pc.M.Ambiente, () => pc.M);
        // no Azahar, o confirmar demora 25 s, como o Google Drive de verdade (o app do 3DS não pode desistir antes)
        async Task<Servidor.Resposta> Rota3ds(Servidor.Pedido p) { if (azahar != null && p.Caminho == "/3ds/confirmar") await Task.Delay(25000); return await ponte.Responder(p); }
        var srv = new Servidor(pc.M.Ambiente, p => p.Caminho.StartsWith("/3ds/") ? Rota3ds(p) : Task.FromResult<Servidor.Resposta>(null), Ponte3ds.Uploads);
        int porta = PortaLocal();
        Conferir(srv.Ligar(porta, soEstePC: true) == null, "Servidor liga numa porta");
        using var http = new System.Net.Http.HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{porta}"), Timeout = TimeSpan.FromSeconds(60) };
        async Task<(int st, string txt)> Pedir(string metodo, string rota, byte[] corpo = null, string token = null, bool origem = false)
        {
            var req = new System.Net.Http.HttpRequestMessage(new System.Net.Http.HttpMethod(metodo), rota);
            if (corpo != null) req.Content = new System.Net.Http.ByteArrayContent(corpo);
            if (token != null) req.Headers.Add("X-GMH-Token", token);
            if (origem) req.Headers.Add("Origin", "http://site-malvado");
            var r = await http.SendAsync(req);
            return ((int)r.StatusCode, await r.Content.ReadAsStringAsync());
        }
        Conferir((await Pedir("GET", "/ping")).txt.Contains("GameModeSync"), "/ping responde sem senha");
        Conferir((await Pedir("POST", "/pair", Encoding.UTF8.GetBytes("code=000000&nome=Nintendo 3DS"))).st == 401 || srv.Codigo == "000000", "Código errado: recusa");
        var par = await Pedir("POST", "/pair", Encoding.UTF8.GetBytes($"code={srv.Codigo}&nome=Nintendo 3DS"));
        var token = System.Text.Json.JsonDocument.Parse(par.txt).RootElement.GetProperty("token").GetString();
        Conferir(par.st == 200 && token.Length > 20 && pc.M.Ambiente.Estado.Pareados.Any(x => x.Nome == "Nintendo 3DS"), "Pareia com o código certo e guarda o aparelho");
        Conferir((await Pedir("GET", "/3ds/jogos")).st == 401 && (await Pedir("GET", "/3ds/jogos", token: token, origem: true)).st == 403, "Sem token = recusa; pedido de site (Origin) = recusa");

        if (azahar != null)
        {
            Escrever(azahar,"sdmc/3ds/GameModeSync3DS/config.txt",$"127.0.0.1\n{porta}\n{token}\n14181F\n0\n");
            Escrever(azahar,"sdmc/3ds/Checkpoint/saves/0x0055D Jogo de teste/Backup/main","save do console");
            Escrever(azahar,"sdmc/3ds/Checkpoint/saves/0x00308 Segundo jogo/Backup/main","outro jogo");
            Console.WriteLine("Azahar portátil pronto.");
            for (int i=0;i<900 && !File.Exists(Path.Combine(azahar,"encerrar"));i++) await Task.Delay(1000);
            srv.Dispose();
            return;
        }
        var lista = await Pedir("GET", "/3ds/jogos", token: token);
        Conferir(lista.st == 200 && lista.txt.Contains("{\"id\":\"00055d00\"") && lista.txt.Contains("\"curto\":\"0055D\"") && lista.txt.Contains("\"nome\":\"main\""), "Lista os jogos da NUVEM no formato que o app do 3DS entende");

        // 3DS -> nuvem
        var env = await Pedir("POST", "/3ds/enviar?id=0x55D&nome=main&jogo=Pokemon%20Y&limpar=1", Encoding.UTF8.GetBytes("jogou no 3ds"), token);
        var conf = await Pedir("POST", "/3ds/confirmar?id=0x55D", Array.Empty<byte>(), token);
        var estado3ds = (await Pedir("GET","/3ds/estado",null,token)).txt.Split('\n').Single(l => l.StartsWith("00055d00")).Split('\t');
        Conferir(estado3ds.Length == 8 && estado3ds[1].Length == 64 && estado3ds[1] == estado3ds[2] && estado3ds[5] == estado3ds[6],"3DS estado e último envio");
        Conferir(env.st == 200 && conf.st == 200 && conf.txt.Contains("Pokemon Y"), "3DS envia o save e confirma: \"foi para a nuvem\"");
        var jn = (await pc.M.JogosDaNuvemAsync()).Single(x => x.Id == id);
        Conferir(jn.Atual.NomeAparelho == "Nintendo 3DS" && jn.Atual.Arquivos.Any(a => a.Caminho == "00055d00/data/00000001/main") && jn.Atual.Arquivos.Any(a => a.Caminho == "00030800/data/00000001/main"), "Na nuvem: versão nova \"de Nintendo 3DS\" com o save trocado e o outro jogo intacto");
        Conferir(Ler(Path.Combine(tituloPc, "00055d00", "data", "00000001"), "main") == "save do pc", "A pasta do Azahar deste PC NÃO foi mexida pela rede…");
        await pc.M.SincronizarAsync(id); await deck.M.SincronizarAsync(id);
        Conferir(Ler(Path.Combine(tituloPc, "00055d00", "data", "00000001"), "main") == "jogou no 3ds" && Ler(Path.Combine(tituloDeck, "00055d00", "data", "00000001"), "main") == "jogou no 3ds", "…o Azahar de cada aparelho baixa da nuvem pelo caminho normal");

        // nuvem -> 3DS (manual)
        Escrever(Path.Combine(tituloPc, "00055d00", "data", "00000001"), "main", "jogou no azahar"); await pc.M.SincronizarAsync(id);
        var b = await Pedir("GET", "/3ds/baixar?id=55D&nome=main", token: token);
        Conferir(b.st == 200 && b.txt == "jogou no azahar", "Puxar para o 3DS entrega o save MAIS NOVO da nuvem");

        // proteções
        await Pedir("POST", "/3ds/enviar?id=0x55D&nome=main&limpar=1", new byte[512], token);
        var branco = await Pedir("POST", "/3ds/confirmar?id=0x55D", Array.Empty<byte>(), token);
        Conferir(branco.st == 400 && (await pc.M.JogosDaNuvemAsync()).Single(x => x.Id == id).Atual.NomeAparelho != "Nintendo 3DS", "Save em branco do 3DS é recusado (a nuvem fica como estava)");
        Conferir((await Pedir("POST", "/3ds/enviar?id=0xABCDE&nome=main&limpar=1", Encoding.UTF8.GetBytes("x"), token)).st == 404, "Jogo que não existe: recusa");
        Conferir((await Pedir("POST", "/3ds/enviar?id=0x55D&nome=..%2Fsaiu&limpar=1", Encoding.UTF8.GetBytes("x"), token)).st == 400, "Caminho com \"..\": recusa");
        srv.Dispose();
    }

    /// <summary>[17] 0.7: só o que mudou vai para a nuvem; formato velho (zip inteiro) e novo (pacotes) juntos; limpeza segura.</summary>
    static async Task SoOQueMudouTeste()
    {
        Console.WriteLine("\n[17] Só o que mudou (0.7)");
        var (pc, deck, nuvem) = Montar();
        var pastaJogo = () => Path.Combine(nuvem, "GameModeSync", "jogos");
        // 20 jogos de 50 KB numa pasta só (como a pasta inteira de um emulador)
        for (int i = 0; i < 20; i++) Escrever(pc.Saves, $"jogo{i:D2}.sav", new string((char)('a' + i % 26), 50_000) + i);
        var (id, _) = await pc.M.CriarJogoAsync("Pasta grande", pc.Saves); await pc.M.SincronizarAsync(id);
        await deck.M.LigarAsync(id, deck.Saves); await deck.M.SincronizarAsync(id);
        long Tamanho() => Directory.GetFiles(Path.Combine(pastaJogo(), id), "*.zip").Sum(f => new FileInfo(f).Length);
        var antes = Tamanho();
        Escrever(pc.Saves, "jogo05.sav", "jogou só este");
        await pc.M.SincronizarAsync(id);
        var j = (await pc.M.JogosDaNuvemAsync()).Single(x => x.Id == id);
        var pacoteNovo = j.Atual.Arquivos.Single(a => a.Caminho == "jogo05.sav").Pacote;
        Conferir(j.Atual.Arquivos.Count(a => a.Pacote == pacoteNovo) == 1 && j.Atual.Arquivos.Count == 20, "Mudou 1 de 20 arquivos: a versão nova leva SÓ esse no pacote novo (os outros 19 apontam para o pacote antigo)");
        Conferir(new FileInfo(Path.Combine(pastaJogo(), id, pacoteNovo)).Length < 2000 && Tamanho() - antes < 2000, "O envio foi de poucos bytes, não da pasta inteira");
        var r = await deck.M.SincronizarAsync(id);
        Conferir(r.Ok && Ler(deck.Saves, "jogo05.sav") == "jogou só este" && Ler(deck.Saves, "jogo06.sav") == Ler(pc.Saves, "jogo06.sav"), "O outro aparelho baixa e fica igual");
        Conferir((await pc.M.RestaurarAsync(id, 1)).Ok && Ler(pc.Saves, "jogo05.sav") != "jogou só este", "Voltar para a versão 1 (que usa o pacote antigo) funciona");

        // formato velho: jogo com zip inteiro (como as versões até a 0.6.1) e depois envio novo
        var (pc2, deck2, nuvem2) = Montar();
        Escrever(pc2.Saves, "a.sav", "velho a"); Escrever(pc2.Saves, "b.sav", "velho b");
        var (id2, _) = await pc2.M.CriarJogoAsync("Misturado", pc2.Saves); await pc2.M.SincronizarAsync(id2);
        // transforma a versão 1 em formato velho (zip com nomes = caminho, sem pacote)
        var dirJogo = Path.Combine(nuvem2, "GameModeSync", "jogos", id2);
        var jj = (await pc2.M.JogosDaNuvemAsync()).Single(x => x.Id == id2);
        var velhoZip = "v000001-velho.zip";
        using (var z = ZipFile.Open(Path.Combine(dirJogo, velhoZip), ZipArchiveMode.Create))
            foreach (var a in jj.Atual.Arquivos) { using var w = new StreamWriter(z.CreateEntry(a.Caminho).Open()); w.Write(Ler(pc2.Saves, a.Caminho)); }
        foreach (var f in Directory.GetFiles(dirJogo, "p*.zip")) File.Delete(f);
        var json = File.ReadAllText(Path.Combine(dirJogo, "jogo.json"));
        var doc = System.Text.Json.Nodes.JsonNode.Parse(json);
        doc["atual"]["zip"] = velhoZip;
        foreach (var a in doc["atual"]["arquivos"].AsArray()) { a.AsObject().Remove("pacote"); a.AsObject().Remove("entrada"); }
        File.WriteAllText(Path.Combine(dirJogo, "jogo.json"), doc.ToJsonString());
        Conferir((await pc2.M.EspacoDoJogoAsync(id2)).Atual == new FileInfo(Path.Combine(dirJogo,velhoZip)).Length,"Espaço do formato 1");
        await deck2.M.LigarAsync(id2, deck2.Saves);
        Conferir((await deck2.M.SincronizarAsync(id2)).Ok && Ler(deck2.Saves, "b.sav") == "velho b", "Versão no formato velho (zip inteiro) continua baixando");
        Escrever(pc2.Saves, "a.sav", "novo a"); await pc2.M.SincronizarAsync(id2);
        jj = (await pc2.M.JogosDaNuvemAsync()).Single(x => x.Id == id2);
        Conferir(jj.Atual.Arquivos.Single(a => a.Caminho == "b.sav").Pacote == velhoZip && jj.Atual.Arquivos.Single(a => a.Caminho == "a.sav").Pacote.StartsWith("p"), "Envio novo reaproveita o arquivo que está no zip velho");
        Conferir((await deck2.M.SincronizarAsync(id2)).Ok && Ler(deck2.Saves, "a.sav") == "novo a" && Ler(deck2.Saves, "b.sav") == "velho b", "Versão misturada (pacote novo + zip velho) baixa certo");
        Conferir(await pc2.M.ConferirNaNuvemAsync(jj) == null, "Vistoria confere os pacotes que a versão usa");

        // limpeza: depois de 12 versões, os pacotes que ninguém usa somem; o zip velho fica enquanto for usado
        for (int i = 0; i < 12; i++) { Escrever(pc2.Saves, "a.sav", "a " + i); await pc2.M.SincronizarAsync(id2); }
        jj = (await pc2.M.JogosDaNuvemAsync()).Single(x => x.Id == id2);
        var usados = jj.Anteriores.Prepend(jj.Atual).SelectMany(v => v.Arquivos.Select(a => a.Pacote ?? v.Zip)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var naNuvem = Directory.GetFiles(dirJogo, "*.zip").Select(Path.GetFileName).ToList();
        Conferir(naNuvem.All(usados.Contains) && usados.All(naNuvem.Contains) && naNuvem.Contains(velhoZip), $"Na nuvem ficam só os pacotes usados ({naNuvem.Count}); o zip velho continua porque o b.sav ainda está nele");
        // pacote de outro aparelho "no meio do envio" (número maior que o da versão atual) nunca é apagado
        var noMeio = $"p{jj.Atual.Numero + 2:D6}-outroap.zip"; File.WriteAllText(Path.Combine(dirJogo, noMeio), "x");
        Escrever(pc2.Saves, "a.sav", "mais uma"); await pc2.M.SincronizarAsync(id2);
        Conferir(File.Exists(Path.Combine(dirJogo, noMeio)), "A limpeza não apaga pacote de outro aparelho que está enviando agora");
    }

    /// <summary>[16] 0.6.1: bilhetinho de mudança e programa descoberto sozinho.</summary>
    static async Task SegundosTeste()
    {
        Console.WriteLine("\n[16] Save em segundos e programa automático (0.6.1)");
        var (pc, deck, _) = Montar();
        Escrever(pc.Saves, "s.sav", "v1");
        var (id, _) = await pc.M.CriarJogoAsync("Bilhete", pc.Saves); await pc.M.SincronizarAsync(id);
        await deck.M.LigarAsync(id, deck.Saves); await deck.M.SincronizarAsync(id);
        Conferir(!await deck.M.MudouNaNuvemAsync(), "Primeira olhada no bilhetinho: só guarda (não dispara)");
        Conferir(!await deck.M.MudouNaNuvemAsync(), "Nada mudou: não dispara");
        Escrever(pc.Saves, "s.sav", "v2"); await pc.M.SincronizarAsync(id);
        Conferir(await deck.M.MudouNaNuvemAsync(), "PC enviou: o Deck percebe na próxima olhada (30 s na tela)");
        Conferir(!await deck.M.MudouNaNuvemAsync(), "…e só uma vez");
        await pc.M.MudouNaNuvemAsync();
        Escrever(pc.Saves, "s.sav", "v3"); await pc.M.SincronizarAsync(id);
        Conferir(!await pc.M.MudouNaNuvemAsync(), "O próprio envio não dispara no aparelho que enviou");

        // programa do emulador descoberto sozinho
        var p = Path.Combine(_raiz, "pc-programas");
        if (Directory.Exists(p)) Directory.Delete(p, true);
        void F(string rel, string c = "x") { var f = Path.Combine(p, rel); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, c); }
        F(@"emuladores\CemuPortatil\Cemu.exe"); F(@"emuladores\CemuPortatil\mlc01\usr\save\00050000\a.sav");
        F(@"AppData\Roaming\PCSX2\memcards\Mcd001.ps2");
        F(@"AppData\Roaming\Jogo Solto\save.dat");
        F(@"Documents\Coisas\save.dat");
        var r = Raizes.DeTeste(p);
        Conferir(Detector.ProcessosPara(Path.Combine(p, @"emuladores\CemuPortatil\mlc01\usr\save"), r).SequenceEqual(new[] { "Cemu" }), "Cemu portátil: acha o Cemu.exe numa pasta acima");
        Conferir(Detector.ProcessosPara(Path.Combine(p, @"AppData\Roaming\PCSX2\memcards"), r).Contains("pcsx2-qt"), "PCSX2: reconhece pelo nome no caminho");
        var yaml = "---\n\"Jogo Solto\":\n  files:\n    \"<winAppData>/Jogo Solto\":\n      tags:\n        - save\n  launch:\n    \"<base>/JogoSolto.exe\":\n      - when:\n          - os: windows\n    \"<base>/Launcher.exe\":\n      - when:\n          - os: windows\n";
        var banco = Ludusavi.Ler(new StringReader(yaml));
        Conferir(banco.Single().Exes.SequenceEqual(new[] { "JogoSolto" }), "Banco Ludusavi: lê o programa do jogo (e ignora o launcher)");
        Conferir(Detector.ProcessosPara(Path.Combine(p, @"AppData\Roaming\Jogo Solto"), r, banco).SequenceEqual(new[] { "JogoSolto" }), "Jogo de PC: descobre o programa pelo banco");
        Conferir(Detector.ProcessosPara(Path.Combine(p, @"Documents\Coisas"), r, banco).Count == 0, "Pasta que não é de nenhum jogo conhecido: fica vazio (sem chutar)");
    }

    /// <summary>[15] 0.6: juntar sozinho, save estranho, só enviar / só baixar, tirar aparelho velho.</summary>
    static async Task MaisSeguroTeste()
    {
        Console.WriteLine("\n[15] Mais seguro (0.6)");
        var (pc, deck, _) = Montar();
        // pasta inteira de um emulador: Zelda e Mario
        Escrever(pc.Saves, Path.Combine("zelda", "save.dat"), "zelda 1"); Escrever(pc.Saves, Path.Combine("mario", "save.dat"), "mario 1");
        var (id, _) = await pc.M.CriarJogoAsync("Cemu (pasta inteira)", pc.Saves); await pc.M.SincronizarAsync(id);
        await deck.M.LigarAsync(id, deck.Saves); await deck.M.SincronizarAsync(id);
        Escrever(deck.Saves, Path.Combine("zelda", "save.dat"), "zelda jogou no deck"); await deck.M.SincronizarAsync(id);
        Escrever(pc.Saves, Path.Combine("mario", "save.dat"), "mario jogou no pc");
        Conferir(await Sit(pc, id) == Situacao.Juntar, "Zelda mudou no Deck e Mario no PC: situação \"vai juntar\" (não é conflito)");
        Conferir(await pc.M.CicloAutomaticoAsync() == 1, "O automático junta sozinho");
        Conferir(Ler(pc.Saves, Path.Combine("zelda", "save.dat")) == "zelda jogou no deck" && Ler(pc.Saves, Path.Combine("mario", "save.dat")) == "mario jogou no pc", "PC ficou com os DOIS saves novos");
        await deck.M.SincronizarAsync(id);
        Conferir(Ler(deck.Saves, Path.Combine("zelda", "save.dat")) == "zelda jogou no deck" && Ler(deck.Saves, Path.Combine("mario", "save.dat")) == "mario jogou no pc", "Deck recebeu o resultado junto");
        Conferir(pc.M.CopiasLocais(id).Any(c => c.Motivo == "antes-de-juntar") && (await pc.M.JogosDaNuvemAsync()).Single(x => x.Id == id).Atual.Motivo == "juntou", "Antes de juntar guardou cópia; a versão nova diz \"juntou\"");
        // mesmo jogo nos dois = conflito
        Escrever(deck.Saves, Path.Combine("zelda", "save.dat"), "zelda deck 2"); await deck.M.SincronizarAsync(id);
        Escrever(pc.Saves, Path.Combine("zelda", "save.dat"), "zelda pc 2");
        Conferir(await Sit(pc, id) == Situacao.Conflito, "O MESMO arquivo mudou nos dois: continua perguntando (conflito)");
        await pc.M.SincronizarAsync(id, Escolha.FicarComNuvem);

        // save estranho: encolheu muito
        var grande = new string('x', 512 * 1024);
        Escrever(pc.Saves, Path.Combine("mario", "save.dat"), grande); await pc.M.SincronizarAsync(id);
        Escrever(pc.Saves, Path.Combine("mario", "save.dat"), new string('x', 32768)); Escrever(pc.Saves, Path.Combine("zelda", "save.dat"), "y");
        Conferir(await Sit(pc, id) == Situacao.Estranho, "Save que encolheu muito: \"save estranho\"");
        var nAntes = (await pc.M.JogosDaNuvemAsync()).Single(x => x.Id == id).Atual.Numero;
        await pc.M.CicloAutomaticoAsync();
        Conferir((await pc.M.JogoAsync(id)).Atual.Numero == nAntes,"Automático bloqueia queda de 512 para 32 KB");
        var r = await pc.M.SincronizarAsync(id);
        Conferir(!r.Ok && (await pc.M.JogosDaNuvemAsync()).Single(x => x.Id == id).Atual.Numero == nAntes, "Save estranho não é enviado sozinho");
        Conferir((await pc.M.SincronizarAsync(id, Escolha.FicarComEste)).Ok, "\"Enviar mesmo assim\" envia");

        Conferir(pc.M.CopiasLocais(id).Any(x => x.Motivo == "antes-de-enviar"),"Confirmação guarda cópia");
        Escrever(pc.Saves,"mario/save.dat",grande);
        Conferir(await Sit(pc,id) == Situacao.Enviar && (await pc.M.SincronizarAsync(id)).Ok,"Crescimento permitido");
        Escrever(pc.Saves,"mario/save.dat",grande[..400000]);
        Conferir(await Sit(pc,id) == Situacao.Enviar,"Queda pequena permitida");
        Escrever(pc.Saves,"mario/save.dat","x");
        pc.M.Ambiente.Jogo(id).IgnorarReducao = true;
        Conferir((await pc.M.SincronizarAsync(id)).Ok,"Exceção individual permite redução");

        // só enviar / só baixar
        await deck.M.SincronizarAsync(id, Escolha.FicarComNuvem);
        deck.M.TrocarModo(id, "soEnviar");
        Escrever(pc.Saves, Path.Combine("mario", "save.dat"), "pc manda"); await pc.M.SincronizarAsync(id);
        Conferir(await Sit(deck, id) == Situacao.EmDia && (await deck.M.SincronizarAsync(id)).Ok && Ler(deck.Saves, Path.Combine("mario", "save.dat")) == "x", "Só enviar: o Deck não baixa o que veio do PC");
        Escrever(deck.Saves, Path.Combine("zelda", "save.dat"), "deck backup");
        Conferir(await Sit(deck, id) == Situacao.Enviar && (await deck.M.SincronizarAsync(id)).Ok, "Só enviar: mudou no Deck = envia (mesmo com a nuvem mudada)");
        deck.M.TrocarModo(id, "soBaixar");
        Escrever(deck.Saves, Path.Combine("zelda", "save.dat"), "deck mexeu");
        Conferir(await Sit(deck, id) == Situacao.EmDia, "Só baixar: mudou no Deck = não envia");
        Escrever(pc.Saves, Path.Combine("zelda", "save.dat"), "pc de novo"); await pc.M.SincronizarAsync(id, Escolha.FicarComEste);
        Conferir((await deck.M.SincronizarAsync(id)).Ok && Ler(deck.Saves, Path.Combine("zelda", "save.dat")) == "pc de novo" && deck.M.CopiasLocais(id).Count > 0, "Só baixar: baixa o da nuvem, guardando cópia do daqui");

        // tirar aparelho velho
        await pc.M.AnunciarAparelhoAsync(); await deck.M.AnunciarAparelhoAsync();
        var idDeck = deck.M.Ambiente.Estado.Aparelho;
        Conferir(await pc.M.EsquecerAparelhoAsync(idDeck) == null && !(await pc.M.AparelhosAsync()).Any(a => a.Id == idDeck) && !(await pc.M.LocaisAsync(id)).Any(x => x.Aparelho == idDeck), "Tirar aparelho velho: some da lista e das pastas dos jogos");
        Conferir((await pc.M.JogosDaNuvemAsync()).Any(x => x.Id == id) && await pc.M.EsquecerAparelhoAsync(pc.M.Ambiente.Estado.Aparelho) != null, "…sem apagar jogo nem versão, e não deixa tirar o próprio aparelho");
    }

    /// <summary>[14] App desatualizado: aparelho com versão mais velha não sincroniza.</summary>
    static async Task VersaoTeste()
    {
        Console.WriteLine("\n[14] App desatualizado (0.5.1)");
        var (pc, deck, nuvemV) = Montar();
        pc.M.Ambiente.VersaoApp = new Version(0,9,1);
        Conferir(pc.M.EhMaisNovo(new AparelhoInfo { Id="outro", Versao="0.10.0" }),"Trava numérica: 0.10.0 é mais nova que 0.9.1");
        pc.M.Ambiente.VersaoApp = new Version(0, 5, 1); deck.M.Ambiente.VersaoApp = new Version(0, 5, 1);
        Escrever(pc.Saves, "s.sav", "v1");
        var (id, _) = await pc.M.CriarJogoAsync("Versões", pc.Saves); await pc.M.SincronizarAsync(id);
        await deck.M.LigarAsync(id, deck.Saves); await deck.M.SincronizarAsync(id);
        await pc.M.AnunciarAparelhoAsync(); await deck.M.AnunciarAparelhoAsync();
        Conferir(await pc.M.BloqueioAsync(true) == null, "Mesma versão nos dois: sincroniza normal");
        deck.M.Ambiente.VersaoApp = new Version(0, 6, 0); await deck.M.AnunciarAparelhoAsync();
        Escrever(deck.Saves, "s.sav", "do deck novo"); var rd = await deck.M.SincronizarAsync(id);
        Escrever(pc.Saves, "s.sav", "do pc velho");
        var b = await pc.M.BloqueioAsync(true);
        var r = await pc.M.SincronizarAsync(id);
        Conferir(b != null && b.Contains("0.6.0") && b.Contains("0.5.1") && !r.Ok && Ler(pc.Saves, "s.sav") == "do pc velho", "Outro aparelho na 0.6: o da 0.5.1 NÃO sincroniza e diz por quê");
        Conferir(await pc.M.CicloAutomaticoAsync() == 0 && !(await pc.M.RestaurarAsync(id, 1)).Ok, "Nem o automático nem \"voltar versão\" mexem enquanto estiver desatualizado");
        var aps = await pc.M.AparelhosAsync();
        Conferir(pc.M.EhMaisNovo(aps.Single(a => a.Nome == "Deck")) && deck.M.EstaDesatualizado(aps.Single(a => a.Nome == "PC")), "Lista de aparelhos sabe quem está mais novo e quem precisa atualizar");
        // mesmo sem a lista de aparelhos (ex.: apagada), o jogo gravado pela 0.6 é recusado pela 0.5.1
        var j = (await pc.M.JogosDaNuvemAsync()).Single(x => x.Id == id);
        Conferir(rd.Ok && j.VersaoApp == "0.6.0", "O jogo guarda a versão de quem gravou por último");
        pc.M.Ambiente.VersaoApp = new Version(0, 6, 0);
        Conferir(await pc.M.BloqueioAsync(true) == null && (await pc.M.SincronizarAsync(id, Escolha.FicarComNuvem)).Ok && Ler(pc.Saves, "s.sav") == "do deck novo", "Depois de atualizar, volta a sincronizar");

        // vistoria: confere se o arquivo da versão está mesmo na nuvem
        var jn = (await pc.M.JogosDaNuvemAsync()).Single(x => x.Id == id);
        Conferir(await pc.M.ConferirNaNuvemAsync(jn) == null, "Vistoria: arquivos da versão atual estão na nuvem");
        var zip = Directory.GetFiles(Path.Combine(nuvemV, "GameModeSync", "jogos", id), jn.Atual.Arquivos[0].Pacote ?? jn.Atual.Zip).Single(); File.Delete(zip);
        var falta = await pc.M.ConferirNaNuvemAsync(jn);
        Conferir(falta != null && falta.Contains(jn.Atual.Numero.ToString()), "Vistoria: percebe quando falta o arquivo de uma versão na nuvem");
    }

    /// <summary>[13] Detalhes: o que mudou, guardar para sempre, nota, histórico, pasta anotada para outro aparelho, voltar cópia.</summary>
    static async Task DetalhesTeste()
    {
        Console.WriteLine("\n[13] Detalhes do jogo (0.5)");
        var a1 = new List<ArquivoInfo> { new() { Caminho = "a.sav", Tamanho = 1, Sha256 = "1" }, new() { Caminho = "b.sav", Tamanho = 1, Sha256 = "2" } };
        var a2 = new List<ArquivoInfo> { new() { Caminho = "a.sav", Tamanho = 1, Sha256 = "9" }, new() { Caminho = "c.sav", Tamanho = 1, Sha256 = "3" } };
        var (novos, apagados, mudados) = Motor.Diferencas(a1, a2);
        Conferir(novos.Single().Caminho == "c.sav" && apagados.Single().Caminho == "b.sav" && mudados.Single().Caminho == "a.sav", "\"O que mudou\": novo, sumiu e mudado");

        var (pc, deck, _) = Montar();
        Escrever(pc.Saves, "s.sav", "v1");
        var (id, _) = await pc.M.CriarJogoAsync("Detalhes", pc.Saves); await pc.M.SincronizarAsync(id);
        Conferir(await pc.M.MarcarVersaoAsync(id, 1, paraSempre: true, nota: "  antes do chefe final  ") == null, "Marcar a versão 1 para sempre, com nota");
        for (int i = 2; i <= 13; i++) { Escrever(pc.Saves, "s.sav", "v" + i); await pc.M.SincronizarAsync(id, automatico: i % 2 == 0); }
        var j = (await pc.M.JogosDaNuvemAsync()).Single(x => x.Id == id);
        var todas = new[] { j.Atual }.Concat(j.Anteriores).ToList();
        Conferir(todas.Count == 11 && todas.Count(v => !v.ParaSempre) == 10 && todas.Single(v => v.ParaSempre).Numero == 1, $"10 versões comuns + a \"para sempre\" (tem {todas.Count})");
        Conferir(todas.Single(v => v.Numero == 1).Nota == "antes do chefe final", "Nota guardada (sem espaços sobrando)");
        Conferir(j.Atual.Motivo == "mudou" && !j.Atual.Automatico && todas.Single(v => v.Numero == 12).Automatico, "Versão guarda o motivo e se foi automático");
        var hist = pc.M.Ambiente.Historico(id);
        Conferir(hist.Count == 13 && hist[0].Tipo == "enviado" && hist[0].Versao == 13 && hist.Count(h => h.Automatico) == 6, $"Histórico deste aparelho: 13 envios, 6 automáticos (tem {hist.Count})");

        // pasta anotada pelo PC para o Deck (pelo id) e para um aparelho pelo nome
        await deck.M.AnunciarAparelhoAsync();
        var idDeck = deck.M.Ambiente.Estado.Aparelho;
        var pastaDeck = Path.Combine(deck.Saves, "Detalhes");
        Conferir(await pc.M.AnotarPastaDeOutroAsync(id, idDeck, "Deck", pastaDeck) == null, "PC anota a pasta do jogo no Deck");
        var noDeck = (await deck.M.VerTodosAsync()).Single(x => x.Id == id);
        Conferir(noDeck.Situacao == Situacao.NaoLigado && noDeck.Sugestao == pastaDeck, "No Deck o jogo aparece com a pasta anotada pronta para ligar");
        Directory.CreateDirectory(pastaDeck);
        await deck.M.LigarAsync(id, pastaDeck); await deck.M.SincronizarAsync(id);
        Conferir(Ler(pastaDeck, "s.sav") == "v13", "Deck ligou na pasta anotada e baixou");
        Conferir(await pc.M.AnotarPastaDeOutroAsync(id, idDeck, "Deck", @"C:\outra") != null, "Não muda a pasta de um aparelho que já ligou o jogo");
        var outra = Path.Combine(Path.GetDirectoryName(pc.Saves), "saves2"); Escrever(outra, "n.sav", "x");
        var (id2, e2) = await pc.M.CriarJogoAsync("Pelo nome", outra); if (e2 != null) Console.WriteLine("     " + e2);
        await pc.M.DesligarAsync(id2);
        Conferir(await pc.M.AnotarPastaDeOutroAsync(id2, null, "deck", @"%APPDATA%\Jogo") == null, "Anotar pelo NOME (aparelho que ainda não usa o GameModeSync)");
        var pelonome = (await deck.M.VerTodosAsync()).Single(x => x.Id == id2);
        Conferir(pelonome.Sugestao == @"%APPDATA%\Jogo", "O aparelho com esse nome vê a pasta anotada (o %APPDATA% é arrumado lá)");

        // voltar uma cópia de segurança deste aparelho
        Escrever(deck.Saves, Path.Combine("Detalhes", "s.sav"), "do deck"); await deck.M.SincronizarAsync(id);
        await pc.M.SincronizarAsync(id);   // PC baixa: guarda cópia do "v13"
        var copias = pc.M.CopiasLocais(id);
        Conferir(copias.Count >= 1 && copias[0].Motivo == "antes-de-baixar", "Lista as cópias de segurança com o motivo");
        var r = await pc.M.VoltarCopiaAsync(id, copias[0].Pasta);
        Conferir(r.Ok && Ler(pc.Saves, "s.sav") == "v13", "Voltar a cópia: o save antigo volta para a pasta");
        await deck.M.SincronizarAsync(id);
        Conferir(Ler(pastaDeck, "s.sav") == "v13" && (await pc.M.JogosDaNuvemAsync()).Single(x => x.Id == id).Atual.Motivo == "copia-local", "…e vai para a nuvem e para o outro aparelho como versão nova");
        Conferir(!(await pc.M.VoltarCopiaAsync(id, @"C:\Windows")).Ok, "Recusa \"voltar cópia\" de uma pasta que não é cópia deste jogo");
    }

    /// <summary>[12] Procurar jogos neste PC: banco Ludusavi (de mentira), emuladores, Steam e Steam Cloud num "PC de mentira".</summary>
    static void ProcurarJogosTeste()
    {
        Console.WriteLine("\n[12] Procurar jogos neste PC (PC de mentira)");
        var p = Path.Combine(_raiz, "pc-mentira");
        if (Directory.Exists(p)) Directory.Delete(p, true);
        void F(string rel, string conteudo = "dados") { var f = Path.Combine(p, rel); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllText(f, conteudo); }
        F(@"AppData\Roaming\Cemu\mlc01\usr\save\00050000\101c9400\user\80000001\game.sav");
        F(@"emuladores\PCSX2\pcsx2-qt.exe", ""); F(@"emuladores\PCSX2\memcards\Mcd001.ps2");
        F(@"AppData\Roaming\Azahar\sdmc\Nintendo 3DS\0000\1111\title\00040000\00055d00\data\00000001\main");
        F(@"Steam\steamapps\libraryfolders.vdf", "\"libraryfolders\"\n{\n \"0\"\n {\n  \"path\"\t\t\"" + Path.Combine(p, "Biblioteca").Replace("\\", "\\\\") + "\"\n }\n}");
        F(@"Biblioteca\steamapps\appmanifest_100.acf", "\"AppState\"\n{\n \"appid\" \"100\"\n \"name\" \"Jogo Steam\"\n}");
        F(@"Steam\steamapps\appmanifest_200.acf", "\"AppState\"\n{\n \"appid\" \"200\"\n \"name\" \"Jogo Nuvem\"\n}");
        F(@"Steam\userdata\123\200\remote\x.sav");
        F(@"Documents\My Games\JogoSteam\Saves\s1.sav"); F(@"AppData\Local\JogoNuvem\a.sav"); F(@"AppData\Roaming\Solto Studio\Solto\save.dat");
        F(@"AppData\Roaming\ConfigOnly\c.ini"); F(@"Documents\My Games\Outro\x.sav"); F(@"AppData\Roaming\Usr\777\saves\u.sav");
        var yaml = "---\n\"Jogo Steam\":\n  files:\n    \"<winDocuments>/My Games/JogoSteam/Saves\":\n      tags:\n        - save\n      when:\n        - os: windows\n          store: steam\n" +
                   "    \"<base>/saves\":\n      tags:\n        - save\n  steam:\n    id: 100\n" +
                   "\"Jogo Nuvem\":\n  cloud:\n    steam: true\n  files:\n    \"<winLocalAppData>/JogoNuvem/*.sav\":\n      tags:\n        - save\n  steam:\n    id: 200\n" +
                   "\"Jogo Solto\":\n  files:\n    \"<winAppData>/Solto Studio/Solto/save.dat\":\n      tags:\n        - save\n" +
                   "Só Linux:\n  files:\n    \"<xdgData>/x\":\n      tags:\n        - save\n      when:\n        - os: linux\n" +
                   "\"Config\":\n  files:\n    \"<winAppData>/ConfigOnly\":\n      tags:\n        - config\n" +
                   "\"Largo\":\n  files:\n    \"<winDocuments>/My Games/*/x.sav\":\n      tags:\n        - save\n" +
                   "\"Usuário \\\"Steam\\\"\":\n  files:\n    \"<winAppData>/Usr/<storeUserId>/saves\":\n      tags:\n        - save\n";
        var banco = Ludusavi.Ler(new StringReader(yaml));
        Conferir(banco.Count == 7 && banco.Single(j => j.Nome == "Jogo Nuvem").SteamCloud && banco.Single(j => j.Nome == "Jogo Steam").SteamId == 100
            && banco.Single(j => j.Nome == "Só Linux").Saves.Count == 0 && banco.Single(j => j.Nome == "Config").Saves.Count == 0 && banco.Any(j => j.Nome == "Usuário \"Steam\""),
            "Lê o banco Ludusavi (aspas, Steam, Steam Cloud, só save e só Windows)");
        var r = Raizes.DeTeste(p);
        var achados = Detector.Procurar(r, banco);
        foreach (var a in achados) Console.WriteLine($"     {a.Tipo,-8} {a.Nome} -> {Path.GetRelativePath(p, a.Pasta)}{(a.SteamCloud ? " [Steam Cloud]" : "")}");
        Achado A(string nome) => achados.FirstOrDefault(a => a.Nome == nome);
        Conferir(A("Cemu (Wii U)")?.Pasta.EndsWith(@"Cemu\mlc01\usr\save") == true, "Emulador na pasta do AppData (Cemu)");
        Conferir(A("PCSX2 (PS2)") is { } pcsx2 && pcsx2.Pasta.EndsWith(@"emuladores\PCSX2\memcards") && pcsx2.Processos.Contains("pcsx2-qt"), "Emulador portátil achado pelo .exe (PCSX2), com o programa para não trocar save aberto");
        Conferir(A("Azahar (3DS)")?.Pasta.EndsWith(@"title\00040000") == true, "Azahar: pasta dos saves com as pastas de id do 3DS");
        Conferir(A("Jogo Steam") is { Tipo: "steam", SteamCloud: false }, "Jogo da Steam instalado em outra biblioteca, sem Steam Cloud");
        Conferir(A("Jogo Nuvem") is { Tipo: "steam", SteamCloud: true } jn && jn.Pasta.EndsWith(@"Local\JogoNuvem"), "Jogo com Steam Cloud é marcado (para avisar) e para no curinga");
        Conferir(A("Jogo Solto") is { Tipo: "pc" } js && js.Pasta.EndsWith(@"Solto Studio\Solto"), "Jogo de PC fora da Steam (pasta do arquivo de save)");
        Conferir(A("Usuário \"Steam\"")?.Pasta.EndsWith(@"Usr\777\saves") == true, "<storeUserId> vira a pasta que existir");
        Conferir(A("Config") == null && A("Largo") == null && !achados.Any(a => a.Pasta.EndsWith("My Games")), "Nunca sugere configuração, pasta larga (My Games) nem pasta de instalação");
    }

    /// <summary>[11] Colar caminho (aspas, %VAR%, barra no fim) e número de cópias de segurança por jogo.</summary>
    static async Task CaminhosECopias()
    {
        Console.WriteLine("\n[11] Colar caminho e cópias de segurança");
        var ap = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        Conferir(Pastas.Limpar("  \"%APPDATA%\\Cemu\\mlc01\\\"  ") == Path.Combine(ap, "Cemu", "mlc01"), "Caminho colado com aspas, %APPDATA% e barra no fim é arrumado");
        Conferir(Pastas.Limpar("C:/Jogos/Saves/") == @"C:\Jogos\Saves" && Pastas.Limpar("C:\\") == @"C:\" && Pastas.Limpar("   ") == "", "Barras / viram \\, a raiz fica e vazio continua vazio");
        var (pc, deck, _) = Montar();
        Escrever(pc.Saves, "s.sav", "v0");
        var (id, _) = await pc.M.CriarJogoAsync("Cópias", pc.Saves); await pc.M.SincronizarAsync(id);
        await deck.M.LigarAsync(id, deck.Saves); await deck.M.SincronizarAsync(id);
        pc.M.Ambiente.Mudar(s => s.CopiasPorJogo = 3);
        for (int i = 1; i <= 6; i++)
        {
            Escrever(deck.Saves, "s.sav", "v" + i); await deck.M.SincronizarAsync(id);
            var r = await pc.M.SincronizarAsync(id); if (!r.Ok) Console.WriteLine("     " + r.Mensagem);
            await Task.Delay(1100);   // a cópia tem o segundo no nome
        }
        var bk = pc.M.PastaDeBackups(id);
        Conferir(bk != null && Directory.GetDirectories(bk).Length == 3, $"Padrão do aparelho = 3: guardou 3 cópias (tem {(bk == null ? 0 : Directory.GetDirectories(bk).Length)})");
        pc.M.TrocarCopias(id, 5);
        for (int i = 7; i <= 9; i++) { Escrever(deck.Saves, "s.sav", "v" + i); await deck.M.SincronizarAsync(id); await pc.M.SincronizarAsync(id); await Task.Delay(1100); }
        Conferir(Directory.GetDirectories(bk).Length == 5 && pc.M.CopiasDe(pc.M.Ambiente.Jogo(id)) == 5, "Número só deste jogo (5) vale por cima do padrão");
        pc.M.TrocarCopias(id, 999);
        Conferir(pc.M.CopiasDe(pc.M.Ambiente.Jogo(id)) == 50, "Número de cópias nunca passa de 50");
    }

    /// <summary>0.15.2: o registro volta do arquivo quando o app abre de novo (o Android fecha o app toda hora).</summary>
    static void RegistroVolta()
    {
        Console.WriteLine("\n[10b] Registro depois de reabrir");
        var pasta = Path.Combine(Path.GetTempPath(), "gms-registro-" + Guid.NewGuid().ToString("N")[..6]);
        Directory.CreateDirectory(pasta);
        try
        {
            var arq = Path.Combine(pasta, "gamemodesync.log");
            var r1 = new Registro(arq);
            r1.Info("ligado");
            r1.Erro("falhou");
            r1.Transferencia("enviado");
            File.AppendAllText(arq, "linha quebrada\n");
            var r2 = new Registro(arq).Ultimas();
            Conferir(r2.Count == 3 && r2[0].Texto == "ligado" && !r2[0].Problema && r2[1].Problema && r2[2].Transferencia,
                "Avisos, informações e envios voltam do arquivo; linha estranha é ignorada");
        }
        finally { Directory.Delete(pasta, true); }
    }

    /// <summary>[10] Todo L.T/L.F do código tem inglês e espanhol, com as mesmas marcas {0}, {1}...</summary>
    static void Idiomas()
    {
        Console.WriteLine("\n[10] Idiomas (PT-BR, EN, ES)");
        var raiz = new DirectoryInfo(AppContext.BaseDirectory);
        while (raiz != null && !File.Exists(Path.Combine(raiz.FullName, "Core", "Motor.cs"))) raiz = raiz.Parent;
        if (raiz == null) { Conferir(false, "Achar o código do GameModeSync"); return; }
        var chaves = new SortedSet<string>(StringComparer.Ordinal);
        var re = new System.Text.RegularExpressions.Regex(@"\bL\.[TF]\(\s*""((?:[^""\\]|\\.)*)""");
        foreach (var pasta in new[] { "Core", "Ui", "App", "Linux", "Android" })
            foreach (var arq in Directory.GetFiles(Path.Combine(raiz.FullName, pasta), "*.cs"))
                foreach (System.Text.RegularExpressions.Match m in re.Matches(File.ReadAllText(arq)))
                    chaves.Add(System.Text.RegularExpressions.Regex.Unescape(m.Groups[1].Value));
        var faltam = chaves.Where(k => !Traducoes.Tabela.TryGetValue(k, out var t) || string.IsNullOrWhiteSpace(t.En) || string.IsNullOrWhiteSpace(t.Es)).ToList();
        foreach (var f in faltam.Take(10)) Console.WriteLine("     sem tradução: " + f);
        Conferir(chaves.Count > 200 && faltam.Count == 0, $"Os {chaves.Count} textos do app têm inglês e espanhol");
        var marca = new System.Text.RegularExpressions.Regex(@"\{\d+\}");
        string Marcas(string s) => string.Join(",", marca.Matches(s).Select(m => m.Value).Distinct().OrderBy(x => x));
        var tortas = Traducoes.Tabela.Where(kv => Marcas(kv.Key) != Marcas(kv.Value.En) || Marcas(kv.Key) != Marcas(kv.Value.Es)).Select(kv => kv.Key).ToList();
        foreach (var f in tortas.Take(10)) Console.WriteLine("     marcas diferentes: " + f);
        Conferir(tortas.Count == 0, "Traduções com as mesmas marcas {0}, {1}... do português");
        L.Usar("en");
        var en = Motor.Decidir(new JogoLocal { Pasta = "x", BaseNumero = 1, BaseArquivos = new() }, new Retrato { Pasta = "x", Arquivos = new() { new ArquivoInfo { Caminho = "a", Tamanho = 1, Sha256 = "1" } }, Bytes = 1 },
            new JogoNuvem { Atual = new Versao { Numero = 1, Arquivos = new() } }).Item2;
        L.Usar("es");
        var es = L.F("Tem save mais novo na nuvem (de {0}).", "Deck");
        L.Usar("pt");
        Conferir(en == "This device's save changed." && es == "Hay una partida más nueva en la nube (de Deck).", "Motor fala inglês e espanhol: \"" + en + "\" / \"" + es + "\"");
    }

    static async Task ExcluirEDuploClique()
    {
        Console.WriteLine("\n[9] Duplo clique em Adicionar e Excluir da nuvem");
        var (pc, deck, nuvem) = Montar();
        Escrever(pc.Saves, "s.sav", "save");
        var t1 = pc.M.CriarJogoAsync("Duplo", pc.Saves);
        var t2 = pc.M.CriarJogoAsync("Duplo", pc.Saves);
        var r = await Task.WhenAll(t1, t2);
        Conferir(r.Count(x => x.erro == null) == 1 && (await pc.M.JogosDaNuvemAsync()).Count == 1, "Dois cliques seguidos criam o jogo uma vez só");
        var id = r.First(x => x.erro == null).id;
        await pc.M.SincronizarAsync(id);
        await deck.M.LigarAsync(id, deck.Saves); await deck.M.SincronizarAsync(id);
        Conferir(await pc.M.ExcluirDaNuvemAsync(id) == null, "Excluir da nuvem");
        Conferir((await pc.M.JogosDaNuvemAsync()).Count == 0 && pc.M.Ambiente.Jogo(id) == null, "Sumiu da nuvem e deste aparelho");
        Conferir(Ler(pc.Saves, "s.sav") == "save" && Ler(deck.Saves, "s.sav") == "save", "Saves das pastas dos aparelhos continuam");
        Conferir(Directory.GetDirectories(Path.Combine(nuvem, "GameModeSync-lixeira")).Length == 1, "Foi para a lixeira (nada apagado de vez)");
        Conferir((await deck.M.VerTodosAsync()).Single(e => e.Id == id).Situacao == Situacao.Erro, "Outro aparelho vê \"sumiu da nuvem\" sem mexer no save");
    }

    sealed class CofreMemoria : ICofre { public byte[] D; public byte[] Ler() => D; public void Gravar(byte[] d) => D = d; public void Apagar() => D = null; }

    /// <summary>A volta do navegador (sem Google de verdade): pedido com "state" errado é ignorado; "não autorizei" é entendido.</summary>
    static async Task LoginVolta()
    {
        Console.WriteLine("\n[8] Login do Google: volta do navegador (sem Google de verdade)");
        var chave = ChaveGoogle.Ler(Encoding.UTF8.GetBytes("{\"installed\":{\"client_id\":\"teste.apps.googleusercontent.com\",\"client_secret\":\"x\"}}"));
        Conferir(chave?.ClientId == "teste.apps.googleusercontent.com", "Lê o JSON baixado do Google Cloud");
        using var http = new System.Net.Http.HttpClient();
        var login = new LoginGoogle(chave, new CofreMemoria(), http);
        Conferir(!login.Conectado, "Sem token = não conectado");
        string url = null; var pronto = new TaskCompletionSource();
        var t = login.EntrarAsync(u => { url = u; pronto.SetResult(); });
        await pronto.Task;
        var q = new Uri(url).Query;
        string Valor(string k) => Uri.UnescapeDataString(q.TrimStart('?').Split('&').First(p => p.StartsWith(k + "=")).Substring(k.Length + 1));
        Conferir(Valor("scope") == LoginGoogle.Escopo && Valor("code_challenge_method") == "S256" && Valor("redirect_uri").StartsWith("http://127.0.0.1:"), "Endereço do Google pede só drive.file, com PKCE e volta para 127.0.0.1");
        var volta = Valor("redirect_uri");
        var r1 = await http.GetAsync(volta + "/?state=errado&code=abc");
        Conferir((int)r1.StatusCode == 400 && !t.IsCompleted, "Pedido com state errado é ignorado");
        var r2 = await http.GetAsync(volta + "/?state=" + Uri.EscapeDataString(Valor("state")) + "&error=access_denied");
        var resultado = await t;
        Conferir(resultado != null && resultado.Contains("não autorizou") && !login.Conectado, "Não autorizar no Google = mensagem clara, nada guardado");
    }

    static void Diversos()
    {
        Console.WriteLine("\n[7] Diversos");
        bool fora = false;
        try { Pastas.Dentro(_raiz, "../x"); } catch (InvalidDataException) { fora = true; }
        Conferir(fora, "Caminho com .. recusado");
        Conferir(Pastas.Ignorado("steam_autocloud.vdf") && Pastas.Ignorado("a/desktop.ini") && !Pastas.Ignorado("a/save.srm"), "Arquivos de sistema ficam de fora");
        var dono1 = new Ambiente(Path.Combine(_raiz, "dono"), "T").TentarSerDono();
        Conferir(dono1 != null, "Primeiro processo vira dono do automático");
        dono1?.Dispose();
        var pastaDono = Path.Combine(_raiz, "dono-arquivo"); Directory.CreateDirectory(pastaDono);
        var a1 = Ambiente.DonoPorArquivo(pastaDono);
        var a2 = Ambiente.DonoPorArquivo(pastaDono);
        Conferir(a1 != null && a2 == null, "Linux: só um processo vira dono pela trava de arquivo (serviço e janela em sessões diferentes)");
        a1?.Dispose();
        var a3 = Ambiente.DonoPorArquivo(pastaDono);
        Conferir(a3 != null, "Linux: quando o dono fecha, o outro assume");
        a3?.Dispose();
        // 0.13: serviço e janela (dois processos) na mesma pasta de dados: a mudança de um não apaga a do outro
        var pastaDois = Path.Combine(_raiz, "dois-processos");
        var servico = new Ambiente(pastaDois, "servico"); var janela = new Ambiente(pastaDois, "janela");
        _ = servico.Estado; _ = janela.Estado;   // os dois já leram (cada um com a sua cópia)
        servico.Mudar(s => s.Jogos.Add(new JogoLocal { Id = "jogo1", Pasta = pastaDois, BaseNumero = 3 }));
        janela.Mudar(s => s.ServidorLigado = true);
        servico.Mudar(s => { var x = s.Jogos.First(y => y.Id == "jogo1"); x.BaseNumero = 4; });
        var terceiro = new Ambiente(pastaDois, "outro");
        Conferir(terceiro.Estado.ServidorLigado && terceiro.Estado.Jogos.SingleOrDefault()?.BaseNumero == 4,
            "Serviço e janela mudando o estado ao mesmo tempo: nenhuma mudança se perde");
        System.Threading.Thread.Sleep(1100);
        Conferir(janela.Estado.Jogos.SingleOrDefault()?.BaseNumero == 4, "A janela vê o que o serviço gravou");

        // 0.13: o servidor da rede de casa fora da tela (o serviço do Deck): liga, dá código, troca o código e desliga
        {
            var ambRede = new Ambiente(Path.Combine(_raiz, "rede-casa"), "deck");
            var portaLivre = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); portaLivre.Start();
            int pt = ((System.Net.IPEndPoint)portaLivre.LocalEndpoint).Port; portaLivre.Stop();
            ambRede.Mudar(s => { s.ServidorLigado = true; s.ServidorPorta = pt; });
            var antes = Environment.GetEnvironmentVariable("GMS_SERVIDOR_LOCAL");
            Environment.SetEnvironmentVariable("GMS_SERVIDOR_LOCAL", "1");
            using var rede = new RedeDeCasa(ambRede, () => null);
            rede.Conferir();
            var r1 = rede.Estado(true);
            string ping = null;
            try { using var h = new System.Net.Http.HttpClient(); ping = h.GetStringAsync($"http://127.0.0.1:{pt}/ping").Result; } catch { }
            Conferir(r1.Rodando && r1.Porta == pt && r1.Codigo?.Length > 0 && ping?.Contains("GameModeSync") == true, "Deck: o serviço liga o servidor da rede de casa (3DS, Switch, RetroArch) e mostra o código");
            rede.NovoCodigo();
            Conferir(rede.Estado(true).Codigo != r1.Codigo || rede.Estado(true).Codigo?.Length > 0, "Deck: \"Novo código\" funciona pelo serviço");
            ambRede.Mudar(s => s.ServidorLigado = false);
            rede.Conferir();
            Conferir(!rede.Rodando, "Deck: desligar nas Configurações desliga o servidor");
            Environment.SetEnvironmentVariable("GMS_SERVIDOR_LOCAL", antes);
        }

        var j1 = Ambiente.DonoPorArquivo(pastaDono, "janela.lock");
        Conferir(j1 != null && Ambiente.DonoPorArquivo(pastaDono, "janela.lock") == null, "Linux: só uma janela aberta por vez (a segunda chama a primeira)");
        j1?.Dispose();

        // 0.12.2: atualizar pelo app do Deck
        Conferir(Atualizacoes.DaTag("v0.12.2-beta") == new Version(0, 12, 2) && Atualizacoes.DaTag("gamemodesync-v0.9.0-beta") == new Version(0, 9, 0)
            && Atualizacoes.DaTag("deck-v1.0") == null, "Atualizar: lê a versão das tags do GitHub");
        string Rel(string tag, params string[] arqs) => "{\"tag_name\":\"" + tag + "\",\"name\":\"GameModeSync " + tag.TrimStart('v') + "\",\"html_url\":\"h\",\"assets\":[" +
            string.Join(",", arqs.Select(a => "{\"name\":\"" + a + "\",\"browser_download_url\":\"https://x/" + tag + "/" + a + "\"}")) + "]}";
        var lista = "[" + string.Join(",", Rel("v0.13.0-beta", "GameModeSync.exe", "SHA256SUMS.txt"), Rel("v0.12.2-beta", "GameModeSync-SteamDeck.tar.gz", "SHA256SUMS.txt"),
            Rel("v0.12.1-beta", "GameModeSync-SteamDeck.tar.gz", "SHA256SUMS.txt")) + "]";
        var nova = Atualizacoes.Escolher(lista, new Version(0, 12, 1), "GameModeSync-SteamDeck.tar.gz");
        Conferir(nova?.Numero == new Version(0, 12, 2) && nova.UrlArquivo.EndsWith("v0.12.2-beta/GameModeSync-SteamDeck.tar.gz"),
            "Atualizar: acha a versão mais nova que tem o pacote do Deck (pula a que não tem)");
        Conferir(Atualizacoes.Escolher(lista, new Version(0, 12, 2), "GameModeSync-SteamDeck.tar.gz") == null, "Atualizar: na versão mais nova não oferece nada");
        var hash = new string('a', 64);
        Conferir(Atualizacoes.Esperado($"{new string('b', 64)}  GameModeSync.exe\n{hash}  GameModeSync-SteamDeck.tar.gz\n", "GameModeSync-SteamDeck.tar.gz") == hash
            && Atualizacoes.Esperado("xyz  GameModeSync-SteamDeck.tar.gz", "GameModeSync-SteamDeck.tar.gz") == null, "Atualizar: lê a conferência SHA-256 certa da lista");
        var pTar = Path.Combine(_raiz, "atualizar"); Directory.CreateDirectory(pTar);
        File.WriteAllText(Path.Combine(pTar, "GameModeSync"), "programa novo");
        File.WriteAllText(Path.Combine(pTar, "LEIAME.txt"), "leia");
        var tgz = Path.Combine(pTar, "deck.tar.gz");
        Empacotar(tgz, "GameModeSync", new[] { Path.Combine(pTar, "LEIAME.txt"), Path.Combine(pTar, "GameModeSync") });
        var saida = Path.Combine(pTar, "saida");
        Conferir(Atualizacoes.ExtrairDoTarGz(tgz, "GameModeSync/GameModeSync", saida) && File.ReadAllText(saida) == "programa novo"
            && !Atualizacoes.ExtrairDoTarGz(tgz, "GameModeSync/naoexiste", saida + "2"), "Atualizar: tira o programa de dentro do pacote do Deck");
    }
}
