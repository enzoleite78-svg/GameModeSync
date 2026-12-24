// ======================================================================================================
//  ARQUIVO: GameModeSync/App/Programa.cs
//  Começo do app separado do GameModeSync: a janela com a tela PainelSync (GameModeSync/Ui) e o ÍCONE PERTO DO RELÓGIO.
//  - Uma cópia por pasta de dados: abrir de novo só mostra a janela que já está aberta (escondida ou não).
//  - "--minimizado" (usado ao abrir com o Windows): começa só com o ícone perto do relógio.
//  - Fechar a janela: se a opção estiver ligada, ela só se esconde e o automático continua; "Sair" no ícone fecha de vez.
//  - "--sincronizar" (usado pelo GameModeLauncher): faz a vistoria geral sem abrir a janela. Com o app já aberto, quem
//    pede é o evento "GameModeSync.Sincronizar.<marca>"; o launcher usa o evento e só abre o programa se ele estiver fechado.
//  - "--trocar-pasta" (usado pelo GameModeLauncher): passa a pasta de um jogo para outro registro, sem abrir a janela. Com o
//    app já aberto, a segunda cópia deixa o pedido, avisa pelo evento "GameModeSync.Trocar.<marca>" e sai. Contrato em Core/PedidosTroca.cs.
//  - "--reaberto" (a 0.16.0 e anteriores abrem assim depois de se atualizar): espera a cópia antiga terminar de fechar.
//  - O Hospedeiro dá à tela: iniciar com o Windows (InicioWindows), notificações (balão do ícone) e Atualizar (Atualizador, pelo GameModeHub).
//  Dados: Ambiente.PastaPadrao() — a mesma pasta que o GameModeHub vai usar quando juntar. Teste em cópia separada:
//  pasta "data" ao lado do .exe (ou GMS_DADOS), GMS_RUN_TESTE=1 e GMS_VERSAO_TESTE. GMS_FOTO fotografa as telas e fecha.
// ======================================================================================================
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using GameModeSync.Ui;
using Forms = System.Windows.Forms;
using Desenho = System.Drawing;

namespace GameModeSync.App
{
    public static class Programa
    {
        public const string Versao = "0.16.2 beta";
        public static readonly Version VersaoNumero = new(0, 16, 2);
        /// <summary>
        /// A versão que os outros aparelhos conferem: quem tem uma mais velha PARA de sincronizar. Só sobe quando muda o que é
        /// gravado na nuvem, junto com Deck e Android. A 0.16.1 (botão Atualizar) e a 0.16.2 (--trocar-pasta) só mudaram o Windows, então continua 0.16.0.
        /// </summary>
        static readonly Version VersaoMotor = new(0, 16, 0);

        [STAThread]
        public static int Main(string[] args)
        {
            bool minimizado = args.Contains("--minimizado"), reaberto = args.Contains("--reaberto"), sincronizar = args.Contains("--sincronizar");
            var amb = new Ambiente(Ambiente.PastaPadrao(), "GameModeSync " + Versao);
            amb.VersaoApp = VersaoMotor;
            L.Usar(amb.Estado.Idioma);
            var marca = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(amb.Pasta.ToLowerInvariant())))[..16];

            // ---- pedido de troca do GameModeLauncher: nunca abre a janela ----
            bool trocar = args.Contains(PedidosTroca.Argumento);
            PedidoTroca troca = null;
            if (trocar)
            {
                minimizado = true;
                (var codigo, troca) = PedidosTroca.DaLinha(args);
                if (codigo == null) return 2;
                if (troca == null) { PedidosTroca.Responder(amb, codigo, new(FimTroca.Recusado, L.T("Pedido de troca inválido. Nada mudou."))); return 2; }
            }

            // ---- uma cópia só: a segunda chama a primeira e sai ----
            using var unico = new Mutex(false, "GameModeSync.Janela." + marca);
            using var chamar = new EventWaitHandle(false, EventResetMode.AutoReset, "GameModeSync.Mostrar." + marca);
            using var pedido = new EventWaitHandle(false, EventResetMode.AutoReset, "GameModeSync.Sincronizar." + marca);
            bool primeiro;
            try { primeiro = unico.WaitOne(reaberto ? 20000 : 0); } catch (AbandonedMutexException) { primeiro = true; }
            if (!primeiro)
            {
                if (trocar) return Repassar(amb, troca, marca);
                if (sincronizar) pedido.Set();
                if (!minimizado) chamar.Set();
                return 0;
            }

            using var trocas = new EventWaitHandle(false, EventResetMode.AutoReset, "GameModeSync.Trocar." + marca);
            PedidosTroca.Anunciar(amb, VersaoNumero);
            if (trocar) PedidosTroca.Deixar(amb, troca);
            trocas.Set();   // atende este e o que uma cópia fechada no meio tenha deixado

            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += (_, e) =>
            {
                amb.Registro.Erro(L.F("Erro na tela: {0}", e.Exception.Message));
                MessageBox.Show(L.T("Aconteceu um erro, mas os seus saves não foram mexidos:") + "\n\n" + e.Exception.Message, "GameModeSync", MessageBoxButton.OK, MessageBoxImage.Warning);
                e.Handled = true;
            };

            Window janela = null;
            PainelSync painel = null;
            Forms.NotifyIcon bandeja = null;
            bool saindo = false, avisouBandeja = false, fechada = false;
            var icone = Icone();

            void Mostrar()
            {
                if (janela.Visibility != Visibility.Visible) janela.Show();
                if (janela.WindowState == WindowState.Minimized) janela.WindowState = WindowState.Normal;
                janela.Activate();
                _ = painel.Atualizar();
            }
            void Sair()
            {
                if (saindo) return;
                saindo = true;
                painel.Fechar();
                if (bandeja != null) { bandeja.Visible = false; bandeja.Dispose(); }
                if (!fechada) janela.Close();
                app.Shutdown();
            }

            var host = new Hospedeiro
            {
                Versao = Versao,
                IniciaComWindows = InicioWindows.Ligado,
                MudarIniciaComWindows = InicioWindows.Mudar,
                Notificar = (titulo, texto) => app.Dispatcher.BeginInvoke(() =>
                {
                    if (bandeja == null || saindo) return;
                    bandeja.ShowBalloonTip(8000, titulo, texto.Length > 240 ? texto[..240] + "…" : texto, Forms.ToolTipIcon.Info);
                }),
                ProcurarAtualizacao = Atualizador.Procurar,
                TemHub = Atualizador.TemHub,
                Atualizar = (ocupado, abrirPagina) => Atualizador.Atualizar(amb, ocupado, abrirPagina, Sair),
            };

            painel = new PainelSync(amb, host);
            janela = new Window
            {
                Title = "GameModeSync " + Versao, Width = 940, Height = 760, MinWidth = 640, MinHeight = 480,
                Background = Estilo.Fundo, Content = painel, WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Icon = Imaging.CreateBitmapSourceFromHIcon(icone.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()),
            };
            janela.Closing += (_, e) =>
            {
                if (saindo || !amb.Estado.FecharMinimiza) return;
                e.Cancel = true;              // só esconde: o automático continua
                janela.Hide();
                if (!avisouBandeja) { avisouBandeja = true; host.Notificar("GameModeSync", L.T("O GameModeSync continua rodando perto do relógio. Para fechar de vez: clique com o botão direito no ícone e em Sair.")); }
            };
            janela.Closed += (_, _) => { fechada = true; if (!saindo) Sair(); };

            // ---- ícone perto do relógio ----
            bandeja = new Forms.NotifyIcon { Icon = icone, Text = "GameModeSync", Visible = true, ContextMenuStrip = new Forms.ContextMenuStrip() };
            bandeja.ContextMenuStrip.Opening += (_, _) =>
            {
                var m = bandeja.ContextMenuStrip.Items;
                m.Clear();
                m.Add(L.T("Abrir GameModeSync"), null, (_, _) => Mostrar());
                m.Add(L.T("Vistoria geral"), null, (_, _) => _ = painel.SincronizarTudo(janela.Visibility != Visibility.Visible));
                m.Add(new Forms.ToolStripSeparator());
                m.Add(L.T("Sair"), null, (_, _) => Sair());
            };
            bandeja.ContextMenuStrip.Items.Add("…");   // sem item nenhum o menu não abre
            bandeja.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) Mostrar(); };
            bandeja.BalloonTipClicked += (_, _) => Mostrar();

            // ---- outra cópia pediu para mostrar ----
            var ouvir = new Thread(() => { while (!saindo) { if (chamar.WaitOne(1000) && !saindo) app.Dispatcher.BeginInvoke(Mostrar); } }) { IsBackground = true };
            ouvir.Start();
            // ---- o GameModeLauncher pediu para sincronizar (evento, ou --sincronizar ao abrir) ----
            var atender = new Thread(() => { while (!saindo) { if (pedido.WaitOne(1000) && !saindo) app.Dispatcher.BeginInvoke(() => _ = painel.SincronizarTudo(true)); } }) { IsBackground = true };
            atender.Start();
            if (sincronizar) pedido.Set();

            // ---- o GameModeLauncher pediu para trocar o registro de uma pasta ----
            var trocador = new Thread(() =>
            {
                while (!saindo)
                    try { if (trocas.WaitOne(1000) && !saindo) app.Dispatcher.InvokeAsync(painel.AtenderTrocas).Task.Unwrap().Wait(); }
                    catch (Exception ex) { if (!saindo) amb.Registro.Erro(L.F("Erro: {0}", ex.GetBaseException().Message)); }
            }) { IsBackground = true };
            trocador.Start();

            InicioWindows.ConferirCaminho();
            var foto = Environment.GetEnvironmentVariable("GMS_FOTO");   // só para teste: fotografa as telas e fecha
            if (!string.IsNullOrEmpty(foto)) janela.Loaded += async (_, _) => { await painel.Fotografar(foto); Sair(); };
            amb.Registro.Info(L.F("{0} aberto (dados em {1})", "GameModeSync " + Versao, amb.Pasta) + (minimizado ? " " + L.T("(perto do relógio)") : ""));
            app.MainWindow = janela;
            if (!minimizado) janela.Show();
            return app.Run();
        }

        /// <summary>Deixa o pedido para a cópia que já está aberta. Se ela for de uma versão que não conhece a troca, responde "recusado".</summary>
        static int Repassar(Ambiente amb, PedidoTroca troca, string marca)
        {
            for (int i = 0; i < 20; i++)   // a outra pode estar abrindo neste instante
            {
                if (EventWaitHandle.TryOpenExisting("GameModeSync.Trocar." + marca, out var aviso))
                    using (aviso) { PedidosTroca.Deixar(amb, troca); aviso.Set(); return 0; }
                Thread.Sleep(100);
            }
            PedidosTroca.Responder(amb, troca.Pedido, new(FimTroca.Recusado, L.T("O GameModeSync aberto é de outra versão. Feche ele (ícone perto do relógio, Sair) e tente de novo.")));
            return 3;
        }

        /// <summary>O ícone do app (perto do relógio e na janela): bolinha verde-azulada com duas setas de sincronizar.</summary>
        static Desenho.Icon Icone()
        {
            using var bmp = new Desenho.Bitmap(64, 64);
            using (var g = Desenho.Graphics.FromImage(bmp))
            {
                g.SmoothingMode = Desenho.Drawing2D.SmoothingMode.AntiAlias;
                g.Clear(Desenho.Color.Transparent);
                using var fundo = new Desenho.SolidBrush(Desenho.Color.FromArgb(15, 159, 143));
                g.FillEllipse(fundo, 2, 2, 60, 60);
                using var caneta = new Desenho.Pen(Desenho.Color.White, 7) { StartCap = Desenho.Drawing2D.LineCap.Round, EndCap = Desenho.Drawing2D.LineCap.Round };
                g.DrawArc(caneta, 16, 16, 32, 32, 200, 130);
                g.DrawArc(caneta, 16, 16, 32, 32, 20, 130);
                using var branco = new Desenho.SolidBrush(Desenho.Color.White);
                g.FillPolygon(branco, new[] { new Desenho.PointF(45, 13), new Desenho.PointF(52, 27), new Desenho.PointF(37, 26) });
                g.FillPolygon(branco, new[] { new Desenho.PointF(19, 51), new Desenho.PointF(12, 37), new Desenho.PointF(27, 38) });
            }
            return Desenho.Icon.FromHandle(bmp.GetHicon());
        }
    }
}
