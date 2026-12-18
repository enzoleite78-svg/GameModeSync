// =====================================================================================================================
//  GameModeSync 3DS  (versao 0.8)
// ---------------------------------------------------------------------------------------------------------------------
//  O QUE E
//    Programa "homebrew" (.3dsx) para o Nintendo 3DS. Leva os backups de save do Checkpoint para o PC (onde o app
//    GameModeSync os guarda na nuvem) e traz de volta, pela rede Wi-Fi local.
//    NAO mexe no save do jogo: so le/escreve nas pastas de backup do Checkpoint (sdmc:/3ds/Checkpoint/saves).
//
//  COMO FALA COM O PC  (servidor: Core/Servidor.cs e Core/Ponte3ds.cs, GET /3ds/estado opcional)
//    POST /pair?...  corpo "code=123456&nome=Nintendo 3DS"  -> devolve {"token":"..."} (pareamento, 1 vez)
//    GET  /3ds/jogos                  -> lista de jogos do emulador com seus arquivos (caminhos relativos "sub/arq")
//    GET  /3ds/baixar?id=&nome=       -> bytes de um arquivo do save do emulador
//    POST /3ds/enviar?id=&nome=&jogo= -> manda um arquivo (corpo = bytes); "limpar=1" no primeiro zera a area temporaria
//    POST /3ds/confirmar?id=          -> nova versao na nuvem
//    Todas (menos /pair) levam o cabecalho X-GMH-Token com o token guardado no config.
//
//  ARQUIVOS NO CARTAO SD
//    sdmc:/3ds/GameModeSync3DS/config.txt   linhas: endereco do PC, porta, token, cor de fundo (RRGGBB, opcional)
//    sdmc:/3ds/GameModeSync3DS/icones/<codigo>.smdh  (opcional) icone/nome para um jogo que o 3DS nao informa sozinho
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
#include "gms.h"
#include "idiomas.h"
#define VERSAO "0.9"
#define DIR_APP "sdmc:/3ds/GameModeSync3DS"
#define DIR_ANTIGO "sdmc:/3ds/GameModeHub3DS"   // pasta do app antigo: so lida (tema, idioma e icones), nunca alterada
#define ARQ_CFG DIR_APP "/config.txt"
#define DIR_ICONES DIR_APP "/icones"
#define DIR_CHECKPOINT "sdmc:/3ds/Checkpoint/saves"
char g_ip[32] = "", g_porta[8] = "", g_token[128] = "";

// =====================================================================================================================
//  TEMA (cores)
// =====================================================================================================================
// Cores prontas (L/R troca). A ultima posicao "Personalizada" e a que o usuario digita com X.
typedef struct { const char *nome; u32 rgb; } Tema;
static const Tema TEMAS[] = {
    { "Escuro",    0x14181F }, { "Preto",    0x000000 }, { "Azul",     0x12233F }, { "Verde",    0x0F2A1E },
    { "Turquesa",  0x103435 }, { "Vermelho", 0x3A1518 }, { "Cinza",    0x3A3F47 }, { "Claro",    0xEEF1F5 },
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
    cAcc = claro ? C2D_Color32(0x0A, 0x72, 0x72, 255) : C2D_Color32(0x14, 0xA3, 0xA3, 255);       // destaque (verde do GameModeSync)
    cAccTxt = claro ? C2D_Color32(255, 255, 255, 255) : C2D_Color32(0x08, 0x20, 0x14, 255);       // texto sobre o destaque
}

// =====================================================================================================================
//  TEXTO (citro2d)
// =====================================================================================================================
static C3D_RenderTarget *rt_top, *rt_bot;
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
    if (i == 0) snprintf(out, tam, TR(0));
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

// Le o SMDH (0x36C0 bytes) do jogo. Primeiro tenta o arquivo manual sdmc:/3ds/GameModeSync3DS/icones/<codigo>.smdh
// (ou o da pasta do app antigo).
static int le_smdh(const char *tok, int idx, u8 *buf) {
    char cam[160]; snprintf(cam, sizeof cam, DIR_ICONES "/%s.smdh", tok);
    FILE *f = fopen(cam, "rb");
    if (!f) { snprintf(cam, sizeof cam, DIR_ANTIGO "/icones/%s.smdh", tok); f = fopen(cam, "rb"); }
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
static char selo[MAX_ITENS][6], data_envio[MAX_ITENS][24];
static int foco;
static float progresso;
static char itens[MAX_ITENS][MAX_NOME];                // pastas listadas (jogos ou backups)
static int g_n = 0, g_sel = 0, g_topo = 0;             // lista: quantidade, selecionado, primeira linha visivel
static char g_titulo[64] = "GameModeSync 3DS", g_dica[160] = "";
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
    faixa_titulo(400, "GameModeSync 3DS");
    texto_direita(392, 6, 0.45f, cDim, "v" VERSAO);
    if (!g_foco[0] || !g_finfo) {      // nada selecionado: tela de boas-vindas
        texto(60, 80, 0.9f, cFg, TR(1));
        texto(60, 116, 0.5f, cDim, TR(2));
        texto(60, 136, 0.5f, cDim, g_ip[0] ? TR(3) : TR(4));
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
        snprintf(linha, sizeof linha, TR(5), tok); texto(140, y, 0.5f, cDim, linha); y += 18;
        if (g_finfo->tid) { snprintf(linha, sizeof linha, "ID %08lX-%08lX", (unsigned long)(g_finfo->tid >> 32), (unsigned long)g_finfo->tid); texto(140, y, 0.5f, cDim, linha); y += 18; }
        if (foco>=0 && foco<MAX_ITENS) {
            snprintf(linha,sizeof linha,"%s  %s%s",selo[foco],data_envio[foco],data_envio[foco][0]?" UTC":"");
            texto(140,184,0.52f,cAcc,linha);
        }
        if (g_nbackups >= 0) { snprintf(linha, sizeof linha, TR(6), g_nbackups); texto(140, y, 0.5f, cDim, linha); }
    }
    C2D_DrawRectSolid(0, 214, 0.1f, 400, 1, cLine);
    char t[64]; snprintf(t, sizeof t, TR(7), g_tema >= 0 ? cores_ui[g_tema][idioma_ui] : TR(8));
    texto(10, 219, 0.45f, cDim, t);
    texto_direita(392, 219, 0.45f, cDim, TR(9));
}

static void desenha_base(void) {
    faixa_titulo(320, g_modo == M_MENU ? TR(10) : g_titulo);
    if (g_modo == M_LOG) {
        // mostra as ultimas mensagens
        if (progresso>0) C2D_DrawRectSolid(10,230,0.3f,300*progresso,6,cAcc);
        int ini = g_nlog > 13 ? g_nlog - 13 : 0;
        for (int i = ini; i < g_nlog; i++) texto_cabe(10, 34 + (i - ini) * 15.5f, 0.5f, cFg, g_log[i], 300);
        return;
    }
    if (g_modo == M_MENU) {
        texto_cabe(10, 34, 0.55f, cFg, g_foco[0] ? sem_codigo(g_foco) : "", 300);
        const char *op[3][2] = { { "A", TR(11) }, { "Y", TR(12) }, { "B", TR(13) } };
        for (int i = 0; i < 3; i++) {
            float y = 70 + i * 44;
            C2D_DrawRectSolid(10, y, 0.2f, 300, 36, cPanel);
            C2D_DrawRectSolid(10, y, 0.25f, 40, 36, cAcc);
            texto(24, y + 5, 0.8f, cAccTxt, op[i][0]);
            texto(62, y + 9, 0.6f, cFg, op[i][1]);
        }
        texto(10, 214, 0.45f, cDim, TR(14));
        return;
    }
    // M_LISTA
    texto_cabe(10, 30, 0.45f, cDim, g_dica, 300);
    const int linhas = 7; const float h = 21;
    if (g_n == 0) texto(14, 60, 0.55f, cDim, TR(15));
    for (int i = g_topo; i < g_n && i < g_topo + linhas; i++) {
        float y = 54 + (i - g_topo) * h;
        int sel = i == g_sel;
        if (sel) { C2D_DrawRectSolid(6, y, 0.2f, 308, h - 1, cAcc); C2D_DrawRectSolid(6, y, 0.25f, 4, h - 1, cFg); }
        else if ((i - g_topo) % 2) C2D_DrawRectSolid(6, y, 0.2f, 308, h - 1, cPanel);
        texto_cabe(16, y + 1, 0.55f, sel ? cAccTxt : cFg, g_lista_de_jogos ? sem_codigo(itens[i]) : itens[i], 264);
        if (g_lista_de_jogos) {
            u32 cor=!strcmp(selo[i],"OK") ? C2D_Color32(47,179,107,255) :
                !strcmp(selo[i],"↑") ? C2D_Color32(228,165,38,255) :
                !strcmp(selo[i],"↓") ? C2D_Color32(59,142,234,255) : cDim;
            texto(283,y+1,0.51f,sel?cAccTxt:cor,selo[i]);
        }
    }
    if (g_n > linhas) {   // barra de rolagem
        float alt = 7 * h, bh = alt * linhas / g_n, by = 54 + alt * g_topo / g_n;
        C2D_DrawRectSolid(316, 54, 0.2f, 3, alt, cPanel);
        C2D_DrawRectSolid(316, by, 0.25f, 3, bh, cAcc);
    }
    C2D_DrawRectSolid(0, 214, 0.1f, 320, 1, cLine);
    char t[24]; snprintf(t, sizeof t, "%d / %d", g_n ? g_sel + 1 : 0, g_n);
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
static void limpa_base(void) { progresso=0; g_modo = M_LOG; g_nlog = 0; }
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
        if (hidKeysDown() & (tecla|KEY_TOUCH)) return;
        quadro();
    }
}

// =====================================================================================================================
//  CONFIGURACAO (sdmc:/3ds/GameModeSync3DS/config.txt)
// =====================================================================================================================
static void salva_cfg(void) {
    mkdir("sdmc:/3ds", 0777); mkdir(DIR_APP, 0777);
    FILE *f = fopen(ARQ_CFG, "w");
    if (!f) return;
    fprintf(f, "%s\n%s\n%s\n%06lX\n", g_ip, g_porta, g_token, (unsigned long)g_bg_rgb);
    fprintf(f,"%d\n",idioma_ui);
    fclose(f);
}
static void tira_nl(char *s) { size_t n = strlen(s); while (n && (s[n - 1] == '\n' || s[n - 1] == '\r')) s[--n] = 0; }
static void acha_tema_atual(void) {
    g_tema = -1;
    for (int i = 0; i < N_TEMAS; i++) if (TEMAS[i].rgb == g_bg_rgb) g_tema = i;
}
static void le_cfg(void) {
    FILE *f = fopen(ARQ_CFG, "r");
    int antigo = 0;
    if (!f) { f = fopen(DIR_ANTIGO "/config.txt", "r"); antigo = 1; }   // primeira vez com o nome novo
    if (!f) return;
    char cor_txt[16] = "";
    if (fgets(g_ip, sizeof g_ip, f)) tira_nl(g_ip);
    if (fgets(g_porta, sizeof g_porta, f)) tira_nl(g_porta);
    if (fgets(g_token, sizeof g_token, f)) tira_nl(g_token);
    if (fgets(cor_txt, sizeof cor_txt, f)) { tira_nl(cor_txt); if (strlen(cor_txt) == 6) g_bg_rgb = (u32)strtoul(cor_txt, NULL, 16); }
    if(fgets(cor_txt,sizeof cor_txt,f) && cor_txt[0]>='0' && cor_txt[0]<='2') idioma_ui=cor_txt[0]-'0';
    fclose(f);
    // do app antigo vem so o tema, o idioma e o endereco: o pareamento pode ser de outro programa (GameModeHub), entao pareia de novo
    if (antigo) g_token[0] = 0;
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
    swkbdSetHintText(&kb, TR(16));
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
//  PAREAMENTO
// =====================================================================================================================
// O usuario digita endereco, porta e o codigo de 6 digitos que o GameModeSync mostra (aba "Saves do 3DS" ou "Celular").
static int escolhe(const char *,const char *,int,int);
static int certo(void) {
    unsigned char *r=NULL; size_t nr; char app[64]={0};
    int ok=http("GET","/ping",NULL,0,&r,&nr)==200 && r && json_str((char*)r,"app",app,sizeof app) && !strcmp(app,"GameModeSync");
    free(r); return ok;
}

static int buscar_pc(void) {
    int u=socket(AF_INET,SOCK_DGRAM,IPPROTO_UDP);
    if (u<0) return 0;
    struct sockaddr_in a={0}; a.sin_family=AF_INET; a.sin_port=htons(5051);
    if (bind(u,(struct sockaddr*)&a,sizeof a)<0) { close(u); return 0; }
    char ips[16][32],portas[16][8],ip0[32],porta0[8];
    strcpy(ip0,g_ip); strcpy(porta0,g_porta);
    int n=0;
    msg(TR(17));
    for (int t=0;t<50 && n<16 && aptMainLoop();t++) {
        if (!espera_fd(u,POLLIN,100)) continue;
        struct sockaddr_in de; socklen_t len=sizeof de;
        char m[400],nome[64],porta[8];
        int tam=recvfrom(u,m,sizeof m-1,0,(struct sockaddr*)&de,&len);
        if (tam<=0) continue;
        m[tam]=0;
        if (sscanf(m,"GMH_SERVER|%*[^|]|%5[0-9]|%63[^|]",porta,nome)!=2) continue;
        u32 ip=ntohl(de.sin_addr.s_addr);
        if (ip>>24!=10 && ip>>20!=0xAC1 && ip>>16!=0xC0A8 && ip>>16!=0xA9FE) continue;
        if (!inet_ntop(AF_INET,&de.sin_addr,g_ip,sizeof g_ip)) continue;
        strcpy(g_porta,porta);
        int repetido=0;
        for(int i=0;i<n;i++) if (!strcmp(ips[i],g_ip) && !strcmp(portas[i],porta)) repetido=1;
        if (repetido || !certo()) continue;
        strcpy(ips[n],g_ip); strcpy(portas[n],porta);
        snprintf(itens[n++],MAX_NOME,"%.50s %s:%s",nome,g_ip,g_porta);
    }
    close(u); strcpy(g_ip,ip0); strcpy(g_porta,porta0);
    if (!n) return 0;
    strcpy(itens[n],TR(18));
    int i=escolhe(TR(19),TR(20),n+1,0);
    if (i<0 || i==n) return 0;
    strcpy(g_ip,ips[i]); strcpy(g_porta,portas[i]); return 1;
}

static int parear_novo(void) {
    limpa_base(); define_foco("");
    snprintf(g_titulo, sizeof g_titulo, TR(21));
    msg(TR(22));
    msg(TR(23));
    if (!buscar_pc()) {
    if (!pergunta_num(TR(24), g_ip, sizeof g_ip, 1)) return 0;
    if (!pergunta_num(TR(25), g_porta, sizeof g_porta, 0)) return 0;
    }
    limpa_base();
    if (!certo()) { msg(TR(26)); return 0; }
    char codigo[16] = "";
    if (!pergunta_num(TR(27), codigo, sizeof codigo, 0)) return 0;
    char corpo[128]; snprintf(corpo, sizeof corpo, "code=%s&nome=Nintendo%%203DS", codigo);
    g_token[0] = 0;
    unsigned char *r; size_t nr;
    int st = http("POST", "/pair", corpo, strlen(corpo), &r, &nr);
    if (st == 200 && r && json_str((char *)r, "token", g_token, sizeof g_token)) {
        free(r); salva_cfg(); msg(TR(28)); return 1;
    }
    if (st == 401) msg(TR(29));
    else if (st == 429) msg(TR(30));
    else if (st == 0) msg(TR(31));
    else msg(TR(32), st);
    free(r);
    return 0;
}

// =====================================================================================================================
//  LISTAS
// =====================================================================================================================
// Preenche itens[] com as pastas (ou tudo) de um diretorio, em ordem alfabetica
static int parear(void) {
    char ip[32],porta[8],token[128];
    strcpy(ip,g_ip); strcpy(porta,g_porta); strcpy(token,g_token);
    if (parear_novo()) return 1;
    strcpy(g_ip,ip); strcpy(g_porta,porta); strcpy(g_token,token); return 0;
}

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
    const int linhas = 7;
    for (;;) {
        if (g_lista_de_jogos && n > 0) { foco=g_sel; define_foco(itens[g_sel]); }
        quadro();
        hidScanInput();
        u32 k = hidKeysDown();
        if (!aptMainLoop()) return -1;
        if (k & KEY_TOUCH) {
            touchPosition pos; hidTouchRead(&pos);
            int i=g_topo+(pos.py-54)/21;
            if(pos.py>=54 && pos.py<214 && i<n) { if(g_sel==i) return i; g_sel=i; }
        }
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
        if (de_jogos && k & KEY_Y) return -4;
        if (k & KEY_SELECT) return -2;
        if (k & KEY_START) return -3;
    }
}

// =====================================================================================================================
//  ENVIAR UM BACKUP AO PC
// =====================================================================================================================
static void consulta(int n) {
    unsigned char *r; size_t nr;
    int status=http("GET","/3ds/estado",NULL,0,&r,&nr);
    int ok=status==200;
    if (!ok && status !=404) {
        limpa_base();
        msg("%s",status==401?TR(58):TR(26));
        espera_tecla(KEY_A|KEY_B);
    }
    for (int i=0;i<n;i++) { strcpy(selo[i],ok?"○":"?"); data_envio[i][0]=0; }
    if (ok && r) {
        char *p=NULL;
        for(char *linha=strtok_r((char*)r,"\n",&p);linha;linha=strtok_r(NULL,"\n",&p)) {
            char hash[65],ultimo[65],data[24]; unsigned long id; int v;
            if (sscanf(linha,"%lx\t%64s\t%64s\t%d\t%23[^\t]",&id,hash,ultimo,&v,data)!=5) continue;
            for(int i=0;i<n;i++) {
                char tok[32];
                if(!token_da_pasta(itens[i],tok,sizeof tok)) continue;
                unsigned long cod=strtoul(tok,NULL,16);
                if(cod!=id && cod!=(id>>8)) continue;
                strcpy(data_envio[i],data);
                char base[300],dir[600],novo[600]="",local[65];
                snprintf(base,sizeof base,"%s/%s",DIR_CHECKPOINT,itens[i]);
                DIR *d=opendir(base); struct dirent *e; time_t recente=0;
                if(d) {
                    while((e=readdir(d))) {
                        if(e->d_name[0]=='.') continue;
                        snprintf(dir,sizeof dir,"%s/%.255s",base,e->d_name);
                        struct stat st;
                        if(!stat(dir,&st) && S_ISDIR(st.st_mode) && st.st_mtime>=recente) {
                            recente=st.st_mtime; strcpy(novo,dir);
                        }
                    }
                    closedir(d);
                }
                strcpy(selo[i],!*novo?"↓":!assinatura(novo,local)?"?":!strcmp(local,hash)?"OK":!strcmp(local,ultimo)?"↓":"↑");
            }
        }
    }
    free(r);
}

static void envia_backup(const char *pasta_jogo, const char *backup, const char *tok) {
    char dir[512]; snprintf(dir, sizeof dir, "%s/%s/%s", DIR_CHECKPOINT, pasta_jogo, backup);
    g_nn = 0; g_estourou = 0;
    junta(dir, "", 0);
    int nn = g_nn;
    if (nn == 0) { limpa_base(); msg(TR(33)); return; }
    if (g_estourou) { limpa_base(); msg(TR(34)); return; }

    // confirmacao
    limpa_base(); snprintf(g_titulo, sizeof g_titulo, TR(35));
    msg(TR(36), backup);
    msg(TR(56));
    for (;;) {
        hidScanInput(); u32 k = hidKeysDown();
        if (k & KEY_B || !aptMainLoop()) return;
        if (k & KEY_TOUCH) { touchPosition pos; hidTouchRead(&pos); if(pos.px>=70) return; k|=KEY_A; }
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
        if (!le_arquivo(arq, &dados, &nd)) { msg(TR(37), nomes[i]); return; }
        char enc[512], cam[1024];
        codifica(nomes[i], enc, sizeof enc);
        snprintf(cam, sizeof cam, "/3ds/enviar?id=%s&nome=%s&jogo=%s%s", tok, enc, enc_jogo, i == 0 ? "&limpar=1" : "");
        unsigned char *r; size_t nr;
        int st = http("POST", cam, dados, nd, &r, &nr);
        free(dados);
        if (st != 200) {
            char erro[160] = "";
            if (r) json_str((char *)r, "erro", erro, sizeof erro);
            msg(TR(38), nomes[i], st, erro); free(r); return;
        }
        free(r);
        progresso=(float)(i+1)/nn;
        msg(TR(39), nomes[i], (unsigned)nd);
    }
    snprintf(dir, sizeof dir, "/3ds/confirmar?id=%s", tok);
    msg("%s", TR(62));
    unsigned char *r; size_t nr;
    g_espera = 120000;                 // o PC so responde depois de guardar no Google Drive
    int st = http("POST", dir, "", 0, &r, &nr);
    g_espera = 10000;
    char txt[200] = "";
    if (r) { if (!json_str((char *)r, "resumo", txt, sizeof txt)) json_str((char *)r, "erro", txt, sizeof txt); }
    if (st == 200) msg(TR(40), txt); else if (st == 0) msg("%s", TR(63)); else msg(TR(41), st, txt);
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

// Baixa os arquivos do save do emulador para uma pasta NOVA do Checkpoint (GameModeSync + data): o Checkpoint depois restaura.
static void recebe_do_pc(const char *pasta_jogo, const char *tok) {
    limpa_base(); snprintf(g_titulo, sizeof g_titulo, TR(49));
    unsigned char *lista; size_t nl;
    int st = http("GET", "/3ds/jogos", NULL, 0, &lista, &nl);
    if (st != 200 || !lista) { msg(st == 401 ? TR(58) : TR(59), st); free(lista); return; }
    int nn = acha_jogo((char *)lista, strtoul(tok, NULL, 16), nomes, MAX_ARQS);
    free(lista);
    if (nn == 0) { msg(TR(60)); return; }

    if (!strcmp(selo[foco],"↑")) {
        msg(TR(55));
        while (aptMainLoop()) { hidScanInput(); u32 k=hidKeysDown(); if(k&KEY_B) return; if(k&KEY_TOUCH) { touchPosition pos; hidTouchRead(&pos); if(pos.px>=85) return; k|=KEY_A; } if(k&KEY_A) break; quadro(); }
    }
    time_t agora=time(NULL); char data[40],dest[512],final[512];
    strftime(data,sizeof data,"%Y-%m-%d %H-%M-%S",localtime(&agora));
    int k=0;
    do {
        snprintf(final,sizeof final,"%s/%s/GameModeSync %s-%d",DIR_CHECKPOINT,pasta_jogo,data,++k);
        snprintf(dest,sizeof dest,"%s/%s/.gms-%s-%d",DIR_CHECKPOINT,pasta_jogo,data,k);
    } while (access(final,F_OK)==0 || access(dest,F_OK)==0);
    if(mkdir(dest,0777)) { msg(TR(50)); return; }
    for (int i = 0; i < nn; i++) {
        if(strstr(nomes[i],"..") || strpbrk(nomes[i],"\\:") || nomes[i][0]=='/') { msg(TR(51)); return; }
        char enc[512], cam[768]; codifica(nomes[i], enc, sizeof enc);
        snprintf(cam, sizeof cam, "/3ds/baixar?id=%s&nome=%s", tok, enc);
        unsigned char *d; size_t nd;
        st = http("GET", cam, NULL, 0, &d, &nd);
        if (st != 200 || !d) { msg(TR(52), nomes[i], st); free(d); return; }
        char arq[800]; snprintf(arq, sizeof arq, "%s/%s", dest, nomes[i]);
        for (char *s = strchr(arq + strlen(dest) + 1, '/'); s; s = strchr(s + 1, '/')) { *s = 0; mkdir(arq, 0777); *s = '/'; }   // cria as subpastas
        FILE *f = fopen(arq, "wb");
        if (!f || fwrite(d, 1, nd, f) != nd) { msg(TR(54), nomes[i]); if (f) fclose(f); free(d); return; }
        if(fclose(f)) { free(d); msg(TR(50)); return; }
        free(d); progresso=(float)(i+1)/nn;
        msg(TR(53), nomes[i], (unsigned)nd);
    }
    if(rename(dest,final)) { msg(TR(50)); return; }
    msg(TR(61), strrchr(final, '/') + 1);
}

// =====================================================================================================================
//  MENU DE UM JOGO
// =====================================================================================================================
static void menu_jogo(const char *pasta_jogo) {
    char tok[32];
    if (!token_da_pasta(pasta_jogo, tok, sizeof tok)) { limpa_base(); msg(TR(42), pasta_jogo); espera_tecla(KEY_A | KEY_B); return; }
    define_foco(pasta_jogo);
    for (;;) {
        g_modo = M_MENU;
        quadro();
        hidScanInput(); u32 k = hidKeysDown();
        if (!aptMainLoop() || (k & KEY_B)) return;
        trata_tema(k);
        if (k & KEY_TOUCH) {
            touchPosition pos; hidTouchRead(&pos);
            if(pos.py>=70 && pos.py<202) { int i=(pos.py-70)/44; if(i==2) return; k|=i?KEY_Y:KEY_A; }
        }
        if (k & KEY_A) {   // escolher qual backup do Checkpoint enviar
            char dir[512]; snprintf(dir, sizeof dir, "%s/%s", DIR_CHECKPOINT, pasta_jogo);
            int n = lista_dir(dir, 1);
            int s = escolhe(TR(43), TR(57), n, 0);
            if (s >= 0) { char b[MAX_NOME]; strcpy(b, itens[s]); envia_backup(pasta_jogo, b, tok); espera_tecla(KEY_A | KEY_B); return; }
            define_foco(pasta_jogo);
        }
        if (k & KEY_Y) { recebe_do_pc(pasta_jogo, tok); espera_tecla(KEY_A | KEY_B); return; }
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
    idioma_ui=g_idioma==9 ? 0 : g_idioma==5 ? 2 : 1;
    le_cfg(); acha_tema_atual(); aplica_tema();
    le_titulos();

    u32 *buf_soc = memalign(0x1000, 0x100000);
    if (!buf_soc || socInit(buf_soc, 0x100000) != 0) {
        msg(TR(44));
        espera_tecla(KEY_START);
        goto fim;
    }
    if (!g_token[0]) {
        if (!parear()) { msg(TR(45)); espera_tecla(KEY_START); goto fim; }
    }

    for (;;) {   // lista de jogos (pastas do Checkpoint)
        int n = lista_dir(DIR_CHECKPOINT, 1);
        consulta(n);
        int s = escolhe(TR(46), n ? TR(47) : TR(48), n, 1);
        hidScanInput();
        if (!aptMainLoop()) break;
        if(s==-4 || s==-2) {
            limpa_base(); define_foco("");
            snprintf(g_titulo,sizeof g_titulo,"%s",TR(s==-4?ABA_NUVEM:ABA_AJUSTES));
            msg("GameModeSync 3DS " VERSAO "\nPC %s:%s",g_ip,g_porta);
            if(s==-4) msg("%s",TR(LEGENDA));
            else msg("%s",TR(AJUSTAR));
            while(aptMainLoop()) {
                quadro(); hidScanInput(); u32 k=hidKeysDown();
                if(k&KEY_B) break;
                if(s==-2 && k&KEY_A) { parear(); espera_tecla(KEY_A|KEY_B); break; }
                if(s==-2 && k&KEY_Y) { idioma_ui=(idioma_ui+1)%3; salva_cfg(); break; }
                trata_tema(k);
            }
            continue;
        }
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
