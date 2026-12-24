// ======================================================================================================
//  ARQUIVO: GameModeSync/Ui/PainelSync.cs
//  A TELA INTEIRA do GameModeSync, em abas: JOGOS (cada jogo com o selo de situação: ✔ sincronizado, ⟳ sincronizando,
//  ⬆⬇ vai enviar/baixar, ✋ manual, ⚠ conflito, ✖ não sincronizou, ○ não está neste aparelho), APARELHOS, ATIVIDADE e
//  CONFIGURAÇÕES (idioma PT-BR/EN/ES e tema claro/escuro). Textos sempre por L.T/L.F (Core/Idioma.cs).
//  Feita para morar em dois lugares: no app separado (GameModeSync/App) e, depois, numa aba do GameModeHub. Quem hospeda
//  só cria "new PainelSync(ambiente)" e chama Fechar() ao sair. O automático só roda se este processo for o "dono"
//  (Ambiente.TentarSerDono): com o app separado e o GameModeHub abertos juntos, só um sincroniza sozinho.
//  Trocar idioma ou tema monta a tela de novo (Montar), sem mexer no motor.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace GameModeSync.Ui
{
    public sealed partial class PainelSync : Grid
    {
        public Ambiente Ambiente { get; }
        public Motor Motor { get; private set; }
        /// <summary>O que o programa que mostra a tela sabe fazer (iniciar com o Windows, notificações, atualizar). Pode ser null.</summary>
        public Hospedeiro Host { get; }

        enum Aba { Jogos, Aparelhos, Atividade, Configuracoes, Tres3ds, Switch, R4, RetroArch }
        static bool EhRede(Aba a) => a is Aba.Tres3ds or Aba.Switch or Aba.R4 or Aba.RetroArch;
        Aba _aba = Aba.Jogos;

        // peças recriadas em Montar()
        StackPanel _lista = new();
        TextBlock _nuvem, _auto;
        ListBox _registro;
        Border _conteudo;
        Panel _abas;
        StackPanel _faixaVersao;

        readonly DispatcherTimer _relogio = new(), _segundos = new(), _vigia = new();
        /// <summary>Emulador de cada jogo estava aberto na última olhada? (para "sincronizar ao fechar")</summary>
        readonly Dictionary<string, bool> _emuAberto = new();
        DateTime _ultimoAnuncio = DateTime.UtcNow;
        readonly HashSet<string> _ocupados = new();
        string _textoNuvem = "";
        IDisposable _dono;
        bool _atualizando, _cicloRodando;
        DateTime _proximoCiclo = DateTime.MinValue;
        Atualizacao _nova;
        /// <summary>A última lista de jogos lida (para a procura saber quais já estão na nuvem).</summary>
        List<EstadoJogo> _ultimos;
        bool _procurouPorBloqueio;
        Servidor _servidor;
        Ponte3ds _ponte3ds;
        PonteSwitch _ponteSwitch;
        PonteRetroArch _ponteRA;
        /// <summary>Problemas já avisados por notificação (chave -> texto): o mesmo problema só avisa uma vez.</summary>
        readonly Dictionary<string, string> _avisados = new();

        Window Dono => Window.GetWindow(this);

        // ícones (fonte de ícones do Windows)
        const string ICerto = "", IGira = "", ISobe = "", IDesce = "", IAviso = "", IErro = "",
                     IMao = "", IPasta = "", IInfo = "";

        public PainelSync(Ambiente ambiente, Hospedeiro host = null)
        {
            Ambiente = ambiente;
            Host = host;
            L.Usar(Ambiente.Estado.Idioma);
            Estilo.Aplicar(Ambiente.Estado.Tema);
            Ambiente.Registro.AoRegistrar += l => Dispatcher.BeginInvoke(() => _atualizarAtividade?.Invoke());
            Ambiente.HistoricoMudou += () => Dispatcher.BeginInvoke(() => _atualizarAtividade?.Invoke());

            _dono = Ambiente.TentarSerDono();
            Montar();
            MontarMotor();
            _relogio.Interval = TimeSpan.FromSeconds(30);
            _relogio.Tick += async (_, _) => await Tique();
            _relogio.Start();
            System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged += RedeMudou;
            _segundos.Interval = TimeSpan.FromSeconds(1);
            _segundos.Tick += (_, _) => AtualizarTextoAuto();
            _segundos.Start();
            _vigia.Interval = TimeSpan.FromSeconds(5);
            _vigia.Tick += (_, _) => { VigiarEmuladores(); VigiarCartaoR4(); };
            _vigia.Start();
            Loaded += async (_, _) => { Estilo.BarraDeTitulo(Dono); await Atualizar(); };
            // só depois que a tela começa a rodar (assim a resposta volta para a tela, mesmo com a janela escondida)
            Dispatcher.BeginInvoke(new Action(() => _ = ProcurarAtualizacaoSozinho()));
            Dispatcher.BeginInvoke(new Action(() => _ = PreencherProgramasSozinho()));
            Dispatcher.BeginInvoke(new Action(LigarServidor));
        }

        /// <summary>Quem hospeda chama ao fechar: para o automático e solta a trava de dono.</summary>
        public void Fechar()
        {
            System.Net.NetworkInformation.NetworkChange.NetworkAvailabilityChanged -= RedeMudou;
            _relogio.Stop(); _segundos.Stop(); _vigia.Stop();
            _servidor?.Dispose(); _servidor = null;
            _dono?.Dispose(); _dono = null;
        }

        // =============================== ESQUELETO ===============================
        /// <summary>Monta (ou remonta, depois de trocar idioma/tema) o topo, as abas e a aba aberta.</summary>
        void Montar()
        {
            Children.Clear(); RowDefinitions.Clear();
            Background = Estilo.Fundo;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var topo = new StackPanel { Margin = new Thickness(20, 14, 20, 6) };
            var marca=new StackPanel { Orientation=Orientation.Horizontal };
            marca.Children.Add(new Border { Background=Estilo.Destaque, CornerRadius=new CornerRadius(9),
                Padding=new Thickness(8,3,8,4),Margin=new Thickness(0,0,10,0),Child=Estilo.Txt("⇄",19,Brushes.White,true) });
            var nomeApp=Estilo.Txt("GameModeSync",21,Estilo.Texto,true);
            nomeApp.VerticalAlignment=VerticalAlignment.Center;
            marca.Children.Add(nomeApp);
            topo.Children.Add(marca);
            _faixaVersao = new StackPanel();
            topo.Children.Add(_faixaVersao);
            MostrarFaixaVersao();
            SetRow(topo, 0); Children.Add(topo);

            _abas = new WrapPanel { Margin = new Thickness(18, 4, 18, 9) };   // 0.13: 8 abas; numa janela estreita elas descem de linha
            var barra = new Border { BorderBrush = Estilo.Borda, BorderThickness = new Thickness(0, 0, 0, 1), Child = _abas };
            SetRow(barra, 1); Children.Add(barra);

            _conteudo = new Border();
            SetRow(_conteudo, 2); Children.Add(_conteudo);

            _nuvem = Estilo.Txt(_textoNuvem, 12, Estilo.Fraco);
            _auto = Estilo.Txt("", 12, Estilo.Fraco);
            _registro = new ListBox { Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = Estilo.Fraco, FontSize = 12 };
            ScrollViewer.SetHorizontalScrollBarVisibility(_registro, ScrollBarVisibility.Disabled);   // linhas longas quebram em vez de rolar para o lado
            _atualizarAtividade = null;
            _lista = new StackPanel();
            AbrirAba(_aba);
            AtualizarTextoAuto();
        }

        void AbrirAba(Aba a)
        {
            _aba = a;
            _abas.Children.Clear();
            foreach (var (aba, nome) in new[] { (Aba.Jogos, L.T("Jogos")), (Aba.Aparelhos, L.T("Aparelhos")), (Aba.Atividade, L.T("Atividade")),
                (Aba.Tres3ds, "3DS"), (Aba.Switch, "Switch"), (Aba.R4, L.T("Cartão R4")), (Aba.RetroArch, "RetroArch"), (Aba.Configuracoes, L.T("Configurações")) })
                _abas.Children.Add(Estilo.Aba(nome, aba == a, () => AbrirAba(aba)));
            DesgrudarAntigos();
            _conteudo.Child = a switch
            {
                Aba.Jogos => PaginaJogos(),
                Aba.Aparelhos => PaginaAparelhos(),
                Aba.Atividade => PaginaAtividade(),
                Aba.Tres3ds => PaginaRede(Aba.Tres3ds),
                Aba.Switch => PaginaRede(Aba.Switch),
                Aba.R4 => PaginaRede(Aba.R4),
                Aba.RetroArch => PaginaRede(Aba.RetroArch),
                _ => PaginaConfiguracoes(),
            };
            if (a == Aba.Jogos) _ = Atualizar();
        }

        /// <summary>Peças fixas (lista, textos, registro) só podem ter um "pai": solta antes de pôr em outra página.</summary>
        void DesgrudarAntigos()
        {
            foreach (FrameworkElement e in new FrameworkElement[] { _lista, _nuvem, _auto, _registro })
                switch (e.Parent)
                {
                    case Panel p: p.Children.Remove(e); break;
                    case Border b: b.Child = null; break;
                    case ScrollViewer s: s.Content = null; break;
                }
        }

        UIElement PaginaJogos()
        {
            var g = new DockPanel();
            var cab = new StackPanel { Margin = new Thickness(20, 12, 20, 4) };
            cab.Children.Add(_nuvem);
            cab.Children.Add(_auto);
            cab.Children.Add(Estilo.Linha(
                Estilo.Botao("+ " + L.T("Adicionar jogo"), AdicionarJogo, true),
                Estilo.Botao("🔎 " + L.T("Vistoria geral"), () => _ = SincronizarTudo()),
                Estilo.Botao("🔍 " + L.T("Procurar jogos neste PC"), ProcurarJogos)));
            if (Ambiente.Estado.UltimaProcuraUtc is { } up)
                cab.Children.Add(Estilo.Txt(L.F("Última procura: {0}, achou {1}.", L.Ha(up), Ambiente.Estado.AchadosNaUltimaProcura), 12, Estilo.Fraco));

            DockPanel.SetDock(cab, Dock.Top); g.Children.Add(cab);
            g.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(20, 4, 20, 8), Content = _lista });
            return g;
        }

        Action _atualizarAtividade;
        UIElement PaginaAtividade()
        {
            var d = new DockPanel { Margin = new Thickness(20, 12, 20, 12) };
            var t = Estilo.Txt(L.T("O que o GameModeSync fez neste aparelho (as mais novas em cima). Em amarelo: problemas e avisos."), 12, Estilo.Fraco);
            t.Margin = new Thickness(0, 0, 0, 8);
            DockPanel.SetDock(t, Dock.Top); d.Children.Add(t);
            var jogos = new Atividade(Ambiente).Jogos.OrderBy(j => j.Value).ToArray();
            var filtro = new ComboBox { ItemsSource = new[] { L.T("Tudo"), L.T("Só problemas") }.Concat(jogos.Select(j => j.Value)).ToArray(),
                SelectedIndex = 0, Foreground = Brushes.Black, Width = 240, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0,0,0,10) };
            DockPanel.SetDock(filtro,Dock.Top);
            d.Children.Add(filtro);
            _atualizarAtividade = () =>
            {
                if (_aba != Aba.Atividade) return;
                _registro.Items.Clear();
                int i = filtro.SelectedIndex;
                foreach (var dia in new Atividade(Ambiente).Dias(i == 1,i >= 2 ? jogos[i-2].Key : null))
                {
                    _registro.Items.Add(Estilo.Txt(dia.Titulo,15,Estilo.Texto,true));
                    foreach (var linha in dia.Itens)
                        _registro.Items.Add(Estilo.Txt($"{linha.Hora:HH:mm} — {linha.Texto}",13,linha.Problema ? Estilo.Amarelo : Estilo.Texto));
                }
                if (_registro.Items.Count == 0) _registro.Items.Add(Estilo.Txt(L.T("Nada ainda.")));
            };
            filtro.SelectionChanged += (_,_) => _atualizarAtividade?.Invoke();
            _atualizarAtividade();
            d.Children.Add(new Border { BorderBrush = Estilo.Borda, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Background = Estilo.Cartao, Padding = new Thickness(4), Child = _registro });
            return d;
        }

        UIElement PaginaAparelhos()
        {
            var lista = new StackPanel();
            lista.Children.Add(Estilo.Txt(L.T("Os aparelhos que já usaram esta nuvem. Cada um aparece aqui depois de abrir o GameModeSync uma vez."), 12, Estilo.Fraco));
            lista.Children.Add(new Border { Height = 10 });
            var carregando = Estilo.Txt(L.T("Lendo a nuvem…"), 13, Estilo.Fraco);
            lista.Children.Add(carregando);
            _ = CarregarAparelhos(lista, carregando);
            return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(20, 12, 20, 12), Content = lista };
        }

        async Task CarregarAparelhos(StackPanel lista, UIElement carregando)
        {
            List<AparelhoInfo> aps;
            try { aps = Motor == null ? null : await Motor.AparelhosAsync(); }
            catch (Exception ex) { lista.Children.Remove(carregando); lista.Children.Add(Estilo.Caixa(Estilo.Txt(L.F("Não consegui ler a nuvem: {0}", ex.Message), 13, Estilo.Vermelho))); return; }
            lista.Children.Remove(carregando);
            if (aps == null) { lista.Children.Add(Estilo.Caixa(Estilo.Txt(L.T("Escolha primeiro onde guardar os saves (aba Configurações)."), 13, Estilo.Fraco))); return; }
            foreach (var a in aps.OrderByDescending(x => x.Id == Ambiente.Estado.Aparelho).ThenByDescending(x => x.VistoUtc))
            {
                var linha = new DockPanel();
                var letra = new Border
                {
                    Width = 36, Height = 36, CornerRadius = new CornerRadius(18), Background = Estilo.Neutro, Margin = new Thickness(0, 0, 12, 0),
                    Child = Estilo.Txt((a.Sistema ?? "?")[..1], 16, Estilo.Texto, true),
                };
                ((TextBlock)letra.Child).HorizontalAlignment = HorizontalAlignment.Center; ((TextBlock)letra.Child).VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(letra, Dock.Left); linha.Children.Add(letra);
                var info = new StackPanel();
                var este = a.Id == Ambiente.Estado.Aparelho;
                info.Children.Add(Estilo.Txt((a.Nome ?? a.Id) + (este ? "  " + L.T("(este aparelho)") : ""), 15, Estilo.Texto, true));
                info.Children.Add(Estilo.Txt($"{a.Sistema} · {a.Programa} · " + L.F("visto pela última vez {0}", L.Ha(a.VistoUtc)) + $" ({L.Data(a.VistoUtc.ToLocalTime())})", 12, Estilo.Fraco));
                if (Motor.EstaDesatualizado(a)) info.Children.Add(Estilo.Txt("⚠ " + L.T("Este aparelho está com o GameModeSync mais velho: ele não sincroniza até atualizar."), 12, Estilo.Amarelo));
                else if (Motor.EhMaisNovo(a)) info.Children.Add(Estilo.Txt("⚠ " + L.T("Este aparelho tem o GameModeSync mais novo: atualize ESTE aparelho para voltar a sincronizar."), 12, Estilo.Vermelho));
                if (!este && DateTime.UtcNow - a.VistoUtc > TimeSpan.FromDays(7))
                    info.Children.Add(Estilo.Txt("⚠ " + L.F("Não aparece há {0} dias: se não usa mais este aparelho, dá para tirar da lista.", (int)(DateTime.UtcNow - a.VistoUtc).TotalDays), 12, Estilo.Amarelo));
                if (!este)
                {
                    var tirar = Estilo.Botao(L.T("Tirar da lista…"), async () =>
                    {
                        if (!Estilo.Perguntar(Dono, a.Nome ?? a.Id, L.F("Tirar \"{0}\" da lista de aparelhos?\n\nSó some da lista e das pastas dos jogos. Nenhum save nem versão é apagado. Se esse aparelho abrir o GameModeSync de novo, ele volta.", a.Nome ?? a.Id))) return;
                        var erro = await Motor.EsquecerAparelhoAsync(a.Id);
                        if (erro != null) Estilo.Avisar(Dono, a.Nome ?? a.Id, erro, true);
                        AbrirAba(Aba.Aparelhos);
                    });
                    tirar.VerticalAlignment = VerticalAlignment.Center;
                    DockPanel.SetDock(tirar, Dock.Right); linha.Children.Add(tirar);
                }
                linha.Children.Add(info);
                lista.Children.Add(Estilo.Caixa(linha));
            }
        }

        UIElement CopiasZip()
        {
            var p = new StackPanel();
            var e = Ambiente.Estado;
            p.Children.Add(Estilo.Txt(L.T("Cópia de tudo (.zip)"), 16, null, true));
            var modo = new ComboBox { ItemsSource = new[] { L.T("Só a atual"), L.T("Atual e para sempre"), L.T("Todas as versões") }, SelectedIndex = (int)e.ExportarVersoes, Width = 210 };
            var barra = new ProgressBar { Height = 6, Maximum = 1, Foreground = Estilo.Destaque, Margin = new Thickness(0,6,0,6) };
            var info = Estilo.Txt("");
            void Ultima() => info.Text = e.ExportarUltimo == null ? "" : L.F("Última cópia: {0} • {1} • {2}", e.ExportarUltimoUtc?.ToLocalTime(), Pastas.Tamanho(e.ExportarBytes), e.ExportarUltimo);
            Ultima();
            System.Threading.CancellationTokenSource cancel = null;
            var rel = Estilo.Txt("");
            TextBlock Rotulo(string texto)
            {
                var t = Estilo.Txt(texto,13,Estilo.Fraco);
                t.VerticalAlignment = VerticalAlignment.Center;
                return t;
            }
            var jogos = new StackPanel();
            modo.VerticalAlignment = VerticalAlignment.Center;
            modo.Margin = new Thickness(0,6,12,6);
            modo.Foreground = Brushes.Black;
            p.Children.Add(Estilo.Linha(modo, Estilo.Botao(L.T("Guardar tudo num .zip…"), async () =>
            {
                if (cancel != null) return;
                try
                {
                    var dlg = new Microsoft.Win32.SaveFileDialog { FileName = Exportador.Nome, Filter = "ZIP|*.zip" };
                    if (dlg.ShowDialog(Dono) != true) return;
                    var caminho = dlg.FileName;
                    cancel = new();
                    var prog = new Progress<(int feito,int total,string jogo)>(x => { barra.Maximum = Math.Max(1,x.total); barra.Value = x.feito; });
                    var motor = Motor;
                    var op = new OpcoesExportar((VersoesZip)modo.SelectedIndex);
                    var resultado = await Task.Run(() => Exportador.ExportarAsync(motor,caminho,op,prog,cancel.Token));
                    Ultima();
                    rel.Text = resultado.Relatorio(e.ExportarBytes);
                }
                catch (Exception ex) { rel.Text = ex.Message; }
                finally { cancel?.Dispose(); cancel = null; }
            }, true), Estilo.Botao(L.T("Cancelar"), () => cancel?.Cancel())));
            p.Children.Add(barra);
            p.Children.Add(info);
            var saude = Estilo.Txt(Motor.ResumoSaude());
            p.Children.Add(saude);
            p.Children.Add(Estilo.Botao(L.T("Conferir agora"), async () =>
            {
                var motor = Motor;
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
            p.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Voltar de um .zip…"), async () =>
            {
                jogos.Children.Clear();
                try
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "ZIP|*.zip" };
                    if (dlg.ShowDialog(Dono) != true) return;
                    var caminho = dlg.FileName;
                    var motor = Motor;
                    var plano = await Task.Run(() => Importador.Conferir(caminho));
                    rel.Text = plano.Relatorio(new FileInfo(caminho).Length);
                    foreach (var j in plano.Jogos.Where(j => j.Erro == null))
                    foreach (var v in j.Versoes)
                    {
                        var nome = $"{j.Nome} • v{v.Numero} • {v.QuandoUtc.ToLocalTime():g}";
                        var pergunta = motor.Ambiente.Jogo(j.Id) != null ? L.T("Fazer backup, restaurar aqui e enviar como versão nova?") : L.T("Restaurar na nuvem, criando o jogo se necessário?");
                        jogos.Children.Add(Estilo.Linha(Estilo.Botao(nome, async () =>
                        {
                            if (MessageBox.Show(Dono,pergunta,nome,MessageBoxButton.YesNo) != MessageBoxResult.Yes) return;
                            try { rel.Text = (await Task.Run(() => Importador.VoltarAsync(motor,caminho,j,v.Numero))).Mensagem; }
                            catch (Exception ex) { rel.Text = ex.Message; }
                        })));
                    }
                }
                catch (Exception ex) { rel.Text = ex.Message; }
            })));
            p.Children.Add(jogos);
            var auto = new CheckBox { Content = Estilo.Txt(L.T("Cópia automática"),13), IsChecked = e.ExportarAuto, Margin = new Thickness(0,6,18,6), VerticalAlignment = VerticalAlignment.Center };
            var pasta = Estilo.Campo(e.ExportarPasta ?? "");
            pasta.Width = 290; pasta.Margin = new Thickness(8,4,16,4);
            var dias = Estilo.Campo(e.ExportarCadaDias.ToString());
            dias.Width = 60; dias.Margin = new Thickness(8,4,16,4);
            var guardar = Estilo.Campo(e.ExportarGuardar.ToString());
            guardar.Width = 60; guardar.Margin = new Thickness(8,4,16,4);
            p.Children.Add(Estilo.Linha(auto, Rotulo(L.T("Pasta de destino")), pasta));
            p.Children.Add(Estilo.Linha(Rotulo(L.T("Intervalo em dias")), dias, Rotulo(L.T("Cópias a manter")), guardar, Estilo.Botao(L.T("Salvar"), () =>
            {
                try
                {
                    if (!int.TryParse(dias.Text,out var d) || d < 1 || d > 3650 || !int.TryParse(guardar.Text,out var g) || g < 1)
                        throw new ArgumentException(L.T("Confira o intervalo e a quantidade de cópias."));
                    var dir = Pastas.Limpar(pasta.Text);
                    if (auto.IsChecked == true) Exportador.Destino(Motor, Path.Combine(dir, Exportador.Nome));
                    Ambiente.Mudar(s => { s.ExportarAuto = auto.IsChecked == true; s.ExportarVersoes = (VersoesZip)modo.SelectedIndex;
                        s.ExportarPasta = dir; s.ExportarCadaDias = d; s.ExportarGuardar = g; });
                    rel.Text = "✓";
                }
                catch (Exception ex) { rel.Text = ex.Message; }
            })));
            return p;
        }

        bool _espacoAberto;
        UIElement Espaco(string id = null)
        {
            var p = new StackPanel();
            var lista = new StackPanel();
            var titulo = Estilo.Txt(L.T("Espaço usado"),16,null,true);
            titulo.Margin = new Thickness(0,8,16,4);
            async Task Ler(bool atualizar)
            {
                try
                {
                    var motor = Motor;
                    if (motor == null) return;
                    var total = await Task.Run(async () => id == null ? await motor.EspacoTotalAsync(atualizar)
                        : new EspacoTotal([await motor.EspacoDoJogoAsync(id)],null));
                    lista.Children.Clear();
                    titulo.Text = L.T("Espaço usado") + " • " + Pastas.Tamanho(total.Total) +
                        (total.Livre is long livre ? " • " + L.F("{0} livres",Pastas.Tamanho(livre)) : "");
                    foreach (var j in total.Jogos)
                    {
                        var nome = Estilo.Txt(j.Nome + "  •  " + Pastas.Tamanho(j.Nuvem),14,null,true);
                        nome.Margin = new Thickness(0,12,0,3);
                        lista.Children.Add(nome);
                        lista.Children.Add(Estilo.Txt(j.Resumo,12,Estilo.Fraco));
                        lista.Children.Add(new ProgressBar { Height = 6, Maximum = Math.Max(1,total.Total), Value = j.Nuvem, Foreground = Estilo.Destaque, Margin = new Thickness(0,5,0,4) });
                        if (j.Remover.Length > 0) lista.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Limpar versões antigas…"),async () =>
                        {
                            try
                            {
                                var msg = L.F("Remover versões {0} e liberar {1} em pacotes? Não dá para desfazer.",string.Join(", ",j.Remover),Pastas.Tamanho(j.Liberar));
                                if (MessageBox.Show(Dono,msg,j.Nome,MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No) != MessageBoxResult.Yes) return;
                                await motor.LimparAntigasAsync(j);
                                await Ler(true);
                            }
                            catch (Exception ex) { titulo.Text = ex.Message; }
                        })));
                    }
                }
                catch (Exception ex) { titulo.Text = ex.Message; }
            }
            // 0.13: a lista é longa (um item por jogo): nas Configurações começa minimizada
            var minimizavel = id == null;
            lista.Visibility = minimizavel && !_espacoAberto ? Visibility.Collapsed : Visibility.Visible;
            Button abre = null;
            abre = Estilo.Botao(_espacoAberto ? "▾ " + L.T("Esconder") : "▸ " + L.T("Mostrar"), () =>
            {
                _espacoAberto = !_espacoAberto;
                lista.Visibility = _espacoAberto ? Visibility.Visible : Visibility.Collapsed;
                abre.Content = _espacoAberto ? "▾ " + L.T("Esconder") : "▸ " + L.T("Mostrar");
            });
            p.Children.Add(minimizavel ? Estilo.Linha(titulo, abre, Estilo.Botao(L.T("Atualizar"), () => _ = Ler(true))) : Estilo.Linha(titulo, Estilo.Botao(L.T("Atualizar"), () => _ = Ler(true))));
            p.Children.Add(lista);

            _ = Ler(false);
            return p;
        }

        UIElement PaginaConfiguracoes()
        {
            var p = new StackPanel();
            var e = Ambiente.Estado;

            // 0.13: ordem nova: este aparelho e nuvem, automático, iniciar e avisos, cópias, espaço, aparência, sobre.
            // (3DS, Switch, Cartão R4 e RetroArch saíram daqui: cada um tem a sua aba)
            // ---- aparência: idioma e tema (num cartão só, montado agora e posto perto do fim) ----
            var idi = new StackPanel();
            idi.Children.Add(Estilo.Txt(L.T("Idioma"), 15, Estilo.Texto, true));
            var opIdi = new List<UIElement> { Estilo.Opcao(L.T("Igual ao Windows"), e.Idioma is null or "auto", () => TrocarIdioma("auto")) };
            foreach (var (cod, nome) in L.Disponiveis) opIdi.Add(Estilo.Opcao(nome, e.Idioma == cod, () => TrocarIdioma(cod)));
            idi.Children.Add(Estilo.Linha(opIdi.ToArray()));
            idi.Children.Add(new Border { Height = 10 });
            idi.Children.Add(Estilo.Txt(L.T("Tema"), 15, Estilo.Texto, true));
            idi.Children.Add(Estilo.Linha(
                Estilo.Opcao(L.T("Igual ao Windows"), e.Tema is null or "auto", () => TrocarTema("auto")),
                Estilo.Opcao(L.T("Claro"), e.Tema == "claro", () => TrocarTema("claro")),
                Estilo.Opcao(L.T("Escuro"), e.Tema == "escuro", () => TrocarTema("escuro"))));
            var aparencia = Estilo.Caixa(Secao(L.T("Idioma e tema"),idi));

            // ---- este aparelho: nome, motor e nuvem ----
            var apa = new StackPanel();
            apa.Children.Add(Estilo.Txt(L.T("Este aparelho"), 15, Estilo.Texto, true));
            apa.Children.Add(Estilo.Txt(L.T("Nome deste aparelho (aparece nos outros aparelhos e nas versões):"), 13, Estilo.Fraco));
            var nomeAp = Estilo.Campo(e.NomeAparelho); nomeAp.Width = 320; nomeAp.Margin = new Thickness(0, 0, 8, 6);
            apa.Children.Add(Estilo.Linha(nomeAp, Estilo.Botao(L.T("Salvar nome"), () =>
            {
                var n = nomeAp.Text.Trim();
                if (n.Length == 0 || n.Length > 40) { Estilo.Avisar(Dono, L.T("Este aparelho"), L.T("Use um nome de 1 a 40 letras."), true); return; }
                Ambiente.Mudar(s => s.NomeAparelho = n);
                Ambiente.Registro.Info(L.F("Nome deste aparelho: {0}", n));
                MontarMotor(); AbrirAba(Aba.Configuracoes);
            })));
            apa.Children.Add(Motor == null ? Estilo.Selo(IInfo, Estilo.Fraco, L.T("O motor espera você escolher onde guardar os saves."))
                : _dono != null ? Estilo.Selo(ICerto, Estilo.Verde, L.T("O motor está rodando neste aparelho."))
                : Estilo.Selo(IInfo, Estilo.Azul, L.T("Quem sincroniza sozinho é o outro programa aberto (GameModeHub ou outra janela).")));
            apa.Children.Add(new Border { Height = 8 });
            apa.Children.Add(Estilo.Txt(L.T("Onde guardar os saves") + ": " + (Motor?.Provedor.Nome ?? (e.Provedor == "google" ? L.T("Google Drive (precisa entrar)") : L.T("nada escolhido"))), 13, Estilo.Fraco));
            apa.Children.Add(Estilo.Linha(Estilo.Botao("☁ " + L.T("Onde guardar…"), EscolherNuvem)));
            p.Children.Add(Estilo.Caixa(apa));

            UIElement iniCx = null;
            // ---- iniciar e avisos (só o que o programa oferece) ----
            if (Host != null)
            {
                var ini = new StackPanel();
                ini.Children.Add(Estilo.Txt(L.T("Iniciar e avisos"), 15, Estilo.Texto, true));
                if (Host.IniciaComWindows != null && Host.MudarIniciaComWindows != null)
                {
                    var c = Estilo.Marcar(L.T("Abrir junto com o Windows (fica perto do relógio, sem abrir a janela)"), Host.IniciaComWindows());
                    bool voltando = false;
                    AoMudar(c, v =>
                    {
                        if (voltando) return;
                        var erro = Host.MudarIniciaComWindows(v);
                        if (erro != null) { Estilo.Avisar(Dono, L.T("Iniciar e avisos"), erro, true); voltando = true; c.IsChecked = Host.IniciaComWindows(); voltando = false; }
                    });
                    ini.Children.Add(c);
                    var f = Estilo.Marcar(L.T("Ao fechar a janela, continuar rodando perto do relógio (o automático continua)"), e.FecharMinimiza);
                    AoMudar(f, v => Ambiente.Mudar(s => s.FecharMinimiza = v));
                    ini.Children.Add(f);
                }
                if (Host.Notificar != null)
                {
                    var sf = Estilo.Marcar(L.T("Sincronizar o jogo assim que o emulador fechar (e avisar se ele abrir com save mais novo na nuvem)"), e.SincronizarAoFechar);
                    AoMudar(sf, v => Ambiente.Mudar(s => s.SincronizarAoFechar = v));
                    ini.Children.Add(sf);
                    var a = Estilo.Marcar(L.T("Avisar com notificação do Windows quando um jogo não sincronizar ou der conflito"), e.AvisarProblemas);
                    AoMudar(a, v => Ambiente.Mudar(s => s.AvisarProblemas = v));
                    ini.Children.Add(a);
                    ini.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Testar notificação"), () => Host.Notificar("GameModeSync", L.T("Assim aparece um aviso do GameModeSync.")))));
                }
                iniCx = Estilo.Caixa(Secao(L.T("Iniciar e avisos"),ini));
            }



            // ---- automático e cópias ----
            var aut = new StackPanel();
            aut.Children.Add(Estilo.Txt(L.T("Automático e cópias de segurança"), 15, Estilo.Texto, true));
            aut.Children.Add(Estilo.Txt(!e.AutomaticoLigado ? L.T("Automático: desligado neste aparelho.") : L.F("Automático: a cada {0} min, nos jogos com automático ligado.", e.MinutosAutomatico), 13, Estilo.Fraco));
            aut.Children.Add(Estilo.Txt(L.F("A nuvem guarda as últimas {0} versões de cada jogo, e este aparelho guarda {1} cópias antes de trocar um save.", Motor.VersoesGuardadas, Math.Clamp(e.CopiasPorJogo, 1, 50)), 13, Estilo.Fraco));
            aut.Children.Add(Estilo.Txt(L.T("Cópias de segurança por jogo neste aparelho (1 a 50; cada jogo pode ter o seu número em \"Opções…\"):"), 13, Estilo.Fraco));
            var copias = Estilo.Campo(Math.Clamp(e.CopiasPorJogo, 1, 50).ToString()); copias.Width = 80; copias.Margin = new Thickness(0, 0, 8, 6);
            aut.Children.Add(Estilo.Linha(copias, Estilo.Botao(L.T("Salvar"), () =>
            {
                if (!int.TryParse(copias.Text.Trim(), out var n) || n < 1 || n > 50) { Estilo.Avisar(Dono, L.T("Cópias de segurança"), L.T("Use um número de 1 a 50."), true); return; }
                Ambiente.Mudar(s => s.CopiasPorJogo = n);
                AbrirAba(Aba.Configuracoes);
            })));
            aut.Children.Add(Estilo.Linha(
                Estilo.Botao("⚙ " + L.T("Automático…"), OpcoesAutomatico),
                Estilo.Botao("📂 " + L.T("Cópias de segurança"), () => AbrirPasta(Ambiente.PastaBackups))));
            p.Children.Add(Estilo.Caixa(Secao(L.T("Automático e cópias de segurança"),aut)));
            if (iniCx != null) p.Children.Add(iniCx);
            if (Motor != null) { p.Children.Add(Estilo.Caixa(Secao(L.T("Cópia de tudo (.zip)"),CopiasZip()))); p.Children.Add(Estilo.Caixa(Espaco())); }
            p.Children.Add(aparencia);

            // ---- sobre e atualização ----
            var sobre = new StackPanel();
            sobre.Children.Add(Estilo.Txt(L.T("Sobre"), 15, Estilo.Texto, true));
            sobre.Children.Add(Estilo.Txt(Ambiente.Programa + " · " + L.T("parte do projeto GameModeHub. Código escrito do zero."), 13, Estilo.Fraco));
            sobre.Children.Add(Estilo.Txt(L.F("dados em {0}", Ambiente.Pasta), 12, Estilo.Fraco));
            var botoesSobre = new List<UIElement>();
            if (Host?.ProcurarAtualizacao != null)
            {
                var proc = Estilo.Marcar(L.T("Procurar versão nova sozinho ao abrir"), e.ProcurarAtualizacao);
                AoMudar(proc, v => Ambiente.Mudar(s => s.ProcurarAtualizacao = v));
                sobre.Children.Add(proc);
                botoesSobre.Add(Estilo.Botao(_nova != null ? L.F("Atualizar para a {0}", _nova.Versao) : L.T("Procurar atualização"), () => _ = ProcurarAtualizacaoAgora(), _nova != null));
            }
            sobre.Children.Add(Estilo.Txt(L.T("Créditos: as pastas de saves dos jogos de PC vêm do Ludusavi Manifest, de Matthew T. Kennerly (mtkennerly), licença MIT. Obrigado!"), 12, Estilo.Fraco));
            botoesSobre.Add(Estilo.Botao(L.T("Política de privacidade"), () => AbrirSite("https://github.com/enzoleite78-svg/GameModeSync/blob/main/PRIVACIDADE.md")));
            botoesSobre.Add(Estilo.Botao("Ludusavi Manifest", () => AbrirSite(Ludusavi.Pagina)));
            sobre.Children.Add(Estilo.Linha(botoesSobre.ToArray()));
            p.Children.Add(Estilo.Caixa(Secao(L.T("Sobre"),sobre)));

            return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(20, 12, 20, 12), Content = p };
        }

        /// <summary>Marcar/desmarcar (com o mouse, o teclado ou leitor de tela) chama f(true/false).</summary>
        static void AoMudar(CheckBox c, Action<bool> f) { c.Checked += (_, _) => f(true); c.Unchecked += (_, _) => f(false); }

        void TrocarIdioma(string cod)
        {
            Ambiente.Mudar(s => s.Idioma = cod);
            L.Usar(cod);
            MontarMotor();
            Montar();
        }

        void TrocarTema(string tema)
        {
            Ambiente.Mudar(s => s.Tema = tema);
            Estilo.Aplicar(tema);
            Montar();
            if (Dono != null) { Dono.Background = Estilo.Fundo; Estilo.BarraDeTitulo(Dono); }
        }



        // =============================== NUVEM ===============================
        static readonly System.Net.Http.HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(15) };
        LoginGoogle _login;

        LoginGoogle Login()
        {
            if (_login != null) return _login;
            var chave = ChaveDoApp.Ler();
            return chave == null ? null : _login = new LoginGoogle(chave, new CofreWindows(Path.Combine(Ambiente.Pasta, "google.bin")), Http);
        }

        void MostrarNuvem(string texto) { _textoNuvem = texto; if (_nuvem != null) _nuvem.Text = texto; }

        void MontarMotor()
        {
            var e = Ambiente.Estado;
            Motor = null;
            string aviso = null;
            try
            {
                if (e.Provedor == "pasta" && !string.IsNullOrWhiteSpace(e.ProvedorPasta)) Motor = new Motor(Ambiente, new ProvedorPasta(e.ProvedorPasta));
                else if (e.Provedor=="webdav") Motor=new Motor(Ambiente,ProvedorWebDav.Abrir(new CofreWindows(Path.Combine(Ambiente.Pasta,"webdav.bin"))));
                else if (e.Provedor == "google")
                {
                    var login = Login();
                    if (login == null) aviso = L.T("Google Drive escolhido, mas esta cópia do GameModeSync foi compilada sem a chave do Google.");
                    else if (!login.Conectado) aviso = L.T("Google Drive: precisa entrar de novo (aba Configurações → Onde guardar).");
                    else
                    {
                        var g = new ProvedorGoogle(login, Http) { Aparelho = e.Aparelho };
                        Motor = new Motor(Ambiente, g);
                        _ = g.LerContaAsync().ContinueWith(_ => Dispatcher.BeginInvoke(() => { if (Motor?.Provedor == g) MostrarNuvem(TextoNuvem(g.Nome)); }));
                    }
                }
            }
            catch (Exception ex) { Ambiente.Registro.Erro(L.F("Não consegui abrir a nuvem: {0}", ex.Message)); }
            if (Motor != null) Motor.ProblemaSaude += texto =>
            {
                if (Ambiente.Estado.AvisarProblemas) Dispatcher.InvokeAsync(() => Host?.Notificar?.Invoke("GameModeSync", texto));
            };
            MostrarNuvem(aviso ?? (Motor == null ? L.T("Nuvem: ainda não escolhida.") : TextoNuvem(Motor.Provedor.Nome)));
            _ = Motor?.AnunciarAparelhoAsync().ContinueWith(t => { if (t.Exception != null) Ambiente.Registro.Erro(L.F("Nuvem fora do ar: {0}", t.Exception.InnerException?.Message)); });
            AtualizarTextoAuto();
        }

        string TextoNuvem(string nome) => L.F("Nuvem: {0}", nome) + "   ·   " + L.F("Este aparelho: {0}", Ambiente.Estado.NomeAparelho);

        /// <summary>Trocar de nuvem solta os jogos deste aparelho (eles moram na nuvem antiga). Nada é apagado. false = cancelou.</summary>
        bool PodeTrocarDeNuvem(Window dono, string nova)
        {
            var e = Ambiente.Estado;
            if (e.Jogos.Count == 0 || e.Provedor == null) return true;
            if (!Estilo.Perguntar(dono, L.T("Trocar de nuvem"), L.F("Este aparelho tem {0} jogo(s) ligado(s) à nuvem atual.\n\nAo trocar para {1}, eles ficam soltos aqui (NADA é apagado: nem as pastas de saves, nem a nuvem antiga). Depois é só adicionar de novo na nuvem nova.\n\nContinuar?", e.Jogos.Count, nova))) return false;
            Ambiente.Mudar(s => s.Jogos.Clear());
            Ambiente.Registro.Info(L.T("Nuvem trocada: os jogos deste aparelho foram soltos (nada apagado)"));
            return true;
        }

        async void EntrarGoogle(Window dono)
        {
            var login = Login();
            if (login == null)
            {
                Estilo.Avisar(dono, "Google Drive", L.T("Esta cópia do GameModeSync foi compilada sem a chave do Google (o arquivo google-oauth.json do cadastro no Google Cloud)."), true);
                return;
            }
            // entrar de novo depois que o login venceu mantém os jogos; trocar de nuvem (ou de conta) solta
            if ((Ambiente.Estado.Provedor != "google" || login.Conectado) && !PodeTrocarDeNuvem(dono, Ambiente.Estado.Provedor == "google" ? L.T("outra conta do Google") : "Google Drive")) return;
            dono?.Close();
            MostrarNuvem(L.T("Google Drive: esperando você entrar no navegador… (a senha é digitada no site do Google, nunca aqui)"));
            var erro = await login.EntrarAsync(url => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }));
            if (erro != null)
            {
                Ambiente.Registro.Erro("Google: " + erro);
                Estilo.Avisar(Dono, "Google Drive", erro, true);
                MontarMotor();
                return;
            }
            Ambiente.Mudar(s => s.Provedor = "google");
            Ambiente.Registro.Info(L.T("Conectado ao Google Drive (pasta \"GameModeHub\")"));
            MontarMotor();
            if (_aba == Aba.Configuracoes) AbrirAba(Aba.Configuracoes);
            await Atualizar();
        }

        void AtualizarTextoAuto()
        {
            if (_auto == null) return;
            var e = Ambiente.Estado;
            if (Motor == null) { _auto.Text = ""; return; }
            if (!e.AutomaticoLigado) { _auto.Text = L.T("Automático desligado"); return; }
            if (_dono == null) { _auto.Text = L.T("Automático: quem está cuidando é o outro programa aberto (GameModeHub ou outra janela do GameModeSync)."); return; }
            if (_cicloRodando) { _auto.Text = "⟳ " + L.T("Automático: conferindo os jogos agora…"); return; }
            var falta = _proximoCiclo - DateTime.Now;
            var quando = falta <= TimeSpan.Zero ? L.T("em instantes") : falta.TotalMinutes >= 1 ? L.F("em {0} min {1} s", (int)falta.TotalMinutes, falta.Seconds) : L.F("em {0} s", falta.Seconds);
            _auto.Text = L.F("Automático: a cada {0} min · próxima verificação {1}", e.MinutosAutomatico, quando);
        }

        void RedeMudou(object sender, System.Net.NetworkInformation.NetworkAvailabilityEventArgs e)
        {
            if (e.IsAvailable) Dispatcher.InvokeAsync(() => { if (Motor?.SemRede == true) _ = Tique(); });
        }

        async Task Tique()
        {
            if (Motor == null) return;
            if (_dono == null) { _dono = Ambiente.TentarSerDono(); AtualizarTextoAuto(); }
            if (DateTime.UtcNow - _ultimoAnuncio > TimeSpan.FromMinutes(30)) { _ultimoAnuncio = DateTime.UtcNow; _ = Motor.AnunciarAparelhoAsync().ContinueWith(_ => { }); }
            if (Motor.SemRede && _dono != null && !_cicloRodando)
            {
                _cicloRodando = true;
                try
                {
                    if (await Motor.TentarReconectarAsync()) _proximoCiclo = DateTime.Now.AddMinutes(Math.Max(1,Ambiente.Estado.MinutosAutomatico));
                    await Atualizar();
                }
                catch (Exception ex) { Ambiente.Registro.Erro(ex.Message); }
                finally { _cicloRodando = false; }
                return;
            }
            // o "bilhetinho": outro aparelho enviou algo? então sincroniza JÁ (sem esperar os minutos do automático)
            bool chegou = false;
            if (_dono != null && Ambiente.Estado.AutomaticoLigado && !_cicloRodando)
                try { chegou = await Motor.MudouNaNuvemAsync(); } catch { }
            if (chegou) Ambiente.Registro.Info(L.T("Chegou save novo de outro aparelho: sincronizando agora."));
            if (_dono != null && (Ambiente.Estado.AutomaticoLigado || Ambiente.Estado.ExportarAuto) && (DateTime.Now >= _proximoCiclo || chegou) && !_cicloRodando)
            {
                _cicloRodando = true; AtualizarTextoAuto();
                _proximoCiclo = DateTime.Now.AddMinutes(Math.Max(1, Ambiente.Estado.MinutosAutomatico));
                try { await Motor.CicloAutomaticoAsync(); } catch (Exception ex) { Ambiente.Registro.Erro(L.F("Automático: {0}", ex.Message)); }
                finally { _cicloRodando = false; AtualizarTextoAuto(); }
            }
            await Atualizar();   // também confere os problemas para avisar, mesmo com a janela escondida
        }

        // =============================== LISTA DE JOGOS ===============================
        public async Task Atualizar()
        {
            if (_atualizando) return;
            _atualizando = true;
            try
            {
                if (Motor == null) { _lista.Children.Clear(); _lista.Children.Add(CartaoBoasVindas()); return; }
                List<EstadoJogo> jogos;
                try { jogos = await Motor.VerTodosAsync(); }
                catch (LoginVencidoException ex)
                {
                    _lista.Children.Clear();
                    AvisarUma("__login", "GameModeSync", ex.Message);
                    var p = new StackPanel();
                    p.Children.Add(Estilo.Selo(IErro, Estilo.Vermelho, L.T("Não sincronizou")));
                    p.Children.Add(Estilo.Txt(ex.Message, 13, Estilo.Texto));
                    p.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Entrar no Google"), () => EntrarGoogle(null), true)));
                    _lista.Children.Add(Estilo.Caixa(p));
                    return;
                }
                catch (Exception ex)
                {
                    _lista.Children.Clear();
                    AvisarUma("__nuvem", "GameModeSync", L.F("Não consegui ler a nuvem: {0}", ex.Message));
                    var p = new StackPanel();
                    p.Children.Add(Estilo.Selo(IErro, Estilo.Vermelho, L.T("Não sincronizou")));
                    p.Children.Add(Estilo.Txt(L.F("Não consegui ler a nuvem: {0}", ex.Message), 13, Estilo.Texto));
                    _lista.Children.Add(Estilo.Caixa(p));
                    return;
                }
                Esquecer("__login"); Esquecer("__nuvem");
                if (Ambiente.Estado.Jogos.Any(x => !x.ProcessosAuto && (x.Processos?.Count ?? 0) == 0)) _ = PreencherProgramasSozinho();
                _ultimos = jogos;
                var bloq = await Motor.BloqueioAsync();
                if (bloq != null)
                {
                    AvisarUma("__versao", "GameModeSync", bloq);
                    if (_nova == null && Host?.ProcurarAtualizacao != null && !_procurouPorBloqueio) { _procurouPorBloqueio = true; try { _nova = await Host.ProcurarAtualizacao(); } catch { } }
                }
                else Esquecer("__versao");
                MostrarFaixaVersao();
                ConferirProblemas(jogos);
                _lista.Children.Clear();
                if (jogos.Count == 0)
                    _lista.Children.Add(Estilo.Caixa(Estilo.Txt(L.T("Nenhum jogo ainda. Clique em \"+ Adicionar jogo\" e escolha a pasta de saves de um emulador ou jogo."), 13, Estilo.Fraco)));
                foreach(var grupo in jogos.GroupBy(j=>j.Grupo).OrderBy(g=>g.Key))
                {
                    var titulo=Estilo.Txt(EstadoJogo.TituloGrupo(grupo.Key)+"   ·   "+grupo.Count(),14,
                        grupo.Key==0?Estilo.Amarelo:Estilo.Fraco,true);
                    titulo.Margin=new Thickness(2,10,0,9);
                    _lista.Children.Add(titulo);
                    foreach(var j in grupo.OrderBy(x=>x.Situacao!=Situacao.Conflito).ThenBy(x=>x.Nome,StringComparer.CurrentCultureIgnoreCase))
                    {
                        _lista.Children.Add(CartaoJogo(j));
                    }
                }
            }
            finally { _atualizando = false; }
        }

        bool _preenchendo;

        /// <summary>
        /// Descobre sozinho o "programa do emulador" dos jogos que estão sem (uma vez por jogo; se você apagar, fica apagado).
        /// Usa os emuladores conhecidos e, se já foi baixado, o banco Ludusavi. Roda por trás, sem travar a tela.
        /// </summary>
        async Task PreencherProgramasSozinho()
        {
            if (_preenchendo) return;
            var faltam = Ambiente.Estado.Jogos.Where(x => !x.ProcessosAuto && (x.Processos?.Count ?? 0) == 0).Select(x => (x.Id, x.Pasta)).ToList();
            if (faltam.Count == 0) return;
            _preenchendo = true;
            try
            {
                var raizes = Raizes.Atuais();
                var arq = Ludusavi.ArquivoExistente(Ambiente.Pasta);
                var achados = await Task.Run(() =>
                {
                    List<Ludusavi.Jogo> banco = null;
                    var r = new List<(string id, List<string> procs)>();
                    foreach (var (id, pasta) in faltam)
                    {
                        var p = Detector.ProcessosPara(pasta, raizes);
                        if (p.Count == 0 && arq != null) { banco ??= Ludusavi.Ler(arq); p = Detector.ProcessosPara(pasta, raizes, banco); }
                        r.Add((id, p));
                    }
                    return r;
                });
                foreach (var (id, procs) in achados)
                {
                    Ambiente.Mudar(s =>
                    {
                        var x = s.Jogos.FirstOrDefault(j => j.Id == id);
                        if (x == null) return;
                        x.ProcessosAuto = true;
                        if (procs.Count > 0 && (x.Processos?.Count ?? 0) == 0) x.Processos = procs;
                    });
                    if (procs.Count > 0)
                        Ambiente.Registro.Info(L.F("\"{0}\": programa descoberto sozinho: {1}", _ultimos?.FirstOrDefault(j => j.Id == id)?.Nome ?? Ambiente.Jogo(id)?.NomeConhecido ?? id, string.Join(", ", procs)));
                }
            }
            catch (Exception ex) { Ambiente.Registro.Erro(L.F("Não consegui descobrir o programa dos jogos: {0}", ex.Message)); }
            finally { _preenchendo = false; }
        }

        // =============================== REDE DE CASA (3DS) ===============================
        string _erroServidor;

        /// <summary>Liga ou desliga o servidor conforme as Configurações (só no processo "dono", para não brigar pela porta).</summary>
        void LigarServidor()
        {
            _erroServidor = null;
            if (!Ambiente.Estado.ServidorLigado || _dono == null) { _servidor?.Desligar(); return; }
            if (_servidor == null)
            {
                _ponte3ds = new Ponte3ds(Ambiente, () => Motor);
                _ponte3ds.Recebido += (nome, resumo) => Dispatcher.BeginInvoke(() =>
                {
                    try { Host?.Notificar?.Invoke(nome, "📥 " + resumo); } catch { }
                    _ = Atualizar();
                });
                _ponteSwitch = new PonteSwitch(Ambiente, () => Motor);
                _ponteSwitch.Recebido += (nome, resumo) => Dispatcher.BeginInvoke(() =>
                {
                    try { Host?.Notificar?.Invoke(nome, "📥 " + resumo); } catch { }
                    _ = Atualizar();
                });
                _ponteRA = new PonteRetroArch(Ambiente, () => Motor);
                _ponteRA.Recebido += (nome, resumo) => Dispatcher.BeginInvoke(() =>
                {
                    try { Host?.Notificar?.Invoke(nome ?? "RetroArch", (nome == null ? "⚠ " : "📥 ") + resumo); } catch { }
                    _ = Atualizar();
                });
                _servidor = new Servidor(Ambiente, p =>
                    p.Caminho.StartsWith("/3ds/") ? _ponte3ds.Responder(p)
                    : p.Caminho.StartsWith("/switch/") ? _ponteSwitch.Responder(p)
                    : Task.FromResult<Servidor.Resposta>(null), Ponte3ds.Uploads.Concat(PonteSwitch.Uploads));
                _servidor.Propria = _ponteRA;
                _servidor.Fulldex = new PonteFulldex(Ambiente,() => Motor);
                if (_ponteRA.Pendentes > 0) _ = _ponteRA.MandarAgora();
                _servidor.AoParear += nome => Dispatcher.BeginInvoke(() =>
                {
                    try { Host?.Notificar?.Invoke("GameModeSync", L.F("Aparelho pareado: {0}", nome)); } catch { }
                    if (_aba == Aba.Configuracoes || EhRede(_aba)) AbrirAba(_aba);
                });
            }
            if (!_servidor.Rodando || _servidor.Porta != Ambiente.Estado.ServidorPorta)
            {
                _erroServidor = _servidor.Ligar(Ambiente.Estado.ServidorPorta);
                if (_erroServidor != null) Ambiente.Registro.Erro(_erroServidor);
            }
        }

        // 0.13: cada aparelho numa aba própria (3DS, Switch, Cartão R4, RetroArch pela rede), em vez de tudo nas Configurações
        const string Baixar = "https://github.com/enzoleite78-svg/GameModeSync/releases/latest/download/";

        UIElement PaginaRede(Aba a)
        {
            var p = new StackPanel();
            switch (a)
            {
                case Aba.Tres3ds:
                    p.Children.Add(Azahar());
                    p.Children.Add(Estilo.Caixa(Secao(L.T("Como conectar"),Cartao3ds())));
                    p.Children.Add(Estilo.Caixa(CartaoServidor()));
                    break;
                case Aba.Switch:
                    p.Children.Add(Eden());
                    p.Children.Add(Estilo.Caixa(Secao(L.T("Como conectar"),CartaoSwitch())));
                    p.Children.Add(Estilo.Caixa(CartaoServidor()));
                    break;
                case Aba.R4:
                    DestinosR4(p);
                    p.Children.Add(Estilo.Caixa(CartaoR4()));
                    break;
                default:
                    RetroPastas(p);
                    p.Children.Add(Estilo.Caixa(CartaoRetroArch()));
                    p.Children.Add(Estilo.Caixa(Secao("Pokémon Fulldex",CartaoFulldex())));
                    p.Children.Add(Estilo.Caixa(CartaoServidor()));
                    break;
            }
            return new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(20, 12, 20, 12), Content = p };
        }

        UIElement Cartao3ds()
        {
            var c = new StackPanel();
            c.Children.Add(Estilo.Txt(L.T("3DS pela rede (Wi-Fi de casa)"), 15, Estilo.Texto, true));
            c.Children.Add(Estilo.Txt(L.T("O app GameModeSync do 3DS manda o save que você exportou no Checkpoint DIRETO para a nuvem; o Azahar/Citra dos PCs baixa de lá. Para jogar no 3DS, você puxa o save mais novo pelo próprio app do 3DS."), 12, Estilo.Fraco));
            c.Children.Add(Estilo.Txt(L.T("Baixar o app do aparelho (copie para o cartão de memória dele):"), 12, Estilo.Fraco));
            c.Children.Add(Estilo.Linha(
                Estilo.Botao(L.T("App do 3DS (.cia, FBI)"), () => AbrirSite(Baixar + "GameModeSync-3DS.cia")),
                Estilo.Botao(L.T("App do 3DS (.3dsx)"), () => AbrirSite(Baixar + "GameModeSync-3DS.3dsx"))));
            var id = _ponte3ds?.JogoId();
            var nomeJogo = id == null ? null : _ultimos?.FirstOrDefault(j => j.Id == id)?.Nome ?? id;
            if (Ambiente.Estado.ServidorLigado && _servidor?.Rodando == true)
                c.Children.Add(Estilo.Txt(id == null ? "⚠ " + Ponte3ds.SemJogo : L.F("Os saves do 3DS vão para o jogo \"{0}\" da nuvem.", nomeJogo), 12, id == null ? Estilo.Amarelo : Estilo.Fraco));
            return c;
        }

        UIElement CartaoSwitch()
        {
            var c = new StackPanel();
            c.Children.Add(Estilo.Txt(L.T("Switch pela rede (Wi-Fi de casa)"), 15, Estilo.Texto, true));
            c.Children.Add(Estilo.Txt(L.T("O app GameModeSync do Switch manda o save do jogo DIRETO para a nuvem (jogo \"Saves do Switch\"). Para jogar no Switch, você traz o save mais novo pelo app do Switch e restaura pelo JKSV."), 12, Estilo.Fraco));
            c.Children.Add(Estilo.Txt(L.T("Baixar o app do aparelho (copie para o cartão de memória dele):"), 12, Estilo.Fraco));
            c.Children.Add(Estilo.Linha(Estilo.Botao(L.T("App do Switch (.nro)"), () => AbrirSite(Baixar + "GameModeSync-Switch.nro"))));
            return c;
        }

        /// <summary>O servidor da rede de casa (o mesmo para 3DS, Switch, RetroArch e Fulldex): ligar, código para parear, porta, pareados.</summary>
        UIElement CartaoServidor()
        {
            var c = new StackPanel();
            var e = Ambiente.Estado;
            c.Children.Add(Estilo.Txt(L.T("Servidor da rede de casa"), 15, Estilo.Texto, true));
            c.Children.Add(Estilo.Txt(L.T("Uma conexão para 3DS, Switch, RetroArch e Fulldex."), 12, Estilo.Fraco));
            var liga = Estilo.Marcar(L.T("Ativar na rede de casa"), e.ServidorLigado);
            AoMudar(liga, v => { Ambiente.Mudar(s => s.ServidorLigado = v); LigarServidor(); AbrirAba(_aba); });
            c.Children.Add(liga);
            if (!e.ServidorLigado) return c;
            if (_dono == null) { c.Children.Add(Estilo.Txt("⚠ " + L.T("Outro programa (GameModeHub ou outra janela) está cuidando do automático: o servidor liga só nele."), 12, Estilo.Amarelo)); return c; }
            if (_erroServidor != null || _servidor?.Rodando != true)
                c.Children.Add(Estilo.Selo(IErro, Estilo.Vermelho, _erroServidor ?? L.T("O servidor não está ligado.")));
            else if (_aba != Aba.RetroArch)
            {
                var ips = Servidor.Enderecos();
                c.Children.Add(Estilo.Selo(ICerto, Estilo.Verde, L.T("Servidor ligado. No 3DS ou no Switch, abra o app e pareie com:")));
                var dados = Estilo.Txt(L.F("Endereço: {0}   ·   Porta: {1}   ·   Código: {2} (vale 10 min)", ips.Count == 0 ? "?" : string.Join(L.T(" ou "), ips), _servidor.Porta, _servidor.Codigo), 15, Estilo.Texto, true);
                dados.Margin = new Thickness(36, 4, 0, 4);
                c.Children.Add(dados);
                c.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Novo código"), () => { _servidor.NovoCodigoAgora(); AbrirAba(_aba); })));
            }
            else c.Children.Add(Estilo.Selo(ICerto, Estilo.Verde, L.T("Servidor ligado.")));
            // porta
            var porta = Estilo.Campo(e.ServidorPorta.ToString()); porta.Width = 90; porta.Margin = new Thickness(0, 0, 8, 6);
            c.Children.Add(Estilo.Txt(L.T("Porta (troque só se der erro):"), 12, Estilo.Fraco));
            c.Children.Add(Estilo.Linha(porta, Estilo.Botao(L.T("Salvar porta"), () =>
            {
                if (!int.TryParse(porta.Text.Trim(), out var n) || n < 1024 || n > 65535) { Estilo.Avisar(Dono, L.T("Porta"), L.T("Use um número de 1024 a 65535."), true); return; }
                Ambiente.Mudar(s => s.ServidorPorta = n); LigarServidor(); AbrirAba(_aba);
            })));
            // aparelhos pareados
            if (e.Pareados.Count > 0 && _aba != Aba.RetroArch)
            {
                c.Children.Add(Estilo.Txt(L.T("Aparelhos pareados:"), 13, Estilo.Texto, true));
                foreach (var pr in e.Pareados.ToList())
                {
                    var linha = new DockPanel { Margin = new Thickness(0, 4, 0, 0) };
                    var tirar = Estilo.Botao(L.T("Tirar"), () =>
                    {
                        if (!Estilo.Perguntar(Dono, pr.Nome, L.F("Tirar o pareamento de \"{0}\"? Ele vai precisar parear de novo com um código.", pr.Nome))) return;
                        Ambiente.Mudar(s => s.Pareados.RemoveAll(x => x.Token == pr.Token)); AbrirAba(_aba);
                    });
                    DockPanel.SetDock(tirar, Dock.Right); linha.Children.Add(tirar);
                    linha.Children.Add(Estilo.Txt(pr.Nome + " · " + L.F("pareado {0}", L.Ha(pr.QuandoUtc)), 13, Estilo.Texto));
                    c.Children.Add(linha);
                }
            }
            return c;
        }

        /// <summary>Fulldex (Pokémon) pelo WebDAV da rede de casa.</summary>
        UIElement CartaoFulldex()
        {
            var c = new StackPanel();
            var e = Ambiente.Estado;
            c.Children.Add(Estilo.Txt("Pokémon Fulldex", 15, Estilo.Texto, true));
            var fulldex = Estilo.Marcar(L.T("Fulldex pela rede"), e.FulldexLigado);
            c.Children.Add(fulldex);
            AoMudar(fulldex, ativo =>
            {
                if (ativo && MessageBox.Show(Dono, L.T("Antes de ligar, faça backup dos saves no Switch ou celular e desligue a nuvem própria do Fulldex. Já fez isso?"),
                    "FullDex", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                { fulldex.IsChecked = false; return; }
                Ambiente.Mudar(s => s.FulldexLigado = ativo);
                AbrirAba(_aba);
            });
            if (e.FulldexLigado && _servidor?.Rodando == true && _servidor.Fulldex is PonteFulldex ponte)
            {
                var ip = Servidor.Enderecos().FirstOrDefault() ?? "?";
                var ini = $"provider=webdav\nwebdav_url=http://{ip}:{_servidor.Porta}/fulldex/\nwebdav_user={PonteFulldex.Usuario}\nwebdav_password={ponte.Senha}";
                c.Children.Add(Estilo.Txt(L.T("Só na rede de casa. No Switch ou celular, feche o Fulldex, copie estas opções para settings/cloud.ini e reabra o jogo. No PC, mantenha a nuvem do Fulldex desligada."), 12, Estilo.Fraco));
                c.Children.Add(Estilo.Txt(ini));
                c.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Copiar opções do Fulldex"), () => Clipboard.SetText(ini))));
            }
            else if (e.FulldexLigado) c.Children.Add(Estilo.Txt("⚠ " + L.T("Ligue o servidor da rede de casa (abaixo) para o Fulldex funcionar."), 12, Estilo.Amarelo));
            return c;
        }

        /// <summary>Parte do cartão da rede: o RetroArch (Switch, celular, Deck...) sincronizando com o GameModeSync por WebDAV.</summary>
        UIElement CartaoRetroArch()
        {
            var c = new StackPanel();
            var e = Ambiente.Estado;
            c.Children.Add(Estilo.Txt(L.T("RetroArch"), 15, Estilo.Texto, true));
            c.Children.Add(Estilo.Txt(L.T("No RetroArch, escolha WebDAV em Sincronização na nuvem."), 12, Estilo.Fraco));
            var liga = Estilo.Marcar(L.T("Ligar o RetroArch pela rede"), e.RetroArchLigado);
            AoMudar(liga, v => { Ambiente.Mudar(s => s.RetroArchLigado = v); AbrirAba(_aba); });
            c.Children.Add(liga);
            if (e.RetroArchLigado && (_ponteRA == null || _servidor?.Rodando != true)) c.Children.Add(Estilo.Txt("⚠ " + L.T("Ligue o servidor da rede de casa (abaixo) para o RetroArch funcionar."), 12, Estilo.Amarelo));
            if (!e.RetroArchLigado || _ponteRA == null || _servidor?.Rodando != true) return c;
            var ips = Servidor.Enderecos();
            var url = $"http://{(ips.Count == 0 ? "?" : ips[0])}:{_servidor.Porta}/retroarch/";
            var dados = Estilo.Txt(L.F("Endereço (URL): {0}\nUsuário: {1}\nSenha: {2}", url, PonteRetroArch.Usuario, _ponteRA.Senha), 14, Estilo.Texto, true);
            dados.Margin = new Thickness(36, 4, 0, 4);
            c.Children.Add(dados);
            c.Children.Add(Estilo.Linha(
                Estilo.Botao(L.T("Copiar endereço"), () => { try { Clipboard.SetText(url); } catch { } }),
                Estilo.Botao(L.T("Nova senha"), () =>
                {
                    if (!Estilo.Perguntar(Dono, L.T("Nova senha"), L.T("Trocar a senha do RetroArch? Os aparelhos vão precisar da senha nova."))) return;
                    _ponteRA.NovaSenha(); AbrirAba(_aba);
                })));
            // em que jogos da nuvem ficam os saves e os states
            var nuvem = (_ultimos ?? new()).Where(j => j.Nuvem != null).OrderBy(j => j.Nome, StringComparer.CurrentCultureIgnoreCase).ToList();
            foreach (var topo in PonteRetroArch.Topos)
            {
                var atual = topo == "saves" ? e.RetroArchSaves : e.RetroArchStates;
                var nome = atual == null ? null : nuvem.FirstOrDefault(j => j.Id == atual)?.Nome;
                var titulo = topo == "saves" ? L.T("Jogo da nuvem dos saves (pasta saves do RetroArch):") : L.T("Jogo da nuvem dos states (pasta states do RetroArch):");
                var trocar = Estilo.Botao(L.T("Trocar…"), () =>
                {
                    // janela com os jogos da nuvem (botões no tema do app; a caixa de lista do Windows fica branca no escuro)
                    var lista = new StackPanel();
                    lista.Children.Add(Estilo.Txt(titulo, 13, Estilo.Texto, true));
                    Window w = null;
                    foreach (var j in nuvem)
                    {
                        var b = Estilo.Opcao(j.Nome, j.Id == atual, async () =>
                        {
                            w.Close();
                            if (j.Id == atual) return;
                            var erro = await _ponteRA.TrocarJogo(topo, j.Id);
                            if (erro != null) Estilo.Avisar(Dono, L.T("RetroArch"), erro, true);
                            AbrirAba(_aba);
                        });
                        b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 6, 0, 0);
                        lista.Children.Add(b);
                    }
                    if (nuvem.Count == 0) lista.Children.Add(Estilo.Txt(L.T("Nenhum jogo na nuvem ainda."), 12, Estilo.Fraco));
                    w = Estilo.Janela(Dono, L.T("RetroArch"), lista, 460);
                    w.ShowDialog();
                });
                c.Children.Add(Estilo.Txt(titulo, 12, Estilo.Fraco));
                c.Children.Add(Estilo.Linha(Estilo.Txt((nome ?? L.T("(criado sozinho na primeira sincronização)")) + "  ", 13, Estilo.Texto, true), trocar));
            }
            if (_ponteRA.Pendentes > 0)
                c.Children.Add(Estilo.Txt("⏳ " + L.F("{0} mudança(s) do RetroArch esperando ir para a nuvem.", _ponteRA.Pendentes), 12, Estilo.Amarelo));
            return c;
        }

        // =============================== CARTÃO R4 (leitor de cartão do PC) ===============================
        PonteR4 _ponteR4;
        PonteR4 R4 => _ponteR4 ??= new PonteR4(Ambiente);
        readonly HashSet<string> _cartoesVistos = new(StringComparer.OrdinalIgnoreCase);
        bool _r4Rodando;

        /// <summary>A cada 5 s (junto com a vigia dos emuladores): o cartão do R4 entrou no PC? Manda os saves para a nuvem.</summary>
        void VigiarCartaoR4()
        {
            if (Motor == null || _dono == null || !Ambiente.Estado.R4Ligado || _r4Rodando) return;
            var agora = PonteR4.Cartoes();
            _cartoesVistos.RemoveWhere(r => !agora.Any(c => c.Raiz.Equals(r, StringComparison.OrdinalIgnoreCase)));
            var novo = agora.FirstOrDefault(c => !_cartoesVistos.Contains(c.Raiz));
            if (novo == null) return;
            _cartoesVistos.Add(novo.Raiz);
            _ = CartaoR4Entrou(novo);
        }

        async Task CartaoR4Entrou(PonteR4.Cartao c)
        {
            _r4Rodando = true;
            try
            {
                var (resumo, _) = await R4.CartaoEntrou(Motor, c);
                if (resumo != null) try { Host?.Notificar?.Invoke(L.T("Cartão R4"), resumo); } catch { }
                await Atualizar();
                if (_aba == Aba.R4) AbrirAba(_aba);
            }
            catch (Exception ex) { Ambiente.Registro.Erro(L.T("Cartão R4") + ": " + ex.Message); }
            finally { _r4Rodando = false; }
        }

        UIElement CartaoR4()
        {
            var c = new StackPanel();
            c.Children.Add(Estilo.Txt(L.T("Cartão R4 (microSD no leitor do PC)"), 15, Estilo.Texto, true));
            c.Children.Add(Estilo.Txt(L.T("O cartão só recebe dados quando você escolhe trazer um save de volta."), 12, Estilo.Fraco));
            var liga = Estilo.Marcar(L.T("Mandar os saves do R4 para a nuvem sozinho quando o cartão entrar no PC"), Ambiente.Estado.R4Ligado);
            AoMudar(liga, v => { Ambiente.Mudar(s => s.R4Ligado = v); _cartoesVistos.Clear(); AbrirAba(_aba); });
            c.Children.Add(liga);
            var cartoes = PonteR4.Cartoes();
            c.Children.Add(cartoes.Count == 0
                ? Estilo.Txt(L.T("Nenhum cartão do R4 no PC agora."), 12, Estilo.Fraco)
                : Estilo.Selo(ICerto, Estilo.Verde, L.F("Cartão encontrado: {0}", cartoes[0].Nome)));
            if (Ambiente.Estado.R4Ligacoes.Count > 0) c.Children.Add(Estilo.Txt(L.F("{0} save(s) ligados a saves do PC.", Ambiente.Estado.R4Ligacoes.Count), 12, Estilo.Fraco));
            var regra=Estilo.Marcar(L.T("Ligar saves pelo nome"),Ambiente.Estado.R4LigarSozinho);
            AoMudar(regra,v=>Ambiente.Mudar(e=>e.R4LigarSozinho=v));
            c.Children.Add(regra);
            var abrir = Estilo.Botao(L.T("Saves do cartão R4…"), () => JanelaR4());
            abrir.IsEnabled = cartoes.Count > 0 && Motor != null;
            c.Children.Add(Estilo.Linha(abrir));
            return c;
        }

        /// <summary>A janela com os saves do cartão: situação de cada um, ligar a um save da nuvem, levar e trazer.</summary>
        Window JanelaR4(bool modal = true)
        {
            var cartao = PonteR4.Cartoes().FirstOrDefault();
            if (cartao == null || Motor == null) return null;
            var corpo = new StackPanel();
            var w = Estilo.Janela(Dono, L.T("Saves do cartão R4"), corpo, 720);
            async Task Montar()
            {
                corpo.Children.Clear();
                corpo.Children.Add(Estilo.Txt(cartao.Nome, 15, Estilo.Texto, true));
                corpo.Children.Add(Estilo.Txt(L.T("Lendo o cartão e a nuvem…"), 12, Estilo.Fraco));
                var leitura = await Task.Run(() => PonteR4.Listar(cartao.Raiz));
                var (_, semDestino) = await R4.LigarSozinho(Motor, leitura.Saves);
                var motivos = semDestino.ToDictionary(x => x.save.Rel, x => x.motivo, StringComparer.OrdinalIgnoreCase);
                var linhas = new List<UIElement>();
                if (semDestino.Count>0) linhas.Add(Estilo.Txt(L.T("Ligar à mão"),16,Estilo.Amarelo,true));
                foreach (var s in leitura.Saves.OrderByDescending(s=>motivos.ContainsKey(s.Rel)))
                {
                    var bloco = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                    bloco.Children.Add(Estilo.Txt(s.Nome, 14, Estilo.Texto, true));
                    bloco.Children.Add(Estilo.Txt((s.Pasta.Length > 0 ? s.Pasta + "  ·  " : "") + Pastas.Tamanho(s.Bytes) + (s.Branco ? "  ·  " + L.T("em branco (o jogo nunca gravou)") : ""), 12, s.Branco ? Estilo.Amarelo : Estilo.Fraco));
                    var l = R4.Ligacao(s.Rel);
                    var botoes = new List<UIElement>();
                    if (l == null)
                    {
                        bloco.Children.Add(Estilo.Txt(L.T("Não ligado a um save do PC (fica só no \"Saves do R4\").") + (motivos.TryGetValue(s.Rel, out var mot) ? " " + L.F("Não liguei sozinho: {0}.", mot) : ""), 12, Estilo.Fraco));
                        botoes.Add(Estilo.Botao(L.T("Ligar a um save do PC…"), () => _ = EscolherLigacao(s, Montar)));
                    }
                    else
                    {
                        var nomeJogo = (await Motor.JogoAsync(l.Jogo))?.Nome ?? "?";
                        bloco.Children.Add(Estilo.Txt("🔗 " + nomeJogo + " › " + l.Caminho, 12, Estilo.Texto));
                        var sit = await R4.Comparar(Motor, s, l);
                        var cor = sit.Estado switch { "igual" => Estilo.Verde, "conflito" or "erro" => Estilo.Vermelho, _ => Estilo.Amarelo };
                        bloco.Children.Add(Estilo.Txt(sit.Texto, 12, cor, true));
                        async Task Fazer(Func<Task<(bool ok, string texto)>> f)
                        {
                            var (ok, texto) = await f();
                            Estilo.Avisar(w, s.Nome, texto, !ok);
                            await Montar(); _ = Atualizar();
                        }
                        if (sit.Estado is "paranuvem" or "conflito")
                            botoes.Add(Estilo.Botao(L.T("Levar para a nuvem"), () =>
                            {
                                if (sit.Estado == "conflito" && !Estilo.Perguntar(w, s.Nome, L.T("O save do CARTÃO vai valer e o da nuvem vira versão antiga (dá para voltar). Continuar?"))) return;
                                _ = Fazer(() => R4.LevarParaNuvem(Motor, s, l));
                            }, sit.Estado == "paranuvem"));
                        if (sit.Estado is "paracartao" or "conflito")
                            botoes.Add(Estilo.Botao(L.T("Trazer para o cartão"), () =>
                            {
                                if (!Estilo.Perguntar(w, s.Nome, L.T("O save da NUVEM vai para o cartão. O que está no cartão fica guardado antes (na nuvem e neste PC). Continuar?"))) return;
                                _ = Fazer(() => R4.TrazerParaCartao(Motor, cartao, s, l));
                            }, sit.Estado == "paracartao"));
                        botoes.Add(Estilo.Botao(L.T("Trocar ligação…"), () => _ = EscolherLigacao(s, Montar)));
                        botoes.Add(Estilo.Botao(L.T("Desligar"), () => { R4.Desligar(s.Rel); _ = Montar(); }));
                    }
                    bloco.Children.Add(Estilo.Linha(botoes.ToArray()));
                    linhas.Add(bloco);
                }
                corpo.Children.Clear();
                corpo.Children.Add(Estilo.Txt(cartao.Nome, 15, Estilo.Texto, true));
                corpo.Children.Add(Estilo.Linha(
                    Estilo.Botao(L.T("Guardar todos na nuvem agora"), async () =>
                    {
                        var (erro, mud) = await R4.GuardarNaNuvem(Motor, cartao, leitura.Saves);
                        Estilo.Avisar(w, L.T("Cartão R4"), erro ?? (mud > 0 ? L.F("{0} save(s) do cartão guardados na nuvem.", mud) : L.T("A nuvem já tinha todos os saves do cartão.")), erro != null);
                        _ = Atualizar();
                    }, true),
                    Estilo.Botao(L.T("Ler de novo"), () => _ = Montar())));
                if (leitura.Saves.Count == 0) corpo.Children.Add(Estilo.Txt(L.T("Nenhum save (.sav) neste cartão."), 13, Estilo.Fraco));
                foreach (var a in leitura.Avisos.Take(5)) corpo.Children.Add(Estilo.Txt("⚠ " + a, 12, Estilo.Amarelo));
                foreach (var b in linhas) corpo.Children.Add(b);
            }
            w.Loaded += async (_, _) => await Montar();
            if (modal) w.ShowDialog(); else w.Show();
            return w;
        }

        /// <summary>Escolher o save da nuvem (de outro jogo) que anda junto com um save do cartão.</summary>
        async Task EscolherLigacao(PonteR4.Save s, Func<Task> depois)
        {
            var lista = new StackPanel();
            lista.Children.Add(Estilo.Txt(L.F("Qual save do PC é o mesmo jogo que \"{0}\"?", s.Nome), 14, Estilo.Texto, true));
            lista.Children.Add(Estilo.Txt(L.T("Os saves dos jogos da nuvem com nome parecido. Se o do PC ainda não estiver na nuvem, adicione antes o jogo dele (ex.: a pasta saves do RetroArch)."), 12, Estilo.Fraco));
            Window w = null;
            var sug = await R4.Sugestoes(Motor, s);
            foreach (var g in sug)
            {
                var b = Estilo.Opcao((g.Novo ? L.T("Novo:") + " " : "") + g.NomeJogo + " › " + g.Caminho, false, async () =>
                {
                    w.Close();
                    R4.Ligar(s.Rel, g.Jogo, g.Caminho);
                    await depois();
                });
                b.HorizontalAlignment = HorizontalAlignment.Stretch; b.HorizontalContentAlignment = HorizontalAlignment.Left; b.Margin = new Thickness(0, 6, 0, 0);
                lista.Children.Add(b);
            }
            if (sug.Count == 0) lista.Children.Add(Estilo.Txt(L.T("Nenhum save parecido na nuvem."), 12, Estilo.Amarelo));
            w = Estilo.Janela(Dono, L.T("Ligar a um save do PC"), lista, 640);
            w.ShowDialog();
        }

        // =============================== AO ABRIR / AO FECHAR O EMULADOR ===============================
        /// <summary>
        /// A cada 5 s olha os programas de cada jogo (Opções → "Programa do emulador"). Fechou → sincroniza na hora (sem esperar
        /// o automático). Abriu com save mais novo na nuvem → avisa para fechar, sincronizar e abrir de novo. Só no processo
        /// "dono" do automático e só nos jogos com automático ligado.
        /// </summary>
        void VigiarEmuladores()
        {
            if (Motor == null || _dono == null || !Ambiente.Estado.SincronizarAoFechar) return;
            foreach (var l in Ambiente.Estado.Jogos.ToList())
            {
                if (l.Processos == null || l.Processos.Count == 0) continue;
                var prog = Motor.EmuladorAberto(l);
                bool agora = prog != null;
                bool conhecido = _emuAberto.TryGetValue(l.Id, out var antes);
                _emuAberto[l.Id] = agora;
                if (!conhecido || antes == agora) continue;   // primeira olhada ou nada mudou
                var est = _ultimos?.FirstOrDefault(x => x.Id == l.Id);
                if (est?.Nuvem?.Automatico == false) continue;
                if (agora)
                {
                    if (est?.Situacao is Situacao.Baixar or Situacao.Conflito or Situacao.Juntar)
                        try { Host?.Notificar?.Invoke(est.Nome, L.F("O {0} abriu, mas a nuvem tem um save mais novo de \"{1}\". Feche o emulador, espere sincronizar e abra de novo.", prog, est.Nome)); } catch { }
                }
                else _ = SincronizarAoFechar(l.Id, est?.Nome ?? l.Id);
            }
        }

        async Task SincronizarAoFechar(string id, string nome)
        {
            await Task.Delay(TimeSpan.FromSeconds(4));   // o emulador termina de gravar
            if (Motor == null || !_ocupados.Add(id)) return;
            Resultado r;
            try { r = await Motor.SincronizarAsync(id, Escolha.Auto, default, true); }
            finally { _ocupados.Remove(id); }
            if (r.Ok && r.Mensagem != L.T("Em dia."))
            {
                Ambiente.Registro.Info(L.F("\"{0}\": sincronizado ao fechar o emulador. {1}", nome, r.Mensagem));
                try { Host?.Notificar?.Invoke(nome, "✔ " + L.T("Sincronizado ao fechar o emulador.") + " " + r.Mensagem); } catch { }
            }
            await Atualizar();
        }

        // =============================== AVISOS ===============================
        /// <summary>Avisa (notificação do Windows) cada jogo com problema, UMA vez por problema; quando resolve, esquece.</summary>
        void ConferirProblemas(List<EstadoJogo> jogos)
        {
            foreach (var j in jogos)
            {
                if (j.Local == null) { Esquecer(j.Id); continue; }
                var falhou = Motor?.FalhaDe(j.Id);
                string motivo = j.Situacao is Situacao.Conflito or Situacao.PastaVazia or Situacao.SemPasta or Situacao.Erro or Situacao.Estranho ? j.Detalhe
                              : falhou != null && j.Situacao is Situacao.Enviar or Situacao.Baixar or Situacao.Juntar ? falhou : null;
                if (motivo == null) Esquecer(j.Id); else AvisarUma(j.Id, j.Nome, motivo);
            }
        }

        void AvisarUma(string chave, string titulo, string texto)
        {
            if (_avisados.TryGetValue(chave, out var ja) && ja == texto) return;
            _avisados[chave] = texto;
            if (Ambiente.Estado.AvisarProblemas) try { Host?.Notificar?.Invoke(titulo, texto); } catch { }
        }

        void Esquecer(string chave) => _avisados.Remove(chave);

        // =============================== APP DESATUALIZADO (faixa no topo, em todas as abas) ===============================
        /// <summary>
        /// Vermelha: outro aparelho tem GameModeSync mais novo, e por isso este NÃO sincroniza até atualizar.
        /// Amarela: tem versão nova no GitHub (ainda sincroniza). Nada: em dia.
        /// </summary>
        void MostrarFaixaVersao()
        {
            if (_faixaVersao == null) return;
            _faixaVersao.Children.Clear();
            var bloq = Motor?.Bloqueio;
            if (bloq == null && _nova == null) return;
            var faixa = new DockPanel();
            if (Host?.Atualizar != null)
            {
                var b = Estilo.Botao(_nova != null ? L.F("Atualizar para a {0}", _nova.Versao) : L.T("Procurar atualização"), () => _ = ProcurarAtualizacaoAgora(), true);
                b.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(b, Dock.Right); faixa.Children.Add(b);
            }
            var texto = new StackPanel();
            texto.Children.Add(Estilo.Selo(IAviso, bloq != null ? Estilo.Vermelho : Estilo.Amarelo,
                bloq != null ? L.T("App desatualizado: a sincronização está parada") : L.F("Este app está desatualizado: já saiu a versão {0}", _nova.Versao)));
            if (bloq != null) { var t = Estilo.Txt(bloq, 12, Estilo.Texto); t.Margin = new Thickness(36, 2, 0, 0); texto.Children.Add(t); }
            faixa.Children.Add(texto);
            var caixa = Estilo.Caixa(faixa, 0);
            caixa.Margin = new Thickness(0, 10, 0, 0); caixa.Padding = new Thickness(10, 8, 10, 8);
            caixa.BorderBrush = bloq != null ? Estilo.Vermelho : Estilo.Amarelo;
            _faixaVersao.Children.Add(caixa);
        }

        // =============================== ATUALIZAÇÃO DO APP ===============================
        async Task ProcurarAtualizacaoSozinho()
        {
            if (Host?.ProcurarAtualizacao == null || !Ambiente.Estado.ProcurarAtualizacao) return;
            await Task.Delay(TimeSpan.FromSeconds(8));
            try { _nova = await Host.ProcurarAtualizacao(); } catch { _nova = null; }
            if (_nova == null) return;
            Ambiente.Registro.Info(L.F("Versão nova do GameModeSync disponível: {0}", _nova.Versao));
            MostrarFaixaVersao();
            if (_aba == Aba.Configuracoes) AbrirAba(_aba);
        }

        async Task ProcurarAtualizacaoAgora()
        {
            if (Host?.ProcurarAtualizacao == null) return;
            if (_nova == null)
            {
                try { _nova = await Host.ProcurarAtualizacao(); }
                catch (Exception ex) { Estilo.Avisar(Dono, L.T("Procurar atualização"), L.F("Não consegui ver no GitHub: {0}", ex.Message), true); return; }
                if (_nova == null) { Estilo.Avisar(Dono, L.T("Procurar atualização"), L.F("Você já está com a versão mais nova ({0}).", Host.Versao)); return; }
            }
            await AtualizarApp(_nova);
        }

        bool _indoParaHub;

        /// <summary>0.16.1: quem baixa e troca o .exe é o GameModeHub. Aqui: avisar, esperar a sincronização, abrir o Hub e fechar.</summary>
        async Task AtualizarApp(Atualizacao a)
        {
            if (Host?.Atualizar == null || _indoParaHub) return;
            bool temHub = Host.TemHub?.Invoke() == true;
            if (!Estilo.Perguntar(Dono, L.T("Atualizar"), temHub
                ? L.F("Atualizar o GameModeSync de {0} para {1}?\n\nQuem atualiza é o GameModeHub. O GameModeSync termina a sincronização que estiver rodando, abre o GameModeHub e fecha. Os seus jogos, saves e o login não mudam.", Host.Versao, a.Versao)
                : L.F("Já saiu a versão {0}, e quem atualiza é o GameModeHub. Ele não foi encontrado neste PC.\n\nAbrir a página para baixar o GameModeHub? O GameModeSync continua aberto.", a.Versao))) return;
            _indoParaHub = true;
            _relogio.Stop(); _vigia.Stop();   // nenhuma sincronização automática nova enquanto espera
            FimHub fim;
            try
            {
                if (temHub) MostrarNuvem(L.T("Esperando a sincronização terminar para abrir o GameModeHub…"));
                fim = await Host.Atualizar(() => _ocupados.Count > 0 || _cicloRodando || _vistoriando, AbrirSite);
            }
            catch (Exception ex) { Ambiente.Registro.Erro(ex.Message); fim = FimHub.NaoAbriu; }
            if (fim == FimHub.Fechou) return;
            _indoParaHub = false;
            _relogio.Start(); _vigia.Start();
            MontarMotorTexto();
            if (fim == FimHub.Ocupado) Estilo.Avisar(Dono, L.T("Atualizar"), L.T("Uma sincronização está rodando. Tente de novo daqui a pouco."), true);
            else if (fim == FimHub.NaoAbriu) Estilo.Avisar(Dono, L.T("Atualizar"), L.T("Não consegui abrir o GameModeHub. Abra ele você mesmo para atualizar; o GameModeSync continua aberto."), true);
        }

        UIElement CartaoBoasVindas()
        {
            var p = new StackPanel();
            p.Children.Add(Estilo.Txt(L.T("Primeiro passo: onde guardar os saves"), 16, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt("\n• " + L.T("Google Drive: os saves ficam na pasta \"GameModeHub/Saves\" do seu Drive. O app só enxerga o que ele mesmo criou.") + "\n• " +
                L.T("Ou uma PASTA: do Google Drive para computador, OneDrive, Dropbox, Syncthing, ou só de teste."), 13, Estilo.Fraco));
            var entrar = Estilo.Botao(L.T("Entrar no Google Drive"), () => EntrarGoogle(null), true);
            entrar.IsEnabled = ChaveDoApp.Ler() != null;
            p.Children.Add(Estilo.Linha(entrar, Estilo.Botao("📂 " + L.T("Usar uma pasta"), EscolherNuvem)));
            return Estilo.Caixa(p);
        }

        /// <summary>O selo de cada jogo: ícone, cor, texto e se gira.</summary>
        (string icone, Brush cor, string texto, bool gira) Selo(EstadoJogo j)
        {
            if (_ocupados.Contains(j.Id)) return (IGira, Estilo.Azul, L.T("Sincronizando…"), true);
            if (Motor?.Bloqueio != null && j.Local != null && j.Situacao is Situacao.Enviar or Situacao.Baixar or Situacao.Conflito or Situacao.Juntar)
                return (IAviso, Estilo.Vermelho, L.T("App desatualizado"), false);
            var falhou = Motor?.FalhaDe(j.Id);
            bool auto = j.Nuvem?.Automatico ?? true;
            switch (j.Situacao)
            {
                case Situacao.EmDia: return (ICerto, Estilo.Verde, L.T("Sincronizado"), false);
                case Situacao.Enviar or Situacao.Baixar or Situacao.Juntar when falhou != null: return (IErro, Estilo.Vermelho, L.T("Não sincronizou"), false);
                case Situacao.Enviar or Situacao.Baixar or Situacao.Juntar when !auto || !Ambiente.Estado.AutomaticoLigado:
                    return (IMao, Estilo.Amarelo, j.Situacao == Situacao.Enviar ? L.T("Manual: precisa enviar") : j.Situacao == Situacao.Baixar ? L.T("Manual: precisa baixar") : L.T("Manual: precisa juntar"), false);
                case Situacao.Juntar: return (IGira, Estilo.Azul, L.T("Vai juntar"), false);
                case Situacao.EsperandoInternet: return (IAviso,Estilo.Amarelo,L.T("Esperando internet"),false);
                case Situacao.Estranho: return (IAviso, Estilo.Amarelo, L.T("Save estranho: confira"), false);
                case Situacao.Enviar: return (ISobe, Estilo.Azul, L.T("Vai enviar"), false);
                case Situacao.Baixar: return (IDesce, Estilo.Azul, L.T("Vai baixar"), false);
                case Situacao.Conflito: return (IAviso, Estilo.Amarelo, L.T("Conflito: escolha"), false);
                case Situacao.PastaVazia or Situacao.SemPasta or Situacao.Erro: return (IErro, Estilo.Vermelho, L.T("Não sincronizou"), false);
                case Situacao.SemSave: return (IInfo, Estilo.Fraco, L.T("Sem save ainda"), false);
                default: return (IPasta, Estilo.Fraco, L.T("Não está neste aparelho"), false);
            }
        }

        readonly HashSet<string> _abertos=new();

        static UIElement Secao(string nome,UIElement conteudo)
        {
            var p=new StackPanel();
            var botao=Estilo.Botao("＋  "+nome,null);
            conteudo.Visibility=Visibility.Collapsed;
            bool aberta=false;
            botao.Click+=(_,_)=>{
                aberta=!aberta;
                conteudo.Visibility=aberta?Visibility.Visible:Visibility.Collapsed;
                botao.Content=(aberta?"−  ":"＋  ")+nome;
            };
            p.Children.Add(botao);
            p.Children.Add(conteudo);
            return p;
        }

        UIElement CartaoJogo(EstadoJogo j)
        {
            var p = new StackPanel();
            var cab = new DockPanel();
            var extra=new StackPanel { Margin=new Thickness(0,10,0,0) };
            bool aberto=_abertos.Contains(j.Id);
            extra.Visibility=aberto?Visibility.Visible:Visibility.Collapsed;
            var mais=Estilo.Botao(aberto?L.T("Recolher"):L.T("Mais ações"),()=>{});
            mais.Margin=new Thickness(14,0,0,0);
            mais.Click+=(_,_)=>{
                aberto=!aberto;
                if (aberto) _abertos.Add(j.Id); else _abertos.Remove(j.Id);
                extra.Visibility=aberto?Visibility.Visible:Visibility.Collapsed;
                mais.Content=aberto?L.T("Recolher"):L.T("Mais ações");
            };
            DockPanel.SetDock(mais,Dock.Right);
            cab.Children.Add(mais);
            var (ic, cor, st, gira) = Selo(j);
            var selo = Estilo.Selo(ic, cor, st, gira); DockPanel.SetDock(selo, Dock.Right);
            cab.Children.Add(selo);
            var nome=Estilo.Txt(j.Nome,17,null,true);
            nome.VerticalAlignment=VerticalAlignment.Center;
            cab.Children.Add(nome);
            p.Children.Add(cab);

            var falhou = Motor?.FalhaDe(j.Id);
            bool ruim = j.Situacao is Situacao.Conflito or Situacao.PastaVazia or Situacao.Erro or Situacao.SemPasta or Situacao.Estranho;
            var detalhe = falhou != null && j.Situacao is Situacao.Enviar or Situacao.Baixar ? falhou : j.Detalhe;
            if (st == L.T("App desatualizado")) { detalhe = Motor.Bloqueio; ruim = true; }
            if ((ruim && j.Situacao!=Situacao.Conflito) || falhou!=null || j.Grupo==1) p.Children.Add(Estilo.Txt(detalhe, 13, ruim || (falhou != null && j.Situacao is Situacao.Enviar or Situacao.Baixar) ? cor : Estilo.Fraco));

            if (j.Local?.IgnorarStates != true && (j.Retrato?.Arquivos.Any(a=>Pastas.EhState(a.Caminho))==true || j.Nuvem?.Atual?.Arquivos.Any(a=>Pastas.EhState(a.Caminho))==true))
            {
                p.Children.Add(Estilo.Txt(L.T("Inclui save states"),12));
                if (GameModeSync.Motor.AvisoState(j.Local,j.Nuvem?.Atual) is string alertaState) p.Children.Add(Estilo.Txt(alertaState,13));
            }
            if (j.Situacao is Situacao.Conflito or Situacao.Estranho)
            {
                p.Children.Add(CompararSaves(j));
            }
            var a = j.Nuvem?.Atual;
            var info=extra;
            if (a != null)
                info.Children.Add(Estilo.Txt(L.F("Nuvem: versão {0}, de {1}, {2}, {3} arquivo(s), {4}", a.Numero, a.NomeAparelho, L.Data(a.QuandoUtc.ToLocalTime()), a.Arquivos.Count, Pastas.Tamanho(a.Arquivos.Sum(x => x.Tamanho)))
                    + (a.EmBranco ? " " + L.T("(em branco)") : "") + (j.Nuvem.Automatico ? "" : "   ·   " + L.T("automático DESLIGADO")), 12, Estilo.Fraco));
            if (j.Local != null)
            {
                var r = j.Retrato;
                var aqui = r == null || r.Erro != null ? "" : r.Vazia ? " " + L.T("(vazia)") : " (" + L.F("{0} arquivo(s), {1}", r.Arquivos.Count, Pastas.Tamanho(r.Bytes))
                    + (r.MaisNovoUtc is { } d ? ", " + L.F("mudou em {0}", L.Data(d.ToLocalTime())) : "") + (r.EmBranco ? ", " + L.T("em branco") : "") + ")";
                info.Children.Add(Estilo.Txt(L.F("Neste aparelho: {0}", j.Local.Pasta) + aqui, 12, Estilo.Fraco));
                if (j.Local.UltimaSyncUtc is { } u) extra.Children.Add(Estilo.Txt(L.F("Última sincronização neste aparelho: {0}", L.Ha(u)), 12, Estilo.Fraco));
                if (j.Local.Processos?.Count > 0) extra.Children.Add(Estilo.Txt(L.F("Não troca o save com aberto: {0}", string.Join(", ", j.Local.Processos)), 12, Estilo.Fraco));
            }

            bool livre = !_ocupados.Contains(j.Id);
            var botoes = new List<UIElement>();
            if (j.Local == null && j.Nuvem != null)
                botoes.Add(Estilo.Botao(j.Sugestao != null ? L.T("Ligar à pasta anotada…") : L.T("Ligar a uma pasta deste aparelho…"), () => Ligar(j, j.Sugestao), true));
            else if (j.Situacao == Situacao.Conflito)
            {
                botoes.Add(Estilo.Botao(L.T("Ficar com o deste aparelho"), () => _ = Escolher(j, Escolha.FicarComEste), false));
                botoes.Add(Estilo.Botao(L.T("Ficar com o da nuvem"), () => _ = Escolher(j, Escolha.FicarComNuvem), false));
                botoes.Add(Estilo.Botao(L.T("Guardar os dois"), () => _ = Escolher(j, Escolha.GuardarOsDois), true));
            }
            else if (j.Situacao == Situacao.PastaVazia)
                botoes.Add(Estilo.Botao(L.T("Ficar com o da nuvem"), () => _ = Escolher(j, Escolha.FicarComNuvem), true));
            else if (j.Situacao == Situacao.Estranho)
            {
                botoes.Add(Estilo.Botao(L.T("Enviar mesmo assim"), () => _ = Escolher(j, Escolha.FicarComEste), false, Estilo.Azul));
                if (j.Nuvem?.Atual != null) botoes.Add(Estilo.Botao(L.T("Ficar com o da nuvem"), () => _ = Escolher(j, Escolha.FicarComNuvem), true));
            }
            else if (j.Local != null && j.Situacao != Situacao.Erro)
                botoes.Add(Estilo.Botao(L.T("Sincronizar agora"), () => _ = Sincronizar(j.Id, j.Nome, Escolha.Auto), j.Situacao is Situacao.Enviar or Situacao.Baixar or Situacao.Juntar));
            if (j.Grupo!=2 && botoes.Count>0)
            {
                foreach(var acao in botoes) acao.IsEnabled=livre;
                p.Children.Add(Estilo.Linha(botoes.ToArray()));
                botoes.Clear();
            }
            if (j.Local != null) botoes.Add(Estilo.Botao(L.T("Abrir pasta"), () => AbrirPasta(j.Local.Pasta)));
            if (j.Nuvem != null) botoes.Add(Estilo.Botao("📋 " + L.T("Detalhes…"), () => Detalhes(j)));
            if (j.Local != null) botoes.Add(Estilo.Botao(L.T("Saves deste jogo…"), () => _ = MenuPerfis(j)));
            botoes.Add(Estilo.Botao(L.T("Opções…"), () => Opcoes(j)));
            foreach (var b in botoes) if (b is Button bt) bt.IsEnabled = livre;
            extra.Children.Add(Estilo.Linha(botoes.ToArray()));
            p.Children.Add(extra);
            return Estilo.Caixa(p);
        }

        // =============================== AÇÕES ===============================
        async Task Sincronizar(string id, string nome, Escolha e)
        {
            if (Motor == null || !_ocupados.Add(id)) return;
            await Atualizar();
            try
            {
                var r = await Motor.SincronizarAsync(id, e);
                if (!r.Ok) Estilo.Avisar(Dono, nome, r.Mensagem, true);
            }
            finally { _ocupados.Remove(id); await Atualizar(); }
        }

        Grid CompararSaves(EstadoJogo j)
        {
            var grade=new Grid { Margin=new Thickness(0,9,0,4) };
            grade.ColumnDefinitions.Add(new ColumnDefinition());
            grade.ColumnDefinitions.Add(new ColumnDefinition());
            StackPanel Lado(int coluna,string titulo,string resumo)
            {
                var p=new StackPanel();
                p.Children.Add(Estilo.Txt(titulo,13,null,true));
                p.Children.Add(Estilo.Txt(resumo,12,Estilo.Fraco));
                var caixa=new Border { Child=p,Background=Estilo.Fundo,CornerRadius=new CornerRadius(8),
                    Padding=new Thickness(12,9,12,9),Margin=new Thickness(coluna==0?0:4,0,coluna==0?4:0,0) };
                Grid.SetColumn(caixa,coluna);
                grade.Children.Add(caixa);
                return p;
            }
            var r=j.Retrato;
            var v=j.Nuvem?.Atual;
            var aqui=Lado(0,L.T("Neste aparelho"),Pastas.Tamanho(r?.Bytes??0)+(r?.MaisNovoUtc is DateTime d?"   ·   "+L.Data(d.ToLocalTime()):""));
            if (r?.Pokemon!=null) aqui.Children.Add(Estilo.Txt(r.Pokemon,13));
            var la=Lado(1,L.T("Nuvem")+"   ·   "+v?.NomeAparelho,v==null?"—":Pastas.Tamanho(v.Bytes)+"   ·   "+L.Data(v.QuandoUtc.ToLocalTime()));
            MostrarPokemon(la,j.Nuvem,v,true);
            return grade;
        }

        async void MostrarPokemon(StackPanel painel, JogoNuvem jogo, Versao versao,bool compacto=false)
        {
            if (versao == null || !versao.Arquivos.Any(a => SavePokemon.Candidato(a.Tamanho))) return;
            var linha = Estilo.Txt("",13);
            painel.Children.Add(linha);
            try
            {
                var resumo = await Motor.ResumoPokemonAsync(jogo,versao);
                if (resumo != null) linha.Text = compacto?resumo.ToString():L.F("Nuvem • {0}",resumo);
            }
            catch (Exception ex) { Ambiente.Registro.Info(ex.Message); }
        }

        async Task Escolher(EstadoJogo j, Escolha e)
        {
            var a = j.Nuvem?.Atual;
            var r = j.Retrato;
            string desteLado = r == null ? "" : "\n\n" + L.F("Neste aparelho: {0} arquivo(s), {1}", r.Arquivos.Count, Pastas.Tamanho(r.Bytes)) + (r.MaisNovoUtc is { } d ? ", " + L.F("mudou em {0}", L.Data(d.ToLocalTime())) : "");
            string daNuvem = a == null ? "" : "\n" + L.F("Na nuvem: versão {0}, de {1}, {2}", a.Numero, a.NomeAparelho, L.Data(a.QuandoUtc.ToLocalTime()));
            string texto = e switch
            {
                Escolha.FicarComEste => L.T("O save DESTE aparelho vai para a nuvem e para os outros aparelhos.\nO da nuvem não se perde: continua em \"Versões\"."),
                Escolha.FicarComNuvem => L.T("O save da NUVEM vem para este aparelho.\nAntes, o deste aparelho é copiado para as cópias de segurança."),
                _ => L.T("O save da NUVEM vem para este aparelho, e o deste aparelho fica guardado numa cópia separada que nunca é apagada sozinha (pasta \"Cópias de segurança\")."),
            };
            if (!Estilo.Perguntar(Dono, j.Nome, texto + desteLado + daNuvem + "\n\n" + L.T("Continuar?"))) return;
            await Sincronizar(j.Id, j.Nome, e);
        }

        /// <summary>Envia/baixa todos os jogos que precisam. semJanela = resultado por notificação (menu perto do relógio).</summary>
        bool _vistoriando;

        /// <summary>
        /// VISTORIA GERAL (botão manual, para tirar a dúvida): confere de novo TODOS os jogos — inclusive os com automático —,
        /// relendo a nuvem e as pastas, conferindo se os arquivos de cada versão estão mesmo na nuvem, e sincroniza o que estiver
        /// pendente. No fim mostra um relatório jogo a jogo. semJanela = resumo por notificação (menu perto do relógio).
        /// </summary>
        public async Task SincronizarTudo(bool semJanela = false)
        {
            if (Motor == null) { if (!semJanela) EscolherNuvem(); return; }
            if (_vistoriando) return;
            _vistoriando = true;
            var linhas = new List<(string nome, string icone, Brush cor, string texto)>();
            int enviados = 0, baixados = 0, emDia = 0, problemas = 0;
            try
            {
                MostrarNuvem(L.T("Vistoria geral: conferindo todos os jogos…"));
                var bloq = await Motor.BloqueioAsync(true);
                MostrarFaixaVersao();
                List<EstadoJogo> jogos;
                try { jogos = await Motor.VerTodosAsync(semCache: true); }
                catch (Exception ex) { linhas.Add(("GameModeSync", IErro, Estilo.Vermelho, L.F("Não consegui ler a nuvem: {0}", ex.Message))); problemas++; jogos = new(); }
                foreach (var j in jogos.OrderBy(x => x.Local == null).ThenBy(x => x.Nome, StringComparer.CurrentCultureIgnoreCase))
                {
                    if (j.Local == null) { linhas.Add((j.Nome, IPasta, Estilo.Fraco, L.T("Não está neste aparelho (nada a conferir aqui)."))); continue; }
                    if (bloq != null && j.Situacao is Situacao.Enviar or Situacao.Baixar or Situacao.Conflito)
                    { linhas.Add((j.Nome, IAviso, Estilo.Vermelho, L.T("App desatualizado") + ": " + bloq)); problemas++; continue; }
                    switch (j.Situacao)
                    {
                        case Situacao.Enviar or Situacao.Baixar or Situacao.Juntar:
                            _ocupados.Add(j.Id); await Atualizar();
                            Resultado r;
                            try { r = await Motor.SincronizarAsync(j.Id); }
                            finally { _ocupados.Remove(j.Id); }
                            if (r.Ok) { if (j.Situacao == Situacao.Enviar) enviados++; else baixados++; linhas.Add((j.Nome, j.Situacao == Situacao.Enviar ? ISobe : IDesce, Estilo.Verde, L.T("Sincronizado agora") + ": " + r.Mensagem)); }
                            else { problemas++; linhas.Add((j.Nome, IErro, Estilo.Vermelho, L.T("Não sincronizou") + ": " + r.Mensagem)); }
                            break;
                        case Situacao.EmDia:
                            var falta = await Motor.ConferirNaNuvemAsync(j.Nuvem);
                            if (falta == null) { emDia++; linhas.Add((j.Nome, ICerto, Estilo.Verde, L.F("Em dia e conferido: os {0} arquivo(s) daqui são iguais aos da nuvem (versão {1}).", j.Retrato?.Arquivos.Count ?? 0, j.Nuvem?.Atual?.Numero ?? 0))); }
                            else { problemas++; linhas.Add((j.Nome, IErro, Estilo.Vermelho, falta)); }
                            break;
                        case Situacao.Conflito:
                            problemas++; linhas.Add((j.Nome, IAviso, Estilo.Amarelo, L.T("Conflito: escolha") + ". " + j.Detalhe)); break;
                        case Situacao.SemSave:
                            linhas.Add((j.Nome, IInfo, Estilo.Fraco, j.Detalhe)); break;
                        default:
                            problemas++; linhas.Add((j.Nome, IErro, Estilo.Vermelho, L.T("Não sincronizou") + ": " + j.Detalhe)); break;
                    }
                }
            }
            finally { _vistoriando = false; MontarMotorTexto(); await Atualizar(); }

            var resumo = L.F("Vistoria geral: {0} em dia, {1} enviado(s), {2} baixado(s), {3} com problema.", emDia, enviados, baixados, problemas);
            Ambiente.Registro.Info(resumo);
            if (semJanela) { Host?.Notificar?.Invoke(L.T("Vistoria geral"), resumo); return; }

            var p = new StackPanel();
            Window w = null;
            p.Children.Add(Estilo.Txt(L.T("Vistoria geral"), 18, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt("\n" + L.T("Conferi de novo todos os jogos deste aparelho (inclusive os com automático): reli a nuvem e as pastas, confirmei que os arquivos estão na nuvem e sincronizei o que estava pendente."), 13, Estilo.Fraco));
            var sel = Estilo.Selo(problemas == 0 ? ICerto : IAviso, problemas == 0 ? Estilo.Verde : Estilo.Amarelo, resumo);
            sel.Margin = new Thickness(0, 10, 0, 6);
            p.Children.Add(sel);
            foreach (var (nome, icone, cor, texto) in linhas)
            {
                var c = new DockPanel();
                var s = Estilo.Selo(icone, cor, ""); s.VerticalAlignment = VerticalAlignment.Top; s.Margin = new Thickness(0, 0, 6, 0);
                DockPanel.SetDock(s, Dock.Left); c.Children.Add(s);
                var t = new StackPanel();
                t.Children.Add(Estilo.Txt(nome, 14, Estilo.Texto, true));
                t.Children.Add(Estilo.Txt(texto, 12, cor == Estilo.Verde || cor == Estilo.Fraco ? Estilo.Fraco : cor));
                c.Children.Add(t);
                p.Children.Add(Estilo.Caixa(c, 6));
            }
            p.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Fechar"), () => w.Close(), true)));
            w = Estilo.Janela(Dono, L.T("Vistoria geral"), p, 700);
            w.ShowDialog();
        }

        /// <summary>Atende os pedidos de troca de registro do GameModeLauncher (Core/PedidosTroca.cs) e atualiza a lista.</summary>
        public async Task AtenderTrocas()
        {
            int n = await PedidosTroca.AtenderAsync(Ambiente, async p =>
            {
                if (Motor is not { } m) return new(FimTroca.Recusado, L.T("O GameModeSync ainda não está conectado à nuvem. Abra ele e confira."));
                if (!_ocupados.Add(p.Atual)) return new(FimTroca.Recusado, L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."));
                try { return await m.TrocarRegistroAsync(p.Atual, p.Novo, p.Nome); }
                finally { _ocupados.Remove(p.Atual); }
            });
            if (n > 0) try { await Atualizar(); } catch (Exception ex) { Ambiente.Registro.Erro(L.F("Erro na tela: {0}", ex.Message)); }
        }

        /// <summary>Volta o texto da nuvem ao normal depois da vistoria.</summary>
        void MontarMotorTexto() { if (Motor != null) MostrarNuvem(TextoNuvem(Motor.Provedor.Nome)); }

        static string EscolherPasta(Window dono, string titulo, string inicial = null)
        {
            var d = new Microsoft.Win32.OpenFolderDialog { Title = titulo };
            if (!string.IsNullOrEmpty(inicial) && Directory.Exists(inicial)) d.InitialDirectory = inicial;
            return d.ShowDialog(dono) == true ? d.FolderName : null;
        }

        string _fotoDialogo;
        void FotoDialogo(Window w,string nome)
        {
            if (_fotoDialogo==null) return;
            w.ContentRendered += async (_,_) =>
            {
                await Task.Delay(500);
                var el=(FrameworkElement)w.Content;
                var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap((int)el.ActualWidth,(int)el.ActualHeight,96,96,PixelFormats.Pbgra32);
                var fundo=new DrawingVisual();
                using (var dc=fundo.RenderOpen()) dc.DrawRectangle(Estilo.Fundo,null,new Rect(0,0,el.ActualWidth,el.ActualHeight));
                bitmap.Render(fundo);
                bitmap.Render(el);
                var png=new System.Windows.Media.Imaging.PngBitmapEncoder();
                png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
                using var f=File.Create(_fotoDialogo+nome+".png");
                png.Save(f);
                w.Close();
            };
        }

        void EscolherNuvem()
        {
            var est = Ambiente.Estado;
            var atual = est.ProvedorPasta;
            var login = Login();
            var p = new StackPanel();
            p.Children.Add(Estilo.Txt(L.T("Onde guardar os saves"), 18, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt("\n" + L.F("Agora: {0}", Motor?.Provedor.Nome ?? (est.Provedor == "google" ? L.T("Google Drive (precisa entrar)") : L.T("nada escolhido"))), 13, Estilo.Texto));
            Window w = null;

            p.Children.Add(Estilo.Txt("\nGOOGLE DRIVE", 13, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt(L.T("Os saves ficam na pasta \"GameModeHub/Saves\" do seu Drive (dá para ver pelo navegador). O app só enxerga o que ele mesmo criou. A senha é digitada no site do Google, nunca no app.")
                + (login == null ? "\n⚠ " + L.T("Esta cópia foi compilada sem a chave do Google.") : ""), 13, Estilo.Fraco));
            var entrar = Estilo.Botao(est.Provedor == "google" && login?.Conectado == true ? L.T("Entrar com outra conta") : L.T("Entrar no Google Drive"), () => EntrarGoogle(w), true);
            entrar.IsEnabled = login != null;
            var sair = login?.Conectado == true ? Estilo.Botao(L.T("Sair do Google"), () =>
            {
                if (!Estilo.Perguntar(w, L.T("Sair do Google"), L.T("Desconectar este aparelho do Google Drive?\n\nNada é apagado (nem no Drive, nem os saves). A sincronização para até entrar de novo."))) return;
                login.Sair(); Ambiente.Registro.Info(L.T("Desconectado do Google Drive")); MontarMotor(); w.Close();
                if (_aba == Aba.Configuracoes) AbrirAba(Aba.Configuracoes); else _ = Atualizar();
            }) : null;
            p.Children.Add(Estilo.Linha(entrar, sair));
            var url=Estilo.Campo("https://");
            var usuario=Estilo.Campo("");
            var senha=new PasswordBox { Padding=new Thickness(6),Margin=new Thickness(0,4,0,6) };
            p.Children.Add(Estilo.Txt("WebDAV · "+L.T("Endereço HTTPS"),14,Estilo.Texto,true));
            p.Children.Add(url);
            p.Children.Add(Estilo.Txt(L.T("Usuário WebDAV"),13)); p.Children.Add(usuario);
            p.Children.Add(Estilo.Txt(L.T("Senha de app"),13)); p.Children.Add(senha);
            Button conectar=null;
            conectar=Estilo.Botao(L.T("Conectar WebDAV"),async () =>
            {
                conectar.IsEnabled=false;
                try
                {
                    var conta=new ProvedorWebDav.Conta(url.Text.Trim(),usuario.Text.Trim(),senha.Password);
                    var cofre=new CofreWindows(Path.Combine(Ambiente.Pasta,"webdav.bin"));
                    if (!await ProvedorWebDav.ConfigurarAsync(Ambiente,cofre,conta,()=>Task.FromResult(Estilo.Perguntar(w,L.T("Trocar de nuvem"),L.T("Ao trocar, os jogos deste aparelho serão desvinculados. Os saves serão preservados. Continuar?"))))) return;
                    MontarMotor(); w.Close();
                    if (_aba==Aba.Configuracoes) AbrirAba(Aba.Configuracoes); else await Atualizar();
                }
                catch (Exception ex) { Estilo.Avisar(w,"WebDAV",ex.Message,true); }
                finally { senha.Clear(); conectar.IsEnabled=true; }
            });
            p.Children.Add(Estilo.Linha(conectar));

            p.Children.Add(Estilo.Txt("\n" + L.T("UMA PASTA"), 13, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt(L.T("Dentro dela o GameModeSync cria a pasta \"GameModeSync\". Pode ser uma pasta do Google Drive para computador, OneDrive, Dropbox ou Syncthing (escolha a MESMA nos outros aparelhos), ou só de teste. Trocar não apaga nada.")
                + (!string.IsNullOrEmpty(atual) ? "\n" + L.F("Última pasta usada: {0}", atual) : ""), 13, Estilo.Fraco));
            p.Children.Add(Estilo.Linha(
                Estilo.Botao("📂 " + L.T("Escolher pasta…"), () =>
                {
                    var pasta = EscolherPasta(w, L.T("Pasta que faz o papel da nuvem"), atual);
                    if (pasta == null) return;
                    var proib = Pastas.Proibida(pasta);
                    if (proib != null && !Directory.Exists(Path.Combine(pasta, "GameModeSync"))) { Estilo.Avisar(w, L.T("Pasta"), proib, true); return; }
                    if (Ambiente.Estado.Jogos.Any(j => Path.GetFullPath(pasta).StartsWith(Path.TrimEndingDirectorySeparator(j.Pasta) + "\\", StringComparison.OrdinalIgnoreCase) || Path.GetFullPath(pasta).Equals(j.Pasta, StringComparison.OrdinalIgnoreCase)))
                    { Estilo.Avisar(w, L.T("Pasta"), L.T("Essa pasta é (ou está dentro de) uma pasta de saves de um jogo. Escolha outra."), true); return; }
                    bool mesma = est.Provedor == "pasta" && string.Equals(Path.GetFullPath(pasta), Path.GetFullPath(atual ?? pasta), StringComparison.OrdinalIgnoreCase) && atual != null;
                    if (!mesma && !PodeTrocarDeNuvem(w, L.F("a pasta {0}", pasta))) return;
                    Ambiente.Mudar(s => { s.Provedor = "pasta"; s.ProvedorPasta = pasta; });
                    Ambiente.Registro.Info(L.F("Nuvem: {0}", pasta));
                    MontarMotor();
                    w.Close();
                    if (_aba == Aba.Configuracoes) AbrirAba(Aba.Configuracoes); else _ = Atualizar();
                }),
                Estilo.Botao(L.T("Cancelar"), () => w.Close())));
            w = Estilo.Janela(Dono, L.T("Onde guardar"), p, 600);
            FotoDialogo(w,"WebDAV");
            w.ShowDialog();
        }

        void OpcoesAutomatico()
        {
            var e = Ambiente.Estado;
            var p = new StackPanel();
            p.Children.Add(Estilo.Txt(L.T("Automático"), 18, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt("\n" + L.T("De tempos em tempos o GameModeSync confere os jogos com \"automático\" ligado e envia ou baixa sozinho. Conflitos e pastas vazias NUNCA são resolvidos sozinhos: ficam esperando você."), 13, Estilo.Fraco));
            var liga = Estilo.Marcar(L.T("Ligado neste aparelho"), e.AutomaticoLigado);
            p.Children.Add(liga);
            p.Children.Add(Estilo.Txt(L.T("A cada quantos minutos (1 a 120):"), 13));
            var min = Estilo.Campo(e.MinutosAutomatico.ToString());
            p.Children.Add(min);
            Window w = null;
            p.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Salvar"), () =>
            {
                if (!int.TryParse(min.Text.Trim(), out var m) || m < 1 || m > 120) { Estilo.Avisar(w, L.T("Automático"), L.T("Use um número de 1 a 120."), true); return; }
                Ambiente.Mudar(s => { s.AutomaticoLigado = liga.IsChecked == true; s.MinutosAutomatico = m; });
                _proximoCiclo = DateTime.MinValue;
                AtualizarTextoAuto();
                w.Close();
                if (_aba == Aba.Configuracoes) AbrirAba(Aba.Configuracoes);
            }, true), Estilo.Botao(L.T("Cancelar"), () => w.Close())));
            w = Estilo.Janela(Dono, L.T("Automático"), p, 480);
            w.ShowDialog();
        }

        // =============================== DETALHES DO JOGO ===============================
        /// <summary>O "porquê" guardado nas versões, no histórico e nas cópias, em texto para gente.</summary>
        static string TextoMotivo(string m)
        {
            if (string.IsNullOrEmpty(m)) return "";
            if (m.StartsWith("voltou-") && int.TryParse(m[7..], out var n)) return L.F("voltou para a versão {0}", n);
            return m switch
            {
                "mudou" => L.T("o save mudou"),
                "conflito-este" => L.T("conflito: ficou com o deste aparelho"),
                "conflito-nuvem" => L.T("ficou com o da nuvem"),
                "conflito-dois" => L.T("conflito: guardou os dois"),
                "nuvem-mais-nova" => L.T("a nuvem tinha um save mais novo"),
                "copia-local" => L.T("voltou uma cópia de segurança"),
                "juntou" => L.T("juntou com o de outro aparelho"),
                "antes-de-juntar" => L.T("antes de juntar"),
                "antes-de-baixar" => L.T("antes de baixar"),
                "conflito" => L.T("conflito (nunca é apagada sozinha)"),
                "antes-de-voltar" => L.T("antes de voltar uma versão"),
                "antes-de-voltar-copia" => L.T("antes de voltar uma cópia"),
                _ => m,
            };
        }

        static string ResumoDiferenca(List<ArquivoInfo> antes, List<ArquivoInfo> depois)
        {
            var (novos, apagados, mudados) = Motor.Diferencas(antes, depois);
            if (novos.Count + apagados.Count + mudados.Count == 0) return L.T("Nenhum arquivo mudou.");
            string Lista(List<ArquivoInfo> l) => string.Join(", ", l.Take(4).Select(x => x.Caminho)) + (l.Count > 4 ? L.F(" e mais {0}", l.Count - 4) : "");
            var partes = new List<string>();
            if (mudados.Count > 0) partes.Add(L.F("{0} mudado(s): {1}", mudados.Count, Lista(mudados)));
            if (novos.Count > 0) partes.Add(L.F("{0} novo(s): {1}", novos.Count, Lista(novos)));
            if (apagados.Count > 0) partes.Add(L.F("{0} que sumiu(ram): {1}", apagados.Count, Lista(apagados)));
            return string.Join("\n", partes);
        }

        Window Detalhes(EstadoJogo inicial, bool modal = true)
        {
            var corpo = new StackPanel();
            Window w = null;
            var id = inicial.Id;

            async Task MontarDetalhes(EstadoJogo j)
            {
                corpo.Children.Clear();
                if (j == null) { corpo.Children.Add(Estilo.Txt(L.T("Esse jogo não existe na nuvem."), 13, Estilo.Vermelho)); return; }
                var n = j.Nuvem; var a = n?.Atual;

                // ---- cabeçalho e estado ----
                var cab = new DockPanel();
                var (ic, cor, st, gira) = Selo(j);
                var selo = Estilo.Selo(ic, cor, st, gira); DockPanel.SetDock(selo, Dock.Right); cab.Children.Add(selo);
                cab.Children.Add(Estilo.Txt(j.Nome, 20, Estilo.Texto, true));
                corpo.Children.Add(cab);
                corpo.Children.Add(Estilo.Caixa(Espaco(j.Id)));
                var est = new StackPanel();
                est.Children.Add(Estilo.Txt(L.T("Estado da sincronização"), 15, Estilo.Texto, true));
                est.Children.Add(Estilo.Txt(Motor.FalhaDe(j.Id) is { } f && j.Situacao is Situacao.Enviar or Situacao.Baixar ? f : j.Detalhe, 13, Estilo.Texto));
                if (a != null)
                {
                    var quem = a.NomeAparelho + (a.Aparelho == Ambiente.Estado.Aparelho ? " " + L.T("(este aparelho)") : "");
                    est.Children.Add(Estilo.Txt(L.F("Na nuvem: {0} em {1} arquivo(s).", Pastas.Tamanho(a.Arquivos.Sum(x => x.Tamanho)), a.Arquivos.Count), 13, Estilo.Fraco));
                    est.Children.Add(Estilo.Txt(L.F("Enviado por último por {0}, {1} ({2})", quem, L.Ha(a.QuandoUtc), L.Data(a.QuandoUtc.ToLocalTime()))
                        + (string.IsNullOrEmpty(a.Motivo) ? "" : " · " + TextoMotivo(a.Motivo)) + " · " + (a.Automatico ? L.T("automático") : L.T("manual")), 13, Estilo.Fraco));
                }
                if (j.Local != null && j.Retrato?.Erro == null && j.Local.BaseArquivos != null && j.Situacao is Situacao.Enviar or Situacao.Conflito or Situacao.Juntar or Situacao.Estranho)
                    est.Children.Add(Estilo.Txt(L.T("O que mudou neste aparelho desde a última sincronização:") + "\n" + ResumoDiferenca(j.Local.BaseArquivos, j.Retrato.Arquivos), 12, Estilo.Fraco));
                var botoes = new List<UIElement>();
                if (j.Local != null && j.Situacao is not (Situacao.Conflito or Situacao.Erro or Situacao.PastaVazia or Situacao.Estranho))
                    botoes.Add(Estilo.Botao(L.T("Sincronizar agora"), async () => { await Sincronizar(j.Id, j.Nome, Escolha.Auto); await Recarregar(); }, j.Situacao is Situacao.Enviar or Situacao.Baixar or Situacao.Juntar));
                botoes.Add(Estilo.Botao("⟳ " + L.T("Conferir de novo"), () => _ = Recarregar()));
                if (j.Local != null) botoes.Add(Estilo.Botao("📂 " + L.T("Abrir pasta"), () => AbrirPasta(j.Local.Pasta)));
                botoes.Add(Estilo.Botao(L.T("Opções…"), () => { w.Close(); Opcoes(j); }));
                est.Children.Add(Estilo.Linha(botoes.ToArray()));
                var ce = Estilo.Caixa(est); ce.Margin = new Thickness(0, 10, 0, 10); corpo.Children.Add(ce);

                // ---- pasta em cada aparelho ----
                var aps = new StackPanel();
                aps.Children.Add(Estilo.Txt(L.T("Pasta em cada aparelho"), 15, Estilo.Texto, true));
                aps.Children.Add(Estilo.Txt(L.T("Dá para anotar daqui a pasta deste jogo nos outros aparelhos (até num que ainda não usa o GameModeSync, pelo nome). Quando o GameModeSync abrir lá, o jogo já aparece com a pasta pronta para ligar. Pode usar %APPDATA% e afins."), 12, Estilo.Fraco));
                corpo.Children.Add(Estilo.Caixa(aps));
                var carregando = Estilo.Txt(L.T("Lendo a nuvem…"), 12, Estilo.Fraco); aps.Children.Add(carregando);
                List<AparelhoInfo> aparelhos = new(); List<LocalAparelho> locais = new();
                try { aparelhos = await Motor.AparelhosAsync(); locais = await Motor.LocaisAsync(j.Id); } catch (Exception ex) { carregando.Text = L.F("Não consegui ler a nuvem: {0}", ex.Message); }
                aps.Children.Remove(carregando);
                var este = Ambiente.Estado.Aparelho;
                // este aparelho primeiro
                var linhaEste = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
                var bEste = Estilo.Botao(j.Local != null ? L.T("Trocar pasta…") : L.T("Ligar…"), () => { w.Close(); Ligar(j, j.Local?.Pasta ?? j.Sugestao); });
                DockPanel.SetDock(bEste, Dock.Right); linhaEste.Children.Add(bEste);
                linhaEste.Children.Add(Estilo.Txt(Ambiente.Estado.NomeAparelho + " " + L.T("(este aparelho)") + "\n" + (j.Local?.Pasta ?? L.T("não ligado")), 13, Estilo.Texto));
                aps.Children.Add(linhaEste);
                // os outros aparelhos que já usaram esta nuvem + os anotados pelo nome
                var linhas = aparelhos.Where(x => x.Id != este).Select(x => (id: x.Id, nome: x.Nome ?? x.Id, local: locais.FirstOrDefault(l => l.Aparelho == x.Id))).ToList();
                foreach (var l in locais.Where(l => l.Aparelho != null && l.Aparelho != este && !linhas.Any(x => x.id == l.Aparelho))) linhas.Add((l.Aparelho, l.NomeAparelho ?? l.Aparelho, l));
                foreach (var l in locais.Where(l => l.Aparelho == null && l.Sugestao)) linhas.Add((null, l.NomeAparelho, l));
                foreach (var (apId, nome, local) in linhas)
                {
                    var bloco = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                    var ligadoLa = local != null && !local.Sugestao;
                    bloco.Children.Add(Estilo.Txt(nome + (apId == null ? " " + L.T("(ainda não usa o GameModeSync)") : "") + (ligadoLa ? "  ✔ " + L.T("ligado lá") : local?.Sugestao == true ? "  · " + L.F("anotada por {0}", local.DefinidaPor) : ""), 13, Estilo.Texto, true));
                    if (ligadoLa) { bloco.Children.Add(Estilo.Txt(local.Pasta, 12, Estilo.Fraco)); aps.Children.Add(bloco); continue; }
                    var campo = Estilo.Campo(local?.Pasta ?? ""); campo.Width = 520; campo.Margin = new Thickness(0, 4, 8, 6);
                    var salvar = Estilo.Botao(L.T("Salvar"), async () =>
                    {
                        var erro = await Motor.AnotarPastaDeOutroAsync(j.Id, apId, nome, campo.Text);
                        if (erro != null) Estilo.Avisar(w, j.Nome, erro, true); else await Recarregar();
                    });
                    bloco.Children.Add(Estilo.Linha(campo, salvar));
                    aps.Children.Add(bloco);
                }
                var novo = new StackPanel { Margin = new Thickness(0, 12, 0, 0) };
                novo.Children.Add(Estilo.Txt("+ " + L.T("Aparelho que ainda não usa o GameModeSync (ex.: steamdeck, celular):"), 13, Estilo.Texto, true));
                var nomeNovo = Estilo.Campo(""); nomeNovo.Width = 160; nomeNovo.Margin = new Thickness(0, 4, 8, 6); nomeNovo.ToolTip = L.T("Nome do aparelho");
                var pastaNova = Estilo.Campo(""); pastaNova.Width = 352; pastaNova.Margin = new Thickness(0, 4, 8, 6); pastaNova.ToolTip = L.T("Pasta de saves lá");
                novo.Children.Add(Estilo.Linha(nomeNovo, pastaNova, Estilo.Botao(L.T("Anotar"), async () =>
                {
                    if (aparelhos.Any(x => string.Equals(x.Nome?.Trim(), nomeNovo.Text.Trim(), StringComparison.OrdinalIgnoreCase)))
                    { Estilo.Avisar(w, j.Nome, L.T("Esse aparelho já aparece na lista acima: use o campo dele."), true); return; }
                    var erro = await Motor.AnotarPastaDeOutroAsync(j.Id, null, nomeNovo.Text, pastaNova.Text);
                    if (erro != null) Estilo.Avisar(w, j.Nome, erro, true); else await Recarregar();
                })));
                aps.Children.Add(novo);

                // ---- versões na nuvem ----
                if (n?.Atual != null)
                {
                    var vs = new StackPanel();
                    vs.Children.Add(Estilo.Txt(L.T("Versões na nuvem"), 15, Estilo.Texto, true));
                    vs.Children.Add(Estilo.Txt(L.F("A nuvem guarda as últimas {0}; as marcadas com ★ \"guardar para sempre\" não entram na conta e nunca saem sozinhas (até {1}).", Motor.VersoesGuardadas, Motor.ParaSempreMaximo), 12, Estilo.Fraco));
                    var todas = new[] { n.Atual }.Concat(n.Anteriores).ToList();
                    for (int i = 0; i < todas.Count; i++)
                    {
                        var v = todas[i]; var anterior = i + 1 < todas.Count ? todas[i + 1] : null;
                        var bloco = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
                        bloco.Children.Add(Estilo.Txt((v == n.Atual ? L.T("Atual") + " · " : "") + (v.ParaSempre ? "★ " : "") +
                            L.F("Versão {0} · {1} · {2} · {3} arquivo(s), {4}", v.Numero, L.Data(v.QuandoUtc.ToLocalTime()), v.NomeAparelho, v.Arquivos.Count, Pastas.Tamanho(v.Arquivos.Sum(x => x.Tamanho)))
                            + (v.EmBranco ? " · " + L.T("em branco") : ""), 13, Estilo.Texto, v == n.Atual));
                        MostrarPokemon(bloco,n,v);
                        var sub = (string.IsNullOrEmpty(v.Motivo) ? "" : TextoMotivo(v.Motivo) + " · ") + (v.Automatico ? L.T("automático") : L.T("manual"));
                        bloco.Children.Add(Estilo.Txt(sub, 12, Estilo.Fraco));
                        if (!string.IsNullOrEmpty(v.Nota)) bloco.Children.Add(Estilo.Txt("📝 " + v.Nota, 13, Estilo.Azul));
                        var difTexto = Estilo.Txt("", 12, Estilo.Fraco); difTexto.Visibility = Visibility.Collapsed;
                        var bs = new List<UIElement>();
                        if (anterior != null) bs.Add(Estilo.Botao(L.T("O que mudou"), () =>
                        {
                            difTexto.Text = L.F("Da versão {0} para a {1}:", anterior.Numero, v.Numero) + "\n" + ResumoDiferenca(anterior.Arquivos, v.Arquivos);
                            difTexto.Visibility = difTexto.Visibility == Visibility.Visible ? Visibility.Collapsed : Visibility.Visible;
                        }));
                        bs.Add(Estilo.Botao(v.ParaSempre ? L.T("Tirar do \"para sempre\"") : "★ " + L.T("Guardar para sempre"), async () =>
                        {
                            var erro = await Motor.MarcarVersaoAsync(j.Id, v.Numero, paraSempre: !v.ParaSempre);
                            if (erro != null) Estilo.Avisar(w, j.Nome, erro, true); else await Recarregar();
                        }));
                        bs.Add(Estilo.Botao("📝 " + L.T("Nota…"), async () =>
                        {
                            var nota = PedirTexto(w, L.F("Nota da versão {0}", v.Numero), L.T("Ex.: \"antes do chefe final\" (até 200 letras; vazio apaga a nota):"), v.Nota ?? "");
                            if (nota == null) return;
                            var erro = await Motor.MarcarVersaoAsync(j.Id, v.Numero, nota: nota);
                            if (erro != null) Estilo.Avisar(w, j.Nome, erro, true); else await Recarregar();
                        }));
                        if (v != n.Atual && j.Local != null) bs.Add(Estilo.Botao(L.T("Voltar para esta"), async () =>
                        {
                            if (!Estilo.Perguntar(w, n.Nome, L.F("Voltar para a versão {0} ({1}, de {2})?\n\nO save atual deste aparelho vai para as cópias de segurança e a versão {0} vira a mais nova em todos os aparelhos.", v.Numero, L.Data(v.QuandoUtc.ToLocalTime()), v.NomeAparelho))) return;
                            if (!_ocupados.Add(j.Id)) return;
                            try { var r = await Motor.RestaurarAsync(j.Id, v.Numero); Estilo.Avisar(w, n.Nome, r.Mensagem, !r.Ok); }
                            finally { _ocupados.Remove(j.Id); }
                            await Recarregar();
                        }));
                        bloco.Children.Add(Estilo.Linha(bs.ToArray()));
                        bloco.Children.Add(difTexto);
                        vs.Children.Add(bloco);
                    }
                    corpo.Children.Add(Estilo.Caixa(vs));
                }

                // ---- cópias de segurança deste aparelho ----
                if (j.Local != null)
                {
                    var cs = new StackPanel();
                    cs.Children.Add(Estilo.Txt(L.T("Cópias de segurança neste aparelho"), 15, Estilo.Texto, true));
                    var copias = Motor.CopiasLocais(j.Id);
                    cs.Children.Add(Estilo.Txt(copias.Count == 0 ? L.T("Nenhuma ainda: o GameModeSync faz uma cópia antes de trocar o save deste aparelho.")
                        : L.F("Este jogo tem {0} cópia(s) que dá para voltar. Voltar uma cópia sobrescreve o save deste aparelho (antes guardando o de agora) e envia como a versão mais nova.", copias.Count), 12, Estilo.Fraco));
                    foreach (var c in copias)
                    {
                        var r = Pastas.Olhar(c.Pasta);
                        var linha = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
                        var bv = Estilo.Botao(L.T("Voltar esta cópia"), async () =>
                        {
                            if (!Estilo.Perguntar(w, j.Nome, L.F("Voltar a cópia de {0} ({1})?\n\nO save de agora deste aparelho é guardado numa cópia nova antes, e a cópia escolhida vai para a nuvem como versão nova.", L.Data(c.Quando), TextoMotivo(c.Motivo)))) return;
                            if (!_ocupados.Add(j.Id)) return;
                            try { var res = await Motor.VoltarCopiaAsync(j.Id, c.Pasta); Estilo.Avisar(w, j.Nome, res.Mensagem, !res.Ok); }
                            finally { _ocupados.Remove(j.Id); }
                            await Recarregar();
                        });
                        var ba = Estilo.Botao("📂", () => AbrirPasta(c.Pasta));
                        DockPanel.SetDock(bv, Dock.Right); DockPanel.SetDock(ba, Dock.Right);
                        linha.Children.Add(bv); linha.Children.Add(ba);
                        linha.Children.Add(Estilo.Txt(L.Data(c.Quando) + " · " + TextoMotivo(c.Motivo) + " · " + (r.Erro ?? L.F("{0} arquivo(s), {1}", r.Arquivos.Count, Pastas.Tamanho(r.Bytes))), 13, Estilo.Texto));
                        cs.Children.Add(linha);
                    }
                    corpo.Children.Add(Estilo.Caixa(cs));
                }

                // ---- histórico deste aparelho ----
                var hs = new StackPanel();
                hs.Children.Add(Estilo.Txt(L.T("Histórico neste aparelho"), 15, Estilo.Texto, true));
                var hist = Ambiente.Historico(j.Id).Take(40).ToList();
                if (hist.Count == 0) hs.Children.Add(Estilo.Txt(L.T("Nada ainda."), 12, Estilo.Fraco));
                var grade = new Grid { Margin = new Thickness(0, 6, 0, 0) };
                foreach (var larg in new[] { 120, 100, 100, 1 }) grade.ColumnDefinitions.Add(new ColumnDefinition { Width = larg == 1 ? new GridLength(1, GridUnitType.Star) : new GridLength(larg) });
                int linhaN = 0;
                void Celula(string t, int col, Brush c, bool negrito = false) { var tb = Estilo.Txt(t, 12, c, negrito); tb.Margin = new Thickness(0, 3, 8, 3); Grid.SetRow(tb, linhaN); Grid.SetColumn(tb, col); grade.Children.Add(tb); }
                if (hist.Count > 0)
                {
                    grade.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    Celula(L.T("Tipo"), 0, Estilo.Fraco, true); Celula(L.T("Automático?"), 1, Estilo.Fraco, true); Celula(L.T("Quando"), 2, Estilo.Fraco, true); Celula(L.T("Detalhes"), 3, Estilo.Fraco, true);
                }
                foreach (var h in hist)
                {
                    linhaN++; grade.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    Celula(h.Tipo == "enviado" ? "⬆ " + L.T("Enviado") : "⬇ " + L.T("Baixado"), 0, h.Tipo == "enviado" ? Estilo.Azul : Estilo.Verde, true);
                    Celula(h.Automatico ? "✓" : "—", 1, Estilo.Texto);
                    Celula(L.Ha(h.QuandoUtc), 2, Estilo.Texto);
                    Celula(L.F("versão {0} · de {1} · {2} arquivo(s), {3}", h.Versao, h.DeQuem, h.Arquivos, Pastas.Tamanho(h.Bytes)) + (string.IsNullOrEmpty(h.Motivo) ? "" : " · " + TextoMotivo(h.Motivo)) + " · " + L.Data(h.QuandoUtc.ToLocalTime()), 3, Estilo.Fraco);
                }
                hs.Children.Add(grade);
                corpo.Children.Add(Estilo.Caixa(hs));
                corpo.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Fechar"), () => w.Close())));
            }

            async Task Recarregar()
            {
                EstadoJogo j = null;
                try { j = (await Motor.VerTodosAsync(semCache: true)).FirstOrDefault(x => x.Id == id); } catch (Exception ex) { Estilo.Avisar(w, inicial.Nome, L.F("Não consegui ler a nuvem: {0}", ex.Message), true); }
                await MontarDetalhes(j ?? inicial);
                _ = Atualizar();
            }

            w = Estilo.Janela(Dono, L.F("Detalhes de {0}", inicial.Nome), corpo, 860);
            w.Loaded += async (_, _) => await MontarDetalhes(inicial);
            if (modal) w.ShowDialog(); else w.Show();
            return w;
        }

        /// <summary>Pergunta um texto numa janelinha (null = cancelou).</summary>
        static string PedirTexto(Window dono, string titulo, string pergunta, string inicial)
        {
            var p = new StackPanel();
            p.Children.Add(Estilo.Txt(pergunta, 13));
            var campo = Estilo.Campo(inicial);
            p.Children.Add(campo);
            string r = null; Window w = null;
            p.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Salvar"), () => { r = campo.Text; w.Close(); }, true), Estilo.Botao(L.T("Cancelar"), () => w.Close())));
            w = Estilo.Janela(dono, titulo, p, 480);
            w.ShowDialog();
            return r;
        }

        // =============================== PROCURAR JOGOS NESTE PC ===============================
        void ProcurarJogos() => AbrirProcura(true);

        /// <summary>
        /// "Procurar jogos neste PC": emuladores, jogos da Steam e jogos de PC (banco Ludusavi). Cada um com "Adicionar"
        /// (ou "Ligar", se já está na nuvem). Jogo com Steam Cloud ligado pergunta antes. modal = false só para as fotos de teste.
        /// </summary>
        Window AbrirProcura(bool modal)
        {
            if (Motor == null) { if (modal) EscolherNuvem(); if (Motor == null) return null; }
            var p = new StackPanel();
            Window w = null;
            p.Children.Add(Estilo.Txt(L.T("Procurar jogos neste PC"), 18, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt("\n" + L.T("O GameModeSync procura as pastas de saves dos emuladores, dos jogos da Steam e de milhares de jogos de PC. Nada é adicionado sem você clicar."), 13, Estilo.Fraco));
            var credito = Estilo.Txt(L.T("Pastas dos jogos de PC: banco aberto Ludusavi Manifest, de Matthew T. Kennerly (mtkennerly), licença MIT. Na primeira vez ele é baixado do GitHub (cerca de 18 MB)."), 12, Estilo.Fraco);
            credito.Margin = new Thickness(0, 6, 0, 0);
            p.Children.Add(credito);
            var filtro = Estilo.Campo(); filtro.Margin = new Thickness(0, 10, 0, 4); filtro.ToolTip = L.T("Filtrar pelo nome");
            p.Children.Add(Estilo.Txt("\n" + L.T("Filtrar pelo nome:"), 13));
            p.Children.Add(filtro);
            var estado = Estilo.Selo("", Estilo.Azul, L.T("Procurando…"), true);
            p.Children.Add(estado);
            var lista = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            p.Children.Add(lista);
            p.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Fechar"), () => w.Close())));
            var cts = new System.Threading.CancellationTokenSource();
            List<Achado> achados = null;
            var adicionados = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Mostrar()
            {
                lista.Children.Clear();
                if (achados == null) return;
                var f = filtro.Text.Trim();
                var vistos = achados.Where(a => f.Length == 0 || a.Nome.Contains(f, StringComparison.CurrentCultureIgnoreCase)).ToList();
                foreach (var (tipo, titulo) in new[] { ("emulador", L.T("Emuladores")), ("steam", L.T("Jogos da Steam")), ("pc", L.T("Outros jogos de PC")) })
                {
                    var grupo = vistos.Where(a => a.Tipo == tipo).ToList();
                    if (grupo.Count == 0) continue;
                    var t = Estilo.Txt(titulo + $" ({grupo.Count})", 15, Estilo.Texto, true); t.Margin = new Thickness(0, 8, 0, 6);
                    lista.Children.Add(t);
                    foreach (var a in grupo) lista.Children.Add(LinhaAchado(a));
                }
                if (vistos.Count == 0) lista.Children.Add(Estilo.Txt(L.T("Nada encontrado."), 13, Estilo.Fraco));
            }

            UIElement LinhaAchado(Achado a)
            {
                var c = new DockPanel();
                var info = new StackPanel();
                info.Children.Add(Estilo.Txt(a.Nome, 14, Estilo.Texto, true));
                info.Children.Add(Estilo.Txt(a.Pasta, 12, Estilo.Fraco));
                var r = a.Retrato;
                info.Children.Add(Estilo.Txt(r == null || r.Vazia ? L.T("(vazia)") : L.F("{0} arquivo(s), {1}", r.Arquivos.Count, Pastas.Tamanho(r.Bytes)) + (r.MaisNovoUtc is { } d ? ", " + L.F("mudou em {0}", L.Data(d.ToLocalTime())) : ""), 12, Estilo.Fraco));
                if (a.SteamCloud) info.Children.Add(Estilo.Txt("⚠ " + L.T("Steam Cloud ligado neste jogo: usar junto com o GameModeSync pode dar conflito."), 12, Estilo.Amarelo));

                var jaAqui = adicionados.Contains(a.Pasta) || Ambiente.Estado.Jogos.Any(j => MesmaOuDentro(a.Pasta, j.Pasta) || MesmaOuDentro(j.Pasta, a.Pasta));
                UIElement acao;
                if (jaAqui) acao = Estilo.Selo(ICerto, Estilo.Verde, L.T("Já está no GameModeSync"));
                else
                {
                    var naNuvem = _ultimos?.FirstOrDefault(j => j.Local == null && j.Nuvem != null && string.Equals(j.Nome, a.Nome, StringComparison.CurrentCultureIgnoreCase));
                    acao = naNuvem != null
                        ? Estilo.Botao(L.T("Ligar ao da nuvem"), () => _ = AdicionarAchado(a, naNuvem, w, Mostrar, adicionados), true)
                        : Estilo.Botao(L.T("Adicionar"), () => _ = AdicionarAchado(a, null, w, Mostrar, adicionados), true);
                }
                if (acao is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Top;
                DockPanel.SetDock(acao, Dock.Right); c.Children.Add(acao);
                c.Children.Add(info);
                return Estilo.Caixa(c, 8);
            }

            var espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
            espera.Tick += (_, _) => { espera.Stop(); Mostrar(); };
            filtro.TextChanged += (_, _) => { espera.Stop(); espera.Start(); };

            async Task Rodar()
            {
                void Status(string s) => Dispatcher.BeginInvoke(() => { if (estado is StackPanel sp && sp.Children.Count > 1 && sp.Children[1] is TextBlock tb) tb.Text = s; });
                try
                {
                    Status(L.T("Baixando o banco de jogos (Ludusavi)…"));
                    var (arq, erro) = await Ludusavi.BaixarAsync(Ambiente.Pasta, Http, false, cts.Token);
                    if (erro != null) Ambiente.Registro.Erro(erro);
                    var raizes = Raizes.Atuais();
                    var progresso = new Progress<string>(Status);
                    achados = await Task.Run(() =>
                    {
                        List<Ludusavi.Jogo> banco = null;
                        if (arq != null) { ((IProgress<string>)progresso).Report(L.T("Lendo o banco de jogos…")); banco = Ludusavi.Ler(arq); }
                        return Detector.Procurar(raizes, banco, progresso, cts.Token);
                    }, cts.Token);
                    Ambiente.Mudar(s => { s.UltimaProcuraUtc = DateTime.UtcNow; s.AchadosNaUltimaProcura = achados.Count; });
                    Ambiente.Registro.Info(L.F("Procura de jogos neste PC: achou {0}.", achados.Count) + (erro != null ? " " + L.T("(sem o banco Ludusavi: só emuladores e Steam)") : ""));
                    var novo = Estilo.Selo(ICerto, Estilo.Verde, L.F("Achou {0}.", achados.Count) + (erro != null ? " " + erro : ""));
                    var i = p.Children.IndexOf(estado); p.Children.RemoveAt(i); p.Children.Insert(i, novo); estado = novo;
                    Mostrar();
                }
                catch (OperationCanceledException) { }
                catch (Exception ex)
                {
                    var novo = Estilo.Selo(IErro, Estilo.Vermelho, L.F("Não consegui procurar: {0}", ex.Message));
                    var i = p.Children.IndexOf(estado); p.Children.RemoveAt(i); p.Children.Insert(i, novo); estado = novo;
                }
            }

            w = Estilo.Janela(Dono, L.T("Procurar jogos neste PC"), p, 760);
            w.Closed += (_, _) => { cts.Cancel(); _ = Atualizar(); };
            w.Loaded += (_, _) => _ = Rodar();
            if (modal) w.ShowDialog(); else w.Show();
            return w;
        }

        static bool MesmaOuDentro(string a, string b) =>
            Path.TrimEndingDirectorySeparator(a).Equals(Path.TrimEndingDirectorySeparator(b), StringComparison.OrdinalIgnoreCase)
            || a.StartsWith(Path.TrimEndingDirectorySeparator(b) + "\\", StringComparison.OrdinalIgnoreCase);

        async Task AdicionarAchado(Achado a, EstadoJogo naNuvem, Window w, Action mostrar, HashSet<string> adicionados)
        {
            if (a.SteamCloud && !Estilo.Perguntar(w, a.Nome, L.F("Pode dar conflito, porque o Steam Cloud está ativo neste jogo.\n\nA Steam e o GameModeSync vão cuidar do mesmo save. Se um aparelho estiver desatualizado, os dois podem trocar o save ao mesmo tempo. O mais seguro é desligar o Steam Cloud deste jogo na Steam (Propriedades → Geral) ou usar só um dos dois.\n\nAdicionar \"{0}\" mesmo assim?", a.Nome))) return;
            string erro;
            if (naNuvem != null)
            {
                if (!Estilo.Perguntar(w, a.Nome, L.F("\"{0}\" já está na nuvem (veio de outro aparelho). Ligar a esta pasta?\n{1}\n\nSe o save daqui for diferente do da nuvem, eu pergunto qual fica (nada é apagado).", a.Nome, a.Pasta))) return;
                erro = await Motor.LigarAsync(naNuvem.Id, a.Pasta, a.Processos);
                if (erro == null) { adicionados.Add(a.Pasta); mostrar(); var est = (await Motor.VerTodosAsync(semCache: true)).FirstOrDefault(x => x.Id == naNuvem.Id); if (est?.Situacao is Situacao.Baixar or Situacao.Enviar) await Sincronizar(naNuvem.Id, a.Nome, Escolha.Auto); }
            }
            else
            {
                string id;
                (id, erro) = await Motor.CriarJogoAsync(a.Nome, a.Pasta, a.Processos);
                if (erro == null) { adicionados.Add(a.Pasta); mostrar(); await Sincronizar(id, a.Nome, Escolha.Auto); }
            }
            if (erro != null) Estilo.Avisar(w, a.Nome, erro, true);
            else mostrar();
        }

        /// <summary>
        /// Campo de pasta onde dá para COLAR o caminho (aspas, %APPDATA% e barra no fim são arrumados) ou escolher com o
        /// botão. Embaixo mostra na hora o que tem na pasta ou o que está errado. valor() devolve o caminho arrumado.
        /// </summary>
        (UIElement tudo, Func<string> valor, Action<Action<string>> aoMudar) CampoDePasta(Func<Window> janela, string titulo, string inicial = "")
        {
            var campo = Estilo.Campo(inicial);
            var info = Estilo.Txt("", 12, Estilo.Fraco);
            Action<string> mudou = null;
            void Conferir()
            {
                var c = Pastas.Limpar(campo.Text);
                if (c.Length == 0) { info.Text = L.T("Cole aqui o caminho da pasta (ex.: %APPDATA%\\Cemu\\mlc01\\usr\\save) ou use \"Escolher pasta…\"."); info.Foreground = Estilo.Fraco; }
                else
                {
                    var proib = Pastas.Proibida(c);
                    var r = proib == null ? Pastas.Olhar(c) : null;
                    var erro = proib ?? r.Erro;
                    info.Foreground = erro != null ? Estilo.Vermelho : r.EmBranco ? Estilo.Amarelo : Estilo.Verde;
                    info.Text = erro != null ? "✖ " + erro
                        : (c != campo.Text.Trim() ? L.F("Caminho: {0}", c) + "\n" : "") + (r.Vazia ? "✔ " + L.T("A pasta existe e está vazia.")
                        : "✔ " + L.F("{0} arquivo(s), {1}", r.Arquivos.Count, Pastas.Tamanho(r.Bytes)) + (r.EmBranco ? " — ⚠ " + L.T("todos em branco (sem dado nenhum)") : ""));
                }
                mudou?.Invoke(c);
            }
            var espera = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            espera.Tick += (_, _) => { espera.Stop(); Conferir(); };
            campo.TextChanged += (_, _) => { espera.Stop(); espera.Start(); };
            var escolher = Estilo.Botao("📂 " + L.T("Escolher pasta…"), () =>
            {
                var atual = Pastas.Limpar(campo.Text);
                var esc = EscolherPasta(janela(), titulo, Directory.Exists(atual) ? atual : null);
                if (esc != null) campo.Text = esc;
            });
            var linha = new DockPanel();
            escolher.Margin = new Thickness(8, 4, 0, 10); escolher.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(escolher, Dock.Right); linha.Children.Add(escolher);
            linha.Children.Add(campo);
            var tudo = new StackPanel();
            tudo.Children.Add(linha); tudo.Children.Add(info);
            Conferir();
            return (tudo, () => Pastas.Limpar(campo.Text), f => { mudou = f; });
        }

        void AdicionarJogo()
        {
            if (Motor == null) { EscolherNuvem(); if (Motor == null) return; }
            var p = new StackPanel();
            Window w = null;
            p.Children.Add(Estilo.Txt(L.T("Adicionar jogo"), 18, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt("\n" + L.T("Um \"jogo\" é uma pasta de saves: pode ser de um jogo só ou de um emulador inteiro (ex.: a pasta saves do RetroArch).\nSe o jogo já está na nuvem (veio de outro aparelho), não crie de novo: use \"Ligar a uma pasta deste aparelho\" no cartão dele."), 13, Estilo.Fraco));
            p.Children.Add(Estilo.Linha(Estilo.Botao("🔍 " + L.T("Procurar no PC (emuladores, Steam e jogos de PC)…"), () => { w.Close(); ProcurarJogos(); })));
            p.Children.Add(Estilo.Txt("\n" + L.T("Nome:"), 13));
            var nome = Estilo.Campo();
            p.Children.Add(nome);
            p.Children.Add(Estilo.Txt(L.T("Pasta de saves:"), 13));
            var (campoPasta, pasta, aoMudar) = CampoDePasta(() => w, L.T("Pasta de saves do jogo ou do emulador"));
            bool nomeDigitado = false;
            nome.TextChanged += (_, _) => { if (nome.IsKeyboardFocused) nomeDigitado = true; };
            var procs = Estilo.Campo();
            bool procsDigitado = false;
            procs.TextChanged += (_, _) => { if (procs.IsKeyboardFocused) procsDigitado = true; };
            aoMudar(c =>
            {
                if (!nomeDigitado && c.Length > 0) nome.Text = Path.GetFileName(c);
                // o programa do emulador é descoberto sozinho (dá para trocar)
                if (!procsDigitado && c.Length > 0) procs.Text = string.Join(", ", Detector.ProcessosPara(c, Raizes.Atuais()));
            });
            p.Children.Add(campoPasta);
            p.Children.Add(Estilo.Txt("\n" + L.T("Programa do emulador ou do jogo (o GameModeSync descobre sozinho quando consegue; pode trocar). Com ele aberto o save não é trocado, e quando ele fecha o save é enviado na hora. Vários: separe por vírgula."), 12, Estilo.Fraco));
            p.Children.Add(procs);
            Button adicionar = null;
            adicionar = Estilo.Botao(L.T("Adicionar e enviar"), async () =>
            {
                if (!adicionar.IsEnabled) return;
                adicionar.IsEnabled = false;   // dois cliques seguidos não criam o jogo duas vezes
                var (id, erro) = await Motor.CriarJogoAsync(nome.Text, pasta(), procs.Text.Split(','));
                if (erro != null) { adicionar.IsEnabled = true; Estilo.Avisar(w, L.T("Adicionar jogo"), erro, true); return; }
                w.Close();
                await Sincronizar(id, nome.Text.Trim(), Escolha.Auto);
            }, true);
            p.Children.Add(Estilo.Linha(adicionar, Estilo.Botao(L.T("Cancelar"), () => w.Close())));
            w = Estilo.Janela(Dono, L.T("Adicionar jogo"), p, 620);
            w.ShowDialog();
        }

        void Ligar(EstadoJogo j, string inicial = null)
        {
            var p = new StackPanel();
            Window w = null;
            p.Children.Add(Estilo.Txt(L.F("Ligar \"{0}\" a uma pasta deste aparelho", j.Nome), 18, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt("\n" + L.T("Escolha (ou cole) a pasta de saves deste jogo NESTE aparelho. Se ela já tiver save diferente do da nuvem, eu pergunto qual fica (nada é apagado). Se estiver vazia, o da nuvem é baixado para ela."), 13, Estilo.Fraco));
            var (campoPasta, pasta, _) = CampoDePasta(() => w, L.F("Pasta de saves de \"{0}\" neste aparelho", j.Nome), string.IsNullOrEmpty(inicial) ? "" : Pastas.Limpar(inicial));
            p.Children.Add(new Border { Height = 8 });
            p.Children.Add(campoPasta);
            Button ligar = null;
            ligar = Estilo.Botao(L.T("Ligar"), async () =>
            {
                if (!ligar.IsEnabled) return;
                ligar.IsEnabled = false;
                var erro = await Motor.LigarAsync(j.Id, pasta());
                if (erro != null) { ligar.IsEnabled = true; Estilo.Avisar(w, j.Nome, erro, true); return; }
                w.Close();
                var est = (await Motor.VerTodosAsync(semCache: true)).FirstOrDefault(x => x.Id == j.Id);
                if (est?.Situacao is Situacao.Baixar or Situacao.Enviar) await Sincronizar(j.Id, j.Nome, Escolha.Auto);
                else await Atualizar();
            }, true);
            p.Children.Add(Estilo.Linha(ligar, Estilo.Botao(L.T("Cancelar"), () => w.Close())));
            w = Estilo.Janela(Dono, L.T("Ligar"), p, 620);
            w.ShowDialog();
        }

        void Versoes(EstadoJogo j)
        {
            var n = j.Nuvem;
            var p = new StackPanel();
            p.Children.Add(Estilo.Txt(L.F("Versões de {0}", n.Nome), 18, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt("\n" + L.F("A nuvem guarda as últimas {0}. Voltar para uma versão antiga faz uma cópia do save deste aparelho antes e envia a versão escolhida para todos os aparelhos como versão nova.", Motor.VersoesGuardadas), 13, Estilo.Fraco));
            Window w = null;
            foreach (var v in new[] { n.Atual }.Concat(n.Anteriores))
            {
                var linha = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
                if (v != n.Atual)
                {
                    var b = Estilo.Botao(L.T("Voltar para esta"), async () =>
                    {
                        if (!Estilo.Perguntar(w, n.Nome, L.F("Voltar para a versão {0} ({1}, de {2})?\n\nO save atual deste aparelho vai para as cópias de segurança e a versão {0} vira a mais nova em todos os aparelhos.", v.Numero, L.Data(v.QuandoUtc.ToLocalTime()), v.NomeAparelho))) return;
                        w.Close();
                        if (!_ocupados.Add(j.Id)) return;
                        await Atualizar();
                        try { var r = await Motor.RestaurarAsync(j.Id, v.Numero); Estilo.Avisar(Dono, n.Nome, r.Mensagem, !r.Ok); }
                        finally { _ocupados.Remove(j.Id); await Atualizar(); }
                    });
                    DockPanel.SetDock(b, Dock.Right); linha.Children.Add(b);
                }
                linha.Children.Add(Estilo.Txt((v == n.Atual ? "★ " : "") + L.F("Versão {0} · {1} · {2} · {3} arquivo(s), {4}", v.Numero, L.Data(v.QuandoUtc.ToLocalTime()), v.NomeAparelho, v.Arquivos.Count, Pastas.Tamanho(v.Arquivos.Sum(x => x.Tamanho))) + (v.EmBranco ? " · " + L.T("em branco") : ""), 13));
                p.Children.Add(linha);
                MostrarPokemon(p,n,v);
            }
            p.Children.Add(Estilo.Linha(Estilo.Botao(L.T("Fechar"), () => w.Close())));
            w = Estilo.Janela(Dono, L.T("Versões"), p, 680);
            FotoDialogo(w,"Versoes");
            w.ShowDialog();
        }

        async Task MenuPerfis(EstadoJogo j)
        {
            var motor = Motor;
            var p = new StackPanel();
            var nome = Estilo.Campo("");
            p.Children.Add(Estilo.Txt(L.T("Nome do save"),14));
            p.Children.Add(nome);
            Window w = null;
            async Task Executar(Func<Task<string>> acao,string pergunta=null)
            {
                w.Close();
                if (pergunta!=null && !Estilo.Perguntar(Dono,j.Nome,pergunta)) return;
                string erro;
                try { erro = await acao(); }
                catch(Exception ex) { erro=ex.Message; }
                if (erro!=null) Estilo.Avisar(Dono,j.Nome,erro,true);
                await Atualizar();
            }
            p.Children.Add(Estilo.Linha(
                Estilo.Botao(L.T("Copiar o atual"),()=>_ = Executar(async ()=>(await motor.CriarPerfilAsync(j.Id,nome.Text)).erro)),
                Estilo.Botao(L.T("Criar vazio"),()=>_ = Executar(async ()=>(await motor.CriarPerfilAsync(j.Id,nome.Text,false)).erro))));
            foreach (var perfil in j.Perfis)
            {
                var rotulo=GameModeSync.Motor.Rotulo(perfil);
                p.Children.Add(Estilo.Txt((perfil.Id==j.Id ? "✓ " : "")+rotulo,15));
                var acoes=new List<UIElement>();
                if (perfil.Id!=j.Id)
                    acoes.Add(Estilo.Botao(L.T("Trocar save"),()=>_ = Executar(async ()=>
                    {
                        var r=await motor.TrocarPerfilAsync(j.Id,perfil.Id);
                        return r.Ok ? null : r.Mensagem;
                    },L.F("Guardar o save atual e trocar para {0}?",rotulo))));
                if (perfil.PerfilDe!=null)
                {
                    acoes.Add(Estilo.Botao(L.T("Renomear"),()=>_ = Executar(()=>motor.RenomearPerfilAsync(perfil.Id,nome.Text))));
                    if (perfil.Id!=j.Id) acoes.Add(Estilo.Botao(L.T("Tirar"),()=>_ = Executar(()=>motor.TirarPerfilAsync(perfil.Id),L.F("Mover {0} para a lixeira da nuvem?",rotulo))));
                }
                p.Children.Add(Estilo.Linha(acoes.ToArray()));
            }
            w=Estilo.Janela(Dono,L.T("Saves deste jogo…"),p,560); FotoDialogo(w,"Perfis"); w.ShowDialog();
        }

        void Opcoes(EstadoJogo j)
        {
            var p = new StackPanel();
            p.Children.Add(Estilo.Txt(L.F("Opções de {0}", j.Nome), 18, Estilo.Texto, true));
            p.Children.Add(Estilo.Txt("\n" + L.T("Nome (vale para todos os aparelhos):"), 13));
            var nome = Estilo.Campo(j.Nuvem?.Nome ?? j.Nome); p.Children.Add(nome);
            var auto = Estilo.Marcar(L.T("Automático (vale para todos os aparelhos)"), j.Nuvem?.Automatico ?? true);
            p.Children.Add(auto);
            TextBox procs = null;
            var reducao = Estilo.Marcar(L.T("Não avisar quando o save diminuir"), j.Local?.IgnorarReducao == true);
            var states = Estilo.Marcar(L.T("Save states • sincronizar junto"),j.Local?.IgnorarStates!=true);
            if (j.Local != null) { p.Children.Add(reducao); p.Children.Add(states); }
            TextBox copiasJogo = null;
            string modo = j.Local?.Modo;
            if (j.Local != null)
            {
                p.Children.Add(Estilo.Txt(L.T("Programa do emulador neste aparelho (com ele aberto não troca o save; separe por vírgula):"), 13));
                procs = Estilo.Campo(string.Join(", ", j.Local.Processos ?? new())); p.Children.Add(procs);
                p.Children.Add(Estilo.Txt(L.F("Cópias de segurança deste jogo neste aparelho (1 a 50; vazio = o padrão, {0}):", Math.Clamp(Ambiente.Estado.CopiasPorJogo, 1, 50)), 13));
                copiasJogo = Estilo.Campo(j.Local.Copias?.ToString() ?? ""); copiasJogo.Width = 80; copiasJogo.HorizontalAlignment = HorizontalAlignment.Left; p.Children.Add(copiasJogo);
                p.Children.Add(Estilo.Txt(L.T("Como este aparelho sincroniza este jogo:"), 13));
                var modos = new WrapPanel { Margin = new Thickness(0, 6, 0, 4) };
                void MontarModos()
                {
                    modos.Children.Clear();
                    foreach (var (cod, nome) in new[] { ((string)null, L.T("Enviar e baixar (normal)")), ("soEnviar", L.T("Só enviar (backup deste aparelho)")), ("soBaixar", L.T("Só baixar (este aparelho só recebe)")) })
                        modos.Children.Add(Estilo.Opcao(nome, modo == cod, () => { modo = cod; MontarModos(); }));
                }
                MontarModos();
                p.Children.Add(modos);
                p.Children.Add(Estilo.Txt(L.T("Só enviar: nunca baixa (bom para guardar o save de um aparelho). Só baixar: nunca envia; antes de trocar, o save daqui vai para as cópias."), 12, Estilo.Fraco));
            }
            Window w = null;
            var botoes = new List<UIElement>
            {
                Estilo.Botao(L.T("Salvar"), async () =>
                {
                    if (j.Nuvem != null)
                    {
                        var erro = await Motor.AlterarAsync(j.Id, nome.Text, auto.IsChecked == true);
                        if (erro != null) { Estilo.Avisar(w, j.Nome, erro, true); return; }
                    }
                    int? copias = null;
                    if (copiasJogo != null && copiasJogo.Text.Trim().Length > 0)
                    {
                        if (!int.TryParse(copiasJogo.Text.Trim(), out var c) || c < 1 || c > 50) { Estilo.Avisar(w, j.Nome, L.T("Use um número de 1 a 50."), true); return; }
                        copias = c;
                    }
                    if (procs != null) Motor.TrocarProcessos(j.Id, procs.Text.Split(','));
                    if (j.Local != null) Ambiente.Mudar(s => { var x = s.Jogos.FirstOrDefault(y => y.Id == j.Id); if (x != null) { x.IgnorarReducao = reducao.IsChecked == true; x.IgnorarStates = states.IsChecked != true; } });
                    if (copiasJogo != null) Motor.TrocarCopias(j.Id, copias);
                    if (j.Local != null) Motor.TrocarModo(j.Id, modo);
                    w.Close(); await Atualizar();
                }, true),
            };
            if (j.Local != null)
                botoes.Add(Estilo.Botao(L.T("Soltar deste aparelho"), async () =>
                {
                    if (!Estilo.Perguntar(w, j.Nome, L.T("Soltar este jogo DESTE aparelho?\n\nNada é apagado: a pasta continua igual e a nuvem também. Só para de sincronizar aqui."))) return;
                    await Motor.DesligarAsync(j.Id); w.Close(); await Atualizar();
                }));
            botoes.Add(Estilo.Botao(L.T("Cancelar"), () => w.Close()));
            p.Children.Add(Estilo.Linha(botoes.ToArray()));
            if (j.Nuvem != null)
            {
                p.Children.Add(Estilo.Txt("\n" + L.T("Excluir da nuvem: o jogo sai da nuvem para TODOS os aparelhos e vai para a lixeira (no Google Drive dá para recuperar por 30 dias). Os saves nas pastas dos aparelhos NÃO são apagados."), 12, Estilo.Fraco));
                p.Children.Add(Estilo.Linha(Estilo.Botao("🗑 " + L.T("Excluir da nuvem…"), async () =>
                {
                    if (!Estilo.Perguntar(w, L.T("Excluir da nuvem"), L.F("Excluir \"{0}\" da nuvem?\n\n• Ele some da nuvem e de todos os aparelhos ({1} versão(ões) vão juntas para a lixeira).\n• Os saves nas pastas dos aparelhos continuam onde estão.\n• No Google Drive dá para recuperar pela lixeira por 30 dias.\n\nContinuar?",
                        j.Nome, j.Nuvem.Anteriores.Count + (j.Nuvem.Atual != null ? 1 : 0)))) return;
                    var erro = await Motor.ExcluirDaNuvemAsync(j.Id);
                    if (erro != null) { Estilo.Avisar(w, j.Nome, erro, true); return; }
                    w.Close(); await Atualizar();
                }, false, Estilo.Perigo)));
            }
            w = Estilo.Janela(Dono, L.T("Opções"), p);
            FotoDialogo(w,"Opcoes");
            w.ShowDialog();
        }

        /// <summary>
        /// SÓ PARA TESTE (variável GMS_FOTO): fotografa cada aba em PT-BR escuro, EN claro e ES escuro, por dentro do app
        /// (funciona até com a tela do PC bloqueada). O primeiro jogo aparece "Sincronizando…" para ver o selo girando.
        /// </summary>
        public async Task Fotografar(string pasta)
        {
            var (idiomaAntes, temaAntes) = (Ambiente.Estado.Idioma, Ambiente.Estado.Tema);
            Directory.CreateDirectory(pasta);
            var j = Ambiente.Estado.Jogos.FirstOrDefault();
            if (j != null) _ocupados.Add(j.Id);
            foreach (var (idi, tema) in new[] { ("pt", "escuro"), ("en", "claro"), ("es", "escuro") })
            {
                Ambiente.Mudar(s => { s.Idioma = idi; s.Tema = tema; });
                L.Usar(idi); Estilo.Aplicar(tema); MontarMotor(); Montar();
                foreach (var a in Enum.GetValues<Aba>())   // 0.13: todas as abas, inclusive 3DS, Switch, Cartão R4 e RetroArch
                {
                    AbrirAba(a);
                    await Task.Delay(400); await Atualizar(); await Task.Delay(1500);
                    UpdateLayout();
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(this);
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    using (var f = File.Create(Path.Combine(pasta, $"{idi}-{tema}-{(int)a}-{a}.png"))) png.Save(f);
                    if (a != Aba.Jogos && _conteudo.Child is ScrollViewer sv && sv.Content is FrameworkElement inteira)
                    {
                        // a página inteira (com o que fica abaixo da rolagem)
                        inteira.Measure(new Size(sv.ActualWidth, double.PositiveInfinity)); inteira.Arrange(new Rect(inteira.DesiredSize)); inteira.UpdateLayout();
                        var r2 = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Max(1, inteira.ActualWidth), (int)Math.Max(1, Math.Min(5000, inteira.ActualHeight)), 96, 96, PixelFormats.Pbgra32);
                        var fundo2 = new DrawingVisual();
                        using (var dc = fundo2.RenderOpen()) dc.DrawRectangle(Estilo.Fundo, null, new Rect(0, 0, inteira.ActualWidth, inteira.ActualHeight));
                        r2.Render(fundo2); r2.Render(inteira);
                        var png2 = new System.Windows.Media.Imaging.PngBitmapEncoder();
                        png2.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(r2));
                        using var f2 = File.Create(Path.Combine(pasta, $"{idi}-{tema}-{(int)a}-{a}-inteira.png"));
                        png2.Save(f2);
                    }
                }
                _fotoDialogo=Path.Combine(pasta,$"{idi}-{tema}-");
                try
                {
                    EscolherNuvem();
                    var jogo=Motor == null ? null : (await Motor.VerTodosAsync(semCache: true)).FirstOrDefault(x=>x.Nuvem?.Nome=="A · Platinum");
                    if (jogo!=null) { await MenuPerfis(jogo); Opcoes(jogo); Versoes(jogo); }
                }
                finally { _fotoDialogo=null; }
                if (Environment.GetEnvironmentVariable("GMS_FOTO_ABAS") == "1") continue;
                // a janela "Procurar jogos neste PC" (sem esperar clique; use GMS_RAIZES_TESTE e GMS_LUDUSAVI_TESTE)
                var jp = AbrirProcura(false);
                if (jp != null)
                {
                    await Task.Delay(15000);
                    var el = (FrameworkElement)jp.Content;
                    el.Measure(new Size(jp.ActualWidth, double.PositiveInfinity)); el.Arrange(new Rect(el.DesiredSize)); el.UpdateLayout();
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Max(1, el.ActualWidth), (int)Math.Max(1, Math.Min(2400, el.ActualHeight)), 96, 96, PixelFormats.Pbgra32);
                    var fundo = new DrawingVisual();
                    using (var dc = fundo.RenderOpen()) dc.DrawRectangle(Estilo.Fundo, null, new Rect(0, 0, el.ActualWidth, el.ActualHeight));
                    rtb.Render(fundo); rtb.Render(el);
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    using (var f = File.Create(Path.Combine(pasta, $"{idi}-{tema}-9-Procurar.png"))) png.Save(f);
                    jp.Close();
                }
                // a janela do cartão R4 (com GMS_R4_TESTE = pasta que faz o papel do microSD)
                var jr = JanelaR4(false);
                if (jr != null)
                {
                    await Task.Delay(8000);
                    var el = (FrameworkElement)jr.Content;
                    el.Measure(new Size(jr.ActualWidth, double.PositiveInfinity)); el.Arrange(new Rect(el.DesiredSize)); el.UpdateLayout();
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Max(1, el.ActualWidth), (int)Math.Max(1, Math.Min(2400, el.ActualHeight)), 96, 96, PixelFormats.Pbgra32);
                    var fundo = new DrawingVisual();
                    using (var dc = fundo.RenderOpen()) dc.DrawRectangle(Estilo.Fundo, null, new Rect(0, 0, el.ActualWidth, el.ActualHeight));
                    rtb.Render(fundo); rtb.Render(el);
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    using (var f = File.Create(Path.Combine(pasta, $"{idi}-{tema}-8-R4.png"))) png.Save(f);
                    jr.Close();
                }
                // a janela "Detalhes" do jogo em conflito (ou do primeiro)
                var js = _ultimos?.FirstOrDefault(x => x.Situacao == Situacao.Conflito) ?? _ultimos?.FirstOrDefault(x => x.Nuvem != null);
                if (js != null)
                {
                    var jd = Detalhes(js, false);
                    await Task.Delay(5000);
                    var el = (FrameworkElement)jd.Content;
                    var sv = el as ScrollViewer; var dentro = (FrameworkElement)(sv?.Content ?? el);
                    dentro.Measure(new Size(jd.ActualWidth, double.PositiveInfinity)); dentro.Arrange(new Rect(dentro.DesiredSize)); dentro.UpdateLayout();
                    var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Max(1, dentro.ActualWidth), (int)Math.Max(1, Math.Min(4000, dentro.ActualHeight)), 96, 96, PixelFormats.Pbgra32);
                    var fundo = new DrawingVisual();
                    using (var dc = fundo.RenderOpen()) dc.DrawRectangle(Estilo.Fundo, null, new Rect(0, 0, dentro.ActualWidth, dentro.ActualHeight));
                    rtb.Render(fundo); rtb.Render(dentro);
                    var png = new System.Windows.Media.Imaging.PngBitmapEncoder();
                    png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
                    using (var f = File.Create(Path.Combine(pasta, $"{idi}-{tema}-8-Detalhes.png"))) png.Save(f);
                    jd.Close();
                }
            }
            _ocupados.Clear();
            Ambiente.Mudar(s => { s.Idioma = idiomaAntes; s.Tema = temaAntes; });   // volta como estava
        }

        static void AbrirPasta(string pasta)
        {
            try { Directory.CreateDirectory(pasta); Process.Start(new ProcessStartInfo("explorer.exe", "\"" + pasta + "\"") { UseShellExecute = true }); } catch { }
        }

        static void AbrirSite(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); } catch { }
        }
    }
}
