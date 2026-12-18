// =====================================================================================================================
//  GameModeSync Switch  (versao 0.2)            ARQUIVO: main.c
// ---------------------------------------------------------------------------------------------------------------------
//  O QUE E
//    Programa homebrew (.nro) para o Nintendo Switch desbloqueado. Mostra os jogos que tem save e, com um botao, manda o save para
//    o PC, onde o GameModeSync guarda uma versao na nuvem. Tambem traz de volta, como backup do JKSV.
//
//  REGRA DE OURO: o save do jogo so e aberto em modo SOMENTE LEITURA (fsOpenReadOnlySaveDataFileSystem). Este programa nunca grava
//    num save: o que vem do PC vira uma pasta em sdmc:/JKSV/<jogo>/, e quem restaura e o JKSV, com a confirmacao da pessoa.
//
//  COMO FALA COM O PC (Core/Servidor.cs e Core/PonteSwitch.cs, GET /switch/estado opcional). Respostas em texto com TAB; acao = "OK" ou "ERRO" + mensagem.
//    POST /pair  corpo code=123456&nome=Nintendo Switch   -> {"token":"..."}
//    GET  /switch/jogos                                   -> E emulador usuario aviso | J chave data usuario
//    POST /switch/comecar?id&jogo&usuario&n&bytes ; /switch/pasta?id&nome ; /switch/enviar?id&nome&sha (corpo = arquivo)
//    POST /switch/confirmar?id                            -> OK estado(trocado|guardado|conflito) mensagem
//    POST /switch/aplicar?id&usuario                      -> compatibilidade com clientes antigos
//    GET  /switch/versoes?id ; /switch/arquivos?id&v ; /switch/baixar?id&v&nome
//    id = codigo do jogo em 16 digitos; saves do aparelho (nao de um usuario) levam "-aparelho".
//
//  ARQUIVOS: tela.c (desenho e letras) · jpeg.c (icones) · rede.c (HTTP e achar o PC) · main.c (jogos, envio, recebimento, telas)
//  NO CARTAO SD: sdmc:/switch/GameModeSync-Switch/config.txt (endereco, porta, token e nome do PC)
//  COMPILAR: devkitPro com libnx -> `make`. Nao precisa de nenhuma outra biblioteca.
// =====================================================================================================================
#include "rede.h"
#include "tela.h"
#include <dirent.h>
#include <stdarg.h>
#include <stdlib.h>
#include <string.h>
#include <strings.h>
#include <sys/stat.h>
#include <time.h>
#include <unistd.h>

#include "idiomas.h"
#define VERSAO "0.3"
#define DIR_APP "sdmc:/switch/GameModeSync-Switch"
#define CFG_ANTIGO "sdmc:/switch/GameModeHub-Switch/config.txt"   // do app antigo: so lido, nunca alterado
#define ARQ_CFG DIR_APP "/config.txt"
#define DIR_TEMP DIR_APP "/baixando"
#define DIR_JKSV "sdmc:/JKSV"
#define MAX_ARQ (300ull * 1024 * 1024)      // mesmo limite do PC
#define MAX_PROF 16
#define MAX_REL 690                         // caminho relativo dentro do save (o PC aceita ate 700)
#define MAX_CAM 1024

// cores (verde do GameModeSync)
static int claro;
#define C_FUNDO (claro ? COR(244,247,249) : COR(0x14, 0x18, 0x1F))
#define C_PAINEL (claro ? COR(255,255,255) : COR(0x1F, 0x25, 0x2F))
#define C_PAINEL2 (claro ? COR(214,226,230) : COR(0x2B, 0x33, 0x40))
#define C_TXT (claro ? COR(18,30,42) : COR(0xF2, 0xF2, 0xF2))
#define C_FRACO (claro ? COR(56,78,92) : COR(0x9A, 0xA4, 0xB2))
#define C_VERDE COR(0x14, 0xA3, 0xA3)
#define C_AMARELO COR(0xFF, 0xC8, 0x57)
#define C_PRETO COR(0x08, 0x20, 0x14)

typedef struct {
    u64 id; AccountUid uid; u8 tipo;        // tipo = FsSaveDataType_Account ou _Device
    char nome[0x201]; u32 *icone;
    char nuvem[65], ultimo[65];
    int selo; // -1 desconhecido, 0 nunca, 1 igual, 2 local diferente, 3 nuvem mudou
    char quando[24];                        // ultimo envio que o PC tem ("12/12 21:30")
} Jogo;
typedef struct { AccountUid uid; char nome[33]; } Usuario;

static Jogo *jogos; static int njogos;
static Usuario us[ACC_USER_LIST_SIZE]; static int nus, uatual;
static int *vis; static int nvis, sel, topo;      // jogos visiveis do usuario atual
static char g_emu[64], g_aviso[200]; static int g_ligado;
static PadState pad;

// =====================================================================================================================
//  ENTRADA (controle e toque)
// =====================================================================================================================
static int toque_x, toque_y, toque_solto; static int tocando, t0x, t0y;
static u64 le_botoes(void) {
    padUpdate(&pad);
    HidTouchScreenState t = { 0 }; toque_solto = 0;
    if (hidGetTouchScreenStates(&t, 1) && t.count > 0) {
        toque_x = t.touches[0].x; toque_y = t.touches[0].y;
        if (!tocando) { t0x = toque_x; t0y = toque_y; }
        tocando = 1;
    } else if (tocando) { tocando = 0; toque_solto = abs(toque_x - t0x) < 25 && abs(toque_y - t0y) < 25; }
#ifdef TESTE     // aperta os botoes escritos (em hexadecimal) em sdmc:/teste/botoes.txt
    FILE *f = fopen("sdmc:/teste/botoes.txt", "r");
    if (f) { unsigned long b = 0; int ok = fscanf(f, "%lx fim", &b); fclose(f); if (ok == 1) { remove("sdmc:/teste/botoes.txt"); return b; } }
#endif
    return padGetButtonsDown(&pad);
}
static int tocou(int x, int y, int w, int h) { return toque_solto && toque_x >= x && toque_x < x + w && toque_y >= y && toque_y < y + h; }

// =====================================================================================================================
//  PECAS DE TELA
// =====================================================================================================================
static int botao(int x, int y, const char *letra, const char *oque) {     // desenha (A) Enviar e devolve o x seguinte
    caixa(x, y, 32, 32, 16, C_TXT, 255); texto(x + (32 - largura(letra, 20)) / 2, y + 4, 20, C_FUNDO, letra);
    return x + 42 + texto(x + 42, y + 3, 22, C_TXT, oque) + 30;
}
static void cabecalho(void) {
    limpa(C_FUNDO);
    caixa(0, 0, LARG, 84, 0, C_PAINEL, 255);
    int w = texto(48, 22, 34, C_VERDE, "GameModeSync");
    texto(48 + w + 12, 34, 20, C_FRACO, "Switch " VERSAO);
    char t[160];
    if (g_ligado) snprintf(t, sizeof t, TR(0), g_pc); else snprintf(t, sizeof t, "%s", g_token[0] ? TR(1) : TR(2));
    int x = LARG - 48 - largura(t, 22);
    texto(x, 30, 22, g_ligado ? C_TXT : C_AMARELO, t);
    caixa(x - 24, 36, 12, 12, 6, g_ligado ? C_VERDE : C_AMARELO, 255);
}

// janela com titulo e texto por cima da tela. barra = 0..1000 ou -1 (sem barra)
static void janela(const char *titulo, const char *corpo, const char *a, const char *b, int barra) {
    caixa(0, 0, LARG, ALT, 0, 0xFF000000u, 150);
    caixa(240, 170, 800, 380, 24, C_PAINEL, 255); contorno(240, 170, 800, 380, 24, 2, C_PAINEL2);
    texto_cabe(284, 204, 32, C_TXT, titulo, 712);
    paragrafo(284, 262, 24, C_FRACO, corpo, 712);
    if (barra >= 0) {
        if (barra > 1000) barra = 1000;
        caixa(284, 440, 712, 16, 8, C_PAINEL2, 255);
        if (barra) caixa(284, 440, 16 + 696 * barra / 1000, 16, 8, C_VERDE, 255);
    }
    int x = 284;
    if (a) x = botao(x, 490, "A", a);
    if (b) botao(x, 490, "B", b);
}
static void desenha_grade(void);

// espera A ou B (tocar no botao da janela tambem serve). 1 = A, 0 = B. Sem o segundo botao, B tambem fecha.
static int pergunta(const char *titulo, const char *corpo, const char *a, const char *b) {
    desenha_grade(); janela(titulo, corpo, a, b, -1);
    int xb = 284 + 42 + largura(a, 22) + 30;
    while (appletMainLoop()) {
        tela_mostra();
        u64 k = le_botoes();
        if (k & HidNpadButton_A || tocou(284, 480, xb - 294, 52)) return 1;
        if (k & HidNpadButton_B || (b && tocou(xb, 480, 300, 52))) return 0;
    }
    return 0;
}
static void avisa(const char *titulo, const char *fmt, ...) {
    char t[1200]; va_list v; va_start(v, fmt); vsnprintf(t, sizeof t, fmt, v); va_end(v);
    pergunta(titulo, t, TR(3), NULL);
}

// ---------- progresso (atualiza no maximo 15x por segundo; B cancela) ----------
static char pr_tit[600], pr_txt[400]; static u64 pr_total, pr_feito, pr_ult; static int cancelou;
static int progresso(size_t n) {
    pr_feito += n;
    u64 agora = armTicksToNs(armGetSystemTick()) / 1000000;
    if (agora - pr_ult < 66) return !cancelou;
    pr_ult = agora;
    if (!appletMainLoop() || (le_botoes() & HidNpadButton_B)) cancelou = 1;
    desenha_grade(); janela(pr_tit, pr_txt, NULL, TR(4), pr_total ? (int)(pr_feito * 1000 / pr_total) : 0); tela_mostra();
    return !cancelou;
}
static void comeca_progresso(const char *tit, const char *txt) {
    snprintf(pr_tit, sizeof pr_tit, "%s", tit); snprintf(pr_txt, sizeof pr_txt, "%s", txt);
    pr_total = pr_feito = pr_ult = 0; cancelou = 0; progresso(0);
}
static int anda_sem_bytes(void) { return progresso(0); }

static int digita(const char *titulo, const char *guia, int max, int ponto, char *out, size_t tam) {
    SwkbdConfig k; char t[64] = "";
    if (R_FAILED(swkbdCreate(&k, 0))) return 0;
    swkbdConfigMakePresetDefault(&k); swkbdConfigSetType(&k, SwkbdType_NumPad);
    if (ponto) swkbdConfigSetLeftOptionalSymbolKey(&k, ".");
    swkbdConfigSetHeaderText(&k, titulo); swkbdConfigSetGuideText(&k, guia);
    swkbdConfigSetStringLenMax(&k, (u32)max); swkbdConfigSetStringLenMin(&k, 1);
    Result r = swkbdShow(&k, t, sizeof t); swkbdClose(&k);
    if (R_FAILED(r) || !t[0]) return 0;
    snprintf(out, tam, "%s", t); return 1;
}

// =====================================================================================================================
//  CONFIGURACAO E PAREAMENTO
// =====================================================================================================================
static void le_linha(FILE *f, char *o, int n) { if (fgets(o, n, f)) o[strcspn(o, "\r\n")] = 0; else o[0] = 0; }
static void le_cfg(void) {
    int antigo = 0;
    FILE *f = fopen(ARQ_CFG, "r");
    if (!f) { f = fopen(CFG_ANTIGO, "r"); antigo = 1; }      // primeira vez com o nome novo
    if (!f) return;
    le_linha(f, g_ip, sizeof g_ip); le_linha(f, g_porta, sizeof g_porta); le_linha(f, g_token, sizeof g_token); le_linha(f, g_pc, sizeof g_pc); fclose(f);
    // o app antigo pode ter pareado com o GameModeHub (outro programa, outra porta): pareia de novo com o GameModeSync
    if (antigo) g_token[0] = 0;
}
static void salva_cfg(void) {
    mkdir("sdmc:/switch", 0777); mkdir(DIR_APP, 0777);
    FILE *f = fopen(ARQ_CFG, "w"); if (!f) return;
    fprintf(f, "%s\n%s\n%s\n%s\n", g_ip, g_porta, g_token, g_pc); fclose(f);
}

static const char *chave(const Jogo *j) { static char c[32]; snprintf(c, sizeof c, "%016lX%s", j->id, j->tipo == FsSaveDataType_Device ? "-aparelho" : ""); return c; }
// nome do dono do save, como o PC guarda
static const char *dono(const Jogo *j) {
    if (j->tipo == FsSaveDataType_Device) return "Todos os usuários";
    for (int u = 0; u < nus; u++) if (!memcmp(&us[u].uid, &j->uid, sizeof(AccountUid))) return us[u].nome;
    return "";
}

// separa "a\tb\tc" no lugar; devolve quantos campos
static int campos(char *l, char **c, int max) { int n = 0; while (n < max) { c[n++] = l; char *t = strchr(l, '\t'); if (!t) break; *t = 0; l = t + 1; } return n; }
static char *linha(char *l) { char *p = strchr(l, '\n'); if (p) *p++ = 0; return p; }      // corta a linha e devolve o comeco da proxima

// pergunta ao PC o que ele ja tem. Devolve o codigo HTTP
static void estados(void);
static int atualiza_do_pc(void) {
    Pedido p = { .metodo = "GET", .caminho = "/switch/jogos", .espera_ms = 8000 };
    int st = g_token[0] ? http(&p) : 0;
    g_ligado = st == 200; g_emu[0] = g_aviso[0] = 0;
    if (st == 200) {
        for (int i = 0; i < njogos; i++) jogos[i].quando[0] = 0;
        for (char *l = p.resp, *prox; l && *l; l = prox) {
            prox = linha(l);
            char *c[4] = { 0 }; if (campos(l, c, 4) != 4) continue;
            if (c[0][0] == 'E') { snprintf(g_emu, sizeof g_emu, "%s", c[1]); snprintf(g_aviso, sizeof g_aviso, "%s", c[3]); }
            else for (int i = 0; i < njogos; i++) if (!strcmp(chave(&jogos[i]), c[1]) && !strcmp(dono(&jogos[i]), c[3])) snprintf(jogos[i].quando, sizeof jogos[i].quando, "%s", c[2]);
        }
        estados();
    } else if (p.resp) { char *t = strchr(p.resp, '\t'); snprintf(g_aviso, sizeof g_aviso, "%s", t ? t + 1 : TR(5)); }
    free(p.resp);
    return st;
}

static int escolhe(const char *, char **, char **, int);
static void parear(void) {
    char ip0[64], porta0[8], token0[128], pc0[64];      // se der errado, o pareamento antigo continua valendo
    strcpy(ip0, g_ip); strcpy(porta0, g_porta); strcpy(token0, g_token); strcpy(pc0, g_pc);
    comeca_progresso(TR(6), TR(7));
    int achou = procura_pc(5, "", anda_sem_bytes);
    if (achou > 1) {
        char *a[16], *b[16];
        for (int i=0;i<achou;i++) { a[i]=pcs[i]; b[i]=enderecos[i]; }
        int i=escolhe(TR(8),a,b,achou);
        if (i<0) goto volta;
        usa_pc(i);
    }
    if (cancelou) goto volta;
    if (!achou) {
        if (!pergunta(TR(9), TR(10), TR(11), TR(12))) goto volta;
        if (!digita(TR(13), "ex.: 192.168.0.10", 15, 1, g_ip, sizeof g_ip)) goto volta;
        if (!digita(TR(14), TR(15), 5, 0, g_porta, sizeof g_porta)) goto volta;
        snprintf(g_pc, sizeof g_pc, "%s", g_ip);
    }
    if (!servidor_certo()) { avisa(TR(16),TR(17)); goto volta; }
    char cod[16] = "", corpo[160], tit[160];
    snprintf(tit, sizeof tit, TR(18), g_pc);
    if (!pergunta(tit, TR(19), TR(20), TR(12))) goto volta;
    if (!digita(TR(21), "6 números", 6, 0, cod, sizeof cod)) goto volta;
    snprintf(corpo, sizeof corpo, "code=%s&nome=Nintendo%%20Switch", cod);
    Pedido p = { .metodo = "POST", .caminho = "/pair", .texto = corpo };
    rede_solta(); g_token[0] = 0;
    int st = http(&p);
    char *t = p.resp ? strstr(p.resp, "\"token\":\"") : NULL;
    if (st == 200 && t) {
        t += 9; size_t n = strcspn(t, "\""); if (n >= sizeof g_token) n = sizeof g_token - 1;
        memcpy(g_token, t, n); g_token[n] = 0; free(p.resp);
        salva_cfg(); atualiza_do_pc();
        avisa(TR(22), TR(23), g_pc);
        return;
    }
    free(p.resp);
    avisa(TR(24), "%s", st == 401 ? TR(25) : st == 429 ? TR(26)
          : TR(27));
volta:
    strcpy(g_ip, ip0); strcpy(g_porta, porta0); strcpy(g_token, token0); strcpy(g_pc, pc0); rede_solta();
}

// garante a ligacao antes de usar: tenta o endereco guardado; se mudou, procura o mesmo PC na rede
static int garante_pc(void) {
    if (!g_token[0]) { parear(); return g_ligado; }
    int st = atualiza_do_pc(); cancelou = 0;
    if (st == 0) {
        char ip0[64], porta0[8]; strcpy(ip0, g_ip); strcpy(porta0, g_porta);
        comeca_progresso(TR(6), TR(28));
        if (procura_pc(8, g_pc, anda_sem_bytes)) st = atualiza_do_pc();
        if (st == 200) salva_cfg(); else { strcpy(g_ip, ip0); strcpy(g_porta, porta0); }
    }
    if (st == 200) return 1;
    if (cancelou) return 0;
    if (st == 401) { if (pergunta(TR(29), TR(30), TR(31), TR(12))) parear(); return g_ligado; }
    if (st == 404) avisa(TR(32), TR(33));
    else if (st == 0) avisa(TR(1), TR(34));
    else avisa(TR(35), "%s", g_aviso);
    return 0;
}

// =====================================================================================================================
//  JOGOS COM SAVE
// =====================================================================================================================
enum { COLS = 6, LADO = 184, VAO = 16, X0 = 48, Y0 = 136, PASSO_Y = 258 };      // grade de jogos

static int ordem(const void *a, const void *b) { return strcasecmp(((const Jogo *)a)->nome, ((const Jogo *)b)->nome); }

static void le_jogo(Jogo *j) {     // nome e icone, do proprio Switch
    static NsApplicationControlData d; u64 n = 0; NacpLanguageEntry *l = NULL;
    snprintf(j->nome, sizeof j->nome, "Jogo %016lX", j->id);
    memset(&d, 0, sizeof d);
#ifdef TESTE     // jogos inventados: nome e icone vem de sdmc:/teste/<codigo>.txt e .jpg
    char tc[80]; snprintf(tc, sizeof tc, "sdmc:/teste/%016lX.txt", j->id); FILE *tf = fopen(tc, "r");
    if (tf) {
        le_linha(tf, j->nome, sizeof j->nome); fclose(tf); snprintf(tc, sizeof tc, "sdmc:/teste/%016lX.jpg", j->id);
        if ((tf = fopen(tc, "rb"))) { size_t l = fread(d.icon, 1, sizeof d.icon, tf); fclose(tf); int w, h; u32 *px = jpeg_abre(d.icon, l, &w, &h); if (px) { j->icone = reduz(px, w, h, LADO); free(px); } }
        return;
    }
#endif
    if (R_FAILED(nsGetApplicationControlData(NsApplicationControlSource_Storage, j->id, &d, sizeof d, &n)) || n < sizeof d.nacp || n > sizeof d) return;
    if (R_SUCCEEDED(nacpGetLanguageEntry(&d.nacp, &l)) && l && l->name[0]) { memcpy(j->nome, l->name, 0x200); j->nome[0x200] = 0; }
    for (char *c = j->nome; *c; c++) if (*c == '\n' || *c == '\t' || *c == '\r') *c = ' ';
    int w, h; u32 *px = jpeg_abre(d.icon, n - sizeof d.nacp, &w, &h);
    if (px) { j->icone = reduz(px, w, h, LADO); free(px); }
}

static int filtro;
static void filtra(void) {
    nvis = sel = topo = 0;
    for (int i = 0; i < njogos; i++) if ((jogos[i].tipo == FsSaveDataType_Device || (nus && !memcmp(&jogos[i].uid, &us[uatual].uid, sizeof(AccountUid)))) &&
        (!filtro || (filtro==1 && jogos[i].selo==2) || (filtro==2 && jogos[i].selo==0))) vis[nvis++] = i;
}

static Result le_jogos(void) {
    AccountUid ids[ACC_USER_LIST_SIZE]; s32 n = 0;
    if (R_SUCCEEDED(accountListAllUsers(ids, ACC_USER_LIST_SIZE, &n))) for (int i = 0; i < n; i++) {
        AccountProfile p; AccountProfileBase b = { 0 };
        us[nus].uid = ids[i]; snprintf(us[nus].nome, sizeof us[nus].nome, "Usuário %d", i + 1);
        if (R_SUCCEEDED(accountGetProfile(&p, ids[i]))) {
            if (R_SUCCEEDED(accountProfileGet(&p, NULL, &b)) && b.nickname[0]) snprintf(us[nus].nome, sizeof us[nus].nome, "%.32s", b.nickname);
            accountProfileClose(&p);
        }
        nus++;
    }
    static FsSaveDataInfo inf[32]; int cap = 0; s64 lidos = 0;
    FsSaveDataInfoReader r; Result rc = fsOpenSaveDataInfoReader(&r, FsSaveDataSpaceId_User);
    if (R_SUCCEEDED(rc)) {
        while (R_SUCCEEDED(rc = fsSaveDataInfoReaderRead(&r, inf, 32, &lidos)) && lidos > 0)
            for (int i = 0; i < lidos; i++) {
                if ((inf[i].save_data_type != FsSaveDataType_Account && inf[i].save_data_type != FsSaveDataType_Device) || !inf[i].application_id) continue;
                if (njogos == cap) { Jogo *nv = realloc(jogos, (cap + 64) * sizeof(Jogo)); if (!nv) break; jogos = nv; cap += 64; }
                Jogo *j = &jogos[njogos++]; memset(j, 0, sizeof *j); j->id = inf[i].application_id; j->uid = inf[i].uid; j->tipo = inf[i].save_data_type;
            }
        fsSaveDataInfoReaderClose(&r);
    }
    int feitos = 0;
    for (; feitos < njogos && appletMainLoop(); feitos++) {
        Jogo *j = &jogos[feitos];
        for (int k = 0; k < feitos; k++) if (jogos[k].id == j->id) {      // outro usuario tem o mesmo jogo: aproveita
            strcpy(j->nome, jogos[k].nome);
            if (jogos[k].icone && (j->icone = malloc(LADO * LADO * 4))) memcpy(j->icone, jogos[k].icone, LADO * LADO * 4);
            break;
        }
        if (j->nome[0]) continue;
        cabecalho(); texto_meio(LARG / 2, 310, 28, C_TXT, TR(36), 900);
        caixa(390, 370, 500, 12, 6, C_PAINEL2, 255); caixa(390, 370, 12 + 488 * feitos / njogos, 12, 6, C_VERDE, 255); tela_mostra();
        le_jogo(j);
    }
    njogos = feitos;
    if (njogos) qsort(jogos, njogos, sizeof(Jogo), ordem);
    vis = malloc((njogos + 1) * sizeof(int));
    // comeca no ultimo usuario que jogou; se ele nao tiver saves, no primeiro que tiver
    AccountUid ult; if (R_SUCCEEDED(accountGetLastOpenedUser(&ult))) for (int i = 0; i < nus; i++) if (!memcmp(&ult, &us[i].uid, sizeof ult)) uatual = i;
    filtra();
    for (int i = 0; i < nus && !nvis; i++) { uatual = i; filtra(); }
    return rc;
}

// =====================================================================================================================
//  TELA PRINCIPAL
// =====================================================================================================================
static int xj(int i) { return X0 + (i % COLS) * (LADO + VAO); }
static int yj(int i) { return Y0 + (i / COLS - topo) * PASSO_Y; }

static void desenha_grade(void) {
    cabecalho();
    char t[300];
    if (nus) {
        snprintf(t, sizeof t, TR(37), us[uatual].nome); int w = texto(48, 94, 26, C_TXT, t);
        if (nus > 1) { botao(48 + w + 24, 93, "L", ""); botao(48 + w + 62, 93, "R", TR(38)); }
    }
    texto(740,98,20,C_FRACO,filtro==1 ? TR(39) : filtro==2 ? TR(40) : TR(41));
    texto(968,98,20,C_FRACO,TR(42));
    if (nvis) { snprintf(t, sizeof t, "%d / %d", sel + 1, nvis); texto(LARG - 48 - largura(t, 22), 98, 22, C_FRACO, t); }
    else texto_meio(LARG / 2, 330, 28, C_FRACO, TR(43), 1100);
    for (int v = topo * COLS; v < nvis && v < (topo + 2) * COLS; v++) {
        Jogo *j = &jogos[vis[v]]; int x = xj(v), y = yj(v);
        if (j->icone) imagem(j->icone, LADO, x, y, 16);
        else {      // sem icone: a primeira letra do nome
            char in[8] = ""; u32 c; ssize_t n = decode_utf8(&c, (const u8 *)j->nome); memcpy(in, j->nome, n > 0 ? n : 1);
            caixa(x, y, LADO, LADO, 16, C_PAINEL2, 255); texto_meio(x + LADO / 2, y + 48, 72, C_FRACO, in, LADO);
        }
        if (g_ligado) {
            caixa(x+6,y+6,42,34,8,j->selo==2 ? C_AMARELO : j->selo==1 ? C_VERDE : j->selo==3 ? COR(59,142,234) : C_PAINEL2,255);
            texto_meio(x+27,y+9,22,j->selo==2 ? C_PRETO : C_TXT,j->selo==1 ? "OK" : j->selo==2 ? "↑" : j->selo==3 ? "↓" : j->selo==0 ? "○" : "?",40);
        }
        if (v == sel) contorno(x - 6, y - 6, LADO + 12, LADO + 12, 22, 5, C_VERDE);
        texto_cabe(x, y + LADO + 9, 20, v == sel ? C_TXT : C_FRACO, j->nome, LADO);
        if (j->quando[0]) { snprintf(t, sizeof t, "No PC: %s", j->quando); texto_cabe(x, y + LADO + 34, 18, C_VERDE, t, LADO); }
        else if (g_ligado) texto_cabe(x, y + LADO + 34, 18, C_FRACO, TR(44), LADO);
    }
    caixa(0, 656, LARG, 64, 0, C_PAINEL, 255);
    int x = 48;
    if (nvis) { x = botao(x, 672, "A", TR(45)); x = botao(x, 672, "X", TR(46)); x = botao(x, 672, "Y", TR(47)); }
    x = botao(x, 672, "-", g_token[0] ? TR(48) : TR(49)); botao(x, 672, "+", TR(50));
}

// =====================================================================================================================
//  ENVIAR
// =====================================================================================================================
typedef struct { char *cam; u64 tam; int pasta; } Item;
static Item *its; static int nits, capits; static u64 itsbytes; static char erro[600];

static void solta_itens(void) { for (int i = 0; i < nits; i++) free(its[i].cam); nits = 0; itsbytes = 0; }
static int poe_item(const char *cam, u64 tam, int pasta) {
    if (nits == capits) { Item *n = realloc(its, (capits + 256) * sizeof(Item)); if (!n) { snprintf(erro, sizeof erro, TR(51)); return 0; } its = n; capits += 256; }
    its[nits] = (Item){ strdup(cam), tam, pasta }; itsbytes += tam; return its[nits++].cam != NULL;
}
// lista tudo que ha no save ("base" + "rel"). 0 = deu erro (em "erro"): nunca manda um save pela metade
static int junta(const char *base, const char *rel, int prof) {
    char cam[MAX_CAM + 8], r[MAX_CAM]; snprintf(cam, sizeof cam, "%s/%s", base, rel);
    DIR *d = opendir(cam); struct dirent *e;
    if (!d) { snprintf(erro, sizeof erro, TR(52), rel[0] ? rel : TR(53)); return 0; }
    int ok = 1;
    while (ok && (e = readdir(d))) {
        if (!strcmp(e->d_name, ".") || !strcmp(e->d_name, "..")) continue;
        int n = snprintf(r, sizeof r, "%s%s%s", rel, rel[0] ? "/" : "", e->d_name);
        if (n > MAX_REL || prof >= MAX_PROF) { snprintf(erro, sizeof erro, TR(54)); ok = 0; break; }
        if (e->d_type == DT_DIR) { ok = poe_item(r, 0, 1) && junta(base, r, prof + 1); continue; }
        struct stat st; snprintf(cam, sizeof cam, "%s/%s", base, r);
        if (stat(cam, &st)) { snprintf(erro, sizeof erro, TR(55), r); ok = 0; }
        else if ((u64)st.st_size > MAX_ARQ) { snprintf(erro, sizeof erro, TR(56), r); ok = 0; }
        else ok = poe_item(r, (u64)st.st_size, 0);
    }
    closedir(d);
    return ok;
}

// faz um pedido de acao; devolve 1 se "OK" e copia a mensagem
static int acao(const char *cam, FILE *f, u64 tam, int espera, char *msg, size_t nmsg) {
    Pedido p = { .metodo = "POST", .caminho = cam, .envia = f, .tam = tam, .andou = progresso, .espera_ms = espera };
    int st = http(&p); msg[0] = 0;
    if (st == 0) { snprintf(msg, nmsg, TR(57)); g_ligado = 0; }
    else if (st == -1) snprintf(msg, nmsg, TR(58));
    else if (st == 401) snprintf(msg, nmsg, TR(59));
    else if (p.resp) { char *t = strchr(p.resp, '\t'); snprintf(msg, nmsg, "%s", t ? t + 1 : p.resp); }
    free(p.resp);
    return st == 200;
}
// as respostas de confirmar/aplicar sao "estado TAB texto": devolve o texto e deixa so o estado em msg
static char *separa(char *msg) { char *t = strchr(msg, '\t'); if (!t) return msg; *t = 0; return t + 1; }

enum { E_ERRO, E_GUARDADO };
// manda um save inteiro. "erro" recebe a mensagem final (boa ou ruim)
static int ordem_hash(const void *a,const void *b) { return memcmp(a,b,32); }

// Lê apenas. Uma falha de leitura nunca vale como igualdade.
static int comparar(Jogo *j) {
    FsFileSystem fs; FsSaveDataAttribute at={0};
    at.application_id=j->id; at.uid=j->uid; at.save_data_type=j->tipo;
    if (R_FAILED(fsOpenReadOnlySaveDataFileSystem(&fs,FsSaveDataSpaceId_User,&at))) return -1;
    if (fsdevMountDevice("save",fs)<0) { fsFsClose(&fs); return -1; }
    int r=-1, n=0; u8 *blocos=NULL;
    solta_itens();
    if (!junta("save:","",0) || !nits || !(blocos=calloc(nits,32))) goto fim;
    for (int i=0;i<nits;i++) {
        if (its[i].pasta) continue;
        char cam[MAX_CAM]; snprintf(cam,sizeof cam,"save:/%s",its[i].cam);
        FILE *f=fopen(cam,"rb"); if (!f) goto fim;
        static u8 buf[65536]; size_t l; u64 tam=0; u8 hash[32]; Sha256Context ctx;
        sha256ContextCreate(&ctx);
        while ((l=fread(buf,1,sizeof buf,f))) { sha256ContextUpdate(&ctx,buf,l); tam+=l; }
        int ok=!ferror(f) && tam==its[i].tam; fclose(f);
        if (!ok) goto fim;
        sha256ContextGetHash(&ctx,hash);
        sha256ContextCreate(&ctx); sha256ContextUpdate(&ctx,its[i].cam,strlen(its[i].cam)+1);
        sha256ContextUpdate(&ctx,hash,32); sha256ContextGetHash(&ctx,blocos+32*n++);
    }
    if (n) {
        u8 hash[32]; char hx[65]; qsort(blocos,n,32,ordem_hash);
        sha256CalculateHash(hash,blocos,n*32); hex(hash,32,hx);
        r=!strcasecmp(hx,j->nuvem) ? 1 : !strcasecmp(hx,j->ultimo) ? 3 : 2;
    }
fim:
    free(blocos); solta_itens(); fsdevUnmountDevice("save"); return r;
}

static void estados(void) {
    Pedido p={.metodo="GET",.caminho="/switch/estado",.espera_ms=8000};
    int ok=http(&p)==200;
    for (int i=0;i<njogos;i++) { jogos[i].selo=ok?0:-1; jogos[i].nuvem[0]=0; }
    if (ok) for(char *l=p.resp,*prox;l && *l;l=prox) {
        prox=linha(l); char *c[8];
        if (campos(l,c,8)!=8 || strlen(c[1])!=64) continue;
        for(int i=0;i<njogos;i++) {
            Jogo *j=&jogos[i]; char k[160]; snprintf(k,sizeof k,"%s/%s",chave(j),dono(j));
            if (strcmp(k,c[0])) continue;
            strcpy(j->nuvem,c[1]); snprintf(j->ultimo,65,"%.64s",c[2]);
            j->selo=comparar(j);
        }
    }
    free(p.resp);
}

static int envia(Jogo *j, int quieto) {
    static char cj[1600], cn[MAX_REL * 3 + 8], cam[4000]; char ch[32], cu[120], msg[500];
    strcpy(ch, chave(j)); codifica(j->nome, cj, sizeof cj); codifica(dono(j), cu, sizeof cu);
    int res = E_ERRO; erro[0] = 0;

    // SOMENTE LEITURA: daqui nada pode ser gravado no save do jogo
    FsFileSystem fs; FsSaveDataAttribute at = { 0 }; at.application_id = j->id; at.uid = j->uid; at.save_data_type = j->tipo;
    Result rc = fsOpenReadOnlySaveDataFileSystem(&fs, FsSaveDataSpaceId_User, &at);
    if (R_FAILED(rc)) { snprintf(erro, sizeof erro, TR(96), 2000 + R_MODULE(rc), R_DESCRIPTION(rc)); return E_ERRO; }
    if (fsdevMountDevice("save", fs) < 0) { snprintf(erro, sizeof erro, TR(60)); return E_ERRO; }

    solta_itens();
    if (!junta("save:", "", 0)) goto fim;
    int narq = 0, k = 0; for (int i = 0; i < nits; i++) narq += !its[i].pasta;
    if (!narq) { snprintf(erro, sizeof erro, TR(61)); goto fim; }
    pr_total = itsbytes + (u64)narq * 2048; pr_feito = 0;

    snprintf(cam, sizeof cam, "/switch/comecar?id=%s&jogo=%s&usuario=%s&n=%d&bytes=%lu", ch, cj, cu, narq, itsbytes);
    if (!acao(cam, NULL, 0, 0, msg, sizeof msg)) { snprintf(erro, sizeof erro, "%s", msg); goto fim; }
    for (int i = 0; i < nits; i++) {
        codifica(its[i].cam, cn, sizeof cn); int ok;
        if (its[i].pasta) { snprintf(cam, sizeof cam, "/switch/pasta?id=%s&nome=%s", ch, cn); ok = acao(cam, NULL, 0, 0, msg, sizeof msg); }
        else {
            k++; if (!quieto) snprintf(pr_txt, sizeof pr_txt, TR(62), k, narq);
            static u8 b[64 * 1024]; char c[MAX_CAM], hx[65]; u8 sh[32]; size_t n; u64 lido = 0;
            snprintf(c, sizeof c, "save:/%s", its[i].cam);
            FILE *f = fopen(c, "rb");
            if (!f) { snprintf(erro, sizeof erro, TR(55), its[i].cam); goto fim; }
            Sha256Context sc; sha256ContextCreate(&sc);
            while ((n = fread(b, 1, sizeof b, f)) > 0) { sha256ContextUpdate(&sc, b, n); lido += n; }
            sha256ContextGetHash(&sc, sh); hex(sh, 32, hx);
            if (lido != its[i].tam) { fclose(f); snprintf(erro, sizeof erro, TR(63), its[i].cam); goto fim; }
            snprintf(cam, sizeof cam, "/switch/enviar?id=%s&sha=%s&nome=%s", ch, hx, cn);
            ok = acao(cam, lido ? f : NULL, lido, 0, msg, sizeof msg); fclose(f); pr_feito += 2048;
        }
        if (!ok) { snprintf(erro, sizeof erro, "%s", msg); goto fim; }
    }
    snprintf(cam, sizeof cam, "/switch/confirmar?id=%s&quieto=%d", ch, quieto);
    int ok = acao(cam, NULL, 0, 120000, msg, sizeof msg); char *txt = separa(msg);
    if (ok) res = E_GUARDADO;
    snprintf(erro, sizeof erro, "%s", txt);
fim:
    solta_itens(); fsdevUnmountDevice("save");
    return res;
}

static void envia_um(Jogo *j) {
    if (!garante_pc()) return;
    comeca_progresso(j->nome, TR(64));
    int r = envia(j, 0); char m[600]; strcpy(m, erro);
    if (r == E_ERRO) { if (!cancelou) avisa(TR(65), "%s", m); return; }
    atualiza_do_pc();
    avisa(TR(22), "%s", m);
}

static void envia_todos(void) {
    if (!garante_pc()) return;
    char t[700]; snprintf(t, sizeof t, TR(66), nvis);

    if (!pergunta(TR(67), t, TR(68), TR(12))) return;
    int bom = 0, ruim = 0, iguais = 0; char falhas[500] = "";
    comeca_progresso(TR(69), "");
    for (int i = 0; i < nvis && !cancelou && g_ligado; i++) {
        Jogo *j = &jogos[vis[i]]; snprintf(pr_tit, sizeof pr_tit, "%s", j->nome); snprintf(pr_txt, sizeof pr_txt, TR(70), i + 1, nvis);
        pr_total = pr_feito = pr_ult = 0; progresso(0);
        if (j->selo == 1) { iguais++; continue; }
        if (j->selo == 3 || j->selo < 0) { ruim++; continue; }
        int r = envia(j, 1);
        if (r != E_ERRO) { bom++; continue; }
        if (cancelou) break;
        size_t l = strlen(falhas); if (++ruim <= 3) snprintf(falhas + l, sizeof falhas - l, "\n%.40s: %.80s", j->nome, erro);
    }
    int parou = cancelou || !g_ligado; atualiza_do_pc();

    char r[60] = ""; if (ruim) snprintf(r, sizeof r, TR(71), ruim);
    avisa(parou ? TR(72) : ruim ? TR(73) : TR(22), TR(74), bom, iguais, "", r, falhas);
}

// =====================================================================================================================
//  TRAZER DO PC (vira um backup do JKSV)
// =====================================================================================================================
// a pasta que o JKSV usa: a do codigo do jogo, se existir, ou o nome do jogo do jeito que o JKSV escreve
static void pasta_jksv(const Jogo *j, char *o, size_t n) {
    char nome[0x220]; size_t k = 0; int ascii = 1;
    for (const char *s = j->nome; *s;) {
        u32 c; ssize_t l = decode_utf8(&c, (const u8 *)s); if (l <= 0) { s++; continue; }
        s += l;
        if (c == 0xE9) c = 'e';
        if (c < 128 ? strchr(",/\\<>:\"|?*", (int)c) != NULL : c == 0x2122 || c == 0xA9 || c == 0xAE) c = ' ';
        if (c < 32 || c > 126) { ascii = 0; break; }
        nome[k++] = (char)c;
    }
    nome[k] = 0; while (k && (nome[k - 1] == ' ' || nome[k - 1] == '.')) nome[--k] = 0;
    struct stat st; snprintf(o, n, DIR_JKSV "/%016lX", j->id);
    if (!ascii || !k || (!stat(o, &st) && S_ISDIR(st.st_mode))) return;
    snprintf(o, n, DIR_JKSV "/%s", nome);
}

// o nome do arquivo vem da rede: nada de sair da pasta
static int nome_ok(const char *s) {
    if (!s[0] || strlen(s) > MAX_REL || strpbrk(s, "\\:")) return 0;
    for (;;) { size_t n = strcspn(s, "/"); if (!n || (n == 1 && s[0] == '.') || (n == 2 && s[0] == '.' && s[1] == '.')) return 0; if (!s[n]) return 1; s += n + 1; }
}

static int escolhe(const char *titulo, char **l1, char **l2, int n) {     // lista simples; -1 = voltar
    int s = 0, t = 0;
    while (appletMainLoop()) {
        desenha_grade(); caixa(0, 0, LARG, ALT, 0, 0xFF000000u, 150); caixa(240, 90, 800, 540, 24, C_PAINEL, 255);
        texto_cabe(284, 116, 30, C_TXT, titulo, 712);
        for (int i = t; i < n && i < t + 5; i++) {
            int y = 172 + (i - t) * 76; caixa(272, y, 736, 68, 12, i == s ? C_VERDE : C_PAINEL2, 255);
            texto_cabe(296, y + 8, 24, i == s ? C_PRETO : C_TXT, l1[i], 690); texto_cabe(296, y + 39, 18, i == s ? C_PRETO : C_FRACO, l2[i], 690);
        }
        int x = botao(284, 576, "A", TR(75)); botao(x, 576, "B", TR(12)); tela_mostra();
        u64 k = le_botoes();
        for (int i = t; i < n && i < t + 5; i++) if (tocou(272, 172 + (i - t) * 76, 736, 68)) { if (i == s) return s; s = i; }
        if (k & HidNpadButton_A) return s;
        if (k & HidNpadButton_B || tocou(x, 570, 200, 50)) return -1;
        if (k & HidNpadButton_AnyDown && s + 1 < n) s++;
        if (k & HidNpadButton_AnyUp && s) s--;
        if (s < t) t = s;
        if (s >= t + 5) t = s - 4;
    }
    return -1;
}

static int copia_arquivo(const char *de, const char *para) {
    static u8 b[64 * 1024]; size_t n; FILE *e = fopen(de, "rb"); if (!e) return 0;
    FILE *s = fopen(para, "wb"); if (!s) { fclose(e); return 0; }
    int ok = 1; while (ok && (n = fread(b, 1, sizeof b, e))) ok = fwrite(b, 1, n, s) == n;
    if (ferror(e)) ok = 0;
    fclose(e); return fclose(s) == 0 && ok;
}
// poe a pasta recebida no lugar. Mover e na hora; quando o sistema recusa (o emulador Eden nao sabe mover pasta), copia tudo.
static int move_pasta(const char *de, const char *para) {
    if (!rename(de, para)) return 1;
    struct stat st; if (mkdir(para, 0777) && (stat(para, &st) || !S_ISDIR(st.st_mode))) return 0;
    DIR *d = opendir(de); if (!d) return 0;
    struct dirent *e; int ok = 1;
    while (ok && (e = readdir(d))) {
        if (!strcmp(e->d_name, ".") || !strcmp(e->d_name, "..")) continue;
        char a[MAX_CAM + 300], b[MAX_CAM + 300]; int n1 = snprintf(a, sizeof a, "%s/%s", de, e->d_name), n2 = snprintf(b, sizeof b, "%s/%s", para, e->d_name);
        ok = n1 < MAX_CAM && n2 < MAX_CAM && (e->d_type == DT_DIR ? move_pasta(a, b) : copia_arquivo(a, b));
    }
    closedir(d); return ok;
}

static void traz(Jogo *j) {
    if (!garante_pc()) return;
    static char cam[4000], cn[MAX_REL * 3 + 8]; char ch[32], m[700]; strcpy(ch, chave(j)); snprintf(cam, sizeof cam, "/switch/versoes?id=%s", ch);
    Pedido p = { .metodo = "GET", .caminho = cam }; int st = http(&p);
    if (st != 200) { free(p.resp); avisa(TR(24), TR(76)); return; }
    char *id[40], *l1[40], *l2[40]; int n = 0;
    for (char *l = p.resp, *prox; l && *l && n < 40; l = prox) { prox = linha(l); char *c[3]; if (campos(l, c, 3) == 3) { id[n] = c[0]; l1[n] = c[1]; l2[n++] = c[2]; } }
    if (!n) { free(p.resp); avisa(TR(77), TR(78)); return; }
    if (j->selo==2 && !pergunta(TR(79),TR(80),TR(81),TR(12))) { free(p.resp); return; }
    int e = escolhe(TR(82), l1, l2, n);
    char v[40] = ""; if (e >= 0) snprintf(v, sizeof v, "%s", id[e]);
    free(p.resp);
    if (e < 0) return;

    comeca_progresso(j->nome, TR(83));
    mkdir("sdmc:/switch", 0777); mkdir(DIR_APP, 0777); fsdevDeleteDirectoryRecursively(DIR_TEMP); mkdir(DIR_TEMP, 0777);
    snprintf(cam, sizeof cam, "/switch/arquivos?id=%s&v=%s", ch, v);
    Pedido q = { .metodo = "GET", .caminho = cam, .andou = progresso, .espera_ms = 60000 }; st = http(&q);
    if (st != 200) { char *t = q.resp ? strchr(q.resp, '\t') : NULL; snprintf(m, sizeof m, "%s", t ? t + 1 : TR(76)); free(q.resp); if (!cancelou) avisa(TR(24), "%s", m); return; }
    for (char *l = q.resp; l && *l; l = strchr(l, '\n') ? strchr(l, '\n') + 1 : NULL) if (*l == 'F') pr_total += strtoull(l + 2, NULL, 10) + 1024;
    int feitos = 0; erro[0] = 0;
    for (char *l = q.resp, *prox; l && *l && !erro[0]; l = prox) {
        prox = linha(l);
        char *c[4] = { 0 }, dest[MAX_CAM]; int nc = campos(l, c, 4), pasta = c[0][0] == 'D'; const char *rel = pasta && nc == 2 ? c[1] : !pasta && nc == 4 ? c[3] : "";
        if (!nome_ok(rel)) { snprintf(erro, sizeof erro, TR(84)); break; }
        snprintf(dest, sizeof dest, DIR_TEMP "/%s", rel);
        if (pasta) { mkdir(dest, 0777); continue; }          // o PC manda as pastas antes, da de fora para a de dentro
        char hx[65]; u8 sh[32] = { 0 }; codifica(rel, cn, sizeof cn); snprintf(cam, sizeof cam, "/switch/baixar?id=%s&v=%s&nome=%s", ch, v, cn);
        FILE *f = fopen(dest, "wb"); if (!f) { snprintf(erro, sizeof erro, TR(85)); break; }
        Pedido b = { .metodo = "GET", .caminho = cam, .recebe = f, .sha = sh, .andou = progresso }; st = http(&b); free(b.resp);
        int fechou = fclose(f) == 0; hex(sh, 32, hx);
        if (st != 200) snprintf(erro, sizeof erro, TR(86));
        else if (!fechou || strcasecmp(hx, c[2])) snprintf(erro, sizeof erro, TR(87));
        else { feitos++; pr_feito += 1024; }
    }
    free(q.resp);
    if (erro[0] || !feitos) { strcpy(m, erro[0] ? erro : TR(61)); fsdevDeleteDirectoryRecursively(DIR_TEMP); if (!cancelou) avisa(TR(24), "%s", m); return; }

    // so agora aparece para o JKSV: pasta completa e conferida
    char dir[MAX_CAM], nome[80], fim[MAX_CAM + 90]; pasta_jksv(j, dir, sizeof dir); mkdir(DIR_JKSV, 0777); mkdir(dir, 0777);
    time_t agora = time(NULL); struct tm tm; localtime_r(&agora, &tm); struct stat sst; char base[40]; strftime(base, sizeof base, "PC %Y-%m-%d %H-%M", &tm);
    snprintf(nome, sizeof nome, "%s", base); snprintf(fim, sizeof fim, "%s/%s", dir, nome);
    for (int k = 2; !stat(fim, &sst) && k < 100; k++) { snprintf(nome, sizeof nome, "%s (%d)", base, k); snprintf(fim, sizeof fim, "%s/%s", dir, nome); }
    if (!move_pasta(DIR_TEMP, fim)) { fsdevDeleteDirectoryRecursively(fim); fsdevDeleteDirectoryRecursively(DIR_TEMP); avisa(TR(24), TR(88)); return; }
    fsdevDeleteDirectoryRecursively(DIR_TEMP);
    avisa(TR(89), TR(90), nome);
}

// =====================================================================================================================
//  PRINCIPAL
// =====================================================================================================================
static void erro_de_texto(const char *m) {      // se a tela bonita nao abrir, usa o console simples
    consoleInit(NULL); printf("\n GameModeSync Switch\n\n %s\n\n Aperte + para sair.\n", m);
    while (appletMainLoop()) { padUpdate(&pad); if (padGetButtonsDown(&pad) & HidNpadButton_Plus) break; consoleUpdate(NULL); }
    consoleExit(NULL);
}

int main(int argc, char **argv) {
    padConfigureInput(8, HidNpadStyleSet_NpadStandard); padInitializeAny(&pad); hidInitializeTouchScreen();
    setInitialize(); u64 idioma=0; setGetSystemLanguage(&idioma); idioma_ui=!strncmp((char*)&idioma,"pt",2)?0:!strncmp((char*)&idioma,"es",2)?2:1; plInitialize(PlServiceType_User); nsInitialize();
    if (R_FAILED(accountInitialize(AccountServiceType_System))) accountInitialize(AccountServiceType_Application);
    Result rede = socketInitializeDefault();
    if (!tela_inicia()) { erro_de_texto(TR(91)); goto fim; }
    appletSetAutoSleepDisabled(true);
    le_cfg();
    Result rc = le_jogos();
    if (!vis) goto fim;
    if (R_FAILED(rc)) avisa(TR(92), "O Switch recusou o acesso (%04d-%04d). Abra o programa pelo menu homebrew do Atmosphère.", 2000 + R_MODULE(rc), R_DESCRIPTION(rc));
    if (R_FAILED(rede)) avisa(TR(93), TR(94));
    else if (g_token[0]) atualiza_do_pc();
    else parear();

    int muda = 1;
    while (appletMainLoop()) {
        if (muda) { desenha_grade(); muda = 0; }
        tela_mostra();
        u64 k = le_botoes(); int s0 = sel;
        if (k & HidNpadButton_StickL) { claro=!claro; muda=1; continue; }
        if (k & HidNpadButton_ZL || tocou(740,90,220,40)) { filtro=(filtro+1)%3; filtra(); muda=1; continue; }
        if (k & HidNpadButton_ZR || tocou(968,90,115,40)) { avisa("GameModeSync " VERSAO,TR(95),g_pc,g_ip,g_porta); muda=1; continue; }
        if (k & HidNpadButton_Plus) break;
        if (k & HidNpadButton_Minus) { parear(); muda = 1; continue; }
        if (nus > 1 && k & (HidNpadButton_L | HidNpadButton_R)) { uatual = (uatual + (k & HidNpadButton_R ? 1 : nus - 1)) % nus; filtra(); muda = 1; continue; }
        if (!nvis) continue;
        if (k & HidNpadButton_AnyRight && sel + 1 < nvis) sel++;
        if (k & HidNpadButton_AnyLeft && sel) sel--;
        if (k & HidNpadButton_AnyDown) { if (sel + COLS < nvis) sel += COLS; else if (sel / COLS < (nvis - 1) / COLS) sel = nvis - 1; }
        if (k & HidNpadButton_AnyUp && sel >= COLS) sel -= COLS;
        int apertou = 0;      // tocar escolhe; tocar de novo no mesmo jogo envia
        for (int v = topo * COLS; v < nvis && v < (topo + 2) * COLS; v++) if (tocou(xj(v), yj(v), LADO, LADO + 50)) { apertou = v == sel; sel = v; }
        if (sel / COLS < topo) topo = sel / COLS;
        if (sel / COLS > topo + 1) topo = sel / COLS - 1;
        if (sel != s0) muda = 1;
        if (k & HidNpadButton_A || apertou) { envia_um(&jogos[vis[sel]]); muda = 1; }
        else if (k & HidNpadButton_X) { envia_todos(); muda = 1; }
        else if (k & HidNpadButton_Y) { traz(&jogos[vis[sel]]); muda = 1; }
    }
fim:
    rede_solta(); tela_fecha();
    for (int i = 0; i < njogos; i++) free(jogos[i].icone);
    free(jogos); free(vis); free(its);
    if (R_SUCCEEDED(rede)) socketExit();
    accountExit(); nsExit(); plExit(); setExit();
    return 0;
}
