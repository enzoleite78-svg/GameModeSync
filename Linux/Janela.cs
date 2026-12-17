// ======================================================================================================
//  ARQUIVO: GameModeSync/Linux/Janela.cs
//  A JANELA do GameModeSync no Linux/Steam Deck (Avalonia, montada em código). Abas:
//  - Jogos: cada jogo com o selo (mesmos textos do Windows), Sincronizar agora, escolher num conflito, Versões, e
//    "Ligar a uma pasta deste aparelho" para os jogos que vieram da nuvem (sugere as pastas do EmuDeck/Flatpak).
//  - Atividade: o registro.
//  - Configurações: onde guardar (Google Drive ou pasta), nome do aparelho, automático, instalar (atalho + serviço que
//    roda também no Modo Jogo), plugin do Decky, idioma, tema, sobre.
//  GMS_FOTO=<pasta>: fotografa as abas e fecha (teste da tela, também no Windows).
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace GameModeSync.Linux
{
    public sealed class AppGms : Application
    {
        public override void Initialize()
        {
            Styles.Add(new FluentTheme());
            RequestedThemeVariant = Programa.Nucleo.Ambiente.Estado.Tema == "claro" ? ThemeVariant.Light : ThemeVariant.Dark;
        }

        public override void OnFrameworkInitializationCompleted()
        {
            // 0.12.2: um erro num botão não derruba mais o app: fica anotado na Atividade
            Dispatcher.UIThread.UnhandledException += (_, e) =>
            {
                try { Programa.Nucleo.Ambiente.Registro.Erro(L.F("Erro na janela: {0}", e.Exception.Message)); } catch { }
                e.Handled = true;
            };
            if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d)
            {
                var janela = new Janela(Programa.Nucleo);
                d.MainWindow = janela;
                CriarIcone(d, janela);
                // 0.12.3: o sistema está saindo (Modo Jogo, desligar, reiniciar): nunca segurar
                d.ShutdownRequested += (_, _) => Programa.Saindo = true;
            }
            base.OnFrameworkInitializationCompleted();
        }

        /// <summary>
        /// 0.12.2: ícone perto do relógio (como no Windows). Só no Modo Desktop do Deck (KDE): no Modo Jogo não existe
        /// bandeja, e a janela escondida ficaria "rodando" na Steam. Fechar a janela então só a esconde; "Sair" fecha.
        /// </summary>
        public static bool TemBandeja { get; private set; }

        void CriarIcone(IClassicDesktopStyleApplicationLifetime d, Janela janela)
        {
            var desktop = Environment.GetEnvironmentVariable("XDG_CURRENT_DESKTOP") ?? "";
            if (OperatingSystem.IsWindows() || !desktop.Contains("KDE", StringComparison.OrdinalIgnoreCase) || Environment.GetEnvironmentVariable("GMS_FOTO") != null) return;
            try
            {
                var menu = new NativeMenu();
                var abrir = new NativeMenuItem(L.T("Abrir GameModeSync")); abrir.Click += (_, _) => janela.Mostrar();
                var sinc = new NativeMenuItem(L.T("Sincronizar tudo")); sinc.Click += (_, _) => { janela.Mostrar(); janela.SincronizarTudoDoIcone(); };
                var sair = new NativeMenuItem(L.T("Sair")); sair.Click += (_, _) => { Programa.Saindo = true; d.Shutdown(); };
                menu.Items.Add(abrir); menu.Items.Add(sinc); menu.Items.Add(new NativeMenuItemSeparator()); menu.Items.Add(sair);
                var t = new TrayIcon { Icon = Janela.Icone(), ToolTipText = "GameModeSync", Menu = menu, IsVisible = true };
                t.Clicked += (_, _) => janela.Mostrar();
                TrayIcon.SetIcons(this, new TrayIcons { t });
                d.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                TemBandeja = true;
            }
            catch (Exception ex) { Programa.Nucleo.Ambiente.Registro.Info(ex.Message); }
        }
    }

    /// <summary>Cores e peças (no tema claro ou escuro).</summary>
    static class E
    {
        public static bool Claro;
        static IBrush C(string hex) => new SolidColorBrush(Color.Parse(hex));
        public static IBrush Fundo => C(Claro ? "#F3F5F7" : "#1B1D22");
        public static IBrush Caixa => C(Claro ? "#FFFFFF" : "#24272E");
        public static IBrush Borda => C(Claro ? "#D9DEE5" : "#343842");
        public static IBrush Texto => C(Claro ? "#1C1F24" : "#ECEFF4");
        public static IBrush Fraco => C(Claro ? "#5B6470" : "#9AA3AF");
        public static IBrush Destaque => C("#14A3A3");
        public static IBrush Cor(string nome) => nome switch
        {
            "verde" => C("#2FB36B"), "azul" => C("#3B8EEA"), "amarelo" => C(Claro ? "#B7791F" : "#E0A526"), "vermelho" => C("#E5484D"), _ => Fraco,
        };

        public static TextBlock T(string texto, double tam = 14, IBrush cor = null, bool negrito = false) => new()
        {
            Text = texto, FontSize = tam, Foreground = cor ?? Texto, FontWeight = negrito ? FontWeight.SemiBold : FontWeight.Normal, TextWrapping = TextWrapping.Wrap,
        };

        public static Button B(string texto, Action clique, bool principal = false)
        {
            var b = new Button { Content = texto, Margin = new Thickness(0, 6, 8, 0), Padding = new Thickness(14, 8), FontSize = 14 };
            if (principal) { b.Background = Destaque; b.Foreground = Brushes.White; }
            b.Click += (_, _) => clique();
            return b;
        }

        public static Border Cx(Control dentro) => new()
        {
            Child = dentro, Background = Caixa, BorderBrush = Borda, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(16), Margin = new Thickness(0, 0, 0, 10),
        };

        public static WrapPanel Linha(params Control[] itens) { var w = new WrapPanel(); foreach (var i in itens) w.Children.Add(i); return w; }

        /// <summary>"● Sincronizado" com a cor.</summary>
        public static Control Selo(string cor, string texto)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            p.Children.Add(T("●", 14, Cor(cor)));
            p.Children.Add(T(texto, 14, Cor(cor), true));
            return p;
        }
    }

    public sealed class Janela : Window
    {
        readonly Nucleo _n;
        Ambiente Amb => _n.Ambiente;
        Motor M => _n.Motor;
        readonly TabControl _abas = new();
        readonly StackPanel _jogos = new() { Spacing = 0 };
        readonly TextBlock _nuvem = E.T("", 13, null), _auto = E.T("", 13, null);
        List<EstadoJogo> _ultimos;
        bool _atualizando, _abaLigada;
        readonly DispatcherTimer _relogio = new() { Interval = TimeSpan.FromSeconds(15) };

        public Janela(Nucleo n)
        {
            _n = n;
            E.Claro = Amb.Estado.Tema == "claro";
            Title = "GameModeSync " + Programa.Versao;
            Width = 980; Height = 720; MinWidth = 640; MinHeight = 460;
            Background = E.Fundo;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            try { Icon = Icone(); } catch { }
            Montar();
            _n.Mudou += () => Dispatcher.UIThread.Post(() => { AtualizarTopo(); _ = Atualizar(); });
            _relogio.Tick += (_, _) => { if (IsVisible) { AtualizarTopo(); _ = Atualizar(); } };
            // outra janela pediu para esta aparecer (abriram o GameModeSync de novo pelo menu)
            var chamado = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            chamado.Tick += (_, _) =>
            {
                var f = Path.Combine(Amb.Pasta, ArquivoMostrar);
                if (!File.Exists(f)) return;
                try { File.Delete(f); } catch { }
                Mostrar();
            };
            chamado.Start();
            Closing += (_, e) =>
            {
                // 0.12.2: com o ícone perto do relógio, fechar só esconde (o automático continua), como no Windows.
                // 0.12.3: SÓ quando é a pessoa clicando no X. Ao sair do Modo Desktop (voltar ao Modo Jogo, desligar) o sistema
                // pede para fechar: esconder aqui contava como "recusou" e o Deck mostrava "saída cancelada".
                if (!Programa.Saindo && e.CloseReason == WindowCloseReason.WindowClosing && AppGms.TemBandeja && Amb.Estado.FecharMinimiza) { e.Cancel = true; Hide(); }
            };
            Closed += (_, _) =>
            {
                if (AppGms.TemBandeja && Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d) d.Shutdown();
            };
            Opened += async (_, _) =>
            {
                if (_n.Motor == null) _n.MontarMotor();
                _n.Comecar();
                _relogio.Start();
                await Atualizar();
                if (Environment.GetEnvironmentVariable("GMS_FOTO") is { Length: > 0 } foto) { await Fotografar(foto); return; }
                if (Amb.Estado.ProcurarAtualizacao) _ = ProcurarNova(false);
            };
        }

        public const string ArquivoMostrar = "mostrar-janela";

        /// <summary>Traz a janela de volta (do ícone perto do relógio ou de outra abertura).</summary>
        public void Mostrar()
        {
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
            AtualizarTopo(); _ = Atualizar();
        }

        public void SincronizarTudoDoIcone() => _ = SincronizarTudo();

        /// <summary>O ícone do app (o mesmo desenho do Windows), desenhado aqui: bolinha verde-azulada com duas setas.</summary>
        public static WindowIcon Icone()
        {
            using var rtb = new RenderTargetBitmap(new PixelSize(64, 64));
            using (var ctx = rtb.CreateDrawingContext())
            {
                ctx.DrawEllipse(new SolidColorBrush(Color.Parse("#14A3A3")), null, new Point(32, 32), 30, 30);
                var caneta = new Pen(Brushes.White, 5, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
                foreach (var d in new[] { "M20 30 A12 12 0 0 1 41 22", "M43 14 L43 24 L33 24", "M44 34 A12 12 0 0 1 23 42", "M21 50 L21 40 L31 40" })
                    ctx.DrawGeometry(null, caneta, Geometry.Parse(d));
            }
            var ms = new MemoryStream();
            rtb.Save(ms);
            ms.Position = 0;
            return new WindowIcon(ms);
        }

        // =============================== ATUALIZAR PELO APP (0.12.2) ===============================
        NovaVersao _nova;

        async Task ProcurarNova(bool manual)
        {
            try
            {
                using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(30) };
                http.DefaultRequestHeaders.UserAgent.ParseAdd("GameModeSync-atualizador");
                _nova = await Atualizacoes.ProcurarAsync(http, Atualizacoes.Atual(Programa.VersaoNumero), Instalador.ArquivoDeck);
                if (_nova != null) Recarregar();
                else if (manual) await Avisar("GameModeSync", L.F("Você já está com a versão mais nova ({0}).", Programa.Versao));
            }
            catch (Exception ex) { if (manual) await Avisar("GameModeSync", L.F("Não consegui ver no GitHub: {0}", ex.Message)); }
        }

        async Task AtualizarAgora()
        {
            var n = _nova;
            if (n == null) { await ProcurarNova(true); return; }
            if (!await Perguntar("GameModeSync", L.F("Atualizar o GameModeSync de {0} para {1}? Ele baixa do GitHub, confere o arquivo (SHA-256), troca o programa e o serviço e abre de novo. Os seus jogos, saves e o login não mudam.", Programa.Versao, n.Nome))) return;
            _auto.Text = L.F("Baixando a versão {0}…", n.Nome);
            var erro = await Task.Run(() => Instalador.AtualizarAsync(n));
            if (erro != null) { await Avisar("GameModeSync", erro); AtualizarTopo(); return; }
            Programa.Saindo = true;
            if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime d) d.Shutdown(); else Close();
        }

        /// <summary>Tira a peça do lugar onde ela estava (o Avalonia não deixa uma peça ter dois "pais": derrubava o app).</summary>
        static void Soltar(Control c)
        {
            switch (c.Parent)
            {
                case Panel p: p.Children.Remove(c); break;
                case Decorator d: d.Child = null; break;
                case ContentControl cc: cc.Content = null; break;
            }
        }

        void Montar()
        {
            // 0.12.2: o Recarregar (idioma, tema, instalar, entrar no Google...) chama Montar de novo com as MESMAS peças
            foreach (var c in new Control[] { _nuvem, _auto, _jogos, _abas }) Soltar(c);
            _nuvem.Foreground = E.Fraco; _auto.Foreground = E.Fraco;
            var topo = new StackPanel { Margin = new Thickness(18, 14, 18, 6), Spacing = 2 };
            topo.Children.Add(E.T("GameModeSync", 22, null, true));
            topo.Children.Add(_nuvem);
            topo.Children.Add(_auto);
            var linha = E.Linha(
                E.B("⟳ " + L.T("Sincronizar tudo"), () => _ = SincronizarTudo(), true),
                E.B("+ " + L.T("Adicionar jogo"), () => _ = Adicionar()),
                E.B(L.T("Procurar jogos neste Deck"), () => _ = ProcurarDeck()));
            if (_nova != null) linha.Children.Add(E.B("⬆ " + L.F("Atualizar para a {0}", _nova.Nome), () => _ = AtualizarAgora(), true));
            topo.Children.Add(linha);
            _abas.Items.Clear();
            _abas.Items.Add(new TabItem { Header = L.T("Jogos"), Content = new ScrollViewer { Content = new Border { Padding = new Thickness(18, 8), Child = _jogos } } });
            _abas.Items.Add(new TabItem { Header = L.T("Atividade"), Content = new ScrollViewer { Content = new Border { Padding = new Thickness(18, 8), Child = AbaAtividade() } } });
            _abas.Items.Add(new TabItem { Header = L.T("Configurações"), Content = new ScrollViewer { Content = new Border { Padding = new Thickness(18, 8), Child = AbaConfig() } } });
            if (!_abaLigada)
            {
                _abaLigada = true;   // uma vez só (antes cada Recarregar somava mais um)
                _abas.SelectionChanged += (_, _) =>
                {
                    if (_abas.SelectedIndex == 1 && _abas.Items.Count > 1 && _abas.Items[1] is TabItem a) a.Content = new ScrollViewer { Content = new Border { Padding = new Thickness(18, 8), Child = AbaAtividade() } };
                    if (_abas.SelectedIndex == 2 && _abas.Items.Count > 2 && _abas.Items[2] is TabItem c) c.Content = new ScrollViewer { Content = new Border { Padding = new Thickness(18, 8), Child = AbaConfig() } };
                };
            }
            var d = new DockPanel();
            DockPanel.SetDock(topo, Dock.Top);
            d.Children.Add(topo);
            d.Children.Add(_abas);
            Content = d;
            AtualizarTopo();
        }

        void AtualizarTopo()
        {
            _nuvem.Text = (M != null ? L.F("Nuvem: {0}", M.Provedor.Nome) : _n.AvisoNuvem ?? L.T("Nuvem: ainda não escolhida.")) + "   ·   " + L.F("Este aparelho: {0}", Amb.Estado.NomeAparelho);
            if (!Amb.Estado.AutomaticoLigado) _auto.Text = L.T("Automático desligado");
            else if (!_n.EhDono) _auto.Text = L.T("O automático está rodando pelo serviço do sistema (também no Modo Jogo).");
            else if (_n.CicloRodando) _auto.Text = L.T("Sincronizando…");
            else
            {
                var s = Math.Max(0, (int)(_n.ProximoCiclo - DateTime.Now).TotalSeconds);
                _auto.Text = L.F("Automático: próxima verificação em {0} min {1} s", s / 60, s % 60);
            }
        }

        // =============================== JOGOS ===============================
        async Task Atualizar()
        {
            if (_atualizando) return;
            _atualizando = true;
            try
            {
                if (M == null)
                {
                    _jogos.Children.Clear();
                    var p = new StackPanel();
                    p.Children.Add(E.T(L.T("Bem-vindo! Primeiro escolha onde guardar os saves."), 16, null, true));
                    p.Children.Add(E.T(L.T("Abra Configurações → Onde guardar e entre no Google Drive (faça isso no Modo Desktop: abre o navegador)."), 13, E.Fraco));
                    p.Children.Add(E.Linha(E.B(L.T("Configurações"), () => _abas.SelectedIndex = 2, true)));
                    _jogos.Children.Add(E.Cx(p));
                    return;
                }
                // 0.12.1: lê a nuvem ANTES de apagar a lista e troca tudo de uma vez (com muitos jogos a leitura leva
                // segundos e a lista ficava em branco quase o tempo todo). Um cartão com defeito não some com os outros.
                List<EstadoJogo> jogos;
                try { jogos = await M.VerTodosAsync(); }
                catch (Exception ex)
                {
                    _jogos.Children.Clear();
                    _jogos.Children.Add(E.Cx(E.T(L.F("Não consegui ler a nuvem: {0}", ex.Message), 14, E.Cor("vermelho")))); return;
                }
                _ultimos = jogos;
                var novos = new List<Control>();
                if (jogos.Count == 0) novos.Add(E.Cx(E.T(L.T("Nenhum jogo ainda. Clique em \"+ Adicionar jogo\" e escolha a pasta de saves de um emulador ou jogo."), 14, E.Fraco)));
                foreach (var j in jogos.OrderBy(j => j.Local == null).ThenBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase))
                {
                    try { novos.Add(Cartao(j)); }
                    catch (Exception ex) { Amb.Registro.Erro(L.F("Não consegui mostrar \"{0}\": {1}", j.Nome, ex.Message)); novos.Add(E.Cx(E.T(j.Nome + ": " + ex.Message, 13, E.Cor("vermelho")))); }
                }
                _jogos.Children.Clear();
                _jogos.Children.AddRange(novos);
            }
            finally { _atualizando = false; }
        }

        async void MostrarPokemon(StackPanel painel, JogoNuvem jogo, Versao versao)
        {
            if (versao == null || !versao.Arquivos.Any(a => SavePokemon.Candidato(a.Tamanho))) return;
            var linha = E.T("",13);
            painel.Children.Add(linha);
            try
            {
                var resumo = await M.ResumoPokemonAsync(jogo,versao);
                if (resumo != null) linha.Text = L.F("Nuvem • {0}",resumo);
            }
            catch (Exception ex) { Amb.Registro.Info(ex.Message); }
        }

        Control Cartao(EstadoJogo j)
        {
            var p = new StackPanel { Spacing = 3 };
            var cab = new DockPanel();
            var (cor, texto) = _n.Selo(j);
            var selo = E.Selo(cor, texto); DockPanel.SetDock(selo, Dock.Right);
            cab.Children.Add(selo);
            cab.Children.Add(E.T(j.Nome, 17, null, true));
            p.Children.Add(cab);
            if (j.Local != null) p.Children.Add(E.T(L.F("Pasta neste aparelho: {0}", j.Local.Pasta), 12, E.Fraco));
            if (j.Local?.IgnorarStates != true && (j.Retrato?.Arquivos.Any(a=>Pastas.EhState(a.Caminho))==true || j.Nuvem?.Atual?.Arquivos.Any(a=>Pastas.EhState(a.Caminho))==true))
            {
                p.Children.Add(E.T(L.T("Inclui save states"),12));
                if (GameModeSync.Motor.AvisoState(j.Local,j.Nuvem?.Atual) is string alertaState) p.Children.Add(E.T(alertaState,13));
            }
            if (j.Situacao is Situacao.Conflito or Situacao.Estranho)
            {
                if (j.Retrato?.Pokemon != null) p.Children.Add(E.T(L.F("Neste aparelho • {0}", j.Retrato.Pokemon),13));
                MostrarPokemon(p,j.Nuvem,j.Nuvem?.Atual);
            }
            if (!string.IsNullOrWhiteSpace(j.Detalhe)) p.Children.Add(E.T(j.Detalhe, 13, E.Fraco));
            if (j.Nuvem?.Atual is { } v) p.Children.Add(E.T(L.F("Versão {0} · {1} · {2}", v.Numero, v.NomeAparelho, L.Ha(v.QuandoUtc)), 12, E.Fraco));
            var botoes = new List<Control>();
            if (j.Local == null)
            {
                p.Children.Add(E.T(L.T("Este jogo está na nuvem, mas não neste aparelho."), 13, E.Fraco));
                botoes.Add(E.B(L.T("Ligar a uma pasta deste aparelho…"), () => _ = Ligar(j), true));
            }
            else
            {
                botoes.Add(E.B(L.T("Sincronizar agora"), () => _ = Sincronizar(j.Id, Escolha.Auto), j.Situacao is Situacao.Enviar or Situacao.Baixar or Situacao.Juntar));
                if (j.Situacao is Situacao.Conflito or Situacao.Estranho)
                {
                    botoes.Add(E.B(j.Situacao == Situacao.Estranho ? L.T("Enviar mesmo assim") : L.T("Ficar com o deste aparelho"), async () =>
                    {
                        if (await Perguntar(j.Nome, L.T("O save DESTE aparelho vai para a nuvem. O da nuvem vira versão antiga (dá para voltar). Continuar?"))) await Sincronizar(j.Id, Escolha.FicarComEste);
                    }));
                    botoes.Add(E.B(L.T("Ficar com o da nuvem"), async () =>
                    {
                        if (await Perguntar(j.Nome, L.T("O save da NUVEM vem para este aparelho. O deste aparelho fica guardado numa cópia antes. Continuar?"))) await Sincronizar(j.Id, Escolha.FicarComNuvem);
                    }));
                }
                botoes.Add(E.B(L.T("Saves deste jogo…"), () => _ = MenuPerfis(j)));
                botoes.Add(E.B(L.T("Opções…"), async () =>
                    {
                        var reduzir = new CheckBox { Content=L.T("Não avisar quando o save diminuir"),IsChecked=j.Local.IgnorarReducao };
                        var states = new CheckBox { Content=L.T("Save states • sincronizar junto"),IsChecked=!j.Local.IgnorarStates };
                        var opcoes = new StackPanel();
                        opcoes.Children.Add(reduzir); opcoes.Children.Add(states);
                        var janela=Dialogo(j.Nome,opcoes);
                        opcoes.Children.Add(E.B(L.T("Salvar"),() =>
                        {
                            Amb.Mudar(s=>{ j.Local.IgnorarReducao=reduzir.IsChecked==true; j.Local.IgnorarStates=states.IsChecked!=true; });
                            janela.Close();
                        }));
                        await janela.ShowDialog(this);
                        await Atualizar();
                    }));
                botoes.Add(E.B(L.T("Versões…"), () => _ = Versoes(j)));
                botoes.Add(E.B(L.T("Trocar pasta…"), () => _ = Ligar(j)));
                botoes.Add(E.B(L.T("Tirar deste aparelho"), async () =>
                {
                    if (!await Perguntar(j.Nome, L.T("Tirar este jogo deste aparelho? Nada é apagado: os saves ficam na pasta e na nuvem."))) return;
                    await M.DesligarAsync(j.Id); await Atualizar();
                }));
            }
            p.Children.Add(E.Linha(botoes.ToArray()));
            return E.Cx(p);
        }

        async Task Sincronizar(string id, Escolha esc)
        {
            var r = await _n.Sincronizar(id, esc);
            if (!r.Ok) await Avisar("GameModeSync", r.Mensagem);
            await Atualizar();
        }

        async Task SincronizarTudo()
        {
            if (M == null) return;
            var (ok, ruim) = await _n.SincronizarTodos();
            await Avisar(L.T("Sincronizar tudo"), L.F("{0} sincronizado(s), {1} com problema.", ok, ruim));
            await Atualizar();
        }

        /// <summary>Jogo da nuvem -> uma pasta deste aparelho (sugere as do EmuDeck/Flatpak com nome parecido).</summary>
        async Task Ligar(EstadoJogo j)
        {
            var lugares = await Task.Run(DetectorLinux.Procurar);
            var sug = DetectorLinux.SugestoesPara(j.Nome, lugares);
            var p = new StackPanel { Spacing = 4 };
            p.Children.Add(E.T(L.F("Onde ficam os saves de \"{0}\" neste aparelho?", j.Nome), 16, null, true));
            p.Children.Add(E.T(L.T("Escolha a pasta do MESMO emulador. Na primeira vez o app compara os dois lados antes de trocar qualquer coisa."), 13, E.Fraco));
            Window w = null;
            void Opcao(DetectorLinux.Lugar l, bool sugerida)
            {
                p.Children.Add(E.B((sugerida ? "★ " : "") + l.Nome + "  —  " + l.Pasta, async () =>
                {
                    w.Close();
                    var erro = await M.LigarAsync(j.Id, l.Pasta, l.Processos);
                    if (erro != null) { await Avisar(j.Nome, erro); return; }
                    await Sincronizar(j.Id, Escolha.Auto);
                }, sugerida));
            }
            // 0.12.3: digitar/colar o caminho (também para TROCAR a pasta de um jogo já ligado). Começa com a pasta de agora,
            // ou a que outro aparelho anotou para este (ex.: o caminho do Deck escrito no PC).
            var (campo, caixa) = CampoPasta(j.Local?.Pasta ?? j.Sugestao ?? "", L.F("Pasta de saves de \"{0}\"", j.Nome));
            p.Children.Add(E.T(L.T("Ou escreva (ou cole) o caminho da pasta:"), 13, E.Fraco));
            p.Children.Add(campo);
            p.Children.Add(E.B(L.T("Ligar a esta pasta"), async () =>
            {
                var pasta = await PastaPronta(caixa.Text, j.Nome);
                if (pasta == null) return;
                if (j.Local != null && string.Equals(Path.GetFullPath(pasta).TrimEnd('/'), Path.GetFullPath(j.Local.Pasta).TrimEnd('/'), StringComparison.Ordinal)) { w.Close(); return; }
                w.Close();
                var erro = await M.LigarAsync(j.Id, pasta);
                if (erro != null) { await Avisar(j.Nome, erro); return; }
                await Sincronizar(j.Id, Escolha.Auto);
            }, true));
            if (sug.Count > 0) p.Children.Add(E.T(L.T("Pastas achadas com nome parecido:"), 13, E.Fraco));
            foreach (var l in sug) Opcao(l, true);
            if (lugares.Count > sug.Count) p.Children.Add(E.T(L.T("Outras pastas de save achadas:"), 13, E.Fraco));
            foreach (var l in lugares.Where(x => !sug.Contains(x))) Opcao(l, false);
            w = Dialogo(j.Local != null ? L.T("Trocar pasta…") : L.T("Ligar a uma pasta deste aparelho"), p, 760);
            await MostrarDialogo(w, "TrocarPasta");
        }

        /// <summary>Caixa para escrever/colar o caminho + botão para escolher no gerenciador de arquivos.</summary>
        (Control campo, TextBox caixa) CampoPasta(string inicial, string titulo)
        {
            var caixa = new TextBox { Text = inicial, Watermark = "/home/deck/...", MinWidth = 480 };
            var escolher = E.B(L.T("Escolher pasta…"), async () =>
            {
                try
                {
                    var p = await EscolherPasta(titulo);
                    if (p != null) caixa.Text = p;
                }
                catch (Exception ex) { await Avisar("GameModeSync", ex.Message); }
            });
            var d = new DockPanel();
            DockPanel.SetDock(escolher, Dock.Right);
            d.Children.Add(escolher);
            caixa.Margin = new Thickness(0, 6, 8, 0);
            d.Children.Add(caixa);
            return (d, caixa);
        }

        /// <summary>Confere o caminho escrito. Se a pasta não existe, pergunta e cria (vazia: o save da nuvem vem para ela). null = não serve.</summary>
        async Task<string> PastaPronta(string escrito, string nome)
        {
            var pasta = Pastas.Limpar(escrito);
            if (pasta.Length == 0 || !Path.IsPathRooted(pasta)) { await Avisar(nome, L.T("Escreva o caminho completo da pasta (começando com / ou ~/).")); return null; }
            if (Pastas.Proibida(pasta) is string proibida) { await Avisar(nome, proibida); return null; }
            if (Directory.Exists(pasta)) return pasta;
            if (!await Perguntar(nome, L.F("A pasta {0} não existe. Criar agora? Ela começa vazia e o save da nuvem vem para ela.", pasta))) return null;
            try { Directory.CreateDirectory(pasta); return pasta; }
            catch (Exception ex) { await Avisar(nome, ex.Message); return null; }
        }

        /// <summary>Adicionar um jogo novo a partir de uma pasta deste aparelho.</summary>
        async Task ProcurarDeck()
        {
            if (M == null) { _abas.SelectedIndex = 2; return; }
            try
            {
                using var http = new System.Net.Http.HttpClient();
                var banco = await Ludusavi.BaixarAsync(Amb.Pasta,http);
                var achados = await Task.Run(() => DetectorLinux.JogosSteam(Amb.Pasta));
                var nuvem = await M.JogosDaNuvemAsync();
                var p = new StackPanel { Spacing = 6 };
                var w = Dialogo(L.T("Procurar jogos neste Deck"),p,760);
                p.Children.Add(E.T("Ludusavi Manifest • mtkennerly (MIT) • " + Ludusavi.Pagina,12,E.Fraco));
                if (banco.erro != null) p.Children.Add(E.T(banco.erro));
                foreach (var a in achados.Where(a => !Amb.Estado.Jogos.Any(l => l.Pasta == a.Pasta)))
                {
                    var par = nuvem.FirstOrDefault(n => n.Nome.Equals(a.Nome,StringComparison.OrdinalIgnoreCase));
                    if (par != null && Amb.Jogo(par.Id) != null) continue;
                    p.Children.Add(E.T(a.Nome + " — " + a.Pasta));
                    if (a.SteamCloud) p.Children.Add(E.T(L.T("Desligue o Steam Cloud antes de sincronizar."),13,E.Cor("amarelo")));
                    p.Children.Add(E.Linha(E.B(par == null ? L.T("Adicionar jogo") : L.T("Ligar ao da nuvem"),async () =>
                    {
                        w.Close();
                        if (!await Perguntar(a.Nome,L.T("Fez backup e desligou outros sincronizadores desta pasta?"))) return;
                        try
                        {
                            var (id,erro) = par == null ? await M.CriarJogoAsync(a.Nome,a.Pasta,a.Processos) :
                                (par.Id,await M.LigarAsync(par.Id,a.Pasta,a.Processos));
                            if (erro != null) { await Avisar(a.Nome,erro); return; }
                            Amb.Mudar(s => s.Jogos.Single(l => l.Id == id).SteamId = a.SteamId);
                            await Atualizar();
                        }
                        catch (Exception ex) { await Avisar(a.Nome,ex.Message); }
                    })));
                }
                if (p.Children.Count == 1) p.Children.Add(E.T(L.T("Nenhum save novo encontrado.")));
                await w.ShowDialog(this);
            }
            catch (Exception ex) { await Avisar("GameModeSync",ex.Message); }
        }

        async Task Adicionar()
        {
            if (M == null) { _abas.SelectedIndex = 2; return; }
            var usadas = Amb.Estado.Jogos.Select(x => x.Pasta).ToHashSet(StringComparer.Ordinal);
            var lugares = (await Task.Run(DetectorLinux.Procurar)).Where(l => !usadas.Contains(l.Pasta)).ToList();
            var p = new StackPanel { Spacing = 4 };
            p.Children.Add(E.T(L.T("Adicionar jogo"), 16, null, true));
            p.Children.Add(E.T(L.T("Se o jogo já veio de outro aparelho (aparece na lista como \"não está neste aparelho\"), use \"Ligar a uma pasta deste aparelho\" nele, em vez de adicionar de novo."), 13, E.Cor("amarelo")));
            Window w = null;
            async Task Criar(string nome, string pasta, IEnumerable<string> procs)
            {
                w.Close();
                var (id, erro) = await M.CriarJogoAsync(nome, pasta, procs);
                if (erro != null) { await Avisar(nome, erro); return; }
                await Sincronizar(id, Escolha.Auto);
            }
            if (lugares.Count > 0) p.Children.Add(E.T(L.T("Pastas de save achadas neste aparelho:"), 13, E.Fraco));
            foreach (var l in lugares)
            {
                var nome = l.Nome.Replace(" · EmuDeck", "");
                p.Children.Add(E.B(nome + "  —  " + l.Pasta, () => _ = Criar(nome, l.Pasta, l.Processos)));
            }
            // 0.12.3: nome e caminho escritos (ou escolhidos) — para qualquer pasta, não só as achadas
            p.Children.Add(E.T(L.T("Outra pasta: escreva o nome do jogo e o caminho da pasta de saves."), 13, E.Fraco));
            var nomeNovo = new TextBox { Watermark = L.T("Nome do jogo"), MaxWidth = 480, HorizontalAlignment = HorizontalAlignment.Left, MinWidth = 300 };
            p.Children.Add(nomeNovo);
            var (campo, caixa) = CampoPasta("", L.T("Pasta de saves"));
            p.Children.Add(campo);
            p.Children.Add(E.B(L.T("Adicionar jogo"), async () =>
            {
                var pasta = await PastaPronta(caixa.Text, L.T("Adicionar jogo"));
                if (pasta == null) return;
                var nome = string.IsNullOrWhiteSpace(nomeNovo.Text) ? Path.GetFileName(pasta.TrimEnd('/', '\\')) : nomeNovo.Text.Trim();
                await Criar(nome, pasta, null);
            }, true));
            w = Dialogo(L.T("Adicionar jogo"), p, 760);
            await w.ShowDialog(this);
        }

        async Task MenuPerfis(EstadoJogo j)
        {
            var motor = M;
            var p = new StackPanel();
            var nome = new TextBox();
            p.Children.Add(E.T(L.T("Nome do save"),14));
            p.Children.Add(nome);
            Window w = null;
            async Task Executar(Func<Task<string>> acao,string pergunta=null)
            {
                w.Close();
                if (pergunta!=null && !await Perguntar(j.Nome,pergunta)) return;
                string erro;
                try { erro = await acao(); }
                catch(Exception ex) { erro=ex.Message; }
                if (erro!=null) await Avisar(j.Nome,erro);
                await Atualizar();
            }
            p.Children.Add(E.Linha(
                E.B(L.T("Copiar o atual"),()=>_ = Executar(async ()=>(await motor.CriarPerfilAsync(j.Id,nome.Text)).erro)),
                E.B(L.T("Criar vazio"),()=>_ = Executar(async ()=>(await motor.CriarPerfilAsync(j.Id,nome.Text,false)).erro))));
            foreach (var perfil in j.Perfis)
            {
                var rotulo=GameModeSync.Motor.Rotulo(perfil);
                p.Children.Add(E.T((perfil.Id==j.Id ? "✓ " : "")+rotulo,15));
                var acoes=new List<Control>();
                if (perfil.Id!=j.Id)
                    acoes.Add(E.B(L.T("Trocar save"),()=>_ = Executar(async ()=>
                    {
                        var r=await motor.TrocarPerfilAsync(j.Id,perfil.Id);
                        return r.Ok ? null : r.Mensagem;
                    },L.F("Guardar o save atual e trocar para {0}?",rotulo))));
                if (perfil.PerfilDe!=null)
                {
                    acoes.Add(E.B(L.T("Renomear"),()=>_ = Executar(()=>motor.RenomearPerfilAsync(perfil.Id,nome.Text))));
                    if (perfil.Id!=j.Id) acoes.Add(E.B(L.T("Tirar"),()=>_ = Executar(()=>motor.TirarPerfilAsync(perfil.Id),L.F("Mover {0} para a lixeira da nuvem?",rotulo))));
                }
                p.Children.Add(E.Linha(acoes.ToArray()));
            }
            w=Dialogo(L.T("Saves deste jogo…"),p);
            await MostrarDialogo(w,"Perfis");
        }

        async Task Versoes(EstadoJogo j)
        {
            var n = await M.JogoAsync(j.Id);
            if (n == null) return;
            var p = new StackPanel { Spacing = 4 };
            p.Children.Add(E.T(L.F("Versões de \"{0}\" na nuvem", j.Nome), 16, null, true));
            Window w = null;
            p.Children.Add(Espaco(j.Id));
            foreach (var v in new[] { n.Atual }.Concat(n.Anteriores ?? new()).Where(x => x != null))
            {
                var linha = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
                if (v != n.Atual)
                {
                    var b = E.B(L.T("Voltar a esta"), async () =>
                    {
                        if (!await Perguntar(j.Nome, L.F("Voltar para a versão {0}? O save de agora fica guardado numa cópia antes.", v.Numero))) return;
                        w.Close();
                        var r = await M.RestaurarAsync(j.Id, v.Numero);
                        await Avisar(j.Nome, r.Mensagem); await Atualizar();
                    });
                    DockPanel.SetDock(b, Dock.Right); linha.Children.Add(b);
                }
                linha.Children.Add(E.T(L.F("Versão {0} · {1} · {2}", v.Numero, v.NomeAparelho, L.Data(v.QuandoUtc.ToLocalTime())) + (v == n.Atual ? "  (" + L.T("atual") + ")" : ""), 14));
                p.Children.Add(linha);
                MostrarPokemon(p,n,v);
            }
            w = Dialogo(L.T("Versões…"), p, 640);
            await MostrarDialogo(w,"Versoes");
        }

        // =============================== ATIVIDADE ===============================
        Control AbaAtividade()
        {
            var p = new StackPanel { Spacing = 2 };
            var dados = new Atividade(Amb);
            var jogos = dados.Jogos.OrderBy(j => j.Value).ToArray();
            var filtro = new ComboBox { ItemsSource = new[] { L.T("Tudo"), L.T("Só problemas") }.Concat(jogos.Select(j => j.Value)).ToArray(), SelectedIndex = 0, Width = 240 };
            p.Children.Add(filtro);
            var lista = new StackPanel { Spacing = 6 };
            p.Children.Add(lista);
            void Mostrar()
            {
                lista.Children.Clear();
                int i = filtro.SelectedIndex;
                foreach (var dia in dados.Dias(i == 1,i >= 2 ? jogos[i-2].Key : null))
                {
                    lista.Children.Add(E.T(dia.Titulo,16,null,true));
                    foreach (var linha in dia.Itens)
                        lista.Children.Add(E.T($"{linha.Hora:HH:mm} — {linha.Texto}",13,linha.Problema ? E.Cor("vermelho") : null));
                }
                if (lista.Children.Count == 0) lista.Children.Add(E.T(L.T("Nada ainda."),13,E.Fraco));
            }
            filtro.SelectionChanged += (_,_) => Mostrar();
            Mostrar();
            return p;
        }

        // =============================== CONFIGURAÇÕES ===============================
        Control CopiasZip()
        {
            var p = new StackPanel();
            var e = Amb.Estado;
            p.Children.Add(E.T(L.T("Cópia de tudo (.zip)"), 16, null, true));
            var modo = new ComboBox { ItemsSource = new[] { L.T("Só a atual"), L.T("Atual e para sempre"), L.T("Todas as versões") }, SelectedIndex = (int)e.ExportarVersoes, Width = 210 };
            var barra = new ProgressBar { Height = 6, Maximum = 1, Foreground = E.Destaque, Margin = new Thickness(0,6,0,6) };
            var info = E.T("");
            void Ultima() => info.Text = e.ExportarUltimo == null ? "" : L.F("Última cópia: {0} • {1} • {2}", e.ExportarUltimoUtc?.ToLocalTime(), Pastas.Tamanho(e.ExportarBytes), e.ExportarUltimo);
            Ultima();
            System.Threading.CancellationTokenSource cancel = null;
            var rel = E.T("");
            TextBlock Rotulo(string texto)
            {
                var t = E.T(texto,13,E.Fraco);
                t.VerticalAlignment = VerticalAlignment.Center;
                return t;
            }
            var jogos = new StackPanel();
            modo.VerticalAlignment = VerticalAlignment.Center;
            modo.Margin = new Thickness(0,6,12,6);

            p.Children.Add(E.Linha(modo, E.B(L.T("Guardar tudo num .zip…"), async () =>
            {
                if (cancel != null) return;
                try
                {
                    var caminho = (await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions { Title = "GameModeSync", SuggestedFileName = Exportador.Nome, DefaultExtension = "zip" }))?.TryGetLocalPath();
                    if (caminho == null) return;
                    cancel = new();
                    var prog = new Progress<(int feito,int total,string jogo)>(x => { barra.Maximum = Math.Max(1,x.total); barra.Value = x.feito; });
                    var motor = M;
                    var op = new OpcoesExportar((VersoesZip)modo.SelectedIndex);
                    var resultado = await Task.Run(() => Exportador.ExportarAsync(motor,caminho,op,prog,cancel.Token));
                    Ultima();
                    rel.Text = resultado.Relatorio(e.ExportarBytes);
                }
                catch (Exception ex) { rel.Text = ex.Message; }
                finally { cancel?.Dispose(); cancel = null; }
            }, true), E.B(L.T("Cancelar"), () => cancel?.Cancel())));
            p.Children.Add(barra);
            p.Children.Add(info);
            var saude = E.T(M.ResumoSaude());
            p.Children.Add(saude);
            p.Children.Add(E.B(L.T("Conferir agora"), async () =>
            {
                var motor = M;
                if (motor == null) return;
                saude.Text = "…";
                try
                {
                    await Task.Run(() => motor.ConferirSaudeAsync());
                    saude.Text = motor.ResumoSaude() + "\n" + string.Join("\n", motor.Ambiente.Estado.SaudeProblemas);
                }
                catch (Exception ex) { saude.Text = ex.Message; }
            }));
            p.Children.Add(rel);
            p.Children.Add(E.Linha(E.B(L.T("Voltar de um .zip…"), async () =>
            {
                jogos.Children.Clear();
                try
                {
                    var caminho = (await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "GameModeSync" })).FirstOrDefault()?.TryGetLocalPath();
                    if (caminho == null) return;
                    var motor = M;
                    var plano = await Task.Run(() => Importador.Conferir(caminho));
                    rel.Text = plano.Relatorio(new FileInfo(caminho).Length);
                    foreach (var j in plano.Jogos.Where(j => j.Erro == null))
                    foreach (var v in j.Versoes)
                    {
                        var nome = $"{j.Nome} • v{v.Numero} • {v.QuandoUtc.ToLocalTime():g}";
                        var pergunta = motor.Ambiente.Jogo(j.Id) != null ? L.T("Fazer backup, restaurar aqui e enviar como versão nova?") : L.T("Restaurar na nuvem, criando o jogo se necessário?");
                        jogos.Children.Add(E.Linha(E.B(nome, async () =>
                        {
                            if (!await Perguntar(nome,pergunta)) return;
                            try { rel.Text = (await Task.Run(() => Importador.VoltarAsync(motor,caminho,j,v.Numero))).Mensagem; }
                            catch (Exception ex) { rel.Text = ex.Message; }
                        })));
                    }
                }
                catch (Exception ex) { rel.Text = ex.Message; }
            })));
            p.Children.Add(jogos);
            var auto = new CheckBox { Content = E.T(L.T("Cópia automática"),13), IsChecked = e.ExportarAuto, Margin = new Thickness(0,6,18,6), VerticalAlignment = VerticalAlignment.Center };
            var pasta = new TextBox { Text = e.ExportarPasta ?? "" };
            pasta.Width = 290; pasta.Margin = new Thickness(8,4,16,4);
            var dias = new TextBox { Text = e.ExportarCadaDias.ToString() };
            dias.Width = 72; dias.Margin = new Thickness(8,4,16,4);
            var guardar = new TextBox { Text = e.ExportarGuardar.ToString() };
            guardar.Width = 72; guardar.Margin = new Thickness(8,4,16,4);
            p.Children.Add(E.Linha(auto, Rotulo(L.T("Pasta de destino")), pasta));
            p.Children.Add(E.Linha(Rotulo(L.T("Intervalo em dias")), dias, Rotulo(L.T("Cópias a manter")), guardar, E.B(L.T("Salvar"), () =>
            {
                try
                {
                    if (!int.TryParse(dias.Text,out var d) || d < 1 || d > 3650 || !int.TryParse(guardar.Text,out var g) || g < 1)
                        throw new ArgumentException(L.T("Confira o intervalo e a quantidade de cópias."));
                    var dir = Pastas.Limpar(pasta.Text);
                    if (auto.IsChecked == true) Exportador.Destino(M, Path.Combine(dir, Exportador.Nome));
                    Amb.Mudar(s => { s.ExportarAuto = auto.IsChecked == true; s.ExportarVersoes = (VersoesZip)modo.SelectedIndex;
                        s.ExportarPasta = dir; s.ExportarCadaDias = d; s.ExportarGuardar = g; });
                    rel.Text = "✓";
                }
                catch (Exception ex) { rel.Text = ex.Message; }
            })));
            return p;
        }

        Control Espaco(string id = null)
        {
            var p = new StackPanel();
            var lista = new StackPanel();
            var titulo = E.T(L.T("Espaço usado"),16,null,true);
            titulo.Margin = new Thickness(0,8,16,4);
            async Task Ler(bool atualizar)
            {
                try
                {
                    var motor = M;
                    if (motor == null) return;
                    var total = await Task.Run(async () => id == null ? await motor.EspacoTotalAsync(atualizar)
                        : new EspacoTotal([await motor.EspacoDoJogoAsync(id)],null));
                    lista.Children.Clear();
                    titulo.Text = L.T("Espaço usado") + " • " + Pastas.Tamanho(total.Total) +
                        (total.Livre is long livre ? " • " + L.F("{0} livres",Pastas.Tamanho(livre)) : "");
                    foreach (var j in total.Jogos)
                    {
                        var nome = E.T(j.Nome + "  •  " + Pastas.Tamanho(j.Nuvem),14,null,true);
                        nome.Margin = new Thickness(0,12,0,3);
                        lista.Children.Add(nome);
                        lista.Children.Add(E.T(j.Resumo,12,E.Fraco));
                        lista.Children.Add(new ProgressBar { Height = 6, Maximum = Math.Max(1,total.Total), Value = j.Nuvem, Foreground = E.Destaque, Margin = new Thickness(0,5,0,4) });
                        if (j.Remover.Length > 0) lista.Children.Add(E.Linha(E.B(L.T("Limpar versões antigas…"),async () =>
                        {
                            try
                            {
                                var msg = L.F("Remover versões {0} e liberar {1} em pacotes? Não dá para desfazer.",string.Join(", ",j.Remover),Pastas.Tamanho(j.Liberar));
                                if (!await Perguntar(j.Nome,msg)) return;
                                await motor.LimparAntigasAsync(j);
                                await Ler(true);
                            }
                            catch (Exception ex) { titulo.Text = ex.Message; }
                        })));
                    }
                }
                catch (Exception ex) { titulo.Text = ex.Message; }
            }
            p.Children.Add(E.Linha(titulo,E.B(L.T("Atualizar"),() => _ = Ler(true))));
            p.Children.Add(lista);
            _ = Ler(false);
            return p;
        }

        Control AbaConfig()
        {
            var tudo = new StackPanel();
            var est = Amb.Estado;

            // onde guardar
            var c1 = new StackPanel { Spacing = 4 };
            c1.Children.Add(E.T(L.T("Onde guardar os saves"), 16, null, true));
            c1.Children.Add(E.T(M != null ? L.F("Agora: {0}", M.Provedor.Nome) : _n.AvisoNuvem ?? L.T("nada escolhido"), 13, E.Fraco));
            c1.Children.Add(E.T(L.T("Use a MESMA conta do Google dos outros aparelhos. O login abre o navegador: faça no Modo Desktop."), 13, E.Fraco));
            c1.Children.Add(E.Linha(
                E.B(L.T("Entrar no Google Drive"), () => _ = EntrarGoogle(), true),
                E.B(L.T("Usar uma pasta…"), async () =>
                {
                    var pasta = await EscolherPasta(L.T("Pasta que faz o papel da nuvem"));
                    if (pasta == null) return;
                    Amb.Mudar(s => { s.Provedor = "pasta"; s.ProvedorPasta = pasta; });
                    _n.MontarMotor(); Recarregar();
                })));
            var url=new TextBox { Text="https://" };
            var usuario=new TextBox();
            var senha=new TextBox { PasswordChar='●' };
            c1.Children.Add(E.T("WebDAV · "+L.T("Endereço HTTPS"),14,null,true));
            c1.Children.Add(url);
            c1.Children.Add(E.T(L.T("Usuário WebDAV"))); c1.Children.Add(usuario);
            c1.Children.Add(E.T(L.T("Senha de app"))); c1.Children.Add(senha);
            Button conectar=null;
            conectar=E.B(L.T("Conectar WebDAV"),async () =>
            {
                conectar.IsEnabled=false;
                try
                {
                    var conta=new ProvedorWebDav.Conta(url.Text?.Trim(),usuario.Text?.Trim(),senha.Text);
                    if (!await ProvedorWebDav.ConfigurarAsync(Amb,new CofreLinux(Amb.Pasta,true),conta,
                        ()=>Perguntar(L.T("Trocar de nuvem"),L.T("Ao trocar, os jogos deste aparelho serão desvinculados. Os saves serão preservados. Continuar?")))) return;
                    _n.MontarMotor(); Recarregar();
                }
                catch(Exception ex) { await Avisar("WebDAV",ex.Message); }
                finally { senha.Text=""; conectar.IsEnabled=true; }
            });
            c1.Children.Add(E.Linha(conectar));
            tudo.Children.Add(E.Cx(c1));

            // este aparelho
            var c2 = new StackPanel { Spacing = 4 };
            c2.Children.Add(E.T(L.T("Este aparelho"), 16, null, true));
            var nome = new TextBox { Text = est.NomeAparelho, Width = 280, HorizontalAlignment = HorizontalAlignment.Left };
            c2.Children.Add(E.T(L.T("Nome deste aparelho (aparece nos outros aparelhos e nas versões):"), 13, E.Fraco));
            c2.Children.Add(E.Linha(nome, E.B(L.T("Salvar nome"), () =>
            {
                var t = (nome.Text ?? "").Trim();
                if (t.Length == 0) return;
                Amb.Mudar(s => s.NomeAparelho = t);
                _ = M?.AnunciarAparelhoAsync(); AtualizarTopo();
            })));
            tudo.Children.Add(E.Cx(c2));

            // automático
            var c3 = new StackPanel { Spacing = 4 };
            c3.Children.Add(E.T(L.T("Automático"), 16, null, true));
            var auto = new CheckBox { Content = L.T("Sincronizar sozinho (nos jogos com automático ligado)"), IsChecked = est.AutomaticoLigado };
            auto.IsCheckedChanged += (_, _) => { Amb.Mudar(s => s.AutomaticoLigado = auto.IsChecked == true); AtualizarTopo(); };
            var fechar = new CheckBox { Content = L.T("Sincronizar o jogo assim que o emulador fechar (e avisar se ele abrir com save mais novo na nuvem)"), IsChecked = est.SincronizarAoFechar };
            fechar.IsCheckedChanged += (_, _) => Amb.Mudar(s => s.SincronizarAoFechar = fechar.IsChecked == true);
            var min = new TextBox { Text = est.MinutosAutomatico.ToString(), Width = 80 };
            c3.Children.Add(auto); c3.Children.Add(fechar);
            var abrir = new CheckBox { Content = L.T("Baixar ao abrir o jogo"), IsChecked = est.BaixarAoAbrir };
            abrir.IsCheckedChanged += (_,_) => Amb.Mudar(s => s.BaixarAoAbrir = abrir.IsChecked == true);
            c3.Children.Add(abrir);
            c3.Children.Add(E.T(L.T("De quantos em quantos minutos:"), 13, E.Fraco));
            c3.Children.Add(E.Linha(min, E.B(L.T("Salvar"), () => { if (int.TryParse(min.Text, out var m) && m >= 1 && m <= 240) { Amb.Mudar(s => s.MinutosAutomatico = m); AtualizarTopo(); } })));
            tudo.Children.Add(E.Cx(c3));
            if (M != null) { tudo.Children.Add(E.Cx(CopiasZip())); tudo.Children.Add(E.Cx(Espaco())); }

            // instalar no Deck
            var c4 = new StackPanel { Spacing = 4 };
            c4.Children.Add(E.T(L.T("Steam Deck: rodar sempre"), 16, null, true));
            c4.Children.Add(E.T(L.T("Instala o GameModeSync no menu de aplicativos e deixa o motor rodando sozinho, também no Modo Jogo (serviço do sistema). Assim o plugin do Decky funciona e os saves sincronizam ao fechar o emulador."), 13, E.Fraco));
            bool inst = Instalador.Instalado;
            c4.Children.Add(inst
                ? E.Selo(Instalador.ServicoRodando() ? "verde" : "amarelo", Instalador.ServicoRodando() ? L.T("Instalado e rodando") : L.T("Instalado, mas o serviço está parado"))
                : E.Selo("cinza", L.T("Ainda não instalado")));
            c4.Children.Add(E.Linha(
                E.B(inst ? L.T("Atualizar instalação") : L.T("Instalar"), async () =>
                {
                    // 0.12.2: o systemctl pode demorar (o serviço termina o que estava fazendo): fora da tela, para ela não congelar
                    _auto.Text = L.T("Instalando…");
                    string e;
                    try { e = await Task.Run(() => Instalador.Instalar()); }
                    catch (Exception ex) { e = ex.Message; }
                    await Avisar("GameModeSync", e ?? L.T("GameModeSync instalado: atalho no menu e serviço ligado (também no Modo Jogo)."));
                    Recarregar();
                }, !inst),
                E.B(L.T("Desinstalar"), async () =>
                {
                    if (!await Perguntar("GameModeSync", L.T("Tirar o atalho e o serviço? Os seus dados e saves continuam."))) return;
                    var e = await Task.Run(() => Instalador.Desinstalar()); await Avisar("GameModeSync", e ?? L.T("Atalho e serviço tirados. Os seus dados e saves continuam.")); Recarregar();
                })));
            tudo.Children.Add(E.Cx(c4));

            // plugin do Decky
            var c5 = new StackPanel { Spacing = 4 };
            c5.Children.Add(E.T(L.T("Plugin do Decky"), 16, null, true));
            c5.Children.Add(E.T(L.T("No Modo Jogo, aperte o botão \"…\" e abra o GameModeSync no menu do Decky: mostra cada jogo e tem Enviar agora / Baixar agora. Para instalar: Decky → Configurações → Modo desenvolvedor → Instalar plugin de um ZIP (GameModeSync-Decky.zip)."), 13, E.Fraco));
            c5.Children.Add(E.Selo(_n.EhDono || Instalador.ServicoRodando() ? "verde" : "amarelo", _n.EhDono || Instalador.ServicoRodando() ? L.T("O plugin consegue falar com o GameModeSync.") : L.T("Instale (acima) para o plugin funcionar também no Modo Jogo.")));
            tudo.Children.Add(E.Cx(c5));

            // idioma e tema
            var c6 = new StackPanel { Spacing = 4 };
            c6.Children.Add(E.T(L.T("Idioma"), 16, null, true));
            var idiomas = new List<Control>();
            foreach (var (cod, nomeI) in L.Disponiveis)
                idiomas.Add(E.B(nomeI, () => { Amb.Mudar(s => s.Idioma = cod); L.Usar(cod); Recarregar(); }, L.Atual == cod));
            c6.Children.Add(E.Linha(idiomas.ToArray()));
            c6.Children.Add(E.T(L.T("Tema"), 16, null, true));
            c6.Children.Add(E.Linha(
                E.B(L.T("Claro"), () => TrocarTema("claro"), est.Tema == "claro"),
                E.B(L.T("Escuro"), () => TrocarTema("escuro"), est.Tema != "claro")));
            tudo.Children.Add(E.Cx(c6));

            // sobre
            var c7 = new StackPanel { Spacing = 4 };
            c7.Children.Add(E.T(L.T("Sobre"), 16, null, true));
            c7.Children.Add(E.T(L.F("GameModeSync {0} · parte do projeto GameModeHub. Código escrito do zero.", Programa.Versao) + "\n" + L.F("dados em {0}", Amb.Pasta), 13, E.Fraco));
            c7.Children.Add(E.Linha(
                E.B(_nova != null ? "⬆ " + L.F("Atualizar para a {0}", _nova.Nome) : L.T("Procurar atualização"), () => _ = AtualizarAgora(), _nova != null),
                E.B(L.T("Política de privacidade"), () => Navegador.Abrir("https://github.com/enzoleite78-svg/GameModeSync/blob/main/PRIVACIDADE.md"))));
            var procurar = new CheckBox { Content = E.T(L.T("Procurar versão nova sozinho ao abrir"), 13), IsChecked = est.ProcurarAtualizacao };
            procurar.IsCheckedChanged += (_, _) => Amb.Mudar(s => s.ProcurarAtualizacao = procurar.IsChecked == true);
            var fecharJanela = new CheckBox { Content = E.T(L.T("No Modo Desktop, fechar a janela deixa o GameModeSync perto do relógio"), 13), IsChecked = est.FecharMinimiza };
            fecharJanela.IsCheckedChanged += (_, _) => Amb.Mudar(s => s.FecharMinimiza = fecharJanela.IsChecked == true);
            c7.Children.Add(procurar);
            c7.Children.Add(fecharJanela);
            tudo.Children.Add(E.Cx(c7));
            return tudo;
        }

        void TrocarTema(string tema)
        {
            Amb.Mudar(s => s.Tema = tema);
            E.Claro = tema == "claro";
            if (Application.Current != null) Application.Current.RequestedThemeVariant = E.Claro ? ThemeVariant.Light : ThemeVariant.Dark;
            Background = E.Fundo;
            Recarregar();
        }

        void Recarregar()
        {
            int aba = _abas.SelectedIndex;
            Montar();
            _abas.SelectedIndex = Math.Max(0, aba);
            _ = Atualizar();
        }

        async Task EntrarGoogle()
        {
            var login = _n.Login;
            if (login == null) { await Avisar("Google Drive", L.T("Google Drive escolhido, mas esta cópia do GameModeSync foi compilada sem a chave do Google.")); return; }
            await Avisar("Google Drive", L.T("O navegador vai abrir na página do Google. Entre com a MESMA conta dos outros aparelhos e volte para cá."));
            var erro = await login.EntrarAsync(Navegador.Abrir);
            if (erro != null) { await Avisar("Google Drive", erro); return; }
            Amb.Mudar(s => s.Provedor = "google");
            _n.MontarMotor(); Recarregar();
        }

        // =============================== JANELINHAS ===============================
        Window Dialogo(string titulo, Control conteudo, double largura = 560) => new()
        {
            Title = titulo, Width = largura, SizeToContent = SizeToContent.Height, MaxHeight = 680, Background = E.Fundo,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false,
            Content = new ScrollViewer { Content = new Border { Padding = new Thickness(18), Child = conteudo } },
        };

        async Task Avisar(string titulo, string texto)
        {
            var p = new StackPanel { Spacing = 8 };
            p.Children.Add(E.T(texto, 14));
            Window w = null;
            p.Children.Add(E.Linha(E.B("OK", () => w.Close(), true)));
            w = Dialogo(titulo, p, 480);
            await w.ShowDialog(this);
        }

        async Task<bool> Perguntar(string titulo, string texto)
        {
            var p = new StackPanel { Spacing = 8 };
            p.Children.Add(E.T(texto, 14));
            bool sim = false;
            Window w = null;
            p.Children.Add(E.Linha(E.B(L.T("Sim"), () => { sim = true; w.Close(); }, true), E.B(L.T("Cancelar"), () => w.Close())));
            w = Dialogo(titulo, p, 480);
            await w.ShowDialog(this);
            return sim;
        }

        async Task<string> EscolherPasta(string titulo)
        {
            var r = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = titulo, AllowMultiple = false });
            return r.Count == 0 ? null : r[0].TryGetLocalPath();
        }

        /// <summary>SÓ PARA TESTE (GMS_FOTO): fotografa as três abas e fecha.</summary>
        string _fotoDialogo;
        async Task MostrarDialogo(Window w,string nome)
        {
            if (_fotoDialogo==null) { await w.ShowDialog(this); return; }
            var tarefa=w.ShowDialog(this);
            try
            {
                await Task.Delay(800);
                using var imagem=new RenderTargetBitmap(new PixelSize((int)w.Bounds.Width,(int)w.Bounds.Height));
                imagem.Render(w);
                imagem.Save(_fotoDialogo+nome+".png");
            }
            finally { w.Close(); }
            await tarefa;
        }

        async Task Fotografar(string pasta)
        {
            Directory.CreateDirectory(pasta);
            _fotoDialogo=Path.Combine(pasta,$"linux-{L.Atual}-");
            Recarregar();   // 0.12.2: redesenhar a janela inteira (idioma, tema, instalar...) não pode derrubar o app
            await Task.Delay(500);
            var jogo=M == null ? null : (await M.VerTodosAsync()).FirstOrDefault(x=>x.Nuvem?.Nome=="A · Platinum");
            if (jogo!=null) { await MenuPerfis(jogo); await Versoes(jogo); await Ligar(jogo); }
            _fotoDialogo=null;
            for (int i = 0; i < 3; i++)
            {
                _abas.SelectedIndex = i;
                await Task.Delay(1500);
                var tam = new PixelSize((int)Bounds.Width, (int)Bounds.Height);
                using var rtb = new RenderTargetBitmap(tam);
                rtb.Render(this);
                if (i == 2 && _abas.Items[i] is TabItem { Content: ScrollViewer { Content: Control painel } })
                {
                    var tamanho = new PixelSize((int)Math.Ceiling(painel.Bounds.Width),(int)Math.Ceiling(painel.Bounds.Height));
                    using var inteira = new RenderTargetBitmap(tamanho);
                    inteira.Render(painel);
                    inteira.Save(Path.Combine(pasta,$"linux-{L.Atual}-config.png"));
                }
                rtb.Save(Path.Combine(pasta, $"linux-{L.Atual}-{(E.Claro ? "claro" : "escuro")}-{i}.png"));
            }
            Close();
        }
    }
}
