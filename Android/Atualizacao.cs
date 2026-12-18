using System;
using System.Net.Http;
using Android.App;

namespace GameModeSync.Celular;

public sealed partial class MainActivity
{
    const string Apk = "GameModeSync-Android.apk";

    partial void Atualizacao()
    {
        Botao(L.T("Procurar atualização"), async () =>
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("GameModeSync/" + Sistema.Versao);
            var json = await http.GetStringAsync($"https://api.github.com/repos/{Atualizacoes.Repo}/releases/latest");
            var nova = Atualizacoes.Escolher("[" + json + "]", Atualizacoes.Atual(Amb.VersaoApp), Apk);
            if (nova == null) Aviso(L.F("Você já está com a versão mais nova ({0}).", Sistema.Versao));
            else Navegador.Abrir($"https://github.com/{Atualizacoes.Repo}/releases/latest/download/{Apk}");
        });
    }
}
