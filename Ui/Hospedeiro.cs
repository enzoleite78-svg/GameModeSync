// ======================================================================================================
//  ARQUIVO: GameModeSync/Ui/Hospedeiro.cs
//  O que o PROGRAMA que mostra o PainelSync sabe fazer e a tela não: iniciar com o Windows, notificação do Windows
//  (ícone perto do relógio) e atualizar pelo GameModeHub. O app separado (GameModeSync/App) preenche tudo; quando a tela
//  entrar no GameModeHub, ele preenche só o que quiser (o que ficar null some das Configurações).
// ======================================================================================================
using System;
using System.Threading.Tasks;

namespace GameModeSync.Ui
{
    /// <summary>Uma versão nova encontrada no GitHub.</summary>
    public sealed record Atualizacao(string Versao, string Pagina);

    public sealed class Hospedeiro
    {
        /// <summary>Versão do programa, ex.: "0.3 beta".</summary>
        public string Versao { get; init; }

        /// <summary>Está marcado para abrir junto com o Windows? (null = o programa não oferece)</summary>
        public Func<bool> IniciaComWindows { get; init; }
        /// <summary>Liga/desliga abrir com o Windows. Devolve null ou o erro.</summary>
        public Func<bool, string> MudarIniciaComWindows { get; init; }

        /// <summary>Mostra uma notificação do Windows (título, texto). null = sem notificações.</summary>
        public Action<string, string> Notificar { get; init; }

        /// <summary>Procura versão nova (null = não há ou não deu para ver).</summary>
        public Func<Task<Atualizacao>> ProcurarAtualizacao { get; init; }
        /// <summary>O GameModeHub está neste PC? (é ele que baixa e troca o .exe)</summary>
        public Func<bool> TemHub { get; init; }
        /// <summary>Espera "ocupado" virar false, abre o Hub e fecha este programa; sem o Hub, abre a página dele (abrirPagina) e continua.</summary>
        public Func<Func<bool>, Action<string>, Task<FimHub>> Atualizar { get; init; }
    }
}
