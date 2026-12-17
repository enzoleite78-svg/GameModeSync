// ARQUIVO: GameModeSync/Core/Sono.cs
using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync;

public sealed partial class Nucleo
{
    int retomou;

    // O logind limita a espera mesmo se o serviço travar. Fechar stdin encerra cat e libera a trava.
    async Task MonitorarSono(CancellationToken ct)
    {
        const string monitor = "/usr/bin/gdbus";
        const string inibir = "/usr/bin/systemd-inhibit";
        if (!File.Exists(monitor) || !File.Exists(inibir)) return;
        using var sinais = new Process { StartInfo = new(monitor,
            "monitor --system --dest org.freedesktop.login1 --object-path /org/freedesktop/login1")
            { UseShellExecute=false, RedirectStandardOutput=true } };
        Process trava = null;
        void Liberar()
        {
            if (trava == null) return;
            try { trava.StandardInput.Close(); }
            finally { trava.Dispose(); trava = null; }
        }
        void Preparar()
        {
            Liberar();
            trava = Process.Start(new ProcessStartInfo(inibir,
                "--what=sleep --mode=delay --who=GameModeSync --why=GameModeSync /usr/bin/cat")
                { UseShellExecute=false, RedirectStandardInput=true });
        }
        try
        {
            sinais.Start();
            Preparar();
            while (await sinais.StandardOutput.ReadLineAsync(ct) is string linha)
            {
                if (!linha.Contains("org.freedesktop.login1.Manager.PrepareForSleep (")) continue;
                if (linha.Contains("(false,"))
                {
                    Interlocked.Exchange(ref retomou,1);
                    Preparar();
                }
                else if (linha.Contains("(true,"))
                {
                    try
                    {
                        if (trava == null || trava.HasExited || Motor == null || CicloRodando) continue;
                        using var limite = CancellationTokenSource.CreateLinkedTokenSource(ct);
                        limite.CancelAfter(4400);
                        var m = Motor;
                        var token = limite.Token;
                        await Task.Run(() => m.AntesDeDormirAsync(token), token).WaitAsync(token);
                    }
                    catch (OperationCanceledException) { }
                    catch (Exception ex) { Ambiente.Registro.Info(ex.Message); }
                    finally { Liberar(); }
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Ambiente.Registro.Info(ex.Message); }
        finally
        {
            Liberar();
            try { if (!sinais.HasExited) sinais.Kill(); } catch (InvalidOperationException) { }
        }
    }
}
