// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Modelos.cs
//  Os dados do GameModeSync, como ficam gravados (JSON).
//  NA NUVEM (pasta "GameModeSync/" do provedor):
//    aparelhos/<idAparelho>.json        -> AparelhoInfo (cada aparelho só escreve o seu; ninguém briga pelo mesmo arquivo)
//    jogos/<idJogo>/jogo.json           -> JogoNuvem (nome, automático, versão atual e as anteriores)
//    jogos/<idJogo>/locais/<ap>.json    -> LocalAparelho (a pasta deste jogo em cada aparelho, só para mostrar)
//    jogos/<idJogo>/v000001-xxxx.zip    -> o conteúdo de cada versão (até 10)
//  EM CADA APARELHO (<dados>\estado.json): EstadoLocal, com a "base" de cada jogo = a última versão enviada ou baixada
//  por este aparelho (é com ela que o Motor decide quem mudou).
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GameModeSync
{
    /// <summary>Um arquivo de save: caminho relativo (com "/"), tamanho e SHA-256 em hexadecimal minúsculo.</summary>
    public sealed class ArquivoInfo
    {
        public string Caminho { get; set; }
        public long Tamanho { get; set; }
        public string Sha256 { get; set; }
        /// <summary>
        /// Formato 2 (0.7): em qual pacote (zip na pasta do jogo na nuvem) está o conteúdo deste arquivo e com que nome lá
        /// dentro. Cada versão nova só leva num pacote os arquivos que mudaram; os iguais apontam para pacotes antigos.
        /// null = formato 1 (o arquivo está no Zip da própria versão, com o nome = Caminho).
        /// </summary>
        public string Pacote { get; set; }
        public string Entrada { get; set; }
    }

    /// <summary>Uma versão de um jogo guardada na nuvem.</summary>
    public sealed class Versao
    {
        public string EmuladorState { get; set; }
        public string SistemaState { get; set; }
        public int Numero { get; set; }
        public string Aparelho { get; set; }
        public string NomeAparelho { get; set; }
        public DateTime QuandoUtc { get; set; }
        public string Zip { get; set; }
        public long Bytes { get; set; }
        /// <summary>Todos os arquivos sem dado nenhum (só 0x00/0xFF). Nunca vai por cima de save com conteúdo sem perguntar.</summary>
        public bool EmBranco { get; set; }
        /// <summary>Por que esta versão foi criada: "mudou", "conflito-este", "voltou-N", "copia-local".</summary>
        public string Motivo { get; set; }
        /// <summary>Foi o automático (true) ou alguém clicou (false).</summary>
        public bool Automatico { get; set; }
        /// <summary>Guardar para sempre: não entra na conta das 10 e nunca sai sozinha.</summary>
        public bool ParaSempre { get; set; }
        /// <summary>Nota escrita por você (ex.: "antes do chefe final").</summary>
        public string Nota { get; set; }
        public List<ArquivoInfo> Arquivos { get; set; } = new();
    }

    public sealed class JogoNuvem
    {
        // IDs compartilhados pelo jogo "Saves do R4". Caminhos ficam só no aparelho.
        public string DestinoDs { get; set; }
        public string DestinoPokemon { get; set; }
        public string PerfilDe { get; set; }
        public string Perfil { get; set; }
        public int Formato { get; set; } = 1;
        public string Id { get; set; }
        public string Nome { get; set; }
        public bool Automatico { get; set; }
        public DateTime CriadoUtc { get; set; }
        public Versao Atual { get; set; }
        /// <summary>Versão do GameModeSync que gravou este jogo por último: aparelho com versão mais velha não mexe.</summary>
        public string VersaoApp { get; set; }
        /// <summary>Versões antigas, a mais nova primeiro (junto com a Atual, no máximo Motor.VersoesGuardadas).</summary>
        public List<Versao> Anteriores { get; set; } = new();
    }

    public sealed class LocalAparelho
    {
        public string Aparelho { get; set; }
        public string NomeAparelho { get; set; }
        public string Pasta { get; set; }
        public DateTime VistoUtc { get; set; }
        /// <summary>true = pasta escrita por OUTRO aparelho ("o Steam Deck guarda aqui"); o aparelho dono só usa quando você ligar.</summary>
        public bool Sugestao { get; set; }
        /// <summary>Nome do aparelho que escreveu a sugestão.</summary>
        public string DefinidaPor { get; set; }
    }

    public sealed class AparelhoInfo
    {
        public string Id { get; set; }
        public string Nome { get; set; }
        public string Sistema { get; set; }
        public string Programa { get; set; }
        /// <summary>Versão do GameModeSync neste aparelho (ex.: "0.5.1").</summary>
        public string Versao { get; set; }
        public DateTime VistoUtc { get; set; }
    }

    /// <summary>0.8: um save do cartão R4 (Rel = caminho no cartão) ligado a um arquivo de um jogo da nuvem. Base = "miolo do cartão|miolo da nuvem" da última vez que ficaram iguais.</summary>
    public sealed class R4Ligacao
    {
        public bool Automatica { get; set; }
        public string Rel { get; set; }
        public string Jogo { get; set; }
        public string Caminho { get; set; }
        public string Base { get; set; }
    }

    public sealed class Pareado
    {
        public Dictionary<string,UltimoConsole> Envios { get; set; } = new();
        public string Nome { get; set; }
        public string Token { get; set; }
        public DateTime QuandoUtc { get; set; }
    }

    /// <summary>Uma linha do histórico DESTE aparelho (historico.json): o que foi enviado ou baixado, quando e por quê.</summary>
    public sealed class EntradaHistorico
    {
        public string NomeJogo { get; set; }
        public string Destino { get; set; }
        public string JogoId { get; set; }
        public DateTime QuandoUtc { get; set; } = DateTime.UtcNow;
        /// <summary>"enviado" ou "baixado".</summary>
        public string Tipo { get; set; }
        public int Versao { get; set; }
        public long Bytes { get; set; }
        public int Arquivos { get; set; }
        /// <summary>De qual aparelho veio o save.</summary>
        public string DeQuem { get; set; }
        public string Motivo { get; set; }
        public bool Automatico { get; set; }
    }

    // ---------------- o que fica só neste aparelho ----------------
    public sealed class EstadoLocal
    {
        public bool BaixarAoAbrir { get; set; } = true;
        public DateTime? SaudeVerificadaUtc { get; set; }
        public DateTime? SaudeUltimaLeveUtc { get; set; }
        public DateTime? SaudeUltimaCompletaUtc { get; set; }
        public DateTime? SaudeUltimoZipUtc { get; set; }
        public DateTime? SaudeTentarUtc { get; set; }
        public int SaudeProximoJogo { get; set; }
        public List<string> SaudeProblemas { get; set; } = new();
        public Dictionary<string,string> SaudePorGrupo { get; set; } = new();
        public bool ExportarAuto { get; set; }
        public string ExportarPasta { get; set; }
        public int ExportarCadaDias { get; set; } = 7;
        public int ExportarGuardar { get; set; } = 3;
        public DateTime? ExportarUltimoUtc { get; set; }
        public string ExportarUltimo { get; set; }
        public long ExportarBytes { get; set; }
        public VersoesZip ExportarVersoes { get; set; }
        public int Formato { get; set; } = 1;
        public string Aparelho { get; set; }
        public string NomeAparelho { get; set; }
        /// <summary>"pasta" (por enquanto) ou "google" (etapa 3).</summary>
        public string Provedor { get; set; }
        /// <summary>Para o provedor "pasta": a pasta que faz o papel da nuvem.</summary>
        public string ProvedorPasta { get; set; }
        public bool AutomaticoLigado { get; set; } = true;
        public int MinutosAutomatico { get; set; } = 5;
        /// <summary>Idioma da tela: "auto" (o do Windows), "pt", "en" ou "es".</summary>
        public string Idioma { get; set; } = "auto";
        /// <summary>Tema: "auto" (o do Windows), "claro" ou "escuro".</summary>
        public string Tema { get; set; } = "auto";
        /// <summary>Quantas cópias de segurança guardar por jogo neste aparelho antes de trocar um save (1 a 50).</summary>
        public int CopiasPorJogo { get; set; } = 10;
        /// <summary>Notificação do Windows quando um jogo não sincroniza ou dá conflito.</summary>
        public bool AvisarProblemas { get; set; } = true;
        /// <summary>Procurar versão nova do app sozinho ao abrir.</summary>
        public bool ProcurarAtualizacao { get; set; } = true;
        /// <summary>Fechar a janela deixa o app rodando perto do relógio (o automático continua).</summary>
        public bool FecharMinimiza { get; set; } = true;
        /// <summary>Sincronizar o jogo assim que o emulador dele (Processos) fechar, e avisar se abrir com save mais novo na nuvem.</summary>
        public bool SincronizarAoFechar { get; set; } = true;
        /// <summary>Última vez que "Procurar jogos neste PC" rodou, e quantos achou.</summary>
        public DateTime? UltimaProcuraUtc { get; set; }
        public int AchadosNaUltimaProcura { get; set; }
        /// <summary>Servidor da rede de casa ligado (3DS e outros aparelhos conversam com o GameModeSync).</summary>
        public bool ServidorLigado { get; set; }
        public int ServidorPorta { get; set; } = 5060;
        /// <summary>Aparelhos pareados pelo código (3DS...). O token fica só aqui e no aparelho.</summary>
        public List<Pareado> Pareados { get; set; } = new();
        /// <summary>Jogo da nuvem que o 3DS usa (a pasta title\00040000 do Azahar/Citra). null = acha sozinho.</summary>
        public string Ponte3dsJogo { get; set; }
        /// <summary>Jogo "Saves do Switch" da nuvem (criado sozinho na primeira vez).</summary>
        public string PonteSwitchJogo { get; set; }
        /// <summary>0.8: o RetroArch (Sincronização na nuvem, WebDAV) conversa com o GameModeSync. Usuário "retroarch" + esta senha.</summary>
        public bool FulldexLigado { get; set; }
        public string FulldexSenha { get; set; }
        public string FulldexJogo { get; set; }
        public bool RetroArchLigado { get; set; }
        public string RetroArchSenha { get; set; }
        /// <summary>Jogos da nuvem que fazem o papel das pastas saves/ e states/ do RetroArch. null = acha ou cria sozinho.</summary>
        public string RetroArchSaves { get; set; }
        public string RetroArchStates { get; set; }
        /// <summary>0.8: cartão R4 no leitor do PC: os saves vão sozinhos para a nuvem (jogo "Saves do R4") quando o cartão entra.</summary>
        public bool R4Ligado { get; set; } = true;
        public string R4Jogo { get; set; }
        /// <summary>Cada save do cartão ligado a um arquivo de outro jogo da nuvem (ex.: RetroArch - Saves / melonDS/x.sav).</summary>
        public List<R4Ligacao> R4Ligacoes { get; set; } = new();
        /// <summary>Ligar sozinho os saves do cartão: Pokémon no Fulldex, o resto (DS) no melonDS.</summary>
        public bool R4LigarSozinho { get; set; } = true;
        /// <summary>Pasta "saves" do Pokémon Fulldex e pasta de saves do melonDS (achadas sozinhas ou escolhidas).</summary>
        public string R4FulldexPasta { get; set; }
        public string R4MelonDsPasta { get; set; }
        public string R4Destino { get; set; }
        public string R4DestinoPokemon { get; set; }
        public bool R4Separar { get; set; }
        public bool R4Migrado { get; set; }
        public List<JogoLocal> Jogos { get; set; } = new();
    }

    public sealed class JogoLocal
    {
        public string PerfilAtivo { get; set; }
        public string Principal { get; set; }
        public string Mapa { get; set; }
        public bool IgnorarStates { get; set; }
        public string NomeConhecido { get; set; }
        public bool IgnorarReducao { get; set; }
        public int? SteamId { get; set; }
        public string Id { get; set; }
        public string Pasta { get; set; }
        /// <summary>Programas que, abertos, impedem trocar o save (ex.: "Cemu", "azahar"). Sem ".exe".</summary>
        public List<string> Processos { get; set; } = new();
        /// <summary>Número da versão da nuvem que esta pasta tinha da última vez (null = nunca sincronizou aqui).</summary>
        public int? BaseNumero { get; set; }
        public List<ArquivoInfo> BaseArquivos { get; set; }
        public DateTime? UltimaSyncUtc { get; set; }
        /// <summary>Cópias de segurança só deste jogo (null = o padrão do aparelho).</summary>
        public int? Copias { get; set; }
        /// <summary>"normal" (ou null), "soEnviar" (backup deste aparelho: nunca baixa) ou "soBaixar" (só recebe: nunca envia).</summary>
        public string Modo { get; set; }
        /// <summary>O app já tentou descobrir sozinho o "programa do emulador" (para não preencher de novo o que você apagou).</summary>
        public bool ProcessosAuto { get; set; }
    }

    internal static class Json
    {
        public static readonly JsonSerializerOptions Opcoes = new()
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };
        public static byte[] Bytes<T>(T obj) => JsonSerializer.SerializeToUtf8Bytes(obj, Opcoes);
        /// <summary>Aceita o arquivo com ou sem BOM (o Bloco de Notas e o PowerShell às vezes põem).</summary>
        public static T Ler<T>(byte[] dados) => JsonSerializer.Deserialize<T>(dados.Length >= 3 && dados[0] == 0xEF && dados[1] == 0xBB && dados[2] == 0xBF ? dados.AsSpan(3) : dados.AsSpan(), Opcoes);
    }
}
