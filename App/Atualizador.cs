// ======================================================================================================
//  ARQUIVO: GameModeSync/App/Atualizador.cs
//  Botão ATUALIZAR do app de Windows. Desde a 0.16.1 ele não baixa nem troca o .exe: procura a versão nova em
//  GameModeSync-Arquivos e passa o serviço para o GameModeHub (as regras estão em Core/AtualizarPeloHub.cs).
//  Testes: GMS_VERSAO_TESTE=0.1 finge versão antiga; GMS_LOCAL_TESTE=<pasta> faz o papel de %LOCALAPPDATA% (onde fica o
//  hub.txt); GMS_GITHUB_TESTE=<arquivo .json> faz o papel da resposta do GitHub.
// ======================================================================================================
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using GameModeSync.Ui;

namespace GameModeSync.App
{
    public static class Atualizador
    {
        static readonly HttpClient Http = Criar();

        static HttpClient Criar()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("GameModeSync-atualizador");
            return h;
        }

        static string Local => Environment.GetEnvironmentVariable("GMS_LOCAL_TESTE") is { Length: > 0 } t
            ? t : Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

        public static async Task<Atualizacao> Procurar()
        {
            var atual = Atualizacoes.Atual(Programa.VersaoNumero);
            var teste = Environment.GetEnvironmentVariable("GMS_GITHUB_TESTE");
            var n = string.IsNullOrEmpty(teste) ? await AtualizarPeloHub.ProcurarAsync(Http, atual) : AtualizarPeloHub.Escolher(File.ReadAllText(teste), atual);
            return n == null ? null : new Atualizacao(n.Nome, n.Pagina);
        }

        public static bool TemHub() => AtualizarPeloHub.Achar(Local) != null;

        public static Task<FimHub> Atualizar(Ambiente amb, Func<bool> ocupado, Action<string> abrirPagina, Action fechar) =>
            AtualizarPeloHub.Rodar(Local, amb, ocupado, Abrir, abrirPagina, fechar, TimeSpan.FromMinutes(10));

        static bool Abrir(ProcessStartInfo i)
        {
            try { using var p = Process.Start(i); return p != null; } catch { return false; }
        }
    }
}
