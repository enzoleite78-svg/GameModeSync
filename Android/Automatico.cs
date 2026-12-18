using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.App.Job;
using Android.Content;
using Android.Service.QuickSettings;

namespace GameModeSync.Celular;

public sealed partial class MainActivity
{
    partial void Agendar()
    {
        var jobs = (JobScheduler)GetSystemService(JobSchedulerService);
        if (!Uso.Permitido && E.AutomaticoLigado) Amb.Mudar(e => e.AutomaticoLigado = false);
        if (!E.AutomaticoLigado || !Uso.Arquivos || M == null)
        {
            jobs.Cancel(Rodada.Id);
            return;
        }
        if (OperatingSystem.IsAndroidVersionAtLeast(33) &&
            CheckSelfPermission(Android.Manifest.Permission.PostNotifications) != Android.Content.PM.Permission.Granted &&
            !File.Exists(Path.Combine(Amb.Pasta, "avisos-pedidos")))
        {
            File.WriteAllText(Path.Combine(Amb.Pasta, "avisos-pedidos"), "");
            RequestPermissions([Android.Manifest.Permission.PostNotifications], 15);
        }
        long intervalo = Math.Max(15,E.MinutosAutomatico) * 60000L;
        if (jobs.GetPendingJob(Rodada.Id)?.IntervalMillis == intervalo) return;
        var job = new JobInfo.Builder(Rodada.Id, new ComponentName(this, Java.Lang.Class.FromType(typeof(Rodada))))
            .SetRequiredNetworkType(NetworkType.Any).SetPeriodic(intervalo).SetPersisted(true).Build();
        if ((int)jobs.Schedule(job) != 1)
        {
            Amb.Mudar(e => e.AutomaticoLigado = false);
            throw new IOException(L.T("Não foi possível agendar a sincronização."));
        }
    }
}

[Service(Exported = true, Permission = "android.permission.BIND_JOB_SERVICE")]
public sealed class Rodada : JobService
{
    public const int Id = 150;
    CancellationTokenSource atual;
    const string Canal = "saves";

    public override bool OnStartJob(JobParameters p)
    {
        var fonte = atual = new CancellationTokenSource();
        _ = Task.Run(async () =>
        {
            bool repetir = false;
            try
            {
                if (!Uso.Permitido || !Uso.Arquivos) return;
                Sistema.Iniciar();
                var app = Sistema.App;
                var amb = app.Ambiente;
                using var dono = amb.TentarSerDono();
                if (dono == null) { repetir = true; return; }
                if (!amb.Estado.AutomaticoLigado) return;
                var motor = app.Motor;
                if (motor == null) { Avisar(app.AvisoNuvem ?? L.T("Não sincronizou")); return; }
                if (File.Exists(Sistema.Marcador)) { Avisar(Sistema.Interrompido); return; }
                var inicio = DateTime.UtcNow;
                var ct = fonte.Token;
                if (await motor.BloqueioAsync(true) != null) { Avisar(L.T("App desatualizado")); return; }
                File.WriteAllText(Sistema.Marcador, "");
                if (motor.SemRede) await motor.TentarReconectarAsync(ct);
                else await motor.CicloAutomaticoAsync(ct);
                File.Delete(Sistema.Marcador);
                if (motor.SemRede) { repetir = true; Avisar(L.T("Esperando internet")); return; }
                foreach (var j in await motor.VerTodosAsync(true))
                {
                    ct.ThrowIfCancellationRequested();
                    if (j.Local == null) continue;
                    if (j.Situacao == Situacao.Conflito) Avisar(L.F("Conflito em {0}. Abra para escolher.", j.Nome), j.Id);
                    else if (j.Situacao != Situacao.EmDia && Uso.Aberto(j.Local) != null)
                        Avisar(L.T("Esperando o emulador fechar"), j.Id);
                    else if (motor.FalhaDe(j.Id) != null || j.Situacao is Situacao.Estranho or Situacao.PastaVazia or Situacao.Erro or Situacao.SemPasta)
                        Avisar(j.Nome + " · " + app.Selo(j).texto, j.Id);
                }
                var resumo = amb.Historico().Where(h => h.QuandoUtc >= inicio)
                    .GroupBy(h => h.Tipo).Select(g => (g.Key == "enviado" ? L.T("Save enviado ✓") : L.T("Save novo baixado")) + " × " + g.Count());
                var texto = string.Join(" · ", resumo);
                if (texto.Length > 0) Avisar(texto);
            }
            catch (OperationCanceledException) when (fonte.IsCancellationRequested) { }
            catch (Exception ex)
            {
                Sistema.App?.Ambiente.Registro.Erro(ex.Message);
                repetir = true;
                Avisar(L.T("Não sincronizou"));
            }
            finally
            {
                if (!fonte.IsCancellationRequested) JobFinished(p, repetir);
                fonte.Dispose();
            }
        });
        return true;
    }

    public override bool OnStopJob(JobParameters p)
    {
        try { atual?.Cancel(); } catch (ObjectDisposedException) { }
        return true;
    }

    void Avisar(string mensagem, string jogo = null)
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(33) &&
            CheckSelfPermission(Android.Manifest.Permission.PostNotifications) != Android.Content.PM.Permission.Granted) return;
        var avisos = (NotificationManager)GetSystemService(NotificationService);
        avisos.CreateNotificationChannel(new NotificationChannel(Canal, "GameModeSync", NotificationImportance.Default));
        var i = new Intent(this, typeof(MainActivity)).PutExtra("jogo", jogo);
        var abrir = PendingIntent.GetActivity(this, jogo?.GetHashCode() ?? 0, i, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
        avisos.Notify(jogo, Id, new Notification.Builder(this, Canal).SetSmallIcon(Resource.Drawable.icone_bloco)
            .SetContentTitle("GameModeSync").SetContentText(mensagem).SetContentIntent(abrir).SetAutoCancel(true).Build());
    }
}

[Service(Exported = true, Permission = "android.permission.BIND_QUICK_SETTINGS_TILE",
    Label = "Sincronizar saves", Icon = "@drawable/icone_bloco")]
[IntentFilter(["android.service.quicksettings.action.QS_TILE"])]
public sealed class Bloco : TileService
{
    public override void OnStartListening()
    {
        base.OnStartListening();
        if (QsTile == null) return;
        L.Usar(Sistema.App?.Ambiente.Estado.Idioma);
        QsTile.Label = L.T("Sincronizar saves");
        QsTile.UpdateTile();
    }

    public override void OnClick()
    {
        base.OnClick();
        var i = new Intent(this, typeof(Atalho)).AddFlags(ActivityFlags.NewTask);
        if (OperatingSystem.IsAndroidVersionAtLeast(34))
            StartActivityAndCollapse(PendingIntent.GetActivity(this, 1, i, PendingIntentFlags.Immutable));
        else StartActivityAndCollapse(i);
    }
}

// Só o bloco do próprio app pode solicitar sincronização sem tocar num botão.
[Activity(Exported = false, NoHistory = true)]
public sealed class Atalho : Activity
{
    protected override void OnCreate(Android.OS.Bundle state)
    {
        base.OnCreate(state);
        Sistema.PedidoBloco = true;
        StartActivity(new Intent(this, typeof(MainActivity)).AddFlags(ActivityFlags.ClearTop));
        Finish();
    }
}

static partial class Sistema
{
    public static bool PedidoBloco;
    public static string Marcador => Path.Combine(App.Ambiente.Pasta, "rodada-pendente");
    public static string Interrompido => L.T("A sincronização foi interrompida. Confira os saves e as cópias antes de continuar.");
}
