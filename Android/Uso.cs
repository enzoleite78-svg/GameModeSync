using System;
using System.Collections.Generic;
using System.Threading;
using Android.App;
using Android.App.Usage;
using Android.Content;

namespace GameModeSync.Celular;

static class Uso
{
    static Context C => Application.Context;
    public static bool Arquivos => Android.OS.Environment.IsExternalStorageManager;
    public static readonly AsyncLocal<bool> Confirmado = new();

    public static bool Permitido
    {
        get
        {
            try
            {
                var ops = (AppOpsManager)C.GetSystemService(Context.AppOpsService);
                if (OperatingSystem.IsAndroidVersionAtLeast(36))
                    return ops.CheckOpNoThrow(AppOpsManager.OpstrGetUsageStats, Android.OS.Process.MyUid(), C.PackageName) == AppOpsManagerMode.Allowed;
                return ops.UnsafeCheckOpNoThrow(AppOpsManager.OpstrGetUsageStats,
                    Android.OS.Process.MyUid(), C.PackageName) == AppOpsManagerMode.Allowed;
            }
            catch { return false; }
        }
    }

    public static string Aberto(JogoLocal jogo)
    {
        string duvida = L.T("Emulador");
        if (!Arquivos || jogo.Processos is not { Count: > 0 }) return duvida;
        if (!Permitido) return Confirmado.Value ? null : duvida;
        try
        {
            var uso = (UsageStatsManager)C.GetSystemService(Context.UsageStatsService);
            long agora = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            using var eventos = uso.QueryEvents(agora - 86400000L * 3, agora + 1);
            if (eventos == null || !eventos.HasNextEvent) return duvida;
            using var e = new UsageEvents.Event();
            var ativos = new HashSet<(string, string)>();
            while (eventos.GetNextEvent(e))
            {
                if (e.EventType == UsageEventType.DeviceStartup) ativos.Clear();
                if (!jogo.Processos.Contains(e.PackageName)) continue;
                var chave = (e.PackageName, e.ClassName);
                if (e.EventType == UsageEventType.ActivityResumed) ativos.Add(chave);
                if (e.EventType is UsageEventType.ActivityPaused or UsageEventType.ActivityStopped)
                {
                    if (agora - e.TimeStamp < 120000) return e.PackageName;
                    ativos.Remove(chave);
                }
            }
            foreach (var chave in ativos) return chave.Item1;
            return null;
        }
        catch { return duvida; }
    }
}
