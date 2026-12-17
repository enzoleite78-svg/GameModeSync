// ======================================================================================================
//  ARQUIVO: GameModeSync/Linux/Programa.cs
//  INÍCIO do GameModeSync para Linux/Steam Deck (0.9).
//    GameModeSync               -> abre a janela (Modo Desktop, ou como "jogo não Steam" no Modo Jogo)
//    GameModeSync --servico     -> sem tela: automático, sincronizar ao fechar o emulador e a API do plugin do Decky
//                                  (é o que o systemd do usuário roda, também no Modo Jogo)
//    GameModeSync --instalar    -> atalho no menu + serviço (o instalar.sh chama isto)
//    GameModeSync --desinstalar -> tira atalho e serviço (os dados e saves ficam)
//  Dados em ~/.config/GameModeSync (GMS_DADOS troca, para testes). Só um processo faz o automático (o "dono").
// ======================================================================================================
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Avalonia;

namespace GameModeSync.Linux
{
    public static class Programa
    {
        public const string Versao = "0.12.1 beta";
        public static readonly Version VersaoNumero = new(0, 12, 1);
        public static Nucleo Nucleo { get; private set; }

        [STAThread]
        public static int Main(string[] args)
        {
            var amb = new Ambiente(Ambiente.PastaPadrao(), "GameModeSync (Linux)") { VersaoApp = VersaoNumero };
            L.Usar(amb.Estado.Idioma);
            if (args.Contains("--instalar"))
            {
                var e = Instalador.Instalar();
                Console.WriteLine(e ?? L.T("GameModeSync instalado: atalho no menu e serviço ligado (também no Modo Jogo)."));
                return e == null ? 0 : 1;
            }
            if (args.Contains("--desinstalar"))
            {
                var e = Instalador.Desinstalar();
                Console.WriteLine(e ?? L.T("Atalho e serviço tirados. Os seus dados e saves continuam."));
                return e == null ? 0 : 1;
            }

            Nucleo = new Nucleo(amb, ChaveDoApp.Ler, new CofreLinux(amb.Pasta)) { Versao = Versao };
            if (args.Contains("--servico"))
            {
                amb.Registro.Info(L.F("{0} aberto (dados em {1})", "GameModeSync " + Versao + " (" + L.T("serviço") + ")", amb.Pasta));
                Nucleo.MontarMotor();
                Nucleo.Comecar();
                using var fim = new ManualResetEventSlim();
                using var s1 = PosixSignalRegistration.Create(PosixSignal.SIGTERM, c => { c.Cancel = true; fim.Set(); });
                using var s2 = PosixSignalRegistration.Create(PosixSignal.SIGINT, c => { c.Cancel = true; fim.Set(); });
                fim.Wait();
                Nucleo.Dispose();
                return 0;
            }

            amb.Registro.Info(L.F("{0} aberto (dados em {1})", "GameModeSync " + Versao, amb.Pasta));
            try
            {
                return AppBuilder.Configure<AppGms>().UsePlatformDetect().WithInterFont().LogToTrace().StartWithClassicDesktopLifetime(args);
            }
            finally { Nucleo.Dispose(); }
        }
    }
}
