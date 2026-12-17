// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Nucleo.cs
//  O GameModeSync RODANDO SEM TELA (0.9, feito para o Steam Deck/Linux; serve em qualquer sistema).
//  - Monta o motor com a nuvem escolhida (pasta ou Google Drive: a chave e o "cofre" do token vêm de quem usa).
//  - Automático: a cada 30 s olha o "bilhetinho" da nuvem e, no horário, faz o ciclo automático (Motor.CicloAutomaticoAsync).
//  - A cada 5 s olha os emuladores de cada jogo: fechou -> sincroniza na hora.
//  - Só um processo por pasta de dados faz isso (o "dono", Ambiente.TentarSerDono): o serviço do Deck ou a janela.
//  - API LOCAL (só dentro do aparelho, 127.0.0.1:5061) para o plugin do Decky: GET /api/estado, POST /api/sincronizar
//    (?id= ou todos), /api/enviar?id= (vale o deste aparelho), /api/baixar?id= (vale o da nuvem), /api/pendentes?tipo=
//    enviar|baixar. Senha: o token do arquivo "api-token" na pasta de dados (só o usuário lê).
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    public sealed partial class Nucleo : IDisposable
    {
        public const int PortaApi = 5061;
        public Ambiente Ambiente { get; }
        public Motor Motor { get; private set; }
        public string AvisoNuvem { get; private set; }
        public HttpClient Http { get; } = new() { Timeout = TimeSpan.FromMinutes(5) };
        readonly Func<ChaveGoogle> _chave;
        readonly ICofre _cofre;
        LoginGoogle _login;
        IDisposable _dono;
        Servidor _api;
        CancellationTokenSource _cts;
        readonly Dictionary<string, bool> _emuAberto = new();
        readonly HashSet<string> _ocupados = new();
        readonly SemaphoreSlim _ciclo = new(1, 1);
        DateTime _ultimoAnuncio;
        public DateTime ProximoCiclo { get; private set; } = DateTime.Now.AddSeconds(20);
        public bool CicloRodando { get; private set; }
        public bool EhDono => _dono != null;
        public string Versao { get; init; } = "";

        /// <summary>Algo mudou (jogos, automático...): a tela atualiza.</summary>
        public event Action Mudou;

        public Nucleo(Ambiente amb, Func<ChaveGoogle> chave, ICofre cofre) { Ambiente = amb; _chave = chave; _cofre = cofre; }

        public LoginGoogle Login
        {
            get
            {
                if (_login != null) return _login;
                var c = _chave?.Invoke();
                return c == null ? null : _login = new LoginGoogle(c, _cofre, Http);
            }
        }

        /// <summary>Monta (ou remonta, depois de trocar de nuvem) o motor.</summary>
        public void MontarMotor()
        {
            var e = Ambiente.Estado;
            Motor = null; AvisoNuvem = null;
            try
            {
                if (e.Provedor == "pasta" && !string.IsNullOrWhiteSpace(e.ProvedorPasta)) Motor = new Motor(Ambiente, new ProvedorPasta(e.ProvedorPasta));
                else if (e.Provedor=="webdav") Motor=new Motor(Ambiente,ProvedorWebDav.Abrir(new CofreLinux(Ambiente.Pasta,true)));
                else if (e.Provedor == "google")
                {
                    if (Login == null) AvisoNuvem = L.T("Google Drive escolhido, mas esta cópia do GameModeSync foi compilada sem a chave do Google.");
                    else if (!Login.Conectado) AvisoNuvem = L.T("Google Drive: precisa entrar de novo (aba Configurações → Onde guardar).");
                    else { var g = new ProvedorGoogle(Login, Http); Motor = new Motor(Ambiente, g); _ = g.LerContaAsync().ContinueWith(_ => Mudou?.Invoke()); }
                }
            }
            catch (Exception ex) { Ambiente.Registro.Erro(L.F("Não consegui abrir a nuvem: {0}", ex.Message)); }
            _ = Motor?.AnunciarAparelhoAsync().ContinueWith(t => { if (t.Exception != null) Ambiente.Registro.Erro(L.F("Nuvem fora do ar: {0}", t.Exception.InnerException?.Message)); });
            Mudou?.Invoke();
        }

        /// <summary>Começa o automático (se conseguir ser o dono) e a API do plugin. Pode chamar de novo: só faz o que falta.</summary>
        public void Comecar(bool comApi = true)
        {
            if (_cts != null) return;
            _cts = new CancellationTokenSource();
            if (Motor == null) MontarMotor();
            _ = Task.Run(() => Laco(comApi, _cts.Token));
        }

        async Task Laco(bool comApi, CancellationToken ct)
        {
            int volta = 0;
            var anterior = DateTime.UtcNow;
            bool monitorando = false;
            while (!ct.IsCancellationRequested)
            {
                try
                {
                    if (_dono == null) { _dono = Ambiente.TentarSerDono(); if (_dono != null) Mudou?.Invoke(); }
                    if (_dono != null && comApi && _api == null && DateTime.UtcNow >= _apiDeNovo) LigarApi();
                    // 0.13: o servidor da rede de casa (3DS, Switch, RetroArch, Fulldex) e o cartão R4 também no Linux/Deck
                    if (_dono != null && comApi) { try { (Rede ??= CriarRede()).Conferir(); } catch (Exception ex) { Ambiente.Registro.Erro(ex.Message); } }
                    if (_dono != null && comApi && Motor != null) await VigiarCartaoR4();
                    if (_dono != null && Motor != null)
                    {
                        if (!monitorando && OperatingSystem.IsLinux() && comApi && Environment.GetEnvironmentVariable("GMS_HOME_TESTE") == null)
                        {
                            monitorando = true;
                            _ = MonitorarSono(ct);
                        }
                        var agora = DateTime.UtcNow;
                        bool acordou = Interlocked.Exchange(ref retomou,0) != 0 || agora-anterior > TimeSpan.FromSeconds(12);
                        if (acordou) ProximoCiclo = DateTime.Now;
                        if (acordou || volta % 6 == 0) await Tique();
                        if (!Motor.SemRede) await VigiarEmuladores();
                    }
                }
                catch (Exception ex) when (Motor != null && GameModeSync.Motor.RedeFalhou(ex)) { Motor.EsperarInternet(""); }
                catch (Exception ex) { Ambiente.Registro.Erro("GameModeSync: " + ex.Message); }
                anterior = DateTime.UtcNow;
                volta++;
                try { await Task.Delay(5000, ct); } catch { break; }
            }
        }

        /// <summary>Bilhetinho (outro aparelho enviou?) e o ciclo automático no horário.</summary>
        public async Task Tique()
        {
            if (Motor == null || _dono == null) return;
            if (DateTime.UtcNow - _ultimoAnuncio > TimeSpan.FromMinutes(30)) { _ultimoAnuncio = DateTime.UtcNow; _ = Motor.AnunciarAparelhoAsync().ContinueWith(_ => { }); }
            if (Motor.SemRede)
            {
                if (await Motor.TentarReconectarAsync()) { ProximoCiclo = DateTime.Now.AddMinutes(Math.Max(1,Ambiente.Estado.MinutosAutomatico)); Mudou?.Invoke(); }
                return;
            }
            if (!Ambiente.Estado.AutomaticoLigado && !Ambiente.Estado.ExportarAuto) return;
            bool chegou = false;
            if (!CicloRodando) try { chegou = await Motor.MudouNaNuvemAsync(); } catch { }
            if (chegou) Ambiente.Registro.Info(L.T("Chegou save novo de outro aparelho: sincronizando agora."));
            if ((DateTime.Now >= ProximoCiclo || chegou) && !CicloRodando)
            {
                if (!await _ciclo.WaitAsync(0)) return;
                CicloRodando = true; Mudou?.Invoke();
                ProximoCiclo = DateTime.Now.AddMinutes(Math.Max(1, Ambiente.Estado.MinutosAutomatico));
                try { await Motor.CicloAutomaticoAsync(); } catch (Exception ex) { Ambiente.Registro.Erro(L.F("Automático: {0}", ex.Message)); }
                finally { CicloRodando = false; _ciclo.Release(); Mudou?.Invoke(); }
            }
        }

        /// <summary>O emulador de um jogo fechou: sincroniza na hora (só jogos com automático ligado).</summary>
        async Task VigiarEmuladores()
        {
            if (!Ambiente.Estado.SincronizarAoFechar && !Ambiente.Estado.BaixarAoAbrir) return;
            foreach (var l in Ambiente.Estado.Jogos.ToList())
            {
                if (l.Processos == null || l.Processos.Count == 0) continue;
                bool agora = Motor.EmuladorAberto(l) != null;
                bool conhecido = _emuAberto.TryGetValue(l.Id, out var antes);
                _emuAberto[l.Id] = agora;
                if (agora && !antes && Ambiente.Estado.BaixarAoAbrir && await Motor.JogoAsync(l.Id) is { } jogo &&
                    Motor.Avaliar(jogo,l).Situacao == Situacao.Baixar) AvisarAbertura(l.Id,jogo.Nome);
                if (!agora) _avisos.TryRemove(l.Id,out _);
                if (!conhecido || antes == agora || agora || !Ambiente.Estado.SincronizarAoFechar) continue;
                var n = await Motor.JogoAsync(l.Id);
                if (n?.Automatico == false || !Ambiente.Estado.AutomaticoLigado) continue;
                Ambiente.Registro.Info(L.F("O emulador de \"{0}\" fechou: sincronizando agora.", n?.Nome ?? l.Id));
                await Sincronizar(l.Id);
            }
        }

        // ---------------- rede de casa e cartão R4 (0.13, iguais aos do app do Windows) ----------------
        public RedeDeCasa Rede { get; private set; }

        RedeDeCasa CriarRede()
        {
            var r = new RedeDeCasa(Ambiente, () => Motor);
            r.Recebido += (nome, resumo) => { Ambiente.Registro.Info(nome + ": " + resumo); Mudou?.Invoke(); };
            r.AoParear += nome => { Ambiente.Registro.Info(L.F("Aparelho pareado: {0}", nome)); Mudou?.Invoke(); };
            return r;
        }

        /// <summary>O que a janela pede ao servidor da rede de casa: "conferir" (aplicar as Configurações já), "codigo" (novo código
        /// de pareamento), "ra-senha" (nova senha do RetroArch), "ra-jogo" (trocar o jogo da nuvem de saves/states). Devolve o erro.</summary>
        public async Task<string> RedeAcao(string acao, string topo = null, string id = null)
        {
            var r = Rede;
            if (r == null) return L.T("O servidor não está ligado.");
            switch (acao)
            {
                case "conferir": r.Conferir(); return r.Erro;
                case "codigo": r.NovoCodigo(); return null;
                case "ra-senha": if (r.RetroArch == null) return L.T("O servidor não está ligado."); r.RetroArch.NovaSenha(); return null;
                case "ra-jogo":
                    if (r.RetroArch == null) return L.T("O servidor não está ligado.");
                    if (topo is not ("saves" or "states") || string.IsNullOrEmpty(id)) return "?";
                    return await r.RetroArch.TrocarJogo(topo, id);
            }
            return "?";
        }

        /// <summary>Como está o servidor da rede de casa: daqui mesmo (se este processo é o dono) ou perguntando ao serviço pela API.</summary>
        public async Task<EstadoRede> RedeAsync()
        {
            if (EhDono || Rede != null) return Rede?.Estado(EhDono) ?? new EstadoRede(Ambiente.Estado.ServidorLigado, false, null, Ambiente.Estado.ServidorPorta, null, Servidor.Enderecos(), null, 0, true);
            var json = await PedirAoServico("GET", "/api/rede");
            var r = json == null ? null : System.Text.Json.JsonSerializer.Deserialize<EstadoRede>(json, new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return r == null ? new EstadoRede(Ambiente.Estado.ServidorLigado, false, L.T("Não consegui falar com o serviço do GameModeSync."), Ambiente.Estado.ServidorPorta, null, Servidor.Enderecos(), null, 0, false)
                : r with { Dono = false };
        }

        /// <summary>Pede uma ação ao servidor da rede de casa (aqui ou no serviço). Devolve o erro ou null.</summary>
        public async Task<string> RedeAcaoAsync(string acao, string topo = null, string id = null)
        {
            if (EhDono) return await RedeAcao(acao, topo, id);
            var q = "acao=" + Uri.EscapeDataString(acao) + (topo == null ? "" : "&topo=" + Uri.EscapeDataString(topo)) + (id == null ? "" : "&id=" + Uri.EscapeDataString(id));
            var json = await PedirAoServico("POST", "/api/rede/acao?" + q);
            if (json == null) return L.T("Não consegui falar com o serviço do GameModeSync.");
            using var d = System.Text.Json.JsonDocument.Parse(json);
            return d.RootElement.TryGetProperty("mensagem", out var m) && m.ValueKind == System.Text.Json.JsonValueKind.String ? m.GetString() : null;
        }

        // A janela acabou de gravar uma pasta. O serviço relê o estado antes de iniciar a transferência.
        public async Task<Resultado> SincronizarVinculoAsync(string id)
        {
            if (EhDono) return await Sincronizar(id);
            var json=await PedirAoServico("POST","/api/sincronizar?id="+Uri.EscapeDataString(id));
            if (json==null) return new(false,L.T("Não consegui falar com o serviço do GameModeSync."));
            using var doc=System.Text.Json.JsonDocument.Parse(json);
            Ambiente.ConferirEstado();
            return new(doc.RootElement.GetProperty("ok").GetBoolean(),doc.RootElement.GetProperty("mensagem").GetString());
        }

        async Task<string> PedirAoServico(string metodo, string caminho)
        {
            try
            {
                if (!File.Exists(ArquivoToken)) return null;
                var token = File.ReadAllText(ArquivoToken).Trim();
                var porta = int.TryParse(Environment.GetEnvironmentVariable("GMS_API_PORTA"), out var pt) ? pt : PortaApi;
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
                using var msg = new HttpRequestMessage(new HttpMethod(metodo), $"http://127.0.0.1:{porta}{caminho}");
                msg.Headers.Add("X-GMH-Token", token);
                using var resp = await http.SendAsync(msg);
                return resp.IsSuccessStatusCode ? await resp.Content.ReadAsStringAsync() : null;
            }
            catch { return null; }
        }

        PonteR4 _r4;
        public PonteR4 R4 => _r4 ??= new PonteR4(Ambiente);
        readonly HashSet<string> _cartoesVistos = new(StringComparer.OrdinalIgnoreCase);

        async Task VigiarCartaoR4()
        {
            if (!Ambiente.Estado.R4Ligado) return;
            var agora = PonteR4.Cartoes();
            _cartoesVistos.RemoveWhere(r => !agora.Any(c => c.Raiz.Equals(r, StringComparison.OrdinalIgnoreCase)));
            var novo = agora.FirstOrDefault(c => !_cartoesVistos.Contains(c.Raiz));
            if (novo == null) return;
            _cartoesVistos.Add(novo.Raiz);
            try { await R4.CartaoEntrou(Motor, novo); Mudou?.Invoke(); }
            catch (Exception ex) { Ambiente.Registro.Erro(L.T("Cartão R4") + ": " + ex.Message); }
        }

        public bool Ocupado(string id) { lock (_ocupados) return _ocupados.Contains(id); }

        /// <summary>Sincroniza um jogo (escolha = o que vale num conflito). Mostra "Sincronizando…" enquanto isso.</summary>
        public async Task<Resultado> Sincronizar(string id, Escolha escolha = Escolha.Auto)
        {
            if (Motor == null) return new Resultado(false, L.T("Nuvem: ainda não escolhida."));
            lock (_ocupados) if (!_ocupados.Add(id)) return new Resultado(false, L.T("Sincronizando…"));
            Mudou?.Invoke();
            try { return await Motor.SincronizarAsync(id, escolha); }
            catch (Exception ex) { return new Resultado(false, ex.Message); }
            finally { lock (_ocupados) _ocupados.Remove(id); Mudou?.Invoke(); }
        }

        /// <summary>Sincroniza todos os jogos deste aparelho (só "Auto": conflito continua esperando a pessoa).</summary>
        public async Task<(int ok, int problemas)> SincronizarTodos(Func<EstadoJogo, bool> filtro = null)
        {
            if (Motor == null) return (0, 0);
            var jogos = await Motor.VerTodosAsync();
            int ok = 0, ruim = 0;
            foreach (var j in jogos.Where(j => j.Local != null && (filtro?.Invoke(j) ?? true)))
            {
                var r = await Sincronizar(j.Id);
                if (r.Ok) ok++; else ruim++;
            }
            return (ok, ruim);
        }

        // ---------------- o "selo" de cada jogo (mesmos textos da tela do Windows) ----------------
        /// <summary>(cor: verde, azul, amarelo, vermelho, cinza; texto)</summary>
        public (string cor, string texto) Selo(EstadoJogo j)
        {
            if (Ocupado(j.Id)) return ("azul", L.T("Sincronizando…"));
            if (Motor?.Bloqueio != null && j.Local != null && j.Situacao is Situacao.Enviar or Situacao.Baixar or Situacao.Conflito or Situacao.Juntar)
                return ("vermelho", L.T("App desatualizado"));
            var falhou = Motor?.FalhaDe(j.Id);
            bool auto = j.Nuvem?.Automatico ?? true;
            return j.Situacao switch
            {
                Situacao.EmDia => ("verde", L.T("Sincronizado")),
                Situacao.Enviar or Situacao.Baixar or Situacao.Juntar when falhou != null => ("vermelho", L.T("Não sincronizou")),
                Situacao.EsperandoInternet => ("amarelo",L.T("Esperando internet")),
                Situacao.Enviar when !auto || !Ambiente.Estado.AutomaticoLigado => ("amarelo", L.T("Manual: precisa enviar")),
                Situacao.Baixar when !auto || !Ambiente.Estado.AutomaticoLigado => ("amarelo", L.T("Manual: precisa baixar")),
                Situacao.Juntar when !auto || !Ambiente.Estado.AutomaticoLigado => ("amarelo", L.T("Manual: precisa juntar")),
                Situacao.Juntar => ("azul", L.T("Vai juntar")),
                Situacao.Estranho => ("amarelo", L.T("Save estranho: confira")),
                Situacao.Enviar => ("azul", L.T("Vai enviar")),
                Situacao.Baixar => ("azul", L.T("Vai baixar")),
                Situacao.Conflito => ("amarelo", L.T("Conflito: escolha")),
                Situacao.PastaVazia or Situacao.SemPasta or Situacao.Erro => ("vermelho", L.T("Não sincronizou")),
                Situacao.SemSave => ("cinza", L.T("Sem save ainda")),
                _ => ("cinza", L.T("Não está neste aparelho")),
            };
        }

        // ---------------- API do plugin do Decky ----------------
        public string ArquivoToken => Path.Combine(Ambiente.Pasta, "api-token");

        /// <summary>O token da API (cria na primeira vez) e o arquivo onde o plugin lê (só o usuário pode ler).</summary>
        public string TokenApi()
        {
            var p = Ambiente.Estado.Pareados.FirstOrDefault(x => x.Nome == "Plugin do Decky");
            if (p == null)
            {
                p = new Pareado { Nome = "Plugin do Decky", Token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant(), QuandoUtc = DateTime.UtcNow };
                var novo = p;
                Ambiente.Mudar(s => s.Pareados.Add(novo));
            }
            try
            {
                if (!File.Exists(ArquivoToken) || File.ReadAllText(ArquivoToken).Trim() != p.Token)
                {
                    File.WriteAllText(ArquivoToken, p.Token);
                    if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(ArquivoToken, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                }
            }
            catch (Exception ex) { Ambiente.Registro.Erro("api-token: " + ex.Message); }
            return p.Token;
        }

        DateTime _apiDeNovo;
        bool _apiAvisou;

        void LigarApi()
        {
            TokenApi();
            _api = new Servidor(Ambiente, RotasApi, Array.Empty<string>());
            var porta = int.TryParse(Environment.GetEnvironmentVariable("GMS_API_PORTA"), out var pt) ? pt : PortaApi;
            var erro = _api.Ligar(porta, soEstePC: true);
            if (erro == null) { _apiAvisou = false; return; }
            _api = null;
            _apiDeNovo = DateTime.UtcNow.AddMinutes(1);   // 0.12.1: tenta de novo a cada minuto, não a cada 5 s
            if (!_apiAvisou) { _apiAvisou = true; Ambiente.Registro.Erro(erro); }   // e avisa uma vez só
        }

        readonly System.Collections.Concurrent.ConcurrentDictionary<string,string> _avisos = new();
        string AvisarAbertura(string id,string nome)
        {
            var aviso = L.F("{0}: a nuvem tem um save mais novo. Feche e abra de novo.",nome);
            _avisos[id] = aviso;
            Ambiente.Registro.Info(aviso);
            return aviso;
        }

        async Task<Servidor.Resposta> Abrindo(Servidor.Pedido p)
        {
            var jogos = Ambiente.Estado.Jogos.Where(l => DetectorLinux.Corresponde(l,p.Q("appid"),p.Q("nome"),p.Q("exe"))).Select(l => l.Id).ToArray();
            var baixados = new List<string>();
            var avisos = new List<string>();
            if (Motor != null && Ambiente.Estado.BaixarAoAbrir)
            foreach (var l in Ambiente.Estado.Jogos.ToArray())
            {
                if (!jogos.Contains(l.Id)) continue;
                var n = await Motor.JogoAsync(l.Id);
                if (n == null) continue;
                var j = Motor.Avaliar(n,l);
                if (j.Situacao is Situacao.Conflito or Situacao.Juntar or Situacao.Estranho) avisos.Add(n.Nome + " — " + j.Detalhe);
                if (j.Situacao != Situacao.Baixar) continue;
                if (Motor.EmuladorAberto(l) != null) { avisos.Add(AvisarAbertura(l.Id,n.Nome)); continue; }
                var r = await Motor.SincronizarAsync(l.Id,Escolha.AoAbrir,automatico:true);
                if (r.Ok) { baixados.Add(n.Nome); _avisos.TryRemove(l.Id,out _); }
                else avisos.Add(Motor.EmuladorAberto(l) != null ? AvisarAbertura(l.Id,n.Nome) : r.Mensagem);
            }
            return Servidor.Json(new { ok=true, jogos, baixados, avisos });
        }

        public async Task<Servidor.Resposta> RotasApi(Servidor.Pedido p)
        {
            switch (p.Caminho)
            {
                case "/api/abrindo" when p.Metodo == "POST": return await Abrindo(p);
                case "/api/baixar-ao-abrir" when p.Metodo == "POST":
                    Ambiente.Mudar(e => e.BaixarAoAbrir = p.Q("ativo") == "1");
                    return Servidor.Json(new { ok=true });
                // 0.13: a janela do Deck pergunta ao serviço como está o servidor da rede de casa (o código só existe aqui)
                case "/api/rede":
                    return Servidor.Json(Rede?.Estado(true) ?? new EstadoRede(Ambiente.Estado.ServidorLigado, false, null, Ambiente.Estado.ServidorPorta, null, Servidor.Enderecos(), null, 0, true));
                case "/api/rede/acao" when p.Metodo == "POST":
                {
                    var erro = await RedeAcao(p.Q("acao"), p.Q("topo"), p.Q("id"));
                    return Servidor.Json(new { ok = erro == null, mensagem = erro });
                }
                case "/api/reconexao":
                    return Servidor.Json(new { ok=true, quando=Motor?.UltimaReconexao ?? 0, enviados=Motor?.EnviadosAoReconectar ?? 0 });
                case "/api/estado":
                {
                    var jogos = Motor == null ? new List<EstadoJogo>() : await Motor.VerTodosAsync();
                    return Servidor.Json(new
                    {
                        ok = true, versao = Versao, aparelho = Ambiente.Estado.NomeAparelho, nuvem = Motor?.Provedor.Nome ?? AvisoNuvem ?? L.T("Nuvem: ainda não escolhida."),
                        baixarAoAbrir = Ambiente.Estado.BaixarAoAbrir, avisos = _avisos.Values.ToArray(),
                        automatico = Ambiente.Estado.AutomaticoLigado, rodando = CicloRodando,
                        proximo = Math.Max(0, (int)(ProximoCiclo - DateTime.Now).TotalSeconds),
                        jogos = jogos.Where(j => j.Local != null).OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase).Select(j =>
                        {
                            var (cor, texto) = Selo(j);
                            if (_avisos.TryGetValue(j.Id,out var aviso) && j.Situacao == Situacao.Baixar) { texto = aviso; cor = "amarelo"; }
                            var v = j.Nuvem?.Atual;
                            return new
                            {
                                perfis = j.Perfis.Where(x=>x.Id!=j.Id).Select(x=>new {id=x.Id,nome=GameModeSync.Motor.Rotulo(x)}),
                                id = j.Id, nome = j.Nome, situacao = j.Situacao.ToString(), cor, texto, detalhe = j.Detalhe,
                                ultimo = v == null ? null : L.F("Versão {0} · {1} · {2}", v.Numero, v.NomeAparelho, L.Ha(v.QuandoUtc)),
                            };
                        }).ToList(),
                    });
                }
                case "/api/perfil" when p.Metodo == "POST":
                {
                    if (Motor == null || Ambiente.Jogo(p.Q("id"))==null) return Servidor.Erro("id");
                    var troca=await Motor.TrocarPerfilAsync(p.Q("id"),p.Q("perfil"));
                    return Servidor.Json(new {ok=troca.Ok,mensagem=troca.Mensagem});
                }
                case "/api/versoes" when p.Metodo == "GET":
                case "/api/voltar" when p.Metodo == "POST":
                {
                    var id = p.Q("id");
                    var motor = Motor;
                    if (motor == null || string.IsNullOrEmpty(id) || Ambiente.Jogo(id) == null) return Servidor.Erro("id");
                    if (p.Metodo == "GET")
                    {
                        var n = await motor.JogoAsync(id);
                        if (n == null) return Servidor.Erro("id",404);
                        return Servidor.Json(new { ok=true, versoes=n.Anteriores.OrderByDescending(v => v.Numero)
                            .Select(v => new { numero=v.Numero, data=v.QuandoUtc, aparelho=v.NomeAparelho, paraSempre=v.ParaSempre }) });
                    }
                    if (!int.TryParse(p.Q("v"),out int numero) || numero <= 0) return Servidor.Erro("v");
                    var r = await motor.RestaurarAsync(id,numero);
                    return Servidor.Json(new { ok=r.Ok, mensagem=r.Mensagem });
                }
                case "/api/sincronizar":
                {
                    if (p.Q("id").Length > 0) { var r = await Sincronizar(p.Q("id")); return Servidor.Json(new { ok = r.Ok, mensagem = r.Mensagem }); }
                    var (ok, ruim) = await SincronizarTodos();
                    return Servidor.Json(new { ok = ruim == 0, mensagem = L.F("{0} sincronizado(s), {1} com problema.", ok, ruim) });
                }
                case "/api/pendentes":
                {
                    var tipo = p.Q("tipo") == "baixar" ? Situacao.Baixar : Situacao.Enviar;
                    var (ok, ruim) = await SincronizarTodos(j => j.Situacao == tipo || (tipo == Situacao.Enviar && j.Situacao == Situacao.Juntar));
                    return Servidor.Json(new { ok = ruim == 0, mensagem = L.F("{0} sincronizado(s), {1} com problema.", ok, ruim) });
                }
                case "/api/enviar":
                case "/api/baixar":
                {
                    if (p.Q("id").Length == 0) return Servidor.Erro("id");
                    var r = await Sincronizar(p.Q("id"), p.Caminho == "/api/enviar" ? Escolha.FicarComEste : Escolha.FicarComNuvem);
                    return Servidor.Json(new { ok = r.Ok, mensagem = r.Mensagem });
                }
            }
            return null;
        }

        public void Dispose()
        {
            try { _cts?.Cancel(); } catch { }
            _api?.Dispose(); _api = null;
            Rede?.Dispose(); Rede = null;
            _dono?.Dispose(); _dono = null;
        }
    }
}
