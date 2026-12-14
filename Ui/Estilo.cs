// ======================================================================================================
//  ARQUIVO: GameModeSync/Ui/Estilo.cs
//  Cores (tema CLARO e ESCURO, sem roxo) e peças prontas das telas do GameModeSync (tudo em código, sem XAML):
//  textos, botões, cartões, campos, o "selo" redondo de situação de cada jogo, botões de escolha e janelas.
//  Aplicar(tema) troca as cores; quem usa as peças monta a tela de novo depois (PainelSync.Montar).
// ======================================================================================================
using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace GameModeSync.Ui
{
    public static class Estilo
    {
        public static bool Escuro { get; private set; } = true;
        public static Brush Fundo, Cartao, Borda, Texto, Fraco, Destaque, Neutro, CampoFundo, Verde, Amarelo, Vermelho, Azul, Perigo;
        public static readonly FontFamily Icones = new("Segoe Fluent Icons, Segoe MDL2 Assets");

        static Estilo() => Aplicar("escuro");

        /// <summary>"claro", "escuro" ou "auto" (segue o Windows).</summary>
        public static void Aplicar(string tema)
        {
            Escuro = tema switch { "claro" => false, "escuro" => true, _ => WindowsEscuro() };
            if (Escuro)
            {
                Fundo = Cor("#121418"); Cartao = Cor("#1B1E24"); Borda = Cor("#2B3038"); Texto = Cor("#E8EAED"); Fraco = Cor("#9AA2AD");
                Destaque = Cor("#0F9F8F"); Neutro = Cor("#2A2F37"); CampoFundo = Cor("#22262D");
                Verde = Cor("#34C77B"); Amarelo = Cor("#E8B23A"); Vermelho = Cor("#F06464"); Azul = Cor("#4C9DF5"); Perigo = Cor("#B83A3A");
            }
            else
            {
                Fundo = Cor("#F3F5F7"); Cartao = Cor("#FFFFFF"); Borda = Cor("#D8DDE3"); Texto = Cor("#1B1F24"); Fraco = Cor("#5E6875");
                Destaque = Cor("#0B857A"); Neutro = Cor("#E4E8EC"); CampoFundo = Cor("#FFFFFF");
                Verde = Cor("#16843F"); Amarelo = Cor("#A86A00"); Vermelho = Cor("#C42B2B"); Azul = Cor("#1D63C9"); Perigo = Cor("#C42B2B");
            }
        }

        /// <summary>O Windows está no modo escuro dos apps? (só lê o registro)</summary>
        public static bool WindowsEscuro()
        {
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return k?.GetValue("AppsUseLightTheme") is int v ? v == 0 : true;
            }
            catch { return true; }
        }

        public static Brush Cor(string hex) { var b = (Brush)new BrushConverter().ConvertFromString(hex); b.Freeze(); return b; }

        static Brush Suave(Brush b, byte alfa)
        {
            var c = ((SolidColorBrush)b).Color;
            var r = new SolidColorBrush(Color.FromArgb(alfa, c.R, c.G, c.B)); r.Freeze(); return r;
        }

        public static TextBlock Txt(string texto, double tamanho = 13, Brush cor = null, bool negrito = false) => new()
        {
            Text = texto, FontSize = tamanho, Foreground = cor ?? Texto, TextWrapping = TextWrapping.Wrap,
            FontWeight = negrito ? FontWeights.SemiBold : FontWeights.Normal,
        };

        public static Button Botao(string texto, Action clique, bool principal = false, Brush cor = null)
        {
            var b = new Button
            {
                Content = texto, Padding = new Thickness(12, 6, 12, 6), Margin = new Thickness(0, 0, 8, 6), Cursor = System.Windows.Input.Cursors.Hand,
                Foreground = principal || cor != null ? Brushes.White : Texto, Background = cor ?? (principal ? Destaque : Neutro), FontSize = 13,
            };
            b.Template = Modelo(6);
            if (clique != null) b.Click += (_, _) => clique();
            return b;
        }

        static ControlTemplate Modelo(double canto)
        {
            var modelo = new ControlTemplate(typeof(Button));
            var borda = new FrameworkElementFactory(typeof(Border));
            borda.SetValue(Border.CornerRadiusProperty, new CornerRadius(canto));
            borda.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            borda.SetBinding(Border.BorderBrushProperty, new System.Windows.Data.Binding("BorderBrush") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            borda.SetBinding(Border.BorderThicknessProperty, new System.Windows.Data.Binding("BorderThickness") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            borda.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var cp = new FrameworkElementFactory(typeof(ContentPresenter));
            cp.SetValue(ContentPresenter.HorizontalAlignmentProperty, HorizontalAlignment.Center);
            cp.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            borda.AppendChild(cp);
            modelo.VisualTree = borda;
            var gatilho = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            gatilho.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45));
            modelo.Triggers.Add(gatilho);
            var passar = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            passar.Setters.Add(new Setter(UIElement.OpacityProperty, 0.85));
            modelo.Triggers.Add(passar);
            return modelo;
        }

        /// <summary>Botão de uma escolha (idioma, tema...): o escolhido fica com a cor de destaque.</summary>
        public static Button Opcao(string texto, bool escolhido, Action clique)
        {
            var b = Botao(texto, clique);
            b.Background = escolhido ? Suave(Destaque, 60) : Neutro;
            b.BorderBrush = escolhido ? Destaque : Borda;
            b.BorderThickness = new Thickness(escolhido ? 2 : 1);
            b.FontWeight = escolhido ? FontWeights.SemiBold : FontWeights.Normal;
            return b;
        }

        /// <summary>Aba do topo (Jogos, Aparelhos...): sublinhada quando aberta.</summary>
        public static Button Aba(string texto, bool aberta, Action clique)
        {
            var b = new Button
            {
                Content = texto, Padding = new Thickness(14, 8, 14, 8), Margin = new Thickness(0, 0, 4, 0), Cursor = System.Windows.Input.Cursors.Hand,
                Background = Brushes.Transparent, Foreground = aberta ? Texto : Fraco, FontSize = 14, FontWeight = aberta ? FontWeights.SemiBold : FontWeights.Normal,
                BorderBrush = aberta ? Destaque : Brushes.Transparent, BorderThickness = new Thickness(0, 0, 0, 3),
            };
            b.Template = Modelo(0);
            b.Click += (_, _) => clique();
            return b;
        }

        public static Border Caixa(UIElement dentro, double margemBaixo = 10) => new()
        {
            Background = Cartao, BorderBrush = Borda, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(10),
            Padding = new Thickness(14), Margin = new Thickness(0, 0, 0, margemBaixo), Child = dentro,
        };

        public static TextBox Campo(string texto = "") => new()
        {
            Text = texto, Padding = new Thickness(6, 4, 6, 4), Background = CampoFundo, Foreground = Texto, BorderBrush = Borda,
            CaretBrush = Texto, FontSize = 13, Margin = new Thickness(0, 4, 0, 10),
        };

        public static CheckBox Marcar(string texto, bool marcado) => new() { Content = texto, IsChecked = marcado, Foreground = Texto, Margin = new Thickness(0, 8, 0, 8) };

        public static WrapPanel Linha(params UIElement[] itens)
        {
            var w = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
            foreach (var i in itens) if (i != null) w.Children.Add(i);
            return w;
        }

        /// <summary>Ícone da fonte de ícones do Windows (código, ex.: "" = ✔).</summary>
        public static TextBlock Icone(string codigo, double tamanho, Brush cor) => new()
        {
            Text = codigo, FontFamily = Icones, FontSize = tamanho, Foreground = cor,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };

        /// <summary>
        /// O SELO de situação: bolinha colorida com ícone + texto (nunca só cor). girando = ícone gira (sincronizando agora).
        /// </summary>
        public static FrameworkElement Selo(string icone, Brush cor, string texto, bool girando = false)
        {
            var ic = Icone(icone, 14, cor);
            if (girando)
            {
                var rot = new RotateTransform();
                ic.RenderTransform = rot; ic.RenderTransformOrigin = new Point(0.5, 0.5);
                rot.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0, 360, TimeSpan.FromSeconds(1.2)) { RepeatBehavior = RepeatBehavior.Forever });
            }
            var bola = new Border { Width = 28, Height = 28, CornerRadius = new CornerRadius(14), Background = Suave(cor, Escuro ? (byte)48 : (byte)36), Child = ic };
            var p = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            p.Children.Add(bola);
            p.Children.Add(new TextBlock { Text = texto, Foreground = cor, FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
            p.ToolTip = texto;
            return p;
        }

        /// <summary>Janela simples por cima da principal, com o conteúdo pedido.</summary>
        public static Window Janela(Window dono, string titulo, UIElement conteudo, double largura = 560)
        {
            var w = new Window
            {
                Title = titulo, Owner = dono, Width = largura, SizeToContent = SizeToContent.Height, MaxHeight = 760,
                WindowStartupLocation = dono != null ? WindowStartupLocation.CenterOwner : WindowStartupLocation.CenterScreen,
                Background = Fundo, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false,
                Content = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = new Border { Padding = new Thickness(18), Child = conteudo } },
            };
            w.SourceInitialized += (_, _) => BarraDeTitulo(w);
            return w;
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int atributo, ref int valor, int tamanho);

        /// <summary>Barra de título escura ou clara junto com o tema (Windows 10 20H1 em diante; nos outros não faz nada).</summary>
        public static void BarraDeTitulo(Window w)
        {
            try
            {
                var h = new WindowInteropHelper(w).Handle;
                if (h == IntPtr.Zero) return;
                int v = Escuro ? 1 : 0;
                DwmSetWindowAttribute(h, 20, ref v, sizeof(int));
            }
            catch { }
        }

        public static bool Perguntar(Window dono, string titulo, string texto) =>
            MessageBox.Show(dono, texto, titulo, MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

        public static void Avisar(Window dono, string titulo, string texto, bool problema = false) =>
            MessageBox.Show(dono, texto, titulo, MessageBoxButton.OK, problema ? MessageBoxImage.Warning : MessageBoxImage.Information);
    }
}
