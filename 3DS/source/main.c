// =====================================================================================================================
//  GameModeHub 3DS  (versao 0.7)
// ---------------------------------------------------------------------------------------------------------------------
//  O QUE E
//    Programa "homebrew" (.3dsx) para o Nintendo 3DS. Leva os backups de save do Checkpoint para o PC (onde o app
//    GameModeHub os coloca no emulador Azahar/Lime3DS/Citra) e traz de volta, pela rede Wi-Fi local.
//    NAO mexe no save do jogo: so le/escreve nas pastas de backup do Checkpoint (sdmc:/3ds/Checkpoint/saves).
//
//  COMO FALA COM O PC  (servidor: GameModeHub-Desktop/Server/ControlServer.cs, regras: Services/Saves3dsService.cs)
//    POST /pair?...  corpo "code=123456&nome=Nintendo 3DS"  -> devolve {"token":"..."} (pareamento, 1 vez)
//    GET  /3ds/jogos                  -> lista de jogos do emulador com seus arquivos (caminhos relativos "sub/arq")
//    GET  /3ds/baixar?id=&nome=       -> bytes de um arquivo do save do emulador
//    POST /3ds/enviar?id=&nome=&jogo= -> manda um arquivo (corpo = bytes); "limpar=1" no primeiro zera a area temporaria
//    POST /3ds/confirmar?id=          -> o PC troca o save do emulador (guardando o antigo em backup)
//    Todas (menos /pair) levam o cabecalho X-GMH-Token com o token guardado no config.
//
//  ARQUIVOS NO CARTAO SD
//    sdmc:/3ds/GameModeHub3DS/config.txt   linhas: endereco do PC, porta, token, cor de fundo (RRGGBB, opcional)
//    sdmc:/3ds/GameModeHub3DS/icones/<codigo>.smdh  (opcional) icone/nome para um jogo que o 3DS nao informa sozinho
//
//  TELAS (biblioteca citro2d)
//    Cima : icone do jogo (lido do proprio 3DS), nome COMPLETO em ate 3 linhas, codigo e numero de backups.
//    Baixo: lista/menu. Tema: L/R troca entre cores prontas, X digita uma cor propria (RRGGBB); o texto escolhe sozinho
//           preto ou branco conforme o fundo.
//
//  LICOES (para quem mexer):
//    * O console de texto da libctru (versao 0.1-0.6 deste programa) nao tem buffer duplo e saia "rasgado"; por isso agora
//      tudo e desenhado com citro2d, quadro a quadro.
//    * Nomes de pasta do Checkpoint tem acentos/simbolos; a fonte do sistema mostra bem, mas o que VAI PARA O PC
//      (parametro "jogo") e convertido para ASCII por so_ascii().
//    * Compilar: devkitPro (pacote 3ds-dev) -> `make` com DEVKITPRO=/opt/devkitpro DEVKITARM=/opt/devkitpro/devkitARM.
// =====================================================================================================================
#define _GNU_SOURCE
#include <strings.h>
#include <3ds.h>
#include <citro2d.h>
#include <arpa/inet.h>
#include <dirent.h>
#include <errno.h>
#include <fcntl.h>
#include <malloc.h>
#include <netinet/in.h>
#include <poll.h>
#include <ctype.h>
#include <stdarg.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/socket.h>
#include <sys/stat.h>
#include <unistd.h>

#define VERSAO "0.7"
#define DIR_APP "sdmc:/3ds/GameModeHub3DS"
#define ARQ_CFG DIR_APP "/config.txt"
#define DIR_ICONES DIR_APP "/icones"
#define DIR_CHECKPOINT "sdmc:/3ds/Checkpoint/saves"
#define MAX_ITENS 256           // pastas (jogos ou backups) listadas
#define MAX_NOME 128            // nome de uma pasta do Checkpoint
#define MAX_ARQ (16 * 1024 * 1024)
#define MAX_ARQS 128            // arquivos por save (inclui subpastas)
#define MAX_REL 160             // caminho relativo dentro do save, ex.: "sub/arq.bin"
#define MAX_CACHE 48            // quantos icones ficam na memoria ao mesmo tempo
#define MAX_TITULOS 1024        // titulos instalados lidos do 3DS (para achar o icone de cada jogo)

static char g_ip[32] = "", g_porta[8] = "", g_token[128] = "";

// =====================================================================================================================
//  TEMA (cores)
// =====================================================================================================================
// Cores prontas (L/R troca). A ultima posicao "Personalizada" e a que o usuario digita com X.
typedef struct { const char *nome; u32 rgb; } Tema;
static const Tema TEMAS[] = {
    { "Escuro",    0x14181F }, { "Preto",    0x000000 }, { "Azul",     0x12233F }, { "Verde",    0x0F2A1E },
    { "Roxo",      0x2A1B3D }, { "Vermelho", 0x3A1518 }, { "Cinza",    0x3A3F47 }, { "Claro",    0xEEF1F5 },
    { "Amarelo",   0xFFF4C2 }, { "Rosa",     0xFBD5E5 },
};
#define N_TEMAS ((int)(sizeof TEMAS / sizeof TEMAS[0]))
static u32 g_bg_rgb = 0x14181F;            // cor de fundo escolhida (0xRRGGBB)
static int g_tema = 0;                      // indice em TEMAS, ou -1 se for cor propria
// Cores derivadas (formato do citro2d), recalculadas em aplica_tema():
static u32 cBg, cFg, cDim, cPanel, cLine, cAcc, cAccTxt;

// mistura duas cores 0xRRGGBB: pct = quanto da segunda (0..100)
static void mistura(u32 a, u32 b, int pct, int *r, int *g, int *bl) {
    *r  = (int)(((a >> 16) & 255) * (100 - pct) + ((b >> 16) & 255) * pct) / 100;
    *g  = (int)(((a >> 8) & 255) * (100 - pct) + ((b >> 8) & 255) * pct) / 100;
    *bl = (int)((a & 255) * (100 - pct) + (b & 255) * pct) / 100;
}
static u32 cor(u32 a, u32 b, int pct) { int r, g, bl; mistura(a, b, pct, &r, &g, &bl); return C2D_Color32(r, g, bl, 255); }

// Calcula todas as cores a partir do fundo. O texto vira escuro em fundo claro e claro em fundo escuro (luminancia).
static void aplica_tema(void) {
    int r = (g_bg_rgb >> 16) & 255, g = (g_bg_rgb >> 8) & 255, b = g_bg_rgb & 255;
    int claro = (299 * r + 587 * g + 114 * b) / 1000 > 150;
    u32 fg = claro ? 0x141414 : 0xF2F2F2;
    cBg = C2D_Color32(r, g, b, 255);
    cFg = C2D_Color32((fg >> 16) & 255, (fg >> 8) & 255, fg & 255, 255);
    cDim = cor(g_bg_rgb, fg, 55);        // texto secundario
    cPanel = cor(g_bg_rgb, fg, 8);       // faixas/paineis
    cLine = cor(g_bg_rgb, fg, 22);       // bordas
    cAcc = claro ? C2D_Color32(0x0B, 0x7A, 0x3E, 255) : C2D_Color32(0x3D, 0xDC, 0x84, 255);       // destaque (verde do GameModeHub)
    cAccTxt = claro ? C2D_Color32(255, 255, 255, 255) : C2D_Color32(0x08, 0x20, 0x14, 255);       // texto sobre o destaque
}

// =====================================================================================================================
//  TEXTO (citro2d)
// =====================================================================================================================
static C3D_RenderTarget *rt_top, *rt_bot;
static C2D_TextBuf tb, tbm;   // tb: textos do quadro atual (limpo a cada quadro); tbm: so para medir larguras

// Largura em pixels de um texto na escala s
static float largura(const char *str, float s) {
    C2D_Text t; float w = 0, h = 0;
    C2D_TextBufClear(tbm);
    if (C2D_TextParse(&t, tbm, str)) C2D_TextGetDimensions(&t, s, s, &w, &h);
    return w;
}

static void texto(float x, float y, float s, u32 clr, const char *str) {
    C2D_Text t;
    if (!C2D_TextParse(&t, tb, str)) return;     // buffer cheio: ignora
    C2D_TextOptimize(&t);
    C2D_DrawText(&t, C2D_WithColor, x, y, 0.5f, s, s, clr);
}

static void texto_direita(float xdir, float y, float s, u32 clr, const char *str) { texto(xdir - largura(str, s), y, s, clr, str); }

// Escreve em no maximo maxw pixels: primeiro encolhe um pouco a letra, depois corta com "..."
static void texto_cabe(float x, float y, float s, u32 clr, const char *str, float maxw) {
    float w = largura(str, s);
    if (w <= maxw) { texto(x, y, s, clr, str); return; }
    float s2 = s * maxw / w;
    if (s2 >= s * 0.78f) { texto(x, y, s2, clr, str); return; }
    char buf[MAX_NOME + 8]; size_t n = strlen(str);
    if (n > MAX_NOME) n = MAX_NOME;
    memcpy(buf, str, n); buf[n] = 0;
    s2 = s * 0.78f;
    while (n > 1) {
        n--; while (n > 1 && ((unsigned char)buf[n] & 0xC0) == 0x80) n--;     // nao corta no meio de um caractere UTF-8
        buf[n] = 0;
        char tmp[MAX_NOME + 8]; snprintf(tmp, sizeof tmp, "%s...", buf);
        if (largura(tmp, s2) <= maxw) { texto(x, y, s2, clr, tmp); return; }
    }
}

// Quebra um texto em ate maxl linhas de no maximo maxw pixels (por palavras). Se sobrar texto, a ultima linha termina em "...".
static int quebra(const char *str, float s, float maxw, char out[][160], int maxl) {
    int nl = 0; char atual[160] = "";
    const char *p = str;
    while (*p && nl < maxl) {
        const char *e = p; while (*e && *e != ' ') e++;            // proxima palavra [p, e)
        char palavra[160]; size_t n = (size_t)(e - p); if (n > 150) n = 150;
        memcpy(palavra, p, n); palavra[n] = 0;
        char teste[330]; snprintf(teste, sizeof teste, atual[0] ? "%s %s" : "%s%s", atual, palavra);
        if (atual[0] && largura(teste, s) > maxw) {
            if (nl == maxl - 1) {   // acabou o espaco: encurta a ultima linha ate caber com "..."
                char corte[160]; snprintf(corte, sizeof corte, "%s", teste); size_t m = strlen(corte);
                for (;;) {
                    char com[170]; snprintf(com, sizeof com, "%s...", corte);
                    if (m <= 1 || largura(com, s) <= maxw) { snprintf(out[nl++], 160, "%s", com); return nl; }
                    m--; while (m > 1 && ((unsigned char)corte[m] & 0xC0) == 0x80) m--;
                    corte[m] = 0;
                }
            }
            strcpy(out[nl++], atual); atual[0] = 0; continue;      // nova linha e tenta a mesma palavra de novo
        }
        strncpy(atual, teste, 159); atual[159] = 0;
        p = *e ? e + 1 : e;
    }
    if (atual[0] && nl < maxl) strcpy(out[nl++], atual);
    return nl;
}

// =====================================================================================================================
//  NOMES PARA O PC / MOSTRAR
// =====================================================================================================================
// O que vai para o PC (parametro "jogo") precisa ser ASCII simples. Converte UTF-8: acentos viram a letra sem acento
// (tabela Latin-1) e o resto (simbolos, japones...) e descartado. tira_codigo: remove o prefixo "0x00335 " do Checkpoint.
static void so_ascii(const char *nome, char *out, size_t tam, int tira_codigo) {
    static const char *latin = "AAAAAAACEEEEIIIIDNOOOOOxOUUUUYTsaaaaaaaceeeeiiiidnooooo/ouuuuyty";   // U+00C0..U+00FF
    const unsigned char *p = (const unsigned char *)nome;
    if (tira_codigo && p[0] == '0' && (p[1] == 'x' || p[1] == 'X')) {
        p += 2;
        while (isxdigit(*p)) p++;
        while (*p == ' ') p++;
    }
    size_t i = 0;
    while (*p && i + 1 < tam) {
        unsigned cp; int extra;
        if (*p < 0x80) { cp = *p; extra = 0; }
        else if ((*p & 0xE0) == 0xC0) { cp = *p & 0x1F; extra = 1; }
        else if ((*p & 0xF0) == 0xE0) { cp = *p & 0x0F; extra = 2; }
        else if ((*p & 0xF8) == 0xF0) { cp = *p & 0x07; extra = 3; }
        else { p++; continue; }                                       // byte solto: ignora
        p++;
        for (int k = 0; k < extra; k++) { if ((*p & 0xC0) != 0x80) break; cp = (cp << 6) | (*p & 0x3F); p++; }
        if (cp >= 0x20 && cp < 0x7F) out[i++] = (char)cp;
        else if (cp >= 0xC0 && cp <= 0xFF) out[i++] = latin[cp - 0xC0];
        else if (cp == '\t') out[i++] = ' ';
    }
    out[i] = 0;
    if (i == 0) snprintf(out, tam, "(sem nome)");
}

// "0x00335 Nome do jogo" -> aponta para "Nome do jogo" (sem copiar)
static const char *sem_codigo(const char *nome) {
    const char *p = nome;
    if (p[0] == '0' && (p[1] == 'x' || p[1] == 'X')) {
        p += 2;
        while (isxdigit((unsigned char)*p)) p++;
        while (*p == ' ') p++;
        return *p ? p : nome;
    }
    return nome;
}

// "0x00335 Nome do jogo" -> "00335" (os digitos hexadecimais do codigo do Checkpoint)
static int token_da_pasta(const char *nome, char *tok, size_t tam) {
    const char *p = nome;
    if (p[0] == '0' && (p[1] == 'x' || p[1] == 'X')) p += 2;
    size_t i = 0;
    while (((*p >= '0' && *p <= '9') || (*p >= 'A' && *p <= 'F') || (*p >= 'a' && *p <= 'f')) && i + 1 < tam) tok[i++] = *p++;
    tok[i] = 0;
    return i > 0;
}

// =====================================================================================================================
//  ICONE E NOME OFICIAL DO JOGO (lidos do proprio 3DS)
// =====================================================================================================================
// O Checkpoint so guarda o nome da pasta. O icone e o nome completo estao no arquivo SMDH de cada jogo instalado
// (ExeFS "icon"). Achamos o jogo pelo codigo: codigo do Checkpoint = (parte baixa do ID do titulo) >> 8.
typedef struct {
    char pasta[MAX_NOME];        // nome da pasta do Checkpoint (chave do cache)
    int estado;                  // 0 = vazio, 1 = carregado (com icone), 2 = sem icone (so o nome da pasta)
    C3D_Tex tex;                 // textura 64x64 RGB565 (o icone 48x48 ocupa o canto)
    Tex3DS_SubTexture sub;       // recorte 48x48 da textura
    char titulo[200];            // nome completo (UTF-8) vindo do SMDH, ou da pasta
    u64 tid;                     // ID completo do titulo (0 se nao achado)
} Info;
static Info cache[MAX_CACHE];
static int cache_prox = 0;       // proxima vaga a reciclar (rodizio simples)

static u64 g_ids[MAX_TITULOS]; static u8 g_media[MAX_TITULOS]; static int g_nids = 0;   // titulos de jogo instalados / no cartucho
static int g_idioma = 1;                                                                // idioma do sistema (indice do SMDH)

// Le a lista de jogos instalados (cartao SD) e do cartucho inserido. Se falhar, ficamos so com os nomes das pastas.
static void le_titulos(void) {
    static const FS_MediaType midias[2] = { MEDIATYPE_SD, MEDIATYPE_GAME_CARD };
    for (int m = 0; m < 2; m++) {
        u32 n = 0;
        if (R_FAILED(AM_GetTitleCount(midias[m], &n)) || n == 0) continue;
        if (n > 512) n = 512;
        static u64 tmp[512]; u32 lidos = 0;
        if (R_FAILED(AM_GetTitleList(&lidos, midias[m], n, tmp))) continue;
        for (u32 i = 0; i < lidos && g_nids < MAX_TITULOS; i++)
            if ((tmp[i] >> 32) == 0x00040000) { g_ids[g_nids] = tmp[i]; g_media[g_nids] = (u8)midias[m]; g_nids++; }   // so jogos
    }
}

// Procura o titulo cujo codigo bate com o do Checkpoint ("00335" -> ...0335xx). Aceita tambem o ID baixo inteiro (8 digitos).
static int acha_titulo(const char *tok) {
    unsigned long v = strtoul(tok, NULL, 16);
    for (int i = 0; i < g_nids; i++) {
        u32 baixo = (u32)g_ids[i];
        if (strlen(tok) >= 8 ? baixo == v : ((baixo >> 8) & 0xFFFFF) == v || baixo == v) return i;
    }
    return -1;
}

// Le o SMDH (0x36C0 bytes) do jogo. Primeiro tenta o arquivo manual sdmc:/3ds/GameModeHub3DS/icones/<codigo>.smdh.
static int le_smdh(const char *tok, int idx, u8 *buf) {
    char cam[160]; snprintf(cam, sizeof cam, DIR_ICONES "/%s.smdh", tok);
    FILE *f = fopen(cam, "rb");
    if (f) { size_t n = fread(buf, 1, 0x36C0, f); fclose(f); if (n == 0x36C0) return 1; }
    if (idx < 0) return 0;
    // ExeFS "icon" do titulo, aberto pelo arquivo (ARCHIVE_SAVEDATA_AND_CONTENT = 0x2345678a)
    u32 arq_path[4] = { (u32)g_ids[idx], (u32)(g_ids[idx] >> 32), g_media[idx], 0 };
    static const u32 file_path[5] = { 0x00000000, 0x00000000, 0x00000002, 0x6E6F6369, 0x00000000 };   // "icon"
    FS_Path ap = { PATH_BINARY, sizeof arq_path, arq_path }, fp = { PATH_BINARY, sizeof file_path, file_path };
    Handle h;
    if (R_FAILED(FSUSER_OpenFileDirectly(&h, ARCHIVE_SAVEDATA_AND_CONTENT, ap, fp, FS_OPEN_READ, 0))) return 0;
    u32 lidos = 0;
    Result r = FSFILE_Read(h, &lidos, 0, buf, 0x36C0);
    FSFILE_Close(h);
    return R_SUCCEEDED(r) && lidos == 0x36C0;
}

// Monta o Info de uma pasta (le o SMDH, converte o nome, cria a textura do icone).
static void carrega_info(Info *in, const char *pasta) {
    memset(&in->tex, 0, sizeof in->tex);
    snprintf(in->pasta, sizeof in->pasta, "%s", pasta);
    snprintf(in->titulo, sizeof in->titulo, "%s", sem_codigo(pasta));    // plano B: nome da pasta
    in->tid = 0; in->estado = 2;
    char tok[32]; if (!token_da_pasta(pasta, tok, sizeof tok)) return;
    int idx = acha_titulo(tok);
    if (idx >= 0) in->tid = g_ids[idx];
    static u8 smdh[0x36C0];
    if (!le_smdh(tok, idx, smdh) || memcmp(smdh, "SMDH", 4) != 0) return;

    // Nome: titulo do idioma do sistema (ou ingles, ou japones). Cada idioma: 0x80 curto + 0x100 longo + 0x80 editora (UTF-16).
    static const int ordem[3] = { -1, 1, 0 };
    for (int k = 0; k < 3; k++) {
        int lg = ordem[k] < 0 ? g_idioma : ordem[k];
        const u16 *t = (const u16 *)(smdh + 8 + 0x200 * lg);
        const u16 *nome = t[64] ? t + 64 : t;            // longo (t+64 u16 = +0x80 bytes) se existir, senao o curto
        if (!nome[0]) continue;
        u8 u8buf[400]; ssize_t n = utf16_to_utf8(u8buf, nome, 128);
        if (n <= 0) continue;
        if (n > (ssize_t)sizeof u8buf - 1) n = sizeof u8buf - 1;
        u8buf[n] = 0;
        for (u8 *c = u8buf; *c; c++) if (*c == '\n' || *c == '\r') *c = ' ';     // titulo e subtitulo viram uma linha so
        snprintf(in->titulo, sizeof in->titulo, "%s", (char *)u8buf);
        break;
    }

    // Icone grande 48x48 RGB565 em 0x24C0. Ja vem em blocos de 8x8 (ordem Morton), igual a textura do 3DS: copia bloco a bloco
    // para dentro de uma textura 64x64 (6x6 blocos no canto, textura tem 8 blocos por linha).
    if (!C3D_TexInit(&in->tex, 64, 64, GPU_RGB565)) return;
    memset(in->tex.data, 0, 64 * 64 * 2);
    const u8 *ico = smdh + 0x24C0;
    for (int by = 0; by < 6; by++)
        for (int bx = 0; bx < 6; bx++)
            memcpy((u8 *)in->tex.data + (by * 8 + bx) * 128, ico + (by * 6 + bx) * 128, 128);
    C3D_TexFlush(&in->tex);
    C3D_TexSetFilter(&in->tex, GPU_NEAREST, GPU_NEAREST);     // ampliar sem borrar
    in->sub.width = 48; in->sub.height = 48;
    in->sub.left = 0.0f; in->sub.right = 48.0f / 64.0f;
    in->sub.top = 1.0f; in->sub.bottom = 1.0f - 48.0f / 64.0f;
    in->estado = 1;
}

// Devolve o Info de uma pasta (usa o cache; recicla a vaga mais antiga quando enche)
static Info *info_de(const char *pasta) {
    for (int i = 0; i < MAX_CACHE; i++) if (cache[i].estado && strcmp(cache[i].pasta, pasta) == 0) return &cache[i];
    Info *in = &cache[cache_prox]; cache_prox = (cache_prox + 1) % MAX_CACHE;
    if (in->estado == 1) C3D_TexDelete(&in->tex);
    carrega_info(in, pasta);
    return in;
}

// =====================================================================================================================
//  ESTADO DA TELA
// =====================================================================================================================
enum { M_LOG, M_LISTA, M_MENU };                       // o que aparece na tela de baixo
static int g_modo = M_LOG;
#define LOG_MAX 14
static char g_log[LOG_MAX][96]; static int g_nlog = 0; // mensagens (modo M_LOG)
static char itens[MAX_ITENS][MAX_NOME];                // pastas listadas (jogos ou backups)
static int g_n = 0, g_sel = 0, g_topo = 0;             // lista: quantidade, selecionado, primeira linha visivel
static char g_titulo[64] = "GameModeHub 3DS", g_dica[160] = "";
static int g_lista_de_jogos = 0;                       // 1 = a tela de cima acompanha o item selecionado
static char g_foco[MAX_NOME] = "";                     // pasta do jogo mostrada em cima
static Info *g_finfo = NULL;
static char g_lin[4][160]; static int g_nlin = 0;      // nome do jogo quebrado em linhas (tela de cima)
static int g_nbackups = -1;                            // quantos backups o Checkpoint tem desse jogo

static int conta_pastas(const char *dir) {
    int n = 0; DIR *d = opendir(dir);
    if (!d) return 0;
    struct dirent *e;
    while ((e = readdir(d))) if (e->d_name[0] != '.' && e->d_type == DT_DIR) n++;
    closedir(d);
    return n;
}

// Define qual jogo aparece na tela de cima (so refaz o trabalho quando muda)
static void define_foco(const char *pasta) {
    if (!pasta || !pasta[0]) { g_foco[0] = 0; g_finfo = NULL; g_nlin = 0; return; }
    if (strcmp(g_foco, pasta) == 0) return;
    snprintf(g_foco, sizeof g_foco, "%s", pasta);
    g_finfo = info_de(pasta);
    g_nlin = quebra(g_finfo->titulo, 0.7f, 240.0f, g_lin, 4);
    char dir[400]; snprintf(dir, sizeof dir, "%s/%s", DIR_CHECKPOINT, pasta);
    g_nbackups = conta_pastas(dir);
}

// =====================================================================================================================
//  DESENHO
// =====================================================================================================================
static void faixa_titulo(float w, const char *tit) {
    C2D_DrawRectSolid(0, 0, 0.1f, w, 26, cPanel);
    C2D_DrawRectSolid(0, 26, 0.1f, w, 1, cLine);
    texto(10, 3, 0.6f, cAcc, tit);
}

static void desenha_topo(void) {
    faixa_titulo(400, "GameModeHub 3DS");
    texto_direita(392, 6, 0.45f, cDim, "v" VERSAO);
    if (!g_foco[0] || !g_finfo) {      // nada selecionado: tela de boas-vindas
        texto(60, 80, 0.9f, cFg, "Saves do 3DS no PC");
        texto(60, 116, 0.5f, cDim, "Escolha um jogo na tela de baixo.");
        texto(60, 136, 0.5f, cDim, g_ip[0] ? "Pareado com o GameModeHub do PC." : "Falta parear com o GameModeHub do PC.");
    } else {
        // moldura + icone ampliado 2x (96x96)
        C2D_DrawRectSolid(22, 52, 0.2f, 104, 104, cLine);
        C2D_DrawRectSolid(24, 54, 0.2f, 100, 100, cPanel);
        if (g_finfo->estado == 1) {
            C2D_Image im = { &g_finfo->tex, &g_finfo->sub };
            C2D_DrawImageAt(im, 26, 56, 0.3f, NULL, 2.0f, 2.0f);
        } else {
            texto(60, 78, 1.2f, cDim, "?");
        }
        for (int i = 0; i < g_nlin; i++) texto(140, 54 + i * 22, 0.7f, cFg, g_lin[i]);
        char tok[32] = ""; token_da_pasta(g_foco, tok, sizeof tok);
        float y = 54 + (g_nlin ? g_nlin : 1) * 22 + 8;
        char linha[96];
        snprintf(linha, sizeof linha, "Codigo 0x%s", tok); texto(140, y, 0.5f, cDim, linha); y += 18;
        if (g_finfo->tid) { snprintf(linha, sizeof linha, "ID %08lX-%08lX", (unsigned long)(g_finfo->tid >> 32), (unsigned long)g_finfo->tid); texto(140, y, 0.5f, cDim, linha); y += 18; }
        if (g_nbackups >= 0) { snprintf(linha, sizeof linha, "Backups do Checkpoint: %d", g_nbackups); texto(140, y, 0.5f, cDim, linha); }
    }
    C2D_DrawRectSolid(0, 214, 0.1f, 400, 1, cLine);
    char t[64]; snprintf(t, sizeof t, "Tema: %s", g_tema >= 0 ? TEMAS[g_tema].nome : "Personalizado");
    texto(10, 219, 0.45f, cDim, t);
    texto_direita(392, 219, 0.45f, cDim, "L/R tema   X cor propria");
}

static void desenha_base(void) {
    faixa_titulo(320, g_modo == M_MENU ? "Jogo" : g_titulo);
    if (g_modo == M_LOG) {
        // mostra as ultimas mensagens
        int ini = g_nlog > 13 ? g_nlog - 13 : 0;
        for (int i = ini; i < g_nlog; i++) texto_cabe(10, 34 + (i - ini) * 15.5f, 0.5f, cFg, g_log[i], 300);
        return;
    }
    if (g_modo == M_MENU) {
        texto_cabe(10, 34, 0.55f, cFg, g_foco[0] ? sem_codigo(g_foco) : "", 300);
        static const char *op[3][2] = { { "A", "Enviar um backup ao PC" }, { "Y", "Receber o save do PC" }, { "B", "Voltar" } };
        for (int i = 0; i < 3; i++) {
            float y = 70 + i * 44;
            C2D_DrawRectSolid(10, y, 0.2f, 300, 36, cPanel);
            C2D_DrawRectSolid(10, y, 0.25f, 40, 36, cAcc);
            texto(24, y + 5, 0.8f, cAccTxt, op[i][0]);
            texto(62, y + 9, 0.6f, cFg, op[i][1]);
        }
        texto(10, 214, 0.45f, cDim, "SELECT parear de novo   START sair");
        return;
    }
    // M_LISTA
    texto_cabe(10, 30, 0.45f, cDim, g_dica, 300);
    const int linhas = 9; const float h = 21;
    if (g_n == 0) texto(14, 60, 0.55f, cDim, "(nada aqui)");
    for (int i = g_topo; i < g_n && i < g_topo + linhas; i++) {
        float y = 54 + (i - g_topo) * h;
        int sel = i == g_sel;
        if (sel) { C2D_DrawRectSolid(6, y, 0.2f, 308, h - 1, cAcc); C2D_DrawRectSolid(6, y, 0.25f, 4, h - 1, cFg); }
        else if ((i - g_topo) % 2) C2D_DrawRectSolid(6, y, 0.2f, 308, h - 1, cPanel);
        texto_cabe(16, y + 1, 0.55f, sel ? cAccTxt : cFg, sem_codigo(itens[i]), 292);
    }
    if (g_n > linhas) {   // barra de rolagem
        float alt = 9 * h, bh = alt * linhas / g_n, by = 54 + alt * g_topo / g_n;
        C2D_DrawRectSolid(316, 54, 0.2f, 3, alt, cPanel);
        C2D_DrawRectSolid(316, by, 0.25f, 3, bh, cAcc);
    }
    C2D_DrawRectSolid(0, 214, 0.1f, 320, 1, cLine);
    char t[24]; snprintf(t, sizeof t, "%d de %d", g_n ? g_sel + 1 : 0, g_n);
    texto(10, 219, 0.45f, cDim, t);
}

// Desenha um quadro completo (as duas telas). Chamado a cada volta dos laracos de espera.
static void quadro(void) {
    C2D_TextBufClear(tb);
    C3D_FrameBegin(C3D_FRAME_SYNCDRAW);
    C2D_TargetClear(rt_top, cBg); C2D_SceneBegin(rt_top); desenha_topo();
    C2D_TargetClear(rt_bot, cBg); C2D_SceneBegin(rt_bot); desenha_base();
    C3D_FrameEnd(0);
}

// ---------- mensagens (substitui o antigo printf do console) ----------
static void limpa_base(void) { g_modo = M_LOG; g_nlog = 0; }
static void msg(const char *fmt, ...) {
    char buf[512];
    va_list a; va_start(a, fmt); vsnprintf(buf, sizeof buf, fmt, a); va_end(a);
    g_modo = M_LOG;
    char *p = buf;
    for (;;) {                                  // cada "\n" vira uma linha
        char *e = strchr(p, '\n');
        if (e) *e = 0;
        if (g_nlog == LOG_MAX) { memmove(g_log[0], g_log[1], sizeof g_log[0] * (LOG_MAX - 1)); g_nlog--; }
        snprintf(g_log[g_nlog++], sizeof g_log[0], "%s", p);
        if (!e) break;
        p = e + 1;
    }
    quadro();
}
static void espera_tecla(u32 tecla) {
    while (aptMainLoop()) {
        hidScanInput();
        if (hidKeysDown() & tecla) return;
        quadro();
    }
}

// =====================================================================================================================
//  CONFIGURACAO (sdmc:/3ds/GameModeHub3DS/config.txt)
// =====================================================================================================================
static void salva_cfg(void) {
    mkdir("sdmc:/3ds", 0777); mkdir(DIR_APP, 0777);
    FILE *f = fopen(ARQ_CFG, "w");
    if (!f) return;
    fprintf(f, "%s\n%s\n%s\n%06lX\n", g_ip, g_porta, g_token, (unsigned long)g_bg_rgb);
    fclose(f);
}
static void tira_nl(char *s) { size_t n = strlen(s); while (n && (s[n - 1] == '\n' || s[n - 1] == '\r')) s[--n] = 0; }
static void acha_tema_atual(void) {
    g_tema = -1;
    for (int i = 0; i < N_TEMAS; i++) if (TEMAS[i].rgb == g_bg_rgb) g_tema = i;
}
static void le_cfg(void) {
    FILE *f = fopen(ARQ_CFG, "r");
    if (!f) return;
    char cor_txt[16] = "";
    if (fgets(g_ip, sizeof g_ip, f)) tira_nl(g_ip);
    if (fgets(g_porta, sizeof g_porta, f)) tira_nl(g_porta);
    if (fgets(g_token, sizeof g_token, f)) tira_nl(g_token);
    if (fgets(cor_txt, sizeof cor_txt, f)) { tira_nl(cor_txt); if (strlen(cor_txt) == 6) g_bg_rgb = (u32)strtoul(cor_txt, NULL, 16); }
    fclose(f);
}

// ---------- teclados (swkbd) ----------
// Teclado numerico (endereco, porta, codigo de pareamento). com_ponto: libera "." para o endereco IP.
static int pergunta_num(const char *dica, char *buf, size_t tam, int com_ponto) {
    SwkbdState kb;
    swkbdInit(&kb, SWKBD_TYPE_NUMPAD, 2, (int)tam - 1);
    swkbdSetHintText(&kb, dica);
    if (com_ponto) swkbdSetNumpadKeys(&kb, '.', 0);
    swkbdSetInitialText(&kb, buf);
    swkbdSetFeatures(&kb, SWKBD_FIXED_WIDTH);
    char tmp[64] = "";
    SwkbdButton b = swkbdInputText(&kb, tmp, sizeof tmp);
    if (b != SWKBD_BUTTON_CONFIRM || !tmp[0]) return 0;
    strncpy(buf, tmp, tam - 1); buf[tam - 1] = 0;
    return 1;
}

// Cor propria: o usuario digita 6 digitos hexadecimais (RRGGBB), com ou sem "#".
static void pergunta_cor(void) {
    SwkbdState kb;
    swkbdInit(&kb, SWKBD_TYPE_NORMAL, 2, 7);
    swkbdSetHintText(&kb, "Cor de fundo RRGGBB (ex: 1E2A3A)");
    char tmp[16] = "";
    if (swkbdInputText(&kb, tmp, sizeof tmp) != SWKBD_BUTTON_CONFIRM) return;
    const char *p = tmp[0] == '#' ? tmp + 1 : tmp;
    if (strlen(p) != 6 || strspn(p, "0123456789abcdefABCDEF") != 6) return;      // invalida: ignora
    g_bg_rgb = (u32)strtoul(p, NULL, 16);
    acha_tema_atual(); aplica_tema(); salva_cfg();
}

// L/R trocam o tema, X pede uma cor propria. Chamado pelos laracos de lista e menu. Devolve 1 se algo mudou.
static int trata_tema(u32 k) {
    if (k & (KEY_L | KEY_R)) {
        int i = g_tema < 0 ? 0 : g_tema;
        i = (k & KEY_R) ? (i + 1) % N_TEMAS : (i + N_TEMAS - 1) % N_TEMAS;
        g_bg_rgb = TEMAS[i].rgb; g_tema = i; aplica_tema(); salva_cfg();
        return 1;
    }
    if (k & KEY_X) { pergunta_cor(); return 1; }
    return 0;
}

// =====================================================================================================================
//  HTTP SIMPLES (sockets nao bloqueantes + poll, com tempo limite)
// =====================================================================================================================
static int espera_fd(int fd, short ev, int ms) {
    struct pollfd p = { fd, ev, 0 };
    int r = poll(&p, 1, ms);
    return r > 0 && (p.revents & ev);
}

static int envia_tudo(int fd, const void *d, size_t n) {
    const char *p = d;
    while (n) {
        if (!espera_fd(fd, POLLOUT, 10000)) return 0;
        ssize_t w = send(fd, p, n, 0);
        if (w <= 0) return 0;
        p += w; n -= (size_t)w;
    }
    return 1;
}

// Faz uma requisicao. Devolve o codigo HTTP (>0) ou 0 se falhou. *saida e malloc (o chamador libera).
static int http(const char *metodo, const char *caminho, const void *corpo, size_t ncorpo, unsigned char **saida, size_t *nsaida) {
    if (saida) *saida = NULL;
    if (nsaida) *nsaida = 0;
    int fd = socket(AF_INET, SOCK_STREAM, 0);
    if (fd < 0) return 0;
    struct sockaddr_in a; memset(&a, 0, sizeof a);
    a.sin_family = AF_INET; a.sin_port = htons((u16)atoi(g_porta));
    if (inet_pton(AF_INET, g_ip, &a.sin_addr) != 1) { close(fd); return 0; }
    fcntl(fd, F_SETFL, fcntl(fd, F_GETFL, 0) | O_NONBLOCK);
    int rc = connect(fd, (struct sockaddr *)&a, sizeof a);
    if (rc < 0 && errno != EINPROGRESS) { close(fd); return 0; }
    if (rc < 0 && !espera_fd(fd, POLLOUT, 6000)) { close(fd); return 0; }

    char cab[512];
    int n = snprintf(cab, sizeof cab, "%s %s HTTP/1.1\r\nHost: %s:%s\r\nX-GMH-Token: %s\r\nContent-Type: application/octet-stream\r\nContent-Length: %u\r\nConnection: close\r\n\r\n",
                     metodo, caminho, g_ip, g_porta, g_token, (unsigned)ncorpo);
    if (!envia_tudo(fd, cab, (size_t)n) || (ncorpo && !envia_tudo(fd, corpo, ncorpo))) { close(fd); return 0; }

    size_t cap = 8192, len = 0;
    unsigned char *buf = malloc(cap + 1);
    if (!buf) { close(fd); return 0; }
    long fim_cab = -1, tam_corpo = -1; int status = 0;
    for (;;) {
        if (fim_cab >= 0 && tam_corpo >= 0 && len >= (size_t)(fim_cab + tam_corpo)) break;
        if (!espera_fd(fd, POLLIN, 10000)) break;
        if (len == cap) {
            if (cap >= (size_t)MAX_ARQ + 8192) break;
            cap *= 2; unsigned char *nb = realloc(buf, cap + 1);
            if (!nb) { free(buf); close(fd); return 0; }
            buf = nb;
        }
        ssize_t r = recv(fd, buf + len, cap - len, 0);
        if (r <= 0) break;
        len += (size_t)r; buf[len] = 0;
        if (fim_cab < 0) {   // achou o fim do cabecalho: le o status e o Content-Length
            char *e = strstr((char *)buf, "\r\n\r\n");
            if (e) {
                fim_cab = (long)(e - (char *)buf) + 4;
                sscanf((char *)buf, "HTTP/1.%*d %d", &status);
                char *cl = strcasestr((char *)buf, "Content-Length:");
                tam_corpo = (cl && cl < e) ? atol(cl + 15) : 0;
            }
        }
    }
    close(fd);
    if (fim_cab < 0 || status == 0) { free(buf); return 0; }
    size_t nb = len - (size_t)fim_cab;
    if (saida) { memmove(buf, buf + fim_cab, nb); buf[nb] = 0; *saida = buf; if (nsaida) *nsaida = nb; }
    else free(buf);
    return status;
}

// pega "campo":"valor" de um JSON simples (sem aninhamento)
static int json_str(const char *j, const char *campo, char *out, size_t tam) {
    char chave[64]; snprintf(chave, sizeof chave, "\"%s\":\"", campo);
    const char *p = strstr(j, chave);
    if (!p) return 0;
    p += strlen(chave);
    size_t i = 0;
    while (*p && *p != '"' && i + 1 < tam) { if (*p == '\\' && p[1]) p++; out[i++] = *p++; }
    out[i] = 0;
    return 1;
}

// codifica um texto para ir na URL (%XX); "/" tambem e codificado (caminhos relativos viajam como %2F)
static void codifica(const char *s, char *out, size_t tam) {
    static const char *hex = "0123456789ABCDEF";
    size_t i = 0;
    for (; *s && i + 4 < tam; s++) {
        unsigned char c = (unsigned char)*s;
        if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '.' || c == '-' || c == '_') out[i++] = (char)c;
        else { out[i++] = '%'; out[i++] = hex[c >> 4]; out[i++] = hex[c & 15]; }
    }
    out[i] = 0;
}

// =====================================================================================================================
//  PAREAMENTO
// =====================================================================================================================
// O usuario digita endereco, porta e o codigo de 6 digitos que o GameModeHub mostra (aba "Saves do 3DS" ou "Celular").
static int parear(void) {
    limpa_base(); define_foco("");
    snprintf(g_titulo, sizeof g_titulo, "Pareamento com o PC");
    msg("No PC: GameModeHub > Saves do 3DS.");
    msg("Veja o endereco, a porta e o codigo.\n");
    if (!pergunta_num("Endereco do PC (ex: 192.168.0.10)", g_ip, sizeof g_ip, 1)) return 0;
    if (!pergunta_num("Porta (veja no GameModeHub)", g_porta, sizeof g_porta, 0)) return 0;
    char codigo[16] = "";
    if (!pergunta_num("Codigo de 6 digitos", codigo, sizeof codigo, 0)) return 0;
    char corpo[128]; snprintf(corpo, sizeof corpo, "code=%s&nome=Nintendo%%203DS", codigo);
    g_token[0] = 0;
    unsigned char *r; size_t nr;
    int st = http("POST", "/pair", corpo, strlen(corpo), &r, &nr);
    if (st == 200 && r && json_str((char *)r, "token", g_token, sizeof g_token)) {
        free(r); salva_cfg(); msg("Pareado com sucesso!"); return 1;
    }
    if (st == 401) msg("Codigo incorreto ou vencido.");
    else if (st == 429) msg("Muitas tentativas. Espere 1 minuto.");
    else if (st == 0) msg("Nao consegui falar com o PC.\nConfira o Wi-Fi, o endereco e a porta.");
    else msg("O PC respondeu erro %d.", st);
    free(r);
    return 0;
}

// =====================================================================================================================
//  LISTAS
// =====================================================================================================================
// Preenche itens[] com as pastas (ou tudo) de um diretorio, em ordem alfabetica
static int lista_dir(const char *dir, int so_pastas) {
    int n = 0;
    DIR *d = opendir(dir);
    if (!d) return 0;
    struct dirent *e;
    while ((e = readdir(d)) && n < MAX_ITENS) {
        if (e->d_name[0] == '.') continue;
        if (so_pastas && e->d_type != DT_DIR) continue;
        strncpy(itens[n], e->d_name, MAX_NOME - 1); itens[n][MAX_NOME - 1] = 0; n++;
    }
    closedir(d);
    for (int i = 1; i < n; i++) {   // ordem alfabetica simples (insercao)
        char t[MAX_NOME]; strcpy(t, itens[i]); int j = i - 1;
        while (j >= 0 && strcasecmp(itens[j], t) > 0) { strcpy(itens[j + 1], itens[j]); j--; }
        strcpy(itens[j + 1], t);
    }
    return n;
}

// Mostra a lista itens[0..n) e espera uma escolha.
// Devolve o indice, -1 = voltar (B), -2 = parear de novo (SELECT), -3 = sair (START).
// de_jogos: 1 = a tela de cima acompanha o item selecionado (icone + nome completo).
static int escolhe(const char *titulo, const char *dica, int n, int de_jogos) {
    snprintf(g_titulo, sizeof g_titulo, "%s", titulo);
    snprintf(g_dica, sizeof g_dica, "%s", dica);
    g_modo = M_LISTA; g_n = n; g_sel = 0; g_topo = 0; g_lista_de_jogos = de_jogos;
    const int linhas = 9;
    for (;;) {
        if (g_lista_de_jogos && n > 0) define_foco(itens[g_sel]);
        quadro();
        hidScanInput();
        u32 k = hidKeysDown();
        if (!aptMainLoop()) return -1;
        if (k & KEY_DOWN && g_sel + 1 < n) g_sel++;
        if (k & KEY_UP && g_sel > 0) g_sel--;
        if (k & KEY_RIGHT) g_sel = (g_sel + 10 < n) ? g_sel + 10 : n - 1;
        if (k & KEY_LEFT) g_sel = (g_sel > 10) ? g_sel - 10 : 0;
        if (g_sel < 0) g_sel = 0;
        if (g_sel < g_topo) g_topo = g_sel;
        if (g_sel >= g_topo + linhas) g_topo = g_sel - linhas + 1;
        trata_tema(k);
        if (k & KEY_A && n > 0) return g_sel;
        if (k & KEY_B) return -1;
        if (k & KEY_SELECT) return -2;
        if (k & KEY_START) return -3;
    }
}

// =====================================================================================================================
//  ENVIAR UM BACKUP AO PC
// =====================================================================================================================
static int le_arquivo(const char *caminho, unsigned char **d, size_t *n) {
    FILE *f = fopen(caminho, "rb");
    if (!f) return 0;
    fseek(f, 0, SEEK_END); long tam = ftell(f); fseek(f, 0, SEEK_SET);
    if (tam < 0 || tam > MAX_ARQ) { fclose(f); return 0; }
    *d = malloc((size_t)tam + 1);
    if (!*d) { fclose(f); return 0; }
    *n = fread(*d, 1, (size_t)tam, f);
    fclose(f);
    return *n == (size_t)tam;
}

// Junta os arquivos de uma pasta, inclusive subpastas (ate 4 niveis), como caminhos relativos "sub/arq.bin".
static char nomes[MAX_ARQS][MAX_REL];
static int g_nn, g_estourou;
static void junta(const char *base, const char *rel, int nivel) {
    char dir[640];
    if (rel[0]) snprintf(dir, sizeof dir, "%s/%s", base, rel); else snprintf(dir, sizeof dir, "%s", base);
    DIR *d = opendir(dir);
    if (!d) return;
    struct dirent *e;
    while ((e = readdir(d))) {
        if (e->d_name[0] == '.') continue;
        char r[MAX_REL];
        int n = rel[0] ? snprintf(r, sizeof r, "%s/%s", rel, e->d_name) : snprintf(r, sizeof r, "%s", e->d_name);
        if (n < 0 || n >= (int)sizeof r) { g_estourou = 1; continue; }
        if (e->d_type == DT_DIR) { if (nivel < 3) junta(base, r, nivel + 1); else g_estourou = 1; continue; }
        if (g_nn >= MAX_ARQS) { g_estourou = 1; break; }
        strcpy(nomes[g_nn++], r);
    }
    closedir(d);
}

static void envia_backup(const char *pasta_jogo, const char *backup, const char *tok) {
    char dir[512]; snprintf(dir, sizeof dir, "%s/%s/%s", DIR_CHECKPOINT, pasta_jogo, backup);
    g_nn = 0; g_estourou = 0;
    junta(dir, "", 0);
    int nn = g_nn;
    if (nn == 0) { limpa_base(); msg("Backup vazio."); return; }
    if (g_estourou) { limpa_base(); msg("Este backup tem arquivos demais ou\ncaminhos longos demais para enviar."); return; }

    // confirmacao
    limpa_base(); snprintf(g_titulo, sizeof g_titulo, "Enviar ao PC");
    msg("Enviar \"%.34s\" ao PC?", backup);
    msg("O save do PC sera trocado.\nO atual vai para uma pasta de backup.\n\nA = enviar    B = cancelar");
    for (;;) {
        hidScanInput(); u32 k = hidKeysDown();
        if (k & KEY_B || !aptMainLoop()) return;
        if (k & KEY_A) break;
        quadro();
    }
    limpa_base();
    // nome do jogo (ASCII) que o PC mostra na tela dele
    char nome_jogo[MAX_NOME], enc_jogo[256];
    Info *inf = info_de(pasta_jogo);
    so_ascii(inf->titulo, nome_jogo, sizeof nome_jogo, 1);
    codifica(nome_jogo, enc_jogo, sizeof enc_jogo);
    for (int i = 0; i < nn; i++) {
        char arq[800]; snprintf(arq, sizeof arq, "%s/%s", dir, nomes[i]);
        unsigned char *dados; size_t nd;
        if (!le_arquivo(arq, &dados, &nd)) { msg("Nao li %s", nomes[i]); return; }
        char enc[512], cam[1024];
        codifica(nomes[i], enc, sizeof enc);
        snprintf(cam, sizeof cam, "/3ds/enviar?id=%s&nome=%s&jogo=%s%s", tok, enc, enc_jogo, i == 0 ? "&limpar=1" : "");
        unsigned char *r; size_t nr;
        int st = http("POST", cam, dados, nd, &r, &nr);
        free(dados);
        if (st != 200) {
            char erro[160] = "";
            if (r) json_str((char *)r, "erro", erro, sizeof erro);
            msg("Falhou em %s (%d)\n%s", nomes[i], st, erro); free(r); return;
        }
        free(r);
        msg("Enviado: %s (%u bytes)", nomes[i], (unsigned)nd);
    }
    snprintf(dir, sizeof dir, "/3ds/confirmar?id=%s", tok);
    unsigned char *r; size_t nr;
    int st = http("POST", dir, "", 0, &r, &nr);
    char txt[200] = "";
    if (r) { if (!json_str((char *)r, "resumo", txt, sizeof txt)) json_str((char *)r, "erro", txt, sizeof txt); }
    if (st == 200) msg("\nPronto! %s", txt); else msg("\nO PC nao aceitou (%d):\n%s", st, txt);
    free(r);
}

// =====================================================================================================================
//  RECEBER O SAVE DO PC
// =====================================================================================================================
// Acha no JSON de /3ds/jogos o jogo cujo "id" ou "curto" vale v e copia os caminhos dos arquivos dele para nomes_out
static int acha_jogo(const char *json, unsigned long v, char nomes_out[][MAX_REL], int max) {
    const char *p = json;
    while ((p = strstr(p, "{\"id\":\"")) != NULL) {
        const char *prox = strstr(p + 5, "{\"id\":\"");
        char id[16] = "", curto[16] = "";
        json_str(p, "id", id, sizeof id); json_str(p, "curto", curto, sizeof curto);
        if (strtoul(id, NULL, 16) == v || strtoul(curto, NULL, 16) == v) {
            const char *a = strstr(p, "\"arquivos\":[");
            if (!a || (prox && a > prox)) return 0;
            const char *fim = strchr(a, ']');
            int n = 0; const char *q = a;
            while ((q = strstr(q, "\"nome\":\"")) != NULL && q < fim && n < max) {
                q += 8; size_t i = 0;
                while (*q && *q != '"' && i + 1 < MAX_REL) { if (*q == '\\' && q[1]) q++; nomes_out[n][i++] = *q++; }
                nomes_out[n][i] = 0; n++;
            }
            return n;
        }
        p = p + 5;
    }
    return 0;
}

// Baixa os arquivos do save do emulador para uma pasta NOVA do Checkpoint (GMH-PC, GMH-PC-2...): o Checkpoint depois restaura.
static void recebe_do_pc(const char *pasta_jogo, const char *tok) {
    limpa_base(); snprintf(g_titulo, sizeof g_titulo, "Receber do PC");
    unsigned char *lista; size_t nl;
    int st = http("GET", "/3ds/jogos", NULL, 0, &lista, &nl);
    if (st != 200 || !lista) { msg(st == 401 ? "Pareamento invalido. Aperte SELECT\nna lista de jogos para parear de novo." : "Nao consegui falar com o PC (%d).", st); free(lista); return; }
    int nn = acha_jogo((char *)lista, strtoul(tok, NULL, 16), nomes, MAX_ARQS);
    free(lista);
    if (nn == 0) { msg("O PC nao tem save desse jogo\n(ou o emulador ainda nao o criou).\nAbra o jogo uma vez no Azahar."); return; }

    // pasta nova dentro do jogo: GMH-PC, GMH-PC-2, ...
    char dest[512]; int k = 1;
    do { snprintf(dest, sizeof dest, k == 1 ? "%s/%s/GMH-PC" : "%s/%s/GMH-PC-%d", DIR_CHECKPOINT, pasta_jogo, k); k++; } while (access(dest, F_OK) == 0 && k < 100);
    mkdir(dest, 0777);
    for (int i = 0; i < nn; i++) {
        char enc[512], cam[768]; codifica(nomes[i], enc, sizeof enc);
        snprintf(cam, sizeof cam, "/3ds/baixar?id=%s&nome=%s", tok, enc);
        unsigned char *d; size_t nd;
        st = http("GET", cam, NULL, 0, &d, &nd);
        if (st != 200 || !d) { msg("Falhou em %s (%d)", nomes[i], st); free(d); return; }
        char arq[800]; snprintf(arq, sizeof arq, "%s/%s", dest, nomes[i]);
        for (char *s = strchr(arq + strlen(dest) + 1, '/'); s; s = strchr(s + 1, '/')) { *s = 0; mkdir(arq, 0777); *s = '/'; }   // cria as subpastas
        FILE *f = fopen(arq, "wb");
        if (!f || fwrite(d, 1, nd, f) != nd) { msg("Nao consegui gravar %s", nomes[i]); if (f) fclose(f); free(d); return; }
        fclose(f); free(d);
        msg("Recebido: %s (%u bytes)", nomes[i], (unsigned)nd);
    }
    msg("\nPronto! Abra o Checkpoint, escolha\neste jogo e restaure o backup\n\"%s\".", strrchr(dest, '/') + 1);
}

// =====================================================================================================================
//  MENU DE UM JOGO
// =====================================================================================================================
static void menu_jogo(const char *pasta_jogo) {
    char tok[32];
    if (!token_da_pasta(pasta_jogo, tok, sizeof tok)) { limpa_base(); msg("Nao entendi o codigo desta pasta:\n%s", pasta_jogo); espera_tecla(KEY_A | KEY_B); return; }
    define_foco(pasta_jogo);
    for (;;) {
        g_modo = M_MENU;
        quadro();
        hidScanInput(); u32 k = hidKeysDown();
        if (!aptMainLoop() || (k & KEY_B)) return;
        trata_tema(k);
        if (k & KEY_A) {   // escolher qual backup do Checkpoint enviar
            char dir[512]; snprintf(dir, sizeof dir, "%s/%s", DIR_CHECKPOINT, pasta_jogo);
            int n = lista_dir(dir, 1);
            int s = escolhe("Escolha o backup", "A = enviar   B = voltar", n, 0);
            if (s >= 0) { char b[MAX_NOME]; strcpy(b, itens[s]); envia_backup(pasta_jogo, b, tok); espera_tecla(KEY_A | KEY_B); }
            define_foco(pasta_jogo);
        }
        if (k & KEY_Y) { recebe_do_pc(pasta_jogo, tok); espera_tecla(KEY_A | KEY_B); }
    }
}

// =====================================================================================================================
//  PRINCIPAL
// =====================================================================================================================
int main(void) {
    gfxInitDefault();
    C3D_Init(C3D_DEFAULT_CMDBUF_SIZE);
    C2D_Init(C2D_DEFAULT_MAX_OBJECTS);
    C2D_Prepare();
    rt_top = C2D_CreateScreenTarget(GFX_TOP, GFX_LEFT);
    rt_bot = C2D_CreateScreenTarget(GFX_BOTTOM, GFX_LEFT);
    tb = C2D_TextBufNew(4096);
    tbm = C2D_TextBufNew(1024);
    cfguInit(); amInit();
    { u8 lg = 1; if (R_SUCCEEDED(CFGU_GetSystemLanguage(&lg)) && lg < 12) g_idioma = lg; }
    le_cfg(); acha_tema_atual(); aplica_tema();
    le_titulos();

    u32 *buf_soc = memalign(0x1000, 0x100000);
    if (!buf_soc || socInit(buf_soc, 0x100000) != 0) {
        msg("Nao consegui iniciar a rede.\nAperte START.");
        espera_tecla(KEY_START);
        goto fim;
    }
    if (!g_token[0]) {
        if (!parear()) { msg("\nSem pareamento nao da para usar.\nAperte START e tente de novo."); espera_tecla(KEY_START); goto fim; }
    }

    for (;;) {   // lista de jogos (pastas do Checkpoint)
        int n = lista_dir(DIR_CHECKPOINT, 1);
        int s = escolhe("Escolha o jogo", n ? "A abrir   SELECT parear   START sair" : "Nenhuma pasta em 3ds/Checkpoint/saves: faca um backup no Checkpoint.", n, 1);
        hidScanInput();
        if (!aptMainLoop()) break;
        if (s == -2) { parear(); espera_tecla(KEY_A | KEY_B); continue; }
        if (s == -1 || s == -3) break;
        char pasta[MAX_NOME]; strcpy(pasta, itens[s]);
        menu_jogo(pasta);
    }
fim:
    socExit(); free(buf_soc);
    for (int i = 0; i < MAX_CACHE; i++) if (cache[i].estado == 1) C3D_TexDelete(&cache[i].tex);
    C2D_TextBufDelete(tb); C2D_TextBufDelete(tbm);
    amExit(); cfguExit();
    C2D_Fini(); C3D_Fini(); gfxExit();
    return 0;
}
