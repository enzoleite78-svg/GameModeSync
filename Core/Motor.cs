// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Motor.cs
//  O MOTOR do GameModeSync. Escrito do zero (nada copiado do EmuSync). Plano completo: docs/MOTOR-PROPRIO.md.
//
//  DECISÃO DE TRÊS LADOS (Decidir): compara a pasta deste aparelho, a versão atual da nuvem e a "base" (o que este
//  aparelho enviou ou baixou da última vez). Só um lado mudou -> envia ou baixa. Os dois mudaram -> CONFLITO (pergunta).
//  "Mudou" = SHA-256 diferente, não data: abrir e fechar o emulador sem jogar não gera envio.
//
//  REGRAS DOS SAVES (regra de ouro 4 do CLAUDE.md):
//   1. Nunca envia pasta vazia; nunca envia arquivos em branco por cima de save com conteúdo (só se ele escolher).
//   2. Antes de baixar por cima: cópia da pasta inteira em <dados>\backups (10 por jogo; as de conflito nunca saem).
//   3. Baixa numa pasta temporária, confere tamanho e SHA-256 de cada arquivo e só então troca.
//   4. Emulador aberto (JogoLocal.Processos) = não troca o save.
//   5. Arquivo que só existe neste aparelho NUNCA é apagado ao baixar.
//   6. Conflito sempre pergunta, até no automático.
//   7. Dois aparelhos ao mesmo tempo: o jogo.json só é gravado se ninguém mudou desde a leitura (etiqueta).
//   8. Pastas perigosas (C:\, pasta do usuário...) são recusadas (Pastas.Proibida).
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    public enum Situacao { EmDia, Enviar, Baixar, Conflito, PastaVazia, SemSave, SemPasta, NaoLigado, Erro, Juntar, Estranho, EsperandoInternet }
    public enum Escolha { Auto, AoAbrir, Dormir, FicarComEste, FicarComNuvem, GuardarOsDois }

    public sealed class EstadoJogo
    {
        public int Grupo => Situacao switch
        {
            Situacao.Conflito or Situacao.Estranho or Situacao.Erro or Situacao.PastaVazia or Situacao.SemPasta => 0,
            Situacao.Enviar or Situacao.Baixar or Situacao.Juntar or Situacao.EsperandoInternet => 1,
            _ => Local==null ? 3 : 2
        };
        public static string TituloGrupo(int grupo) => grupo switch
        {
            0=>L.T("Precisa de atenção"), 1=>L.T("Sincronização pendente"),
            2=>L.T("Neste aparelho"), _=>L.T("Só na nuvem")
        };
        public string Id { get; init; }
        public string Nome { get; init; }
        public JogoNuvem Nuvem { get; init; }
        public List<JogoNuvem> Perfis { get; set; } = new();
        /// <summary>null = este jogo não está ligado a nenhuma pasta deste aparelho.</summary>
        public JogoLocal Local { get; init; }
        public Retrato Retrato { get; init; }
        public Situacao Situacao { get; init; }
        public string Detalhe { get; init; }
        /// <summary>Jogo não ligado aqui, mas outro aparelho já escreveu a pasta dele NESTE aparelho (null = não).</summary>
        public string Sugestao { get; init; }
    }

    public sealed record Resultado(bool Ok, string Mensagem);

    public sealed partial class Motor
    {
        public const int VersoesGuardadas = 10;
        public const int BackupsPorJogo = 10;

        public Ambiente Ambiente { get; }
        public IProvedor Provedor { get; }
        Registro Reg => Ambiente.Registro;
        string EsteAparelho => Ambiente.Estado.Aparelho;

        public Motor(Ambiente ambiente, IProvedor provedor)
        {
            Ambiente = ambiente;
            Provedor = provedor;
        }

        static string CJogo(string id) => $"jogos/{id}/jogo.json";

        // =============================== LER ===============================
        public async Task AnunciarAparelhoAsync()
        {
            var e = Ambiente.Estado;
            var info = new AparelhoInfo
            {
                Id = e.Aparelho, Nome = e.NomeAparelho, Programa = Ambiente.Programa, Versao = Minha?.ToString(3), VistoUtc = DateTime.UtcNow,
                Sistema = OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsAndroid() ? "Android" : OperatingSystem.IsLinux() ? "Linux" : "Outro",
            };
            await Provedor.GravarAsync($"aparelhos/{e.Aparelho}.json", Json.Bytes(info), null);
        }

        public async Task<List<AparelhoInfo>> AparelhosAsync()
        {
            var r = new List<AparelhoInfo>();
            var nomes = (await Provedor.ListarAsync("aparelhos")).Where(n => n.EndsWith(".json")).ToList();
            await Parallel.ForEachAsync(nomes, new ParallelOptions { MaxDegreeOfParallelism = 6 }, async (n, _) =>
            {
                try { var l = await Provedor.LerAsync("aparelhos/" + n); if (l != null) { var a = Json.Ler<AparelhoInfo>(l.Dados); lock (r) r.Add(a); } } catch { }
            });
            return r.OrderBy(a => a.Id, StringComparer.Ordinal).ToList();
        }

        async Task<(JogoNuvem jogo, string etiqueta)> LerJogoAsync(string id)
        {
            var l = await Provedor.LerAsync(CJogo(id));
            if (l == null) return (null, null);
            var j = Json.Ler<JogoNuvem>(l.Dados);
            j.Anteriores ??= new();
            return (j, l.Etiqueta);
        }

        readonly SemaphoreSlim _leituraJogos = new(1, 1);
        long _revisao;
        internal long Revisao => Interlocked.Read(ref _revisao);
        void InvalidarJogos() => Interlocked.Increment(ref _revisao);
        record ListaNuvem(long Revisao, long Inicio, byte[] Bilhete, byte[] Jogos);
        ListaNuvem _lista;

        async Task GravarJogoAsync(string caminho, byte[] dados, string etiqueta, CancellationToken ct = default)
        {
            try { await Provedor.GravarAsync(caminho, dados, etiqueta, ct); }
            finally { InvalidarJogos(); }
        }

        // Só a consulta visual pode reaproveitar a lista. Cada leitor recebe objetos próprios.
        public async Task<List<JogoNuvem>> JogosDaNuvemAsync(bool semCache = true)
        {
            await _leituraJogos.WaitAsync();
            try
            {
                var inicio = Stopwatch.GetTimestamp();
                var revisao = Revisao;
                byte[] sinal = null;
                if (!semCache)
                {
                    // Não consumir _bilheteVisto do automático.
                    sinal = (await Provedor.LerAsync(Bilhete))?.Dados ?? Array.Empty<byte>();
                    if (_lista is { } c && c.Revisao == Revisao && Stopwatch.GetElapsedTime(c.Inicio) < TimeSpan.FromMinutes(2)
                        && sinal.SequenceEqual(c.Bilhete)) return Json.Ler<List<JogoNuvem>>(c.Jogos);
                }
                else _lista = null;

                var jogos = new List<JogoNuvem>();
                var ids = await Provedor.ListarAsync("jogos");
                await Parallel.ForEachAsync(ids, new ParallelOptions { MaxDegreeOfParallelism = 6 }, async (id, ct) =>
                {
                    try
                    {
                        var (j, _) = await LerJogoAsync(id);
                        if (j != null) lock (jogos) jogos.Add(j);
                    }
                    catch (Exception ex) when (RedeFalhou(ex)) { throw; }
                    catch (Exception ex) { Reg.Erro(L.F("Não consegui ler o jogo {0} da nuvem ({1})", id, ex.Message)); }
                });
                jogos = jogos.OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase).ThenBy(j => j.Id).ToList();
                if (!semCache && revisao == Revisao) _lista = new(revisao, inicio, sinal, Json.Bytes(jogos));
                return jogos;
            }
            finally { _leituraJogos.Release(); }
        }

        /// <summary>As pastas deste jogo nos outros aparelhos (só para mostrar).</summary>
        public async Task<List<LocalAparelho>> LocaisAsync(string id)
        {
            var r = new List<LocalAparelho>();
            var nomes = await Provedor.ListarAsync($"jogos/{id}/locais");
            var lidos = new LocalAparelho[nomes.Count];
            await Parallel.ForEachAsync(Enumerable.Range(0, nomes.Count), new ParallelOptions { MaxDegreeOfParallelism = 4 }, async (i, _) =>
            {
                try { var l = await Provedor.LerAsync($"jogos/{id}/locais/{nomes[i]}"); if (l != null) lidos[i] = Json.Ler<LocalAparelho>(l.Dados); } catch { }
            });
            r.AddRange(lidos.Where(x => x != null));
            return r;
        }

        /// <summary>Todos os jogos da nuvem, com a situação neste aparelho. Só lê: não muda nada.</summary>
        /// <param name="sugestoes">false: não procura as pastas anotadas por outros aparelhos (a lista sai bem mais rápido; ver SugestaoAsync).</param>
        public async Task<List<EstadoJogo>> VerTodosAsync(bool semCache = false, bool sugestoes = true)
        {
            if (SemRede) return Ambiente.Estado.Jogos.ToArray().Select(Pendente).ToList();
            List<JogoNuvem> nuvem;
            try { nuvem = await JogosDaNuvemAsync(semCache); }
            catch (Exception ex) when (RedeFalhou(ex))
            {
                foreach (var l in Ambiente.Estado.Jogos.ToArray()) EsperarInternet(l.Id);
                return Ambiente.Estado.Jogos.Select(Pendente).ToList();
            }
            var r = await Task.Run(() =>
            {
                var lista = new List<EstadoJogo>();
                foreach (var grupo in nuvem.GroupBy(Raiz))
                {
                    var ativo=grupo.FirstOrDefault(n=>Ambiente.Jogo(n.Id)!=null) ?? grupo.FirstOrDefault(n=>n.PerfilDe==null);
                    if (ativo==null) continue;
                    var item=Avaliar(ativo,Ambiente.Jogo(ativo.Id), semCache);
                    item.Perfis=grupo.ToList();
                    lista.Add(item);
                }
                foreach (var l in Ambiente.Estado.Jogos.ToList())
                    if (!nuvem.Any(n => n.Id == l.Id))
                        lista.Add(new EstadoJogo { Id = l.Id, Nome = L.T("(jogo que não está mais na nuvem)"), Local = l, Situacao = Situacao.Erro,
                            Detalhe = L.F("Este jogo sumiu da nuvem. A pasta deste aparelho não foi mexida: {0}", l.Pasta) });
                return lista;
            });
            // jogo que não está aqui: outro aparelho já anotou a pasta dele NESTE aparelho? (lido no máximo a cada 5 min por jogo)
            // 0.15.2: vários ao mesmo tempo (um por um, no celular com o Drive, a lista levava muitos segundos)
            if (!sugestoes) return r;
            var soltos = Enumerable.Range(0, r.Count).Where(i => r[i].Situacao == Situacao.NaoLigado).ToList();
            var achadas = new string[r.Count];
            await Parallel.ForEachAsync(soltos, new ParallelOptions { MaxDegreeOfParallelism = 6 }, async (i, _) =>
            {
                var id = r[i].Id;
                if (_sugestoes.TryGetValue(id, out var c) && DateTime.UtcNow - c.quando < TimeSpan.FromMinutes(5)) { achadas[i] = c.pasta; return; }
                try { var s = SugestaoPara(await LocaisAsync(id)); _sugestoes[id] = (s, DateTime.UtcNow); achadas[i] = s; } catch { }
            });
            foreach (int i in soltos)
            {
                var e = r[i];
                var s = achadas[i];
                if (s != null)
                    r[i] = new EstadoJogo { Id = e.Id, Nome = e.Nome, Nuvem = e.Nuvem, Situacao = e.Situacao, Sugestao = s,
                        Detalhe = L.F("Outro aparelho já anotou a pasta deste jogo aqui: {0}", s) };
            }
            return r;
        }

        readonly System.Collections.Concurrent.ConcurrentDictionary<string, (string pasta, DateTime quando)> _sugestoes = new();

        /// <summary>A pasta que outro aparelho anotou para este jogo NESTE aparelho, ou null (lida no máximo a cada 5 min).</summary>
        public async Task<string> SugestaoAsync(string id)
        {
            if (_sugestoes.TryGetValue(id, out var c) && DateTime.UtcNow - c.quando < TimeSpan.FromMinutes(5)) return c.pasta;
            try { var s = SugestaoPara(await LocaisAsync(id)); _sugestoes[id] = (s, DateTime.UtcNow); return s; } catch { return null; }
        }

        /// <summary>A pasta que OUTRO aparelho anotou para este aparelho (pelo id ou, para aparelho que ainda não existia, pelo nome).</summary>
        string SugestaoPara(List<LocalAparelho> locais) =>
            locais.FirstOrDefault(x => x.Sugestao && (x.Aparelho == EsteAparelho
                || x.Aparelho == null && string.Equals(x.NomeAparelho?.Trim(), Ambiente.Estado.NomeAparelho?.Trim(), StringComparison.OrdinalIgnoreCase)))?.Pasta;

        static string ChaveDeNome(string nome) =>
            "nome-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes((nome ?? "").Trim().ToLowerInvariant())))[..12].ToLowerInvariant();

        /// <summary>
        /// Anota a pasta deste jogo em OUTRO aparelho (ex.: o Steam Deck), já cadastrado (aparelhoId) ou que ainda vai usar o
        /// GameModeSync (só o nome). Pode ter %APPDATA% e afins: é arrumado lá. Pasta vazia = tira a anotação. Nunca muda um
        /// aparelho que já está ligado (lá ele muda por conta própria). null = deu certo.
        /// </summary>
        public async Task<string> AnotarPastaDeOutroAsync(string id, string aparelhoId, string nomeAparelho, string pasta)
        {
            if (aparelhoId == EsteAparelho) return L.T("Para este aparelho, use \"Ligar\" ou \"Trocar pasta\".");
            nomeAparelho = (nomeAparelho ?? "").Trim();
            if (aparelhoId == null && nomeAparelho.Length == 0) return L.T("Escreva o nome do aparelho.");
            var chave = aparelhoId ?? ChaveDeNome(nomeAparelho);
            var caminho = $"jogos/{id}/locais/{chave}.json";
            var atual = await Provedor.LerAsync(caminho);
            if (atual != null && !Json.Ler<LocalAparelho>(atual.Dados).Sugestao) return L.T("Esse aparelho já ligou este jogo a uma pasta. Para trocar, use o GameModeSync nele.");
            pasta = (pasta ?? "").Trim().Trim('"');
            if (pasta.Length == 0) { if (atual != null) await Provedor.ApagarAsync(caminho); _sugestoes.Clear(); return null; }
            var la = new LocalAparelho { Aparelho = aparelhoId, NomeAparelho = nomeAparelho, Pasta = pasta, VistoUtc = DateTime.UtcNow, Sugestao = true, DefinidaPor = Ambiente.Estado.NomeAparelho };
            await Provedor.GravarAsync(caminho, Json.Bytes(la), null);
            _sugestoes.Clear();
            Reg.Info(L.F("Pasta anotada para o aparelho \"{0}\": {1}", nomeAparelho, pasta));
            return null;
        }

        public EstadoJogo Avaliar(JogoNuvem n, JogoLocal l, bool semCache = true)
        {
            if (l == null) return new EstadoJogo { Id = n.Id, Nome = n.Nome, Nuvem = n, Situacao = Situacao.NaoLigado, Detalhe = L.T("Não está ligado a nenhuma pasta deste aparelho.") };
            var r = Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa, semCache);
            var (s, d) = ForaDoFormatoDs(l,r,n.Atual) ? (Situacao.Erro, AvisoDs) : Decidir(l, r, n);
            return new EstadoJogo { Id = n.Id, Nome = n.Perfil == null ? n.Nome : n.Nome + " · " + n.Perfil, Nuvem = n, Local = l, Retrato = r, Situacao = s, Detalhe = d };
        }

        // O vínculo melonDS do celular só aceita saves crus, inclusive após a primeira ligação.
        bool ForaDoFormatoDs(JogoLocal l, Retrato local, Versao nuvem)
        {
            if (Ambiente.Programa != "android" || l.Processos?.Contains("me.magnum.melonds") != true) return false;
            static bool Outro(ArquivoInfo a) => !(a.Caminho.EndsWith(".sav", StringComparison.OrdinalIgnoreCase) || a.Caminho.EndsWith(".srm", StringComparison.OrdinalIgnoreCase));   // .srm: saves de GBA que o cartão R4 manda para o mesmo destino
            return local.Arquivos.Any(Outro) || nuvem?.Arquivos.Any(Outro) == true;
        }

        static string AvisoDs => L.T("Escolha uma pasta exclusiva de saves .sav, separada das ROMs e dos arquivos .dsv.");

        static string Reducao(long antes, long agora, JogoLocal jogo) =>
            jogo?.IgnorarReducao != true && antes > 64 * 1024 && agora * 4 < antes
            ? L.F("O save daqui ficou muito menor que o da nuvem ({0} → {1}). Confira antes de enviar.", Pastas.Tamanho(antes), Pastas.Tamanho(agora)) : null;

        internal string ConferirPonte(string id, string nome, long antes, long agora)
        {
            var erro = Reducao(antes, agora, Ambiente.Jogo(id));
            if (erro != null) Reg.Erro(nome + ": " + erro);
            return erro;
        }

        static List<ArquivoInfo> Filtrar(JogoLocal l,List<ArquivoInfo> arquivos)
        {
            if (arquivos==null || l.Mapa==null) return FiltrarBase(l,arquivos);
            var mapa=new MapaPastas(l.Mapa);
            var lista=new List<ArquivoInfo>();
            foreach(var a in arquivos)
            {
                var rel=mapa.ParaLocal(a.Caminho);
                if (rel==null || l.IgnorarStates && Pastas.EhState(rel)) continue;
                lista.Add(new ArquivoInfo { Caminho=rel, Entrada=a.Entrada ?? a.Caminho,
                    Pacote=a.Pacote, Tamanho=a.Tamanho, Sha256=a.Sha256 });
            }
            return lista;
        }

        static string Titulo(string rel) { int i = rel.IndexOf('/'); return i < 0 ? rel : rel[..i]; }

        /// <summary>Bytes da nuvem para comparar com esta pasta. Com mapa (Eden): só os jogos que existem nesta pasta, para um
        /// jogo que ficou só na nuvem não parecer "o save diminuiu".</summary>
        static long BytesComparaveis(JogoLocal l, List<ArquivoInfo> nuvemLocal, List<ArquivoInfo> local)
        {
            if (l.Mapa == null) return nuvemLocal.Sum(a => a.Tamanho);
            var t = local.Select(a => Titulo(a.Caminho)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            return nuvemLocal.Where(a => t.Contains(Titulo(a.Caminho))).Sum(a => a.Tamanho);
        }

        static List<ArquivoInfo> FiltrarBase(JogoLocal l,List<ArquivoInfo> arquivos) =>
            l.IgnorarStates ? arquivos?.Where(a=>!Pastas.EhState(a.Caminho)).ToList() : arquivos;

        static Versao Filtrar(JogoLocal l,Versao v)
        {
            if (v==null || l.Mapa==null && (!l.IgnorarStates || !v.Arquivos.Any(a=>Pastas.EhState(a.Caminho)))) return v;
            var copia=Json.Ler<Versao>(Json.Bytes(v));
            copia.Arquivos=Filtrar(l,v.Arquivos);
            copia.Bytes=copia.Arquivos.Sum(a=>a.Tamanho);
            return copia;
        }

        static string Sistema => OperatingSystem.IsAndroid() ? "Android" : OperatingSystem.IsWindows() ? "Windows" : OperatingSystem.IsLinux() ? "Linux" : Environment.OSVersion.Platform.ToString();
        static string Programa(JogoLocal l) => l.Processos?.FirstOrDefault();
        public static string AvisoState(JogoLocal l,Versao v)
        {
            if (l==null || l.IgnorarStates || v==null || !v.Arquivos.Any(a=>Pastas.EhState(a.Caminho))) return null;
            if ((v.SistemaState!=null && v.SistemaState!=Sistema) ||
                (v.EmuladorState!=null && !string.Equals(v.EmuladorState,Programa(l),StringComparison.OrdinalIgnoreCase)))
                return L.T("Save state de outro emulador/versão pode não abrir. O save normal está seguro.");
            return null;
        }

        public static (Situacao, string) Decidir(JogoLocal l, Retrato r, JogoNuvem n)
        {
            if (r.Erro != null) return (Directory.Exists(l.Pasta) ? Situacao.Erro : Situacao.SemPasta, r.Erro);
            var atual = Filtrar(l,n.Atual);
            if (r.PokemonRuim && (atual == null || !Pastas.Iguais(r.Arquivos,atual.Arquivos))) return (Situacao.Estranho,SavePokemon.Alerta);
            if (atual?.Arquivos.Count==0 && (l.IgnorarStates || l.Mapa!=null)) atual=null;
            if (atual == null)
                return r.TemSave ? (Situacao.Enviar, L.T("A nuvem ainda não tem save deste jogo."))
                                 : (Situacao.SemSave, r.Vazia ? L.T("Ainda não há save nem aqui nem na nuvem.") : L.T("A pasta só tem arquivos em branco: nada para enviar."));
            if (Pastas.Iguais(r.Arquivos, atual.Arquivos)) return (Situacao.EmDia, L.T("Igual à nuvem."));

            if (l.BaseNumero == null)   // primeira vez neste aparelho
            {
                if (!r.TemSave) return (Situacao.Baixar, L.T("Este aparelho ainda não tem save: vai baixar o da nuvem."));
                if (atual.EmBranco) return (Situacao.Enviar, L.T("A nuvem só tem arquivos em branco: vai enviar o deste aparelho."));
                return (Situacao.Conflito, L.T("Este aparelho e a nuvem têm saves DIFERENTES deste jogo. Escolha qual fica."));
            }

            bool localMudou = !Pastas.Iguais(r.Arquivos, FiltrarBase(l,l.BaseArquivos));
            bool nuvemMudou = atual.Numero != l.BaseNumero && (l.Mapa==null && !l.IgnorarStates || !Pastas.Iguais(atual.Arquivos,FiltrarBase(l,l.BaseArquivos)));
            if (localMudou && !r.TemSave && !atual.EmBranco)
                return (Situacao.PastaVazia, (r.Vazia ? L.T("A pasta deste aparelho ficou VAZIA, mas a nuvem tem save. Não vou enviar. Para trazer o da nuvem, use \"Ficar com o da nuvem\".") : L.T("Os arquivos deste aparelho ficaram EM BRANCO, mas a nuvem tem save. Não vou enviar. Para trazer o da nuvem, use \"Ficar com o da nuvem\"."))
                    );
            if (!localMudou && !nuvemMudou) return (Situacao.EmDia, L.T("Em dia."));
            var estranho = localMudou ? Reducao(BytesComparaveis(l, atual.Arquivos, r.Arquivos), r.Bytes, l) ?? SaveEstranho(FiltrarBase(l,l.BaseArquivos), r) : null;

            switch (l.Modo)
            {
                case "soBaixar":   // este aparelho só recebe
                    if (!nuvemMudou) return (Situacao.EmDia, L.T("Só baixar: as mudanças deste aparelho não são enviadas."));
                    return (Situacao.Baixar, L.F("Tem save mais novo na nuvem (de {0}).", atual.NomeAparelho) + (localMudou ? " " + L.T("Só baixar: o save daqui é guardado numa cópia antes.") : ""));
                case "soEnviar":   // backup deste aparelho: nunca baixa
                    if (!localMudou) return (Situacao.EmDia, L.T("Só enviar: este aparelho não baixa da nuvem."));
                    if (estranho != null) return (Situacao.Estranho, estranho);
                    return (Situacao.Enviar, nuvemMudou ? L.T("Só enviar: o save daqui vai por cima do da nuvem (o outro continua nas versões).") : L.T("O save deste aparelho mudou."));
            }

            if (localMudou && !nuvemMudou) return estranho != null ? (Situacao.Estranho, estranho) : (Situacao.Enviar, L.T("O save deste aparelho mudou."));
            if (!localMudou) return (Situacao.Baixar, L.F("Tem save mais novo na nuvem (de {0}).", atual.NomeAparelho));
            if (PodeJuntar(FiltrarBase(l,l.BaseArquivos), r.Arquivos, atual.Arquivos))
                return estranho != null ? (Situacao.Estranho, estranho) :
                (Situacao.Juntar, L.F("Mudou aqui e em {0}, mas em arquivos DIFERENTES: vai juntar os dois sozinho (com cópia antes).", atual.NomeAparelho));
            return (Situacao.Conflito, L.F("O save mudou AQUI e também na nuvem (em {0}). Escolha qual fica.", atual.NomeAparelho));
        }

        /// <summary>
        /// Save ESTRANHO por perda de arquivos independente do limite de tamanho:
        /// sumiu mais da metade dos arquivos (se tinha pelo menos 4). Pode ser corrupção ou jogo que apagou o save: aí nada é
        /// enviado sozinho. Devolve a explicação ou null.
        /// </summary>
        public static string SaveEstranho(List<ArquivoInfo> antes, Retrato agora)
        {
            if (antes == null || antes.Count == 0 || agora?.Arquivos == null) return null;
            string fim = " " + L.T("Por segurança não enviei sozinho. Se estiver certo, use \"Enviar mesmo assim\".");
            if (antes.Count >= 4 && agora.Arquivos.Count * 2 < antes.Count) return L.F("Sumiram muitos arquivos do save (de {0} para {1}).", antes.Count, agora.Arquivos.Count) + fim;
            return null;
        }

        /// <summary>
        /// Os dois lados mudaram, mas arquivos DIFERENTES? (ex.: pasta inteira do Cemu: Zelda mudou no Deck e Mario no PC)
        /// Mudou aqui = novo, diferente ou apagado em relação à base. Mudou na nuvem = novo ou diferente (sumir na nuvem não
        /// conta: baixar nunca apaga). Arquivo igual nos dois lados não atrapalha.
        /// </summary>
        public static bool PodeJuntar(List<ArquivoInfo> base0, List<ArquivoInfo> local, List<ArquivoInfo> nuvem)
        {
            if (base0 == null) return false;
            var aquiMudou = ArquivosMudados(base0, local, true);
            var laMudou = ArquivosMudados(base0, nuvem, false);
            if (aquiMudou.Count == 0 || laMudou.Count == 0) return false;
            var l = local.ToDictionary(x => x.Caminho, x => x.Sha256, StringComparer.OrdinalIgnoreCase);
            var n = nuvem.ToDictionary(x => x.Caminho, x => x.Sha256, StringComparer.OrdinalIgnoreCase);
            return !aquiMudou.Where(laMudou.Contains).Any(p => !(l.TryGetValue(p, out var a) && n.TryGetValue(p, out var b) && a == b));
        }

        /// <summary>Caminhos que mudaram de "base" para "agora" (novos ou diferentes; com contarApagados, também os que sumiram).</summary>
        static HashSet<string> ArquivosMudados(List<ArquivoInfo> base0, List<ArquivoInfo> agora, bool contarApagados)
        {
            var b = base0.GroupBy(x => x.Caminho, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().Sha256, StringComparer.OrdinalIgnoreCase);
            var r = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var a in agora) if (!b.TryGetValue(a.Caminho, out var s) || s != a.Sha256) r.Add(a.Caminho);
            if (contarApagados) foreach (var p in b.Keys) if (!agora.Any(x => string.Equals(x.Caminho, p, StringComparison.OrdinalIgnoreCase))) r.Add(p);
            return r;
        }

        // =============================== CADASTRO ===============================
        string ConferirPasta(string pasta, string idIgnorar)
        {
            var p = Pastas.Proibida(pasta);
            if (p != null) return p;
            if (!Directory.Exists(pasta)) return L.T("A pasta não existe.");
            var cheia = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pasta));
            foreach (var j in Ambiente.Estado.Jogos)
            {
                if (j.Id == idIgnorar) continue;
                var outra = Path.TrimEndingDirectorySeparator(Path.GetFullPath(j.Pasta));
                if (cheia.Equals(outra, StringComparison.OrdinalIgnoreCase) ||
                    cheia.StartsWith(outra + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                    outra.StartsWith(cheia + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    return L.F("Essa pasta (ou uma dentro dela) já é de outro jogo deste aparelho: {0}", j.Pasta);
            }
            return null;
        }

        /// <summary>Cria um jogo SÓ na nuvem, sem pasta neste aparelho (ex.: "Saves do Switch", que chegam pela rede). Devolve o id.</summary>
        internal async Task RegistrarDestinoAsync(string cartao,string jogo,bool pokemon)
        {
            var (n,et)=await LerJogoAsync(cartao);
            if ((pokemon?n.DestinoPokemon:n.DestinoDs)==jogo) return;
            if (pokemon) n.DestinoPokemon=jogo; else n.DestinoDs=jogo;
            await GravarJogoAsync(CJogo(cartao),Json.Bytes(n),et);
        }

        public async Task<string> CriarJogoSoNaNuvemAsync(string nome)
        {
            var id = Guid.NewGuid().ToString("N").Substring(0, 12);
            var j = new JogoNuvem { Id = id, Nome = nome, Automatico = true, CriadoUtc = DateTime.UtcNow, Formato = 2 };
            await GravarJogoAsync(CJogo(id), Json.Bytes(j), "");
            Reg.Info(L.F("Jogo criado só na nuvem: \"{0}\"", nome));
            return id;
        }

        /// <summary>0.8 (R4): o conteúdo de UM arquivo da versão atual do jogo da nuvem, ou null se ele não existe lá.</summary>
        public async Task<byte[]> LerArquivoDaNuvemAsync(string id, string caminho, CancellationToken ct = default)
        {
            var (n, _) = await LerJogoAsync(id);
            var v = n?.Atual;
            var a = v?.Arquivos.FirstOrDefault(x => x.Caminho.Equals(caminho, StringComparison.OrdinalIgnoreCase));
            if (a == null) return null;
            var temp = Path.Combine(Ambiente.PastaTemp, Guid.NewGuid().ToString("N"));
            try
            {
                var fora = new HashSet<string>(v.Arquivos.Where(x => x != a).Select(x => x.Caminho), StringComparer.OrdinalIgnoreCase);
                var (erro, _, _) = await MontarVersaoAsync(n, v, temp, fora, ct);
                if (erro != null) throw new IOException(erro);
                return await File.ReadAllBytesAsync(Pastas.Dentro(temp, a.Caminho), ct);
            }
            finally { try { Directory.Delete(temp, true); } catch { } }
        }

        /// <summary>O jogo da nuvem (só leitura), ou null.</summary>
        public async Task<JogoNuvem> JogoAsync(string id) => (await LerJogoAsync(id)).jogo;

        /// <summary>Monta em "destino" (pasta do próprio GameModeSync) os arquivos de uma versão que começam com "prefixo".</summary>
        public async Task<string> MontarParteAsync(string id, int numero, string prefixo, string destino, CancellationToken ct = default)
        {
            var (n, _) = await LerJogoAsync(id);
            var v = n == null ? null : Versoes(n).FirstOrDefault(x => x.Numero == numero);
            if (v == null) return L.T("Essa versão não existe mais.");
            prefixo = prefixo.Trim('/') + "/";
            var temp = Path.Combine(Ambiente.PastaTemp, Guid.NewGuid().ToString("N"));
            try
            {
                var fora = new HashSet<string>(v.Arquivos.Where(a => !a.Caminho.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase)).Select(a => a.Caminho), StringComparer.OrdinalIgnoreCase);
                var (erro, _, _) = await MontarVersaoAsync(n, v, temp, fora, ct);
                if (erro != null) return erro;
                if (Directory.Exists(destino)) Directory.Delete(destino, true);
                var origem = Path.Combine(temp, prefixo.TrimEnd('/').Replace('/', Path.DirectorySeparatorChar));
                if (Directory.Exists(origem)) Pastas.Copiar(origem, destino); else Directory.CreateDirectory(destino);
                return null;
            }
            finally { try { Directory.Delete(temp, true); } catch { } }
        }

        /// <summary>Um cadastro por vez: dois cliques seguidos não criam o mesmo jogo duas vezes (conferir + gravar juntos).</summary>
        readonly SemaphoreSlim _cadastro = new(1, 1);

        /// <summary>Cria um jogo novo na nuvem com a pasta deste aparelho. Devolve (id, null) ou (null, erro). Não envia: chame SincronizarAsync.</summary>
        public async Task<(string id, string erro)> CriarJogoAsync(string nome, string pasta, IEnumerable<string> processos = null)
        {
            nome = (nome ?? "").Trim();
            if (nome.Length == 0) return (null, L.T("Dê um nome ao jogo."));
            await _cadastro.WaitAsync();
            try
            {
                var e = ConferirPasta(pasta, null);
                if (e != null) return (null, e);
                var id = Guid.NewGuid().ToString("N").Substring(0, 12);
                var j = new JogoNuvem { Id = id, Nome = nome, Automatico = true, CriadoUtc = DateTime.UtcNow };
                await GravarJogoAsync(CJogo(id), Json.Bytes(j), "");
                await LigarLocalAsync(id, pasta, processos, j.Nome);
                Reg.Info(L.F("Jogo criado: \"{0}\" com a pasta {1}", nome, pasta));
                return (id, null);
            }
            finally { _cadastro.Release(); }
        }

        /// <summary>Liga um jogo que já está na nuvem a uma pasta deste aparelho. Não mexe em nada: chame SincronizarAsync.</summary>
        public async Task<string> LigarAsync(string id, string pasta, IEnumerable<string> processos = null,string mapa=null)
        {
            var (j, _) = await LerJogoAsync(id);
            if (j == null) return L.T("Esse jogo não existe na nuvem.");
            await _cadastro.WaitAsync();
            try
            {
                using var trava=await Task.Run(()=>Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
                if (trava==null) return L.T("Outra sincronização está rodando. Tente de novo daqui a pouco.");
                Ambiente.ConferirEstado();
                if (j.PerfilDe != null || Ambiente.Estado.Jogos.Any(l=>l.Principal==id && l.Id!=id)) return L.T("Confira o save atual antes de trocar.");
                var e = ConferirPasta(pasta, id);
                if (e != null) return e;
                if (mapa==null && (Ambiente.Jogo(id)?.Mapa!=null || j.Nome=="Saves do Switch" || Ambiente.Estado.PonteSwitchJogo==id))
                    return L.T("Escolha o perfil do Eden na aba Switch.");
                if (mapa!=null)
                {
                    var filtro=new MapaPastas(mapa);
                    if (!MapaPastas.Usuarios(j.Atual).Contains(filtro.Usuario) || !MapaPastas.Perfis(pasta).Contains(Path.TrimEndingDirectorySeparator(Path.GetFullPath(pasta))))
                        return L.T("Escolha o perfil do Eden na aba Switch.");
                }
                await LigarLocalAsync(id, pasta, processos, j.Nome, mapa);
            }
            finally { _cadastro.Release(); }
            Reg.Info(L.F("\"{0}\" ligado à pasta {1}", j.Nome, pasta));
            return null;
        }

        /// <summary>
        /// Tira o jogo da NUVEM (para todos os aparelhos): a pasta dele vai para a lixeira da nuvem (no Google Drive, recuperável
        /// por 30 dias). Os saves das pastas dos aparelhos NUNCA são apagados. Este aparelho solta o jogo; os outros passam a ver
        /// "sumiu da nuvem" e podem soltar também. null = deu certo.
        /// </summary>
        public async Task<string> ExcluirDaNuvemAsync(string id)
        {
            using var trava = await Task.Run(() => Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
            if (trava == null) return L.T("Uma sincronização está rodando. Tente de novo daqui a pouco.");
            var (j, _) = await LerJogoAsync(id);
            if (j?.PerfilDe==null && (await PerfisAsync(id)).Count>1) return L.T("O Principal não pode ser removido ou renomeado.");
            if (j?.PerfilDe!=null && Ambiente.Jogo(id)!=null) return L.T("Troque de save antes de remover o ativo.");
            try { await Provedor.ApagarPastaAsync($"jogos/{id}"); }
            catch (Exception ex) { return L.F("Não consegui tirar da nuvem: {0}", ex.Message); }
            await AvisarMudancaAsync(id, 0);
            Ambiente.Mudar(s => s.Jogos.RemoveAll(x => x.Id == id));
            InvalidarJogos();
            Reg.Info(L.F("\"{0}\" excluído da nuvem (foi para a lixeira; os saves dos aparelhos não foram mexidos)", j?.Nome ?? id));
            return null;
        }

        async Task LigarLocalAsync(string id, string pasta, IEnumerable<string> processos, string nome, string mapa=null)
        {
            var cheia = Path.GetFullPath(pasta);
            Ambiente.Mudar(s =>
            {
                s.Jogos.RemoveAll(x => x.Id == id);
                s.Jogos.Add(new JogoLocal { Id = id, NomeConhecido=nome, PerfilAtivo=id, Principal=id, Mapa=mapa, Pasta = cheia, Processos = processos?.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToList() ?? new() });
            });
            InvalidarJogos();
            var la = new LocalAparelho { Aparelho = EsteAparelho, NomeAparelho = Ambiente.Estado.NomeAparelho, Pasta = cheia, VistoUtc = DateTime.UtcNow };
            try { await Provedor.GravarAsync($"jogos/{id}/locais/{EsteAparelho}.json", Json.Bytes(la), null); } catch (Exception ex) { Reg.Erro(L.F("Não consegui anotar a pasta na nuvem: {0}", ex.Message)); }
            // a anotação "pelo nome" feita por outro aparelho já foi usada
            try { var chave = ChaveDeNome(Ambiente.Estado.NomeAparelho); if (await Provedor.LerAsync($"jogos/{id}/locais/{chave}.json") != null) await Provedor.ApagarAsync($"jogos/{id}/locais/{chave}.json"); } catch { }
            _sugestoes.TryRemove(id, out _);
        }

        /// <summary>Solta o jogo DESTE aparelho. Não apaga nada: nem a pasta, nem a nuvem.</summary>
        public async Task DesligarAsync(string id)
        {
            Ambiente.Mudar(s => s.Jogos.RemoveAll(x => x.Id == id));
            InvalidarJogos();
            try { await Provedor.ApagarAsync($"jogos/{id}/locais/{EsteAparelho}.json"); } catch { }
            Reg.Info(L.F("Jogo {0} desligado deste aparelho (nada foi apagado)", id));
        }

        /// <summary>Modo deste jogo NESTE aparelho: "normal", "soEnviar" ou "soBaixar".</summary>
        public void TrocarModo(string id, string modo) =>
            Ambiente.Mudar(s => { var j = s.Jogos.FirstOrDefault(x => x.Id == id); if (j != null) j.Modo = modo is "soEnviar" or "soBaixar" ? modo : null; });

        /// <summary>
        /// Tira da nuvem um aparelho que não é mais usado: o arquivo dele em aparelhos/ e as pastas dele nos jogos. Os saves e
        /// as versões ficam. Se o aparelho voltar a abrir o GameModeSync, ele aparece de novo.
        /// </summary>
        public async Task<string> EsquecerAparelhoAsync(string aparelhoId)
        {
            if (aparelhoId == EsteAparelho) return L.T("Este aparelho não pode ser tirado daqui.");
            try
            {
                await Provedor.ApagarAsync($"aparelhos/{aparelhoId}.json");
                foreach (var j in await JogosDaNuvemAsync())
                    if (await Provedor.LerAsync($"jogos/{j.Id}/locais/{aparelhoId}.json") != null) await Provedor.ApagarAsync($"jogos/{j.Id}/locais/{aparelhoId}.json");
            }
            catch (Exception ex) { return L.F("Não consegui ler a nuvem: {0}", ex.Message); }
            _bloqueio = default;
            InvalidarJogos();
            Reg.Info(L.F("Aparelho tirado da lista: {0}", aparelhoId));
            return null;
        }

        public void TrocarProcessos(string id, IEnumerable<string> processos) =>
            Ambiente.Mudar(s => { var j = s.Jogos.FirstOrDefault(x => x.Id == id); if (j != null) j.Processos = processos.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim()).ToList(); });

        /// <summary>Muda nome e/ou automático (vale para todos os aparelhos). null = deu certo.</summary>
        public async Task<string> AlterarAsync(string id, string nome = null, bool? automatico = null)
        {
            for (int tentativa = 0; tentativa < 3; tentativa++)
            {
                var (j, et) = await LerJogoAsync(id);
                if (j == null) return L.T("Esse jogo não existe na nuvem.");
                if (!string.IsNullOrWhiteSpace(nome)) j.Nome = nome.Trim();
                if (automatico != null) j.Automatico = automatico.Value;
                try { await GravarJogoAsync(CJogo(id), Json.Bytes(j), et); return null; }
                catch (ConflitoNaNuvemException) { await Task.Delay(300); }
            }
            return L.T("Outro aparelho está mexendo neste jogo agora. Tente de novo.");
        }

        // =============================== SINCRONIZAR ===============================
        /// <summary>Última vez que um jogo NÃO sincronizou (id -> motivo). Some quando ele sincroniza. A tela mostra ✖.</summary>
        readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> _falhas = new();
        public string FalhaDe(string id) => id != null && _falhas.TryGetValue(id, out var m) ? m : null;

        public async Task<Resultado> SincronizarAsync(string id, Escolha escolha = Escolha.Auto, CancellationToken ct = default, bool automatico = false)
        {
            if (await BloqueioAsync() is { } bloq) { _falhas[id] = bloq; return new(false, bloq); }
            var r = await SincronizarUmAsync(id, escolha, ct, automatico);
            if (r.Ok) esperando.TryRemove(id,out _);
            if (r.Ok || esperando.ContainsKey(id)) _falhas.TryRemove(id, out _); else _falhas[id] = r.Mensagem;
            return r;
        }

        async Task<Resultado> SincronizarUmAsync(string id, Escolha escolha, CancellationToken ct, bool automatico)
        {
            using var trava = await Task.Run(() => Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
            if (trava == null) return new(false, L.T("Outra sincronização está rodando (aqui ou no GameModeHub). Tente de novo daqui a pouco."));
            Ambiente.ConferirEstado();
            var l = Ambiente.Jogo(id);
            if (l == null) return new(false, L.T("Este jogo não está ligado a uma pasta deste aparelho."));
            JogoNuvem n; string et;
            try { (n, et) = await LerJogoAsync(id); }
            catch (Exception ex) when (RedeFalhou(ex)) { return EsperarInternet(id); }
            catch (Exception ex) { return Falha(null, L.F("Não consegui ler a nuvem: {0}", ex.Message)); }
            if (n == null) return new(false, L.T("Este jogo não existe mais na nuvem. A pasta deste aparelho não foi mexida."));
            if (JogoMaisNovo(n) is { } velho) return new(false, velho);
            try
            {
                var r = await Task.Run(() => Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa), ct);
                if (r.Erro != null) return Falha(n, r.Erro);
                if (ForaDoFormatoDs(l, r, n.Atual)) return Falha(n, AvisoDs);
                var (sit, det) = Decidir(l, r, n);
                if (EmuladorAbertoExtra != null && (sit != Situacao.EmDia || escolha != Escolha.Auto) && EmuladorAberto(l) is string aberto)   // em dia e sem escolha: nada a gravar, não marca falha
                    return Falha(n, L.F("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.", aberto));
                if (escolha == Escolha.Dormir)
                {
                    if (sit != Situacao.Enviar || !n.Automatico || !Ambiente.Estado.AutomaticoLigado || EmuladorAberto(l) != null)
                        return new(true,det);
                    return await EnviarAsync(l,n,et,false,ct,"dormir",true);
                }
                if (escolha == Escolha.AoAbrir && (sit != Situacao.Baixar || l.Modo == "soEnviar" ||
                    !Ambiente.Estado.BaixarAoAbrir || !n.Automatico || l.Processos?.Count is null or 0))
                    return new(false,det);
                switch (escolha)
                {
                    case Escolha.FicarComEste:
                        if (r.Vazia) return Falha(n, L.T("A pasta deste aparelho está vazia: não há o que enviar."));
                        if (sit == Situacao.Estranho) Backup(l, n.Nome, "antes-de-enviar");
                        return await EnviarAsync(l, n, et, true, ct, "conflito-este");
                    case Escolha.FicarComNuvem:
                    case Escolha.GuardarOsDois:
                        if (n.Atual == null) return Falha(n, L.T("A nuvem ainda não tem save deste jogo."));
                        return await BaixarAsync(l, n, n.Atual, escolha == Escolha.GuardarOsDois ? "conflito" : "antes-de-baixar", true, null, ct, escolha == Escolha.GuardarOsDois ? "conflito-dois" : "conflito-nuvem");
                }
                switch (sit)
                {
                    case Situacao.EmDia:
                        if (n.Atual != null && (l.BaseNumero != n.Atual.Numero || !Pastas.Iguais(FiltrarBase(l,l.BaseArquivos), r.Arquivos)))
                            GravarBase(l.Id, n.Atual.Numero, r.Arquivos);
                        return new(true, L.T("Em dia."));
                    case Situacao.Enviar: return await EnviarAsync(l, n, et, false, ct, "mudou", automatico);
                    case Situacao.Baixar: return await BaixarAsync(l, n, n.Atual, "antes-de-baixar", false, null, ct, "nuvem-mais-nova", automatico);
                    case Situacao.Juntar: return await JuntarAsync(l, n, et, ct, automatico);
                    case Situacao.Estranho: Reg.Erro(L.F("\"{0}\": {1}", n.Nome, det)); return new(false, det);
                    case Situacao.Conflito: Reg.Erro(L.F("\"{0}\": conflito, esperando você escolher", n.Nome)); return new(false, det);
                    default: return Falha(n, det);
                }
            }
            catch (Exception ex) when (RedeFalhou(ex)) { return EsperarInternet(id); }
            catch (OperationCanceledException) { return new(false, L.T("Cancelado.")); }
            catch (Exception ex) { return Falha(n, L.F("Erro: {0}", ex.Message)); }
        }

        Resultado Falha(JogoNuvem n, string msg)
        {
            Reg.Erro((n != null ? $"\"{n.Nome}\": " : "") + msg);
            return new(false, msg);
        }

        void GravarBase(string id, int numero, List<ArquivoInfo> arquivos) =>
            Ambiente.Mudar(s =>
            {
                var j = s.Jogos.FirstOrDefault(x => x.Id == id);
                if (j == null) return;
                j.BaseNumero = numero; j.BaseArquivos = arquivos; j.UltimaSyncUtc = DateTime.UtcNow;
            });

        /// <summary>No máximo quantos pacotes diferentes uma versão pode usar; passou disso, a versão nova leva tudo num pacote só.</summary>
        const int PacotesMaximo = 12;

        /// <summary>
        /// ENVIAR (formato 2, 0.7): olha a pasta, e SÓ os arquivos que a nuvem ainda não tem (pelo SHA-256) vão num "pacote"
        /// novo (p000012-xxxxxx.zip). Os iguais apontam para os pacotes (ou zips antigos) onde já estão. Depois grava o
        /// jogo.json (com etiqueta: dois aparelhos nunca se atropelam) e tira da nuvem os pacotes que nenhuma versão usa mais.
        /// </summary>
        async Task<Resultado> EnviarAsync(JogoLocal l, JogoNuvem n, string et, bool escolhido, CancellationToken ct, string causa = "mudou", bool automatico = false)
        {
            Directory.CreateDirectory(Ambiente.PastaTemp);
            var zip = Path.Combine(Ambiente.PastaTemp, Guid.NewGuid().ToString("N") + ".zip");
            string nomePacote = null; bool gravou = false;
            try
            {
                var ret = await Task.Run(() => Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa), ct);
                if (ret.Erro != null) return Falha(n, ret.Erro);
                if (ret.Arquivos.Count == 0) return Falha(n, L.T("A pasta está vazia: não há o que enviar."));
                if (ForaDoFormatoDs(l, ret, n.Atual)) return Falha(n, AvisoDs);
                if (!escolhido && ret.PokemonRuim) return Falha(n,SavePokemon.Alerta);
                if (!escolhido && n.Atual != null && Reducao(BytesComparaveis(l, Filtrar(l,n.Atual.Arquivos), ret.Arquivos),ret.Bytes,l) is string reducao)
                    return Falha(n,reducao);
                if (ret.EmBranco && n.Atual != null && !n.Atual.EmBranco && !escolhido)
                    return Falha(n, L.T("RECUSEI enviar: os arquivos deste aparelho estão em branco e a nuvem tem save com conteúdo."));
                int num = (n.Atual?.Numero ?? 0) + 1;
                nomePacote = $"p{num:D6}-{EsteAparelho.Substring(0, 6)}.zip";

                // onde cada conteúdo (SHA-256) já está na nuvem
                var conhecido = new Dictionary<string, (string pacote, string entrada)>(StringComparer.Ordinal);
                foreach (var v in Versoes(n))
                    foreach (var a in v.Arquivos)
                    {
                        var onde = a.Pacote ?? v.Zip;
                        if (onde != null && !conhecido.ContainsKey(a.Sha256)) conhecido[a.Sha256] = (onde, a.Entrada ?? a.Caminho);
                    }
                bool tudoNovo = ret.Arquivos.Where(a => conhecido.ContainsKey(a.Sha256)).Select(a => conhecido[a.Sha256].pacote).Distinct().Count() > PacotesMaximo;
                var novos = ret.Arquivos.Where(a => tudoNovo || !conhecido.ContainsKey(a.Sha256)).GroupBy(a => a.Sha256).Select(g => g.First()).ToList();

                var mapa=new MapaPastas(l.Mapa);
                var arquivos = new List<ArquivoInfo>();
                if (novos.Count > 0)
                {
                    var erro = await Task.Run(() => CriarPacote(l.Pasta, novos, zip), ct);
                    if (erro != null) return new(false, erro);
                    await Provedor.EnviarArquivoAsync($"jogos/{n.Id}/{nomePacote}", zip, ct);
                }
                var noNovo = new HashSet<string>(novos.Select(a => a.Sha256), StringComparer.Ordinal);
                foreach (var a in ret.Arquivos)
                {
                    var (p, e) = noNovo.Contains(a.Sha256) ? (nomePacote, a.Sha256) : conhecido[a.Sha256];
                    arquivos.Add(new ArquivoInfo { Caminho = mapa.ParaNuvem(a.Caminho), Tamanho = a.Tamanho, Sha256 = a.Sha256, Pacote = p, Entrada = e });
                }
                // 0.14 (revisão): com mapa (Eden), o jogo que não tem pasta aqui continua na nuvem como estava. Apagar a pasta
                // de um jogo no Eden (ou ainda não ter) nunca tira o save dele da versão atual: quem manda nele é o Switch.
                var titulosAqui = l.Mapa == null ? null : ret.Arquivos.Select(a => Titulo(a.Caminho)).ToHashSet(StringComparer.OrdinalIgnoreCase);
                bool Manter(ArquivoInfo a)
                {
                    var rel = mapa.ParaLocal(a.Caminho);
                    return rel == null || (titulosAqui != null && !titulosAqui.Contains(Titulo(rel))) || (l.IgnorarStates && Pastas.EhState(a.Caminho));
                }
                if ((l.IgnorarStates || l.Mapa!=null) && n.Atual!=null)
                    foreach (var state in n.Atual.Arquivos.Where(Manter))
                    {
                        var salvo=Json.Ler<ArquivoInfo>(Json.Bytes(state));
                        salvo.Pacote ??= n.Atual.Zip;
                        arquivos.Add(salvo);
                    }
                long bytes = arquivos.Sum(a=>a.Tamanho);

                if (n.Atual != null) n.Anteriores.Insert(0, n.Atual);
                // as "guardar para sempre" não entram na conta das 10 (e nunca saem sozinhas)
                var comuns = n.Anteriores.Where(x => !x.ParaSempre).ToList();
                while (comuns.Count > VersoesGuardadas - 1) { var velha = comuns[^1]; comuns.RemoveAt(comuns.Count - 1); n.Anteriores.Remove(velha); }
                n.Atual = new Versao
                {
                    Numero = num, Aparelho = EsteAparelho, NomeAparelho = Ambiente.Estado.NomeAparelho, QuandoUtc = DateTime.UtcNow,
                    EmuladorState=l.IgnorarStates ? n.Atual?.EmuladorState : Programa(l),
                    SistemaState=l.IgnorarStates ? n.Atual?.SistemaState : Sistema,
                    Zip = null, Bytes = bytes, EmBranco = ret.EmBranco, Arquivos = arquivos, Motivo = causa, Automatico = automatico,
                };
                n.Formato = 2;
                if (Minha is { } vm) n.VersaoApp = vm.ToString(3);
                ct.ThrowIfCancellationRequested();
                if (EmuladorAbertoExtra != null && EmuladorAberto(l) is string aberto)
                    return Falha(n, L.F("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.", aberto));
                if (causa == "dormir" && EmuladorAberto(l) != null) return new(true,"");
                try { await GravarJogoAsync(CJogo(n.Id), Json.Bytes(n), et, ct); gravou = true; }
                catch (ConflitoNaNuvemException) { return Falha(n, L.T("Outro aparelho enviou este jogo ao mesmo tempo. Nada foi perdido: sincronize de novo para ver quem ficou.")); }

                GravarBase(l.Id, num, l.Mapa != null ? ret.Arquivos : Filtrar(l,arquivos));   // com mapa: a base é o que está NESTA pasta (os jogos que ficaram só na nuvem não contam)
                await LimparPacotesAsync(n);
                var enviado = novos.Sum(a => a.Tamanho);
                Reg.Transferencia(L.F("\"{0}\": enviado (versão {1}, {2} arquivo(s), {3})", n.Nome, num, arquivos.Count, Pastas.Tamanho(bytes))
                    + (novos.Count < ret.Arquivos.Count ? " " + L.F("— só {0} mudaram ({1})", novos.Count, Pastas.Tamanho(enviado)) : ""));
                await AvisarMudancaAsync(n.Id, num);
                Ambiente.Anotar(new EntradaHistorico { JogoId = n.Id, NomeJogo = n.Nome, Destino = Provedor is ProvedorGoogle ? "Drive" : Provedor is ProvedorWebDav ? "WebDAV" : "Pasta", Tipo = "enviado", Versao = num, Bytes = bytes, Arquivos = arquivos.Count, DeQuem = Ambiente.Estado.NomeAparelho, Motivo = causa, Automatico = automatico });
                return new(true, L.F("Enviado para a nuvem (versão {0}).", num));
            }
            finally
            {
                try { File.Delete(zip); } catch { }
                if (!gravou && nomePacote != null) { await DescartarSeOrfao(n.Id, nomePacote); }
            }
        }

        // =============================== PONTE COM APARELHOS (3DS...) ===============================
        /// <summary>
        /// Manda DIRETO PARA A NUVEM o conteúdo de "origem" no lugar da subpasta "prefixo" do jogo (ex.: um save do 3DS em
        /// "00055d00/data/00000001/"), sem mexer em pasta nenhuma deste PC: vira uma versão nova com o resto igual. Os
        /// aparelhos ligados ao jogo (Azahar, Citra...) baixam pelo caminho normal. Recusa pasta vazia e save em branco por
        /// cima de save com conteúdo. quem = nome de quem mandou (aparece nas versões). null = deu certo (e o número da versão).
        /// </summary>
        public async Task<(string erro, int versao)> SubstituirNaNuvemAsync(string id, string prefixo, string origem, string quem, string causa, CancellationToken ct = default)
        {
            if (await BloqueioAsync() is { } bloq) return (bloq, 0);
            if (causa is "3ds" or "switch") id=(await JogoAsync(id))?.PerfilDe ?? id;
            prefixo = (prefixo ?? "").Replace('\\', '/').Trim('/') + "/";
            using var trava = await Task.Run(() => Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
            if (trava == null) return (L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."), 0);
            var ret = await Task.Run(() => Pastas.Olhar(origem), ct);
            if (ret.Erro != null) return (ret.Erro, 0);
            if (ret.Arquivos.Count == 0) return (L.T("A pasta está vazia: não há o que enviar."), 0);
            Directory.CreateDirectory(Ambiente.PastaTemp);
            for (int tentativa = 0; tentativa < 3; tentativa++)
            {
                var (n, et) = await LerJogoAsync(id);
                if (n == null) return (L.T("Esse jogo não existe na nuvem."), 0);
                if (JogoMaisNovo(n) is { } velho) return (velho, 0);
                var atuais = n.Atual?.Arquivos ?? new();
                var antesAqui = atuais.Where(a => a.Caminho.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase)).ToList();
                if (ret.PokemonRuim) { Reg.Erro(SavePokemon.Alerta); return (SavePokemon.Alerta,0); }
                    if (ret.TemSave && ConferirPonte(id, n.Nome, antesAqui.Sum(a => a.Tamanho), ret.Bytes) is string alerta)
                        return (alerta, 0);
                    if (ret.EmBranco && antesAqui.Count > 0 && !(n.Atual?.EmBranco ?? false))
                    return (L.T("RECUSEI enviar: os arquivos recebidos estão em branco e a nuvem tem save com conteúdo."), 0);
                int num = (n.Atual?.Numero ?? 0) + 1;
                var nomePacote = $"p{num:D6}-{EsteAparelho.Substring(0, 6)}.zip";
                var conhecido = new Dictionary<string, (string pacote, string entrada)>(StringComparer.Ordinal);
                foreach (var v in Versoes(n))
                    foreach (var a in v.Arquivos)
                    {
                        var onde = a.Pacote ?? v.Zip;
                        if (onde != null && !conhecido.ContainsKey(a.Sha256)) conhecido[a.Sha256] = (onde, a.Entrada ?? a.Caminho);
                    }
                var novos = ret.Arquivos.Where(a => !conhecido.ContainsKey(a.Sha256)).GroupBy(a => a.Sha256).Select(g => g.First()).ToList();
                var zip = Path.Combine(Ambiente.PastaTemp, Guid.NewGuid().ToString("N") + ".zip");
                bool gravou = false;
                try
                {
                    if (novos.Count > 0)
                    {
                        var erro = await Task.Run(() => CriarPacote(origem, novos, zip), ct);
                        if (erro != null) return (erro, 0);
                        await Provedor.EnviarArquivoAsync($"jogos/{n.Id}/{nomePacote}", zip, ct);
                    }
                    var noNovo = new HashSet<string>(novos.Select(a => a.Sha256), StringComparer.Ordinal);
                    var lista = atuais.Where(a => !a.Caminho.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase))
                        .Select(a => new ArquivoInfo { Caminho = a.Caminho, Tamanho = a.Tamanho, Sha256 = a.Sha256, Pacote = a.Pacote ?? n.Atual.Zip, Entrada = a.Entrada ?? a.Caminho }).ToList();
                    foreach (var a in ret.Arquivos)
                    {
                        var (p, e) = noNovo.Contains(a.Sha256) ? (nomePacote, a.Sha256) : conhecido[a.Sha256];
                        lista.Add(new ArquivoInfo { Caminho = prefixo + a.Caminho, Tamanho = a.Tamanho, Sha256 = a.Sha256, Pacote = p, Entrada = e });
                    }
                    lista.Sort((x, y) => string.CompareOrdinal(x.Caminho.ToLowerInvariant(), y.Caminho.ToLowerInvariant()));
                    if (n.Atual != null) n.Anteriores.Insert(0, n.Atual);
                    var comuns = n.Anteriores.Where(x => !x.ParaSempre).ToList();
                    while (comuns.Count > VersoesGuardadas - 1) { var velha = comuns[^1]; comuns.RemoveAt(comuns.Count - 1); n.Anteriores.Remove(velha); }
                    bool branco = ret.EmBranco && lista.All(x => x.Caminho.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase));
                    n.Atual = new Versao
                    {
                        Numero = num, Aparelho = EsteAparelho, NomeAparelho = string.IsNullOrWhiteSpace(quem) ? Ambiente.Estado.NomeAparelho : quem,
                        QuandoUtc = DateTime.UtcNow, Zip = null, Bytes = lista.Sum(x => x.Tamanho), EmBranco = branco, Arquivos = lista, Motivo = causa,
                    };
                    n.Formato = 2;
                    if (Minha is { } vm) n.VersaoApp = vm.ToString(3);
                    ct.ThrowIfCancellationRequested();
                    try { await GravarJogoAsync(CJogo(n.Id), Json.Bytes(n), et, ct); gravou = true; }
                    catch (ConflitoNaNuvemException) { await Task.Delay(400, ct); continue; }   // outro aparelho gravou junto: tenta de novo
                    await LimparPacotesAsync(n);
                    await AvisarMudancaAsync(n.Id, num);
                    Reg.Transferencia(L.F("\"{0}\": {1} arquivo(s) recebidos de {2} foram direto para a nuvem (versão {3})", n.Nome, ret.Arquivos.Count, quem, num));
                    Ambiente.Anotar(new EntradaHistorico { JogoId = n.Id, NomeJogo = n.Nome, Destino = Provedor is ProvedorGoogle ? "Drive" : Provedor is ProvedorWebDav ? "WebDAV" : "Pasta", Tipo = "enviado", Versao = num, Bytes = ret.Bytes, Arquivos = ret.Arquivos.Count, DeQuem = quem, Motivo = causa });
                    return (null, num);
                }
                finally
                {
                    try { File.Delete(zip); } catch { }
                    if (!gravou && novos.Count > 0) { await DescartarSeOrfao(n.Id, nomePacote); }
                }
            }
            return (L.T("Outro aparelho está mexendo neste jogo agora. Tente de novo."), 0);
        }

        /// <summary>
        /// 0.8 (RetroArch pela rede): grava na nuvem uma versão nova = a atual + os arquivos "enviar" (lidos de "origem", com
        /// o mesmo caminho) − os "apagar". O resto do jogo fica igual (o que outro aparelho mandou no meio do caminho não se
        /// perde). Arquivo em branco por cima de um com conteúdo é deixado de fora. Não mexe em pasta nenhuma deste PC.
        /// Devolve (erro, versão, quantos arquivos mudaram). Nada para mudar = (null, versão atual, 0).
        /// </summary>
        public async Task<(string erro, int versao, int mudados)> MudarNaNuvemAsync(string id, string origem, IReadOnlyCollection<string> enviar, IReadOnlyCollection<string> apagar, string quem, string causa, CancellationToken ct = default)
        {
            if (await BloqueioAsync() is { } bloq) return (bloq, 0, 0);
            using var trava = await Task.Run(() => Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
            if (trava == null) return (L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."), 0, 0);
            if (causa=="r4") id=(await JogoAsync(id))?.PerfilDe ?? id;
            var lidos = new List<(ArquivoInfo a, bool branco)>();
            foreach (var rel in enviar.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                var f = Pastas.Dentro(origem, rel);
                if (!File.Exists(f) || Pastas.Ignorado(rel)) continue;
                if (SavePokemon.Corrompido(f)) { Reg.Erro(SavePokemon.Alerta); return (SavePokemon.Alerta,0,0); }
                try { var (sha, br) = Pastas.Hash(f); lidos.Add((new ArquivoInfo { Caminho = rel, Tamanho = new FileInfo(f).Length, Sha256 = sha }, br)); }
                catch (IOException ex) { return (L.F("Não consegui ler {0} ({1}).", rel, ex.Message), 0, 0); }
            }
            var tirar = new HashSet<string>(apagar ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            Directory.CreateDirectory(Ambiente.PastaTemp);
            for (int tentativa = 0; tentativa < 3; tentativa++)
            {
                var (n, et) = await LerJogoAsync(id);
                if (n == null) return (L.T("Esse jogo não existe na nuvem."), 0, 0);
                if (JogoMaisNovo(n) is { } velho) return (velho, 0, 0);
                var atuais = n.Atual?.Arquivos ?? new();
                var porCaminho = atuais.ToDictionary(a => a.Caminho, StringComparer.OrdinalIgnoreCase);
                // o que muda de verdade: arquivo novo/diferente (sem branco por cima de conteúdo) e o que sai
                var muda = lidos.Where(x => !(porCaminho.TryGetValue(x.a.Caminho, out var c) && c.Sha256 == x.a.Sha256))
                    .Where(x => !(x.branco && porCaminho.TryGetValue(x.a.Caminho, out var c2) && !EmBrancoNaNuvem(c2, n))).Select(x => x.a).ToList();
                var sai = tirar.Where(t => porCaminho.ContainsKey(t) && !lidos.Any(x => x.a.Caminho.Equals(t, StringComparison.OrdinalIgnoreCase))).ToList();
                if (causa != "voltou-zip")
                        foreach (var a in muda)
                            if (porCaminho.TryGetValue(a.Caminho, out var anterior) &&
                                ConferirPonte(id, n.Nome, anterior.Tamanho, a.Tamanho) is string alerta)
                                return (alerta, 0, 0);
                    if (muda.Count == 0 && sai.Count == 0) return (null, n.Atual?.Numero ?? 0, 0);
                int num = (n.Atual?.Numero ?? 0) + 1;
                var nomePacote = $"p{num:D6}-{EsteAparelho.Substring(0, 6)}.zip";
                var conhecido = new Dictionary<string, (string pacote, string entrada)>(StringComparer.Ordinal);
                foreach (var v in Versoes(n))
                    foreach (var a in v.Arquivos)
                    {
                        var onde = a.Pacote ?? v.Zip;
                        if (onde != null && !conhecido.ContainsKey(a.Sha256)) conhecido[a.Sha256] = (onde, a.Entrada ?? a.Caminho);
                    }
                var novos = muda.Where(a => !conhecido.ContainsKey(a.Sha256)).GroupBy(a => a.Sha256).Select(g => g.First()).ToList();
                var zip = Path.Combine(Ambiente.PastaTemp, Guid.NewGuid().ToString("N") + ".zip");
                bool gravou = false;
                try
                {
                    if (novos.Count > 0)
                    {
                        var erro = await Task.Run(() => CriarPacote(origem, novos, zip), ct);
                        if (erro != null) return (erro, 0, 0);
                        await Provedor.EnviarArquivoAsync($"jogos/{n.Id}/{nomePacote}", zip, ct);
                    }
                    var noNovo = new HashSet<string>(novos.Select(a => a.Sha256), StringComparer.Ordinal);
                    var trocados = new HashSet<string>(muda.Select(a => a.Caminho).Concat(sai), StringComparer.OrdinalIgnoreCase);
                    var lista = atuais.Where(a => !trocados.Contains(a.Caminho))
                        .Select(a => new ArquivoInfo { Caminho = a.Caminho, Tamanho = a.Tamanho, Sha256 = a.Sha256, Pacote = a.Pacote ?? n.Atual.Zip, Entrada = a.Entrada ?? a.Caminho }).ToList();
                    foreach (var a in muda)
                    {
                        var (p, e) = noNovo.Contains(a.Sha256) ? (nomePacote, a.Sha256) : conhecido[a.Sha256];
                        lista.Add(new ArquivoInfo { Caminho = a.Caminho, Tamanho = a.Tamanho, Sha256 = a.Sha256, Pacote = p, Entrada = e });
                    }
                    lista.Sort((x, y) => string.CompareOrdinal(x.Caminho.ToLowerInvariant(), y.Caminho.ToLowerInvariant()));
                    if (n.Atual != null) n.Anteriores.Insert(0, n.Atual);
                    var comuns = n.Anteriores.Where(x => !x.ParaSempre).ToList();
                    while (comuns.Count > VersoesGuardadas - 1) { var velha = comuns[^1]; comuns.RemoveAt(comuns.Count - 1); n.Anteriores.Remove(velha); }
                    n.Atual = new Versao
                    {
                        Numero = num, Aparelho = EsteAparelho, NomeAparelho = string.IsNullOrWhiteSpace(quem) ? Ambiente.Estado.NomeAparelho : quem,
                        QuandoUtc = DateTime.UtcNow, Zip = null, Bytes = lista.Sum(x => x.Tamanho), EmBranco = false, Arquivos = lista, Motivo = causa,
                    };
                    n.Formato = 2;
                    if (Minha is { } vm) n.VersaoApp = vm.ToString(3);
                    ct.ThrowIfCancellationRequested();
                    try { await GravarJogoAsync(CJogo(n.Id), Json.Bytes(n), et, ct); gravou = true; }
                    catch (ConflitoNaNuvemException) { await Task.Delay(400, ct); continue; }
                    await LimparPacotesAsync(n);
                    await AvisarMudancaAsync(n.Id, num);
                    Reg.Transferencia(L.F("\"{0}\": {1} arquivo(s) mudados por {2} foram direto para a nuvem (versão {3})", n.Nome, muda.Count + sai.Count, quem, num));
                    Ambiente.Anotar(new EntradaHistorico { JogoId = n.Id, NomeJogo = n.Nome, Destino = Provedor is ProvedorGoogle ? "Drive" : Provedor is ProvedorWebDav ? "WebDAV" : "Pasta", Tipo = "enviado", Versao = num, Bytes = muda.Sum(a => a.Tamanho), Arquivos = muda.Count + sai.Count, DeQuem = quem, Motivo = causa });
                    return (null, num, muda.Count + sai.Count);
                }
                finally
                {
                    try { File.Delete(zip); } catch { }
                    if (!gravou && novos.Count > 0) { await DescartarSeOrfao(n.Id, nomePacote); }
                }
            }
            return (L.T("Outro aparelho está mexendo neste jogo agora. Tente de novo."), 0, 0);
        }

        /// <summary>O arquivo da nuvem é "em branco"? Sem baixar: só sabemos pela versão inteira; na dúvida, diz que tem conteúdo.</summary>
        static bool EmBrancoNaNuvem(ArquivoInfo a, JogoNuvem n) => a.Tamanho == 0 || (n.Atual?.EmBranco ?? false);

        /// <summary>
        /// Deixa "destino" IGUAL à versão atual da nuvem (baixando só o que é diferente e tirando o que sobra). É uma pasta do
        /// próprio GameModeSync (o "espelho" que o 3DS lê), nunca a pasta de um emulador. Devolve o erro ou null.
        /// </summary>
        public async Task<string> EspelharAsync(string id, string destino, CancellationToken ct = default)
        {
            var (n, _) = await LerJogoAsync(id);
            if (n == null) return L.T("Esse jogo não existe na nuvem.");
            Directory.CreateDirectory(destino);
            var v = n.Atual;
            var aqui = Pastas.Olhar(destino);
            var lista = v?.Arquivos ?? new();
            var iguais = new HashSet<string>(lista.Where(a => aqui.Arquivos.Any(x => string.Equals(x.Caminho, a.Caminho, StringComparison.OrdinalIgnoreCase) && x.Sha256 == a.Sha256)).Select(a => a.Caminho), StringComparer.OrdinalIgnoreCase);
            if (v != null)
            {
                var temp = Path.Combine(Ambiente.PastaTemp, Guid.NewGuid().ToString("N"));
                try
                {
                    var (erro, _, _) = await MontarVersaoAsync(n, v, temp, iguais, ct);
                    if (erro != null) return erro;
                    foreach (var a in lista.Where(a => !iguais.Contains(a.Caminho)))
                    {
                        var para = Pastas.Dentro(destino, a.Caminho);
                        Directory.CreateDirectory(Path.GetDirectoryName(para));
                        File.Copy(Pastas.Dentro(temp, a.Caminho), para, true);
                    }
                }
                finally { try { Directory.Delete(temp, true); } catch { } }
            }
            var manter = new HashSet<string>(lista.Select(a => a.Caminho), StringComparer.OrdinalIgnoreCase);
            foreach (var a in aqui.Arquivos.Where(a => !manter.Contains(a.Caminho))) { try { File.Delete(Pastas.Dentro(destino, a.Caminho)); } catch { } }
            return null;
        }

        /// <summary>A versão atual e as anteriores (as que a nuvem guarda).</summary>
        static IEnumerable<Versao> Versoes(JogoNuvem n) => (n.Atual != null ? new[] { n.Atual } : Array.Empty<Versao>()).Concat(n.Anteriores ?? new());

        /// <summary>Monta o pacote com os arquivos novos (nome dentro = SHA-256), conferindo que cada um não mudou desde que foi olhado.</summary>
        static string CriarPacote(string pasta, List<ArquivoInfo> novos, string zip)
        {
            using var fs = new FileStream(zip, FileMode.Create, FileAccess.ReadWrite);
            using var z = new ZipArchive(fs, ZipArchiveMode.Create);
            foreach (var a in novos)
            {
                var e = z.CreateEntry(a.Sha256, CompressionLevel.Optimal);
                using var de = new FileStream(Pastas.Dentro(pasta, a.Caminho), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                string sha;
                using (var para = e.Open()) (sha, _) = Pastas.Hash(de, de.Length, para);
                if (sha != a.Sha256) return L.T("O save mudou enquanto eu enviava (o jogo ainda está gravando?). Tento de novo na próxima vez.");
            }
            return null;
        }

        /// <summary>
        /// Tira da nuvem os pacotes/zips que NENHUMA versão guardada usa mais. Só os com número até o da versão atual: um
        /// pacote mais novo pode ser de outro aparelho enviando agora (ainda sem o jogo.json gravado).
        /// </summary>
        // Uma queda de rede pode perder só a resposta de gravação. Preserve o pacote em caso de dúvida.
        async Task DescartarSeOrfao(string id, string pacote)
        {
            try
            {
                var confirmado = await JogoAsync(id);
                if (confirmado != null && !Pacotes(Versoes(confirmado)).Contains(pacote))
                    await Provedor.ApagarAsync($"jogos/{id}/{pacote}");
            }
            catch (Exception ex) { Reg.Info(ex.Message); }
        }

        async Task LimparPacotesAsync(JogoNuvem n, HashSet<string> candidatos = null)
        {
            try
            {
                var usados = Pacotes(Versoes(n));
                var pasta = $"jogos/{n.Id}";
                var nomes = await Provedor.ListarAsync(pasta);
                if (nomes.Contains("p"))
                    nomes.AddRange((await Provedor.ListarAsync(pasta + "/p")).Select(x => "p/" + x));
                foreach (var nome in nomes.Where(x => !usados.Contains(x) && PacoteRemovivel(x,n) &&
                    (candidatos?.Contains(x) ?? System.Text.RegularExpressions.Regex.IsMatch(x,@"^(?:p/)?[pv]\d{6}-[^/\\]+\.zip$"))))
                {
                    var atual = await JogoAsync(n.Id);
                    if (atual == null || Pacotes(Versoes(atual)).Contains(nome)) continue;
                    await Provedor.ApagarAsync($"{pasta}/{nome}");
                }
            }
            catch (Exception ex) when (candidatos == null) { Reg.Erro(ex.Message); }
        }

        /// <summary>
        /// Monta em "destino" os arquivos da versão v (menos os de "pular", que este aparelho já tem iguais), baixando só os
        /// pacotes necessários e conferindo tamanho e SHA-256 de cada arquivo. Serve para o formato 1 (zip da versão) e o 2.
        /// Devolve (erro, quantos arquivos, quantos bytes baixados).
        /// </summary>
        internal async Task<(string erro, int arquivos, long baixado)> MontarVersaoAsync(JogoNuvem n, Versao v, string destino, ISet<string> pular, CancellationToken ct)
        {
            Directory.CreateDirectory(destino);
            int qtd = 0; long baixado = 0;
            foreach (var g in v.Arquivos.Where(a => pular == null || !pular.Contains(a.Caminho)).GroupBy(a => a.Pacote ?? v.Zip, StringComparer.OrdinalIgnoreCase))
            {
                if (g.Key == null) return (L.T("a versão não diz onde estão os arquivos."), qtd, baixado);
                var zip = Path.Combine(destino, "..", Guid.NewGuid().ToString("N") + ".zip");
                try
                {
                    await Provedor.BaixarArquivoAsync($"jogos/{n.Id}/{g.Key}", zip, ct);
                    baixado += new FileInfo(zip).Length;
                    var erro = await Task.Run(() =>
                    {
                        try
                        {
                            using var z = ZipFile.OpenRead(zip);
                            foreach (var a in g)
                            {
                                var e = z.GetEntry(a.Entrada ?? a.Caminho);
                                if (e == null) return L.F("falta um arquivo na cópia da nuvem ({0}).", a.Caminho);
                                var alvo = Pastas.Dentro(destino, a.Caminho);
                                Directory.CreateDirectory(Path.GetDirectoryName(alvo));
                                string sha;
                                using (var de = e.Open())
                                using (var para = new FileStream(alvo, FileMode.Create, FileAccess.Write))
                                    (sha, _) = Pastas.Hash(de, e.Length, para);
                                if (sha != a.Sha256 || new FileInfo(alvo).Length != a.Tamanho) return L.F("a cópia da nuvem está estragada ({0}).", a.Caminho);
                                if (a.Pacote == null) File.SetLastWriteTime(alvo, e.LastWriteTime.DateTime);
                                qtd++;
                            }
                            return null;
                        }
                        catch (InvalidDataException ex) { return L.F("a cópia da nuvem está estragada ({0}).", ex.Message); }
                    }, ct);
                    if (erro != null) return (erro, qtd, baixado);
                }
                catch (FileNotFoundException) { return (L.F("falta um arquivo na cópia da nuvem ({0}).", g.Key), qtd, baixado); }
                finally { try { File.Delete(zip); } catch { } }
            }
            return (null, qtd, baixado);
        }

        /// <summary>
        /// Traz a versão v para a pasta deste aparelho. baseDepois: qual versão fica como "base" (null = a própria v com
        /// os arquivos que ficaram na pasta). Arquivos que só existem aqui ficam (regra 5).
        /// </summary>
        async Task<Resultado> BaixarAsync(JogoLocal l, JogoNuvem n, Versao v, string motivo, bool escolhido, Versao baseDepois, CancellationToken ct, string causa = "nuvem-mais-nova", bool automatico = false)
        {
            var aberto = EmuladorAberto(l);
            if (aberto != null) return Falha(n, L.F("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.", aberto));
            var temp = Path.Combine(Ambiente.PastaTemp, Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(temp);
                var ext = Path.Combine(temp, "x");
                var r = await Task.Run(() => Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa), ct);
                if (r.Erro != null) return Falha(n, r.Erro);
                if (ForaDoFormatoDs(l, r, v)) return Falha(n, AvisoDs);
                v=Filtrar(l,v);
                if (l.Mapa!=null && v.Arquivos.Count==0) return Falha(n,L.T("Essa cópia não tem save (está vazia ou em branco)."));
                var avisoState=AvisoState(l,v);
                if (avisoState!=null) Reg.Erro(avisoState);
                if (v.EmBranco && r.TemSave && !escolhido)
                    return Falha(n, L.T("RECUSEI baixar: a nuvem só tem arquivos em branco e este aparelho tem save com conteúdo."));
                // só o que é DIFERENTE daqui é baixado (os arquivos iguais já estão na pasta)
                var aqui = r.Arquivos.ToDictionary(x => x.Caminho, x => x.Sha256, StringComparer.OrdinalIgnoreCase);
                var iguais = new HashSet<string>(v.Arquivos.Where(a => aqui.TryGetValue(a.Caminho, out var s) && s == a.Sha256).Select(a => a.Caminho), StringComparer.OrdinalIgnoreCase);
                var (erroMontar, _, _) = await MontarVersaoAsync(n, v, ext, iguais, ct);
                if (erroMontar != null) return Falha(n, L.F("RECUSEI baixar: {0} O save deste aparelho não foi mexido.", erroMontar));

                string copia = null;
                if (r.Arquivos.Count > 0) copia = await Task.Run(() => Backup(l, n.Nome, motivo), ct);

                await Task.Run(() =>
                {
                    var conferencia = Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa);
                    if (conferencia.Erro != null || !Pastas.Iguais(r.Arquivos,conferencia.Arquivos))
                        throw new IOException(L.T("O save mudou durante o download. Confira antes de continuar."));
                    foreach (var a in v.Arquivos)
                    {
                        if (iguais.Contains(a.Caminho)) continue;
                        var de = Pastas.Dentro(ext, a.Caminho);
                        var para = Pastas.Dentro(l.Pasta, a.Caminho);
                        Directory.CreateDirectory(Path.GetDirectoryName(para));
                        var tmp = para + Guid.NewGuid().ToString("N") + ".gms-tmp";
                        File.Copy(de, tmp, false);
                        File.SetLastWriteTimeUtc(tmp, File.GetLastWriteTimeUtc(de));
                        if (EmuladorAberto(l) is string abriu)
                        {
                            File.Delete(tmp);
                            throw new IOException(L.F("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.",abriu));
                        }
                        File.Move(tmp, para, true);
                    }
                }, ct);

                var depois = await Task.Run(() => Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa), ct);
                if (baseDepois != null) GravarBase(l.Id, baseDepois.Numero, Filtrar(l,baseDepois.Arquivos));
                else GravarBase(l.Id, v.Numero, depois.Arquivos);
                Reg.Transferencia(L.F("\"{0}\": baixada a versão {1} (de {2})", n.Nome, v.Numero, v.NomeAparelho) + (copia != null ? L.F("; cópia do save anterior em {0}", copia) : ""));
                Ambiente.Anotar(new EntradaHistorico { JogoId = n.Id, NomeJogo = n.Nome, Destino = Ambiente.Estado.NomeAparelho, Tipo = "baixado", Versao = v.Numero, Bytes = v.Arquivos.Sum(x => x.Tamanho), Arquivos = v.Arquivos.Count, DeQuem = v.NomeAparelho, Motivo = causa, Automatico = automatico });
                return new(true, (avisoState==null ? "" : avisoState+"\n") + L.F("Baixado da nuvem (versão {0}, de {1}).", v.Numero, v.NomeAparelho) + (copia != null ? " " + L.T("O save anterior foi guardado.") : ""));
            }
            finally { try { Directory.Delete(temp, true); } catch { } }
        }

        /// <summary>
        /// JUNTAR: os dois lados mudaram arquivos diferentes. Guarda cópia da pasta, traz da nuvem SÓ os arquivos que mudaram
        /// lá (conferidos pelo SHA-256), mantém os que mudaram aqui e envia o resultado como versão nova para todos.
        /// </summary>
        async Task<Resultado> JuntarAsync(JogoLocal l, JogoNuvem n, string et, CancellationToken ct, bool automatico)
        {
            var aberto = EmuladorAberto(l);
            if (aberto != null) return Falha(n, L.F("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.", aberto));
            var v = Filtrar(l,n.Atual);
            var temp = Path.Combine(Ambiente.PastaTemp, Guid.NewGuid().ToString("N"));
            int trazidos;
            try
            {
                Directory.CreateDirectory(temp);
                var ext = Path.Combine(temp, "x");
                var r = await Task.Run(() => Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa), ct);
                if (r.Erro != null) return Falha(n, r.Erro);
                if (!PodeJuntar(FiltrarBase(l,l.BaseArquivos), r.Arquivos, v.Arquivos))   // mudou de novo enquanto lia
                    return new(false, L.F("O save mudou AQUI e também na nuvem (em {0}). Escolha qual fica.", v.NomeAparelho));
                var trazer = ArquivosMudados(FiltrarBase(l,l.BaseArquivos), v.Arquivos, false).ToList();
                var naoTrazer = new HashSet<string>(v.Arquivos.Select(a => a.Caminho).Where(p => !trazer.Contains(p, StringComparer.OrdinalIgnoreCase)), StringComparer.OrdinalIgnoreCase);
                var (erroMontar, _, _) = await MontarVersaoAsync(n, v, ext, naoTrazer, ct);
                if (erroMontar != null) return Falha(n, L.F("RECUSEI baixar: {0} O save deste aparelho não foi mexido.", erroMontar));
                await Task.Run(() =>
                {
                    Backup(l, n.Nome, "antes-de-juntar");
                    foreach (var p in trazer)
                    {
                        var a = v.Arquivos.First(x => string.Equals(x.Caminho, p, StringComparison.OrdinalIgnoreCase));
                        var de = Pastas.Dentro(ext, a.Caminho);
                        var para = Pastas.Dentro(l.Pasta, a.Caminho);
                        Directory.CreateDirectory(Path.GetDirectoryName(para));
                        var tmp = para + Guid.NewGuid().ToString("N") + ".gms-tmp";
                        File.Copy(de, tmp, false);
                        File.SetLastWriteTimeUtc(tmp, File.GetLastWriteTimeUtc(de));
                        if (EmuladorAberto(l) is string abriu)
                        {
                            File.Delete(tmp);
                            throw new IOException(L.F("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.",abriu));
                        }
                        File.Move(tmp, para, true);
                    }
                }, ct);
                trazidos = trazer.Count;
            }
            finally { try { Directory.Delete(temp, true); } catch { } }
            Reg.Info(L.F("\"{0}\": juntou {1} arquivo(s) que mudaram em {2} com os que mudaram aqui", n.Nome, trazidos, v.NomeAparelho));
            var e = await EnviarAsync(l, n, et, false, ct, "juntou", automatico);
            return e.Ok ? new(true, L.F("Juntou: trouxe {0} arquivo(s) de {1}, manteve os daqui e enviou o resultado como versão nova.", trazidos, v.NomeAparelho)) : e;
        }

        /// <summary>Volta o jogo para uma versão antiga: baixa ela (com cópia do atual) e envia como versão nova para todos.</summary>
        public async Task<Resultado> RestaurarAsync(string id, int numero, CancellationToken ct = default)
        {
            if (await BloqueioAsync() is { } bloq) return new(false, bloq);
            using var trava = await Task.Run(() => Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
            if (trava == null) return new(false, L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."));
            Ambiente.ConferirEstado();
            var l = Ambiente.Jogo(id);
            if (l == null) return new(false, L.T("Este jogo não está ligado a uma pasta deste aparelho."));
            var (n, et) = await LerJogoAsync(id);
            if (n?.Atual == null) return new(false, L.T("A nuvem não tem save deste jogo."));
            if (n.Atual.Numero == numero) return await BaixarAsync(l, n, n.Atual, "antes-de-voltar", true, null, ct, "voltou-" + numero);
            var v = n.Anteriores.FirstOrDefault(x => x.Numero == numero);
            if (v == null) return new(false, L.T("Essa versão não existe mais."));
            var b = await BaixarAsync(l, n, v, "antes-de-voltar", true, n.Atual, ct, "voltou-" + numero);
            if (!b.Ok) return b;
            var e = await EnviarAsync(l, n, et, true, ct, "voltou-" + numero);
            return e.Ok ? new(true, L.F("Voltou para a versão {0}; ela foi enviada como versão nova para todos os aparelhos.", numero)) : e;
        }

        // =============================== "BILHETINHO" DE MUDANÇA ===============================
        /// <summary>Arquivo pequeno na nuvem que muda a cada envio: os outros aparelhos olham SÓ ele a cada 30 s (bem leve).</summary>
        const string Bilhete = "mudancas.json";
        sealed class Mudanca { public string Aparelho { get; set; } public string Jogo { get; set; } public int Versao { get; set; } public DateTime QuandoUtc { get; set; } }
        string _bilheteVisto;

        /// <summary>Depois de enviar (ou excluir): "mudou algo". Se falhar, tudo bem: o automático de 5 min continua.</summary>
        async Task AvisarMudancaAsync(string jogo, int versao)
        {
            try { await Provedor.GravarAsync(Bilhete, Json.Bytes(new Mudanca { Aparelho = EsteAparelho, Jogo = jogo, Versao = versao, QuandoUtc = DateTime.UtcNow }), null); }
            catch { }
        }

        /// <summary>
        /// Outro aparelho enviou algo desde a última olhada? (lê só o bilhetinho). A primeira olhada só guarda como está.
        /// Mudança feita por este mesmo aparelho não conta.
        /// </summary>
        public async Task<bool> MudouNaNuvemAsync()
        {
            Lido l;
            try { l = await Provedor.LerAsync(Bilhete); } catch { return false; }
            var agora = l == null ? "" : System.Text.Encoding.UTF8.GetString(l.Dados);
            var antes = _bilheteVisto;
            _bilheteVisto = agora;
            if (antes == null || antes == agora || l == null) return false;
            try { return Json.Ler<Mudanca>(l.Dados)?.Aparelho != EsteAparelho; } catch { return true; }
        }

        // =============================== VISTORIA ===============================
        /// <summary>
        /// Confere se os arquivos de um jogo estão mesmo na nuvem: o zip da versão atual e os das versões "para sempre".
        /// Só lê. Devolve o problema ou null.
        /// </summary>
        public async Task<string> ConferirNaNuvemAsync(JogoNuvem n)
        {
            if (n?.Atual == null) return null;
            List<string> tem;
            try { tem = await Provedor.ListarAsync($"jogos/{n.Id}"); }
            catch (Exception ex) { return L.F("Não consegui ler a nuvem: {0}", ex.Message); }
            // cada versão precisa de TODOS os pacotes/zips que ela usa (formato 2: um arquivo pode estar num pacote antigo)
            var faltam = new[] { n.Atual }.Concat(n.Anteriores.Where(v => v.ParaSempre))
                .Where(v => v.Arquivos.Select(a => a.Pacote ?? v.Zip).Where(x => x != null).Distinct().Any(p => !tem.Contains(p, StringComparer.OrdinalIgnoreCase))).Select(v => v.Numero).ToList();
            return faltam.Count == 0 ? null : L.F("Falta na nuvem o arquivo da(s) versão(ões) {0}. Sincronize de um aparelho que tenha o save certo para enviar de novo.", string.Join(", ", faltam));
        }

        // =============================== APP DESATUALIZADO ===============================
        static Version Ver(string s) => Version.TryParse(s, out var v) ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null;
        /// <summary>A versão deste app (null nos testes = não confere).</summary>
        Version Minha => Ambiente.VersaoApp is { } v ? new Version(v.Major, v.Minor, Math.Max(0, v.Build)) : null;
        (string msg, AparelhoInfo quem, DateTime quando) _bloqueio;

        /// <summary>
        /// Outro aparelho (visto nos últimos 60 dias) usa um GameModeSync MAIS NOVO? Então este não sincroniza até atualizar,
        /// para um app velho nunca mexer no que um app novo gravou. Devolve a explicação, ou null. Lido no máximo a cada 2 min.
        /// </summary>
        public async Task<string> BloqueioAsync(bool forcar = false)
        {
            var minha = Minha;
            if (minha == null) return null;
            if (!forcar && DateTime.UtcNow - _bloqueio.quando < TimeSpan.FromMinutes(2)) return _bloqueio.msg;
            AparelhoInfo novo = null;
            try
            {
                novo = (await AparelhosAsync()).Where(a => a.Id != EsteAparelho && DateTime.UtcNow - a.VistoUtc < TimeSpan.FromDays(60) && Ver(a.Versao) is { } v && v > minha)
                    .OrderByDescending(a => Ver(a.Versao)).FirstOrDefault();
            }
            catch { return _bloqueio.msg; }   // sem nuvem agora: fica como estava
            var msg = novo == null ? null : L.F("Não dá para sincronizar: o aparelho \"{0}\" usa o GameModeSync {1} e este está no {2}. Atualize este aparelho (Configurações → Procurar atualização).", novo.Nome, Ver(novo.Versao).ToString(3), minha.ToString(3));
            if (msg != null && _bloqueio.msg == null) Reg.Erro(msg);
            _bloqueio = (msg, novo, DateTime.UtcNow);
            return msg;
        }

        /// <summary>A última resposta de BloqueioAsync (para a tela, sem ir à nuvem).</summary>
        public string Bloqueio => _bloqueio.msg;

        /// <summary>Versões dos outros aparelhos que estão MAIS VELHAS que este app (para avisar "esse aparelho precisa atualizar").</summary>
        public bool EstaDesatualizado(AparelhoInfo a) => Minha is { } m && a.Id != EsteAparelho && Ver(a.Versao) is { } v && v < m;
        /// <summary>Esse aparelho usa um GameModeSync mais novo que este?</summary>
        public bool EhMaisNovo(AparelhoInfo a) => Minha is { } m && a.Id != EsteAparelho && Ver(a.Versao) is { } v && v > m;

        /// <summary>O jogo foi gravado por um GameModeSync mais novo? Então este não mexe (mesmo sem saber dos aparelhos).</summary>
        string JogoMaisNovo(JogoNuvem n) =>
            Minha is { } m && Ver(n?.VersaoApp) is { } vj && vj > m
                ? L.F("Não dá para sincronizar \"{0}\": ele foi gravado pelo GameModeSync {1} e este aparelho está no {2}. Atualize este aparelho.", n.Nome, vj.ToString(3), m.ToString(3))
                : null;

        // =============================== VERSÕES: PARA SEMPRE, NOTAS, O QUE MUDOU ===============================
        public const int ParaSempreMaximo = 20;

        /// <summary>Marca/desmarca "guardar para sempre" e/ou troca a nota de uma versão (vale para todos). null = deu certo.</summary>
        public async Task<string> MarcarVersaoAsync(string id, int numero, bool? paraSempre = null, string nota = null)
        {
            for (int tentativa = 0; tentativa < 3; tentativa++)
            {
                var (j, et) = await LerJogoAsync(id);
                if (j == null) return L.T("Esse jogo não existe na nuvem.");
                var v = j.Atual?.Numero == numero ? j.Atual : j.Anteriores.FirstOrDefault(x => x.Numero == numero);
                if (v == null) return L.T("Essa versão não existe mais.");
                if (paraSempre == true && !v.ParaSempre && new[] { j.Atual }.Concat(j.Anteriores).Count(x => x?.ParaSempre == true) >= ParaSempreMaximo)
                    return L.F("Já tem {0} versões guardadas para sempre. Tire uma antes.", ParaSempreMaximo);
                if (paraSempre != null) v.ParaSempre = paraSempre.Value;
                if (nota != null) { nota = nota.Trim(); v.Nota = nota.Length == 0 ? null : nota.Length > 200 ? nota[..200] : nota; }
                try { await GravarJogoAsync(CJogo(id), Json.Bytes(j), et); return null; }
                catch (ConflitoNaNuvemException) { await Task.Delay(300); }
            }
            return L.T("Outro aparelho está mexendo neste jogo agora. Tente de novo.");
        }

        /// <summary>O que mudou de "antes" para "depois": arquivos novos, apagados e mudados (pelo SHA-256).</summary>
        public static (List<ArquivoInfo> novos, List<ArquivoInfo> apagados, List<ArquivoInfo> mudados) Diferencas(List<ArquivoInfo> antes, List<ArquivoInfo> depois)
        {
            antes ??= new(); depois ??= new();
            var a = antes.GroupBy(x => x.Caminho, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            var d = depois.GroupBy(x => x.Caminho, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
            return (depois.Where(x => !a.ContainsKey(x.Caminho)).ToList(),
                    antes.Where(x => !d.ContainsKey(x.Caminho)).ToList(),
                    depois.Where(x => a.TryGetValue(x.Caminho, out var y) && y.Sha256 != x.Sha256).ToList());
        }

        // =============================== CÓPIAS DE SEGURANÇA DESTE APARELHO ===============================
        public sealed record CopiaLocal(string Pasta, DateTime Quando, string Motivo);

        /// <summary>As cópias de segurança deste jogo neste aparelho, a mais nova primeiro.</summary>
        public List<CopiaLocal> CopiasLocais(string id)
        {
            var r = new List<CopiaLocal>();
            var p = PastaDeBackups(id);
            if (p == null) return r;
            foreach (var d in Directory.GetDirectories(p).OrderByDescending(x => Path.GetFileName(x), StringComparer.Ordinal))
            {
                var nome = Path.GetFileName(d);
                var quando = nome.Length >= 19 && DateTime.TryParseExact(nome[..19], "yyyy-MM-dd_HH-mm-ss", null, System.Globalization.DateTimeStyles.AssumeLocal, out var q) ? q : Directory.GetCreationTime(d);
                r.Add(new CopiaLocal(d, quando, nome.Length > 20 ? nome[20..] : ""));
            }
            return r;
        }

        /// <summary>
        /// Volta uma cópia de segurança DESTE aparelho: guarda o save de agora numa cópia nova, põe os arquivos da cópia na
        /// pasta (sem apagar o que só existe aqui) e envia como versão nova para todos.
        /// </summary>
        public Task<Resultado> VoltarCopiaAsync(string id, string pastaCopia, CancellationToken ct = default) =>
            RestaurarPastaAsync(id,pastaCopia,false,ct);

        internal async Task<Resultado> RestaurarPastaAsync(string id, string pastaCopia, bool zip, CancellationToken ct)
        {
            if (await BloqueioAsync() is { } bloq) return new(false, bloq);
            using var trava = await Task.Run(() => Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
            if (trava == null) return new(false, L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."));
            Ambiente.ConferirEstado();
            var l = Ambiente.Jogo(id);
            if (l == null) return new(false, L.T("Este jogo não está ligado a uma pasta deste aparelho."));
            var raiz = PastaDeBackups(id);
            var cheia = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pastaCopia ?? ""));
            if (zip) raiz = Ambiente.PastaTemp;
            if (raiz == null || !cheia.StartsWith(Path.GetFullPath(raiz) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(cheia))
                return new(false, L.T("Essa cópia não existe mais."));
            var (n, et) = await LerJogoAsync(id);
            if (n == null) return new(false, L.T("Este jogo não existe mais na nuvem. A pasta deste aparelho não foi mexida."));
            var aberto = EmuladorAberto(l);
            if (aberto != null) return Falha(n, L.F("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.", aberto));
            var ret = Pastas.Olhar(cheia,l.IgnorarStates,zip?null:l.Mapa);
            if (ret.Erro != null) return Falha(n, ret.Erro);
            if (!ret.TemSave) return Falha(n, L.T("Essa cópia não tem save (está vazia ou em branco)."));
            try
            {
                await Task.Run(() =>
                {
                    // copia a escolhida para o temp ANTES: a cópia nova de agora pode tirar a mais velha da lista
                    var temp = Path.Combine(Ambiente.PastaTemp, Guid.NewGuid().ToString("N"));
                    Pastas.Copiar(cheia, temp);
                    var origem=temp;
                    try
                    {
                    var agora = Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa);
                    if (agora.Erro != null) throw new IOException(agora.Erro);
                    if (!Pastas.Iguais(ret.Arquivos,Pastas.Olhar(temp,l.IgnorarStates,zip?null:l.Mapa).Arquivos)) throw new InvalidDataException("SHA-256");
                    if (zip && l.Mapa!=null)
                    {
                        var mapa=new MapaPastas(l.Mapa);
                        var pastaLocal=Path.Combine(temp,Guid.NewGuid().ToString("N"));
                        foreach(var arquivo in ret.Arquivos)
                            if (mapa.ParaLocal(arquivo.Caminho) is string rel)
                            {
                                var para=Pastas.Dentro(pastaLocal,rel);
                                Directory.CreateDirectory(Path.GetDirectoryName(para));
                                File.Copy(Pastas.Dentro(temp,arquivo.Caminho),para);
                            }
                        ret=Pastas.Olhar(pastaLocal,l.IgnorarStates,l.Mapa);
                        if (!ret.TemSave) throw new IOException(L.T("Essa cópia não tem save (está vazia ou em branco)."));
                        origem=pastaLocal;
                    }
                    // atalho/link só DENTRO da pasta do save (a própria pasta pode ser um link, como no EmuDeck)
                    var raizSave = Path.TrimEndingDirectorySeparator(Path.GetFullPath(l.Pasta));
                    foreach (var a in ret.Arquivos)
                    {
                        var alvo = Pastas.Dentro(l.Pasta,a.Caminho);
                        for (var d = new FileInfo(alvo).Directory; d != null && d.FullName.Length > raizSave.Length; d = d.Parent)
                            if (d.Exists && d.Attributes.HasFlag(FileAttributes.ReparsePoint)) throw new IOException(L.T("Caminho inválido."));
                    }
                    if (agora.Arquivos.Count > 0) Backup(l, n.Nome, zip ? "antes-de-voltar-zip" : "antes-de-voltar-copia");
                    if (EmuladorAberto(l) is string abertoAgora) throw new IOException(L.F("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.",abertoAgora));
                    foreach (var a in ret.Arquivos)
                    {
                        var de = Pastas.Dentro(origem, a.Caminho);
                        var para = Pastas.Dentro(l.Pasta, a.Caminho);
                        Directory.CreateDirectory(Path.GetDirectoryName(para));
                        var tmp = para + Guid.NewGuid().ToString("N") + ".gms-tmp";
                        File.Copy(de, tmp, false);
                        File.Move(tmp, para, true);
                    }
                    }
                    finally { try { Directory.Delete(temp, true); } catch { } }
                }, ct);
            }
            catch (Exception ex) { return Falha(n, L.F("Erro: {0}", ex.Message)); }
            var e = await EnviarAsync(l, n, et, true, ct, zip ? "voltou-zip" : "copia-local");
            return e.Ok ? new(true, L.T("A cópia voltou para este aparelho e foi enviada como versão nova para todos os aparelhos.")) : e;
        }

        /// <summary>Roda o automático uma vez: envia/baixa os jogos com "automático" ligado. Conflitos ficam esperando. Devolve quantos mexeu.</summary>
        public async Task<int> CicloAutomaticoAsync(CancellationToken ct = default, Action aoEnviar = null)
        {
            if (await BloqueioAsync() != null) return 0;   // app desatualizado: o automático espera (a tela avisa)
            int feitos = 0;
            if (Ambiente.Estado.AutomaticoLigado)
            foreach (var l in Ambiente.Estado.Jogos.ToList())
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var (n, _) = await LerJogoAsync(l.Id);
                    if (n == null || !n.Automatico) continue;
                    var e = await Task.Run(() => Avaliar(n, l), ct);
                    if (e.Situacao is Situacao.Baixar or Situacao.Juntar && EmuladorAberto(l) != null) continue;   // espera fechar
                    if (e.Situacao is Situacao.Enviar or Situacao.Baixar or Situacao.Juntar)
                    {
                        var r = await SincronizarAsync(l.Id, Escolha.Auto, ct, true);
                        if (r.Ok) { feitos++; if (e.Situacao is Situacao.Enviar or Situacao.Juntar) aoEnviar?.Invoke(); }
                        if (SemRede) return feitos;
                    }
                }
                catch (Exception ex) when (RedeFalhou(ex)) { EsperarInternet(l.Id); return feitos; }
                catch (Exception ex) when (ex is not OperationCanceledException) { Reg.Erro(L.F("Automático: {0}", ex.Message)); }
            }
            try { await Exportador.AutomaticoAsync(this, ct); }
            catch (Exception ex) when (RedeFalhou(ex)) { EsperarInternet(""); return feitos; }
            catch (Exception ex) when (ex is not OperationCanceledException) { Reg.Erro(L.F("Automático: {0}", ex.Message)); }
            await Task.Run(() => ConferirSaudeAsync(ct,false),ct);
            return feitos;
        }

        // =============================== AJUDANTES ===============================
        public static Func<JogoLocal, string> EmuladorAbertoExtra { get; set; }

        public static string EmuladorAberto(JogoLocal l)
        {
            if (EmuladorAbertoExtra is { } verificar) return verificar(l);
            if (OperatingSystem.IsAndroid()) return L.T("Emulador");
            foreach (var p in l.Processos ?? new())
            {
                var nome = p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? p[..^4] : p;
                try { var ps = Process.GetProcessesByName(nome); bool tem = ps.Length > 0; foreach (var x in ps) x.Dispose(); if (tem) return nome; } catch { }
            }
            return null;
        }

        /// <summary>Copia a pasta inteira para backups\<jogo>\<data>-<motivo>. Mantém as 10 mais novas (as de conflito ficam sempre).</summary>
        string Backup(JogoLocal l, string nome, string motivo)
        {
            var seguro = new string((nome ?? "jogo").Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c).ToArray()).Trim();
            if (seguro.Length > 40) seguro = seguro[..40];
            var pastaJogo = Path.Combine(Ambiente.PastaBackups, seguro + "-" + l.Id[..6]);
            var destino = Path.Combine(pastaJogo, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + "-" + motivo);
            if (Directory.Exists(destino)) destino += "-" + Guid.NewGuid().ToString("N")[..4];
            Pastas.Copiar(l.Pasta, destino);
            var velhas = Directory.GetDirectories(pastaJogo).Where(d => !d.EndsWith("-conflito")).OrderByDescending(d => d, StringComparer.Ordinal).Skip(CopiasDe(l));
            foreach (var d in velhas) { try { Directory.Delete(d, true); } catch { } }
            return destino;
        }

        /// <summary>Quantas cópias guardar deste jogo: a dele, senão a do aparelho (sempre de 1 a 50).</summary>
        public int CopiasDe(JogoLocal l) => Math.Clamp(l?.Copias ?? Ambiente.Estado.CopiasPorJogo, 1, 50);

        /// <summary>Muda quantas cópias guardar só deste jogo (null = volta ao padrão do aparelho).</summary>
        public void TrocarCopias(string id, int? copias) =>
            Ambiente.Mudar(s => { var j = s.Jogos.FirstOrDefault(x => x.Id == id); if (j != null) j.Copias = copias is { } c ? Math.Clamp(c, 1, 50) : null; });

        public string PastaDeBackups(string id) =>
            Directory.Exists(Ambiente.PastaBackups) ? Directory.GetDirectories(Ambiente.PastaBackups).FirstOrDefault(d => d.EndsWith("-" + id[..6])) : null;
    }
}
