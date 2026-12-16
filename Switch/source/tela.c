// =====================================================================================================================
//  ARQUIVO: tela.c
//  Tudo que aparece na tela: formas, imagens e texto, desenhados em software num quadro de 1280x720.
//  Por que sem SDL2/freetype: o programa fica pequeno e so depende da libnx. O texto usa as fontes do proprio Switch (servico pl),
//  que sao TrueType: aqui lemos cmap/glyf/hmtx e pintamos o contorno com suavizacao (metodo da "area acumulada").
//  Fontes tentadas em ordem para cada letra: padrao, chines simplificado, chines tradicional, coreano (nomes de jogos podem ser em qualquer lingua).
// =====================================================================================================================
#include "tela.h"
#include <math.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>

static u32 *q;            // o quadro
static Framebuffer fb;
static int fb_ok;

// =====================================================================================================================
//  FONTES (TrueType)
// =====================================================================================================================
typedef struct { const u8 *d; u32 n; u32 cmap, glyf, loca, hmtx; int f12, longo, nhm, ng, upm, sobe; } Fonte;
static Fonte fts[6]; static int nf;

static u16 U16(const Fonte *f, u32 o) { return o + 2 <= f->n ? (u16)((f->d[o] << 8) | f->d[o + 1]) : 0; }
static s16 S16(const Fonte *f, u32 o) { return (s16)U16(f, o); }
static u32 U32(const Fonte *f, u32 o) { return ((u32)U16(f, o) << 16) | U16(f, o + 2); }

static int abre_fonte(Fonte *f, const void *d, u32 n) {
    memset(f, 0, sizeof *f); f->d = d; f->n = n;
    if (U32(f, 0) == 0x74746366) return 0;                      // colecao .ttc: nao usada pelo Switch
    u32 head = 0, hhea = 0, maxp = 0, cm = 0;
    for (int i = 0, t = U16(f, 4); i < t; i++) {
        u32 e = 12 + i * 16, tag = U32(f, e), o = U32(f, e + 8);
        if (tag == 0x68656164) head = o; else if (tag == 0x68686561) hhea = o; else if (tag == 0x6D617870) maxp = o;
        else if (tag == 0x636D6170) cm = o; else if (tag == 0x676C7966) f->glyf = o; else if (tag == 0x6C6F6361) f->loca = o; else if (tag == 0x686D7478) f->hmtx = o;
    }
    if (!head || !hhea || !maxp || !cm || !f->glyf || !f->loca || !f->hmtx) return 0;
    f->upm = U16(f, head + 18); f->longo = U16(f, head + 50); f->sobe = S16(f, hhea + 4); f->nhm = U16(f, hhea + 34); f->ng = U16(f, maxp + 4);
    for (int i = 0, t = U16(f, cm + 2); i < t; i++) {
        u32 o = cm + U32(f, cm + 4 + i * 8 + 4); int plat = U16(f, cm + 4 + i * 8), fmt = U16(f, o);
        if (plat != 3 && plat != 0) continue;
        if (fmt == 12) { f->cmap = o; f->f12 = 1; } else if (fmt == 4 && !f->f12) f->cmap = o;
    }
    return f->cmap && f->upm && f->nhm;
}

static int glifo(const Fonte *f, u32 c) {
    u32 o = f->cmap;
    if (f->f12) {
        u32 a = 0, b = U32(f, o + 12);
        while (a < b) {
            u32 m = (a + b) / 2, e = o + 16 + m * 12;
            if (c < U32(f, e)) b = m; else if (c > U32(f, e + 4)) a = m + 1; else return (int)(U32(f, e + 8) + c - U32(f, e));
        }
        return 0;
    }
    if (c > 0xFFFF) return 0;
    u32 n2 = U16(f, o + 6);
    for (u32 i = 0; i < n2; i += 2) {
        if (c > U16(f, o + 14 + i)) continue;
        u32 ini = U16(f, o + 16 + n2 + i), ro = o + 16 + 3 * n2 + i, dl = U16(f, o + 16 + 2 * n2 + i), r = U16(f, ro);
        if (c < ini) return 0;
        if (!r) return (c + dl) & 0xFFFF;
        u32 g = U16(f, ro + r + (c - ini) * 2);
        return g ? (int)((g + dl) & 0xFFFF) : 0;
    }
    return 0;
}

// ---------- pintor: cada reta soma a sua area; no fim a soma corrida vira a cobertura de cada ponto ----------
typedef struct { float *a; int w, h; float ox, oy, s; } Pintor;

static void reta(Pintor *p, float x0, float y0, float x1, float y1) {
    if (y0 == y1) return;
    float dir = 1; if (y0 > y1) { float t = x0; x0 = x1; x1 = t; t = y0; y0 = y1; y1 = t; dir = -1; }
    float dx = (x1 - x0) / (y1 - y0), x = x0;
    if (y0 < 0) { x -= y0 * dx; y0 = 0; }
    for (int y = (int)y0; y < p->h && y < y1; y++) {
        float *l = p->a + y * (p->w + 2);
        float dy = fminf(y + 1, y1) - fmaxf(y, y0), xn = x + dx * dy, d = dy * dir;
        float a = fminf(x, xn), b = fmaxf(x, xn);
        if (a < 0) a = 0;
        if (b < a) b = a;
        if (b > p->w) b = p->w;
        if (a > b) a = b;
        int ia = (int)a, ib = (int)ceilf(b);
        if (ib <= ia + 1) { float m = 0.5f * (a + b) - ia; l[ia] += d - d * m; l[ia + 1] += d * m; }
        else {
            float s = 1 / (b - a), fa = a - ia, a0 = 0.5f * s * (1 - fa) * (1 - fa), fb1 = b - ib + 1, am = 0.5f * s * fb1 * fb1;
            l[ia] += d * a0;
            if (ib == ia + 2) l[ia + 1] += d * (1 - a0 - am);
            else {
                float a1 = s * (1.5f - fa); l[ia + 1] += d * (a1 - a0);
                for (int i = ia + 2; i < ib - 1; i++) l[i] += d * s;
                float a2 = a1 + (ib - ia - 3) * s; l[ib - 1] += d * (1 - a2 - am);
            }
            l[ib] += d * am;
        }
        x = xn;
    }
}
static void curva(Pintor *p, float x0, float y0, float cx, float cy, float x1, float y1) {
    float px = x0, py = y0;
    for (int i = 1; i <= 8; i++) {
        float t = i / 8.0f, u = 1 - t, nx = u * u * x0 + 2 * u * t * cx + t * t * x1, ny = u * u * y0 + 2 * u * t * cy + t * t * y1;
        reta(p, px, py, nx, ny); px = nx; py = ny;
    }
}

static int onde(const Fonte *f, int g, u32 *ini) {
    if (g < 0 || g >= f->ng) return 0;
    u32 a = f->longo ? U32(f, f->loca + g * 4) : 2u * U16(f, f->loca + g * 2), b = f->longo ? U32(f, f->loca + g * 4 + 4) : 2u * U16(f, f->loca + g * 2 + 2);
    *ini = f->glyf + a;
    return b > a && f->glyf + b <= f->n;
}

// m = matriz 2x2 + deslocamento, em unidades da fonte
static void pinta(Pintor *p, const Fonte *f, int g, const float m[6], int nivel) {
    u32 o; if (nivel > 4 || !onde(f, g, &o)) return;
    int nc = S16(f, o);
    if (nc < 0) {                                                        // letra composta (ex.: a + til)
        u32 e = o + 10; int fl;
        do {
            fl = U16(f, e); int gi = U16(f, e + 2); e += 4; float dx, dy, a = 1, b = 0, c = 0, d = 1;
            if (fl & 1) { dx = S16(f, e); dy = S16(f, e + 2); e += 4; } else { dx = (s8)(U16(f, e) >> 8); dy = (s8)(U16(f, e) & 255); e += 2; }
            if (!(fl & 2)) dx = dy = 0;
            if (fl & 8) { a = d = S16(f, e) / 16384.0f; e += 2; }
            else if (fl & 0x40) { a = S16(f, e) / 16384.0f; d = S16(f, e + 2) / 16384.0f; e += 4; }
            else if (fl & 0x80) { a = S16(f, e) / 16384.0f; b = S16(f, e + 2) / 16384.0f; c = S16(f, e + 4) / 16384.0f; d = S16(f, e + 6) / 16384.0f; e += 8; }
            float n[6] = { m[0] * a + m[2] * b, m[1] * a + m[3] * b, m[0] * c + m[2] * d, m[1] * c + m[3] * d, m[0] * dx + m[2] * dy + m[4], m[1] * dx + m[3] * dy + m[5] };
            pinta(p, f, gi, n, nivel + 1);
        } while ((fl & 0x20) && e < f->n);
        return;
    }
    if (!nc) return;
    int np = U16(f, o + 10 + (nc - 1) * 2) + 1;
    if (np > 4000) return;
    u32 e = o + 10 + nc * 2; e += 2 + U16(f, e);
    u8 *fl = malloc(np); float *x = malloc(np * 4), *y = malloc(np * 4);
    if (!fl || !x || !y) goto fim;
    for (int i = 0; i < np;) {
        if (e >= f->n) goto fim;
        u8 b = f->d[e++]; int r = 1;
        if (b & 8) { if (e >= f->n) goto fim; r += f->d[e++]; }
        while (r-- && i < np) fl[i++] = b;
    }
    for (int eixo = 0; eixo < 2; eixo++) {
        int v = 0, curto = eixo ? 4 : 2, igual = eixo ? 32 : 16;
        for (int i = 0; i < np; i++) {
            if (fl[i] & curto) { if (e >= f->n) goto fim; int d = f->d[e++]; v += fl[i] & igual ? d : -d; }
            else if (!(fl[i] & igual)) { v += S16(f, e); e += 2; }
            (eixo ? y : x)[i] = v;
        }
    }
    for (int i = 0; i < np; i++) {
        float a = m[0] * x[i] + m[2] * y[i] + m[4], b = m[1] * x[i] + m[3] * y[i] + m[5];
        x[i] = a * p->s + p->ox; y[i] = p->oy - b * p->s;
    }
    for (int c = 0, i0 = 0; c < nc; c++) {
        int i1 = U16(f, o + 10 + c * 2), n = i1 - i0 + 1;
        if (i1 >= np || n < 2) { i0 = i1 + 1; continue; }
        // comeca num ponto que esta na curva (ou no meio de dois que nao estao)
        int s = 0; while (s < n && !(fl[i0 + s] & 1)) s++;
        float sx, sy;
        if (s == n) { s = 0; sx = (x[i0] + x[i1]) / 2; sy = (y[i0] + y[i1]) / 2; s = -1; } else { sx = x[i0 + s]; sy = y[i0 + s]; }
        float px = sx, py = sy, cx = 0, cy = 0; int tem = 0;
        for (int k = 1; k <= n; k++) {
            int i = i0 + (s + k + n) % n; int em = fl[i] & 1;
            if (em) { if (tem) curva(p, px, py, cx, cy, x[i], y[i]); else reta(p, px, py, x[i], y[i]); px = x[i]; py = y[i]; tem = 0; }
            else { if (tem) { float mx = (cx + x[i]) / 2, my = (cy + y[i]) / 2; curva(p, px, py, cx, cy, mx, my); px = mx; py = my; } cx = x[i]; cy = y[i]; tem = 1; }
        }
        if (tem) curva(p, px, py, cx, cy, sx, sy); else reta(p, px, py, sx, sy);
        i0 = i1 + 1;
    }
fim:
    free(fl); free(x); free(y);
}

// ---------- letras ja pintadas (memoria) ----------
typedef struct { u32 c; int tam; s16 x, y, w, h; float anda; u8 *px; } Letra;
#define MEM 2048
static Letra mem[MEM]; static int nmem;

static Letra *letra(u32 c, int tam) {
    u32 k = (c * 31 + (u32)tam * 7919) % MEM;
    while (mem[k].tam) { if (mem[k].c == c && mem[k].tam == tam) return &mem[k]; k = (k + 1) % MEM; }
    if (nmem > MEM * 3 / 4) { for (int i = 0; i < MEM; i++) free(mem[i].px); memset(mem, 0, sizeof mem); nmem = 0; return letra(c, tam); }
    Letra *l = &mem[k]; nmem++; l->c = c; l->tam = tam;
    const Fonte *f = &fts[0]; int g = 0;
    for (int i = 0; i < nf && !g; i++) if ((g = glifo(&fts[i], c))) f = &fts[i];
    float s = (float)tam / f->upm;
    l->anda = U16(f, f->hmtx + 4 * (g < f->nhm ? g : f->nhm - 1)) * s;
    u32 o; if (!onde(f, g, &o)) return l;
    int x0 = (int)floorf(S16(f, o + 2) * s), y0 = (int)floorf(-S16(f, o + 8) * s), x1 = (int)ceilf(S16(f, o + 6) * s) + 1, y1 = (int)ceilf(-S16(f, o + 4) * s) + 1;
    int w = x1 - x0, h = y1 - y0;
    if (w < 1 || h < 1 || w > 512 || h > 512) return l;
    Pintor p = { calloc((size_t)(w + 2) * h, 4), w, h, (float)-x0, (float)-y0, s };
    l->px = malloc((size_t)w * h);
    if (p.a && l->px) {
        static const float um[6] = { 1, 0, 0, 1, 0, 0 };
        pinta(&p, f, g, um, 0);
        for (int y = 0; y < h; y++) { float a = 0; for (int x = 0; x < w; x++) { a += p.a[y * (w + 2) + x]; float v = fabsf(a); l->px[y * w + x] = v >= 1 ? 255 : (u8)(v * 255 + 0.5f); } }
        l->x = x0; l->y = y0; l->w = w; l->h = h;
    }
    free(p.a);
    return l;
}

static u32 prox(const char **s) {          // proximo caractere UTF-8
    u32 c; ssize_t n = decode_utf8(&c, (const u8 *)*s);
    if (n <= 0) { (*s)++; return '?'; }
    *s += n; return c;
}

// =====================================================================================================================
//  DESENHO
// =====================================================================================================================
static inline void mistura(u32 *d, u32 c, u32 a) {
    u32 i = 255 - a, o = *d;
    u32 rb = ((c & 0xFF00FF) * a + (o & 0xFF00FF) * i + 0x800080) >> 8 & 0xFF00FF, g = ((c & 0xFF00) * a + (o & 0xFF00) * i + 0x8000) >> 8 & 0xFF00;
    *d = 0xFF000000u | rb | g;
}
// quanto do ponto (x,y) esta dentro do retangulo de cantos redondos, 0..1
static float dentro(int x, int y, int w, int h, float r) {
    float dx = fmaxf(fmaxf(r - (x + 0.5f), (x + 0.5f) - (w - r)), 0), dy = fmaxf(fmaxf(r - (y + 0.5f), (y + 0.5f) - (h - r)), 0);
    if (dx == 0 || dy == 0) return 1;
    float d = r - sqrtf(dx * dx + dy * dy) + 0.5f;
    return d < 0 ? 0 : d > 1 ? 1 : d;
}
void limpa(u32 cor) { for (int i = 0; i < LARG * ALT; i++) q[i] = cor; }
void caixa(int x, int y, int w, int h, int raio, u32 cor, int alfa) {
    for (int j = y < 0 ? -y : 0; j < h && y + j < ALT; j++) for (int i = x < 0 ? -x : 0; i < w && x + i < LARG; i++) {
        int a = (int)(alfa * (raio ? dentro(i, j, w, h, raio) : 1));
        if (a >= 255) q[(y + j) * LARG + x + i] = cor; else if (a > 0) mistura(&q[(y + j) * LARG + x + i], cor, a);
    }
}
void contorno(int x, int y, int w, int h, int raio, int g, u32 cor) {
    for (int j = y < 0 ? -y : 0; j < h && y + j < ALT; j++) for (int i = x < 0 ? -x : 0; i < w && x + i < LARG; i++) {
        float a = dentro(i, j, w, h, raio);
        if (i >= g && j >= g && i < w - g && j < h - g) a -= dentro(i - g, j - g, w - 2 * g, h - 2 * g, raio > g ? raio - g : 0);
        if (a > 0) mistura(&q[(y + j) * LARG + x + i], cor, (u32)(a * 255));
    }
}
void imagem(const u32 *px, int lado, int x, int y, int raio) {
    for (int j = 0; j < lado; j++) for (int i = 0; i < lado; i++) {
        if (x + i < 0 || x + i >= LARG || y + j < 0 || y + j >= ALT) continue;
        mistura(&q[(y + j) * LARG + x + i], px[j * lado + i], (u32)(dentro(i, j, lado, lado, raio) * 255));
    }
}

int largura(const char *s, int tam) { float x = 0; while (*s) x += letra(prox(&s), tam)->anda; return (int)ceilf(x); }

int texto(int x, int y, int tam, u32 cor, const char *s) {
    float px = x; int base = y + (int)(tam * 0.88f);
    while (*s) {
        Letra *l = letra(prox(&s), tam);
        int lx = (int)(px + 0.5f) + l->x, ly = base + l->y;
        if (l->px) for (int j = 0; j < l->h; j++) for (int i = 0; i < l->w; i++) {
            u8 a = l->px[j * l->w + i];
            if (a && lx + i >= 0 && lx + i < LARG && ly + j >= 0 && ly + j < ALT) mistura(&q[(ly + j) * LARG + lx + i], cor, a);
        }
        px += l->anda;
    }
    return (int)ceilf(px) - x;
}

static void corta(const char *s, int tam, int maxw, char *o, size_t n) {
    snprintf(o, n, "%s", s);
    if (largura(o, tam) <= maxw) return;
    size_t k = strlen(o); if (k > n - 4) k = n - 4;
    while (k > 0) {
        do k--; while (k > 0 && ((u8)o[k] & 0xC0) == 0x80);        // nao corta no meio de uma letra
        strcpy(o + k, "...");
        if (largura(o, tam) <= maxw) return;
    }
}
void texto_cabe(int x, int y, int tam, u32 cor, const char *s, int maxw) { char b[600]; corta(s, tam, maxw, b, sizeof b); texto(x, y, tam, cor, b); }
void texto_meio(int cx, int y, int tam, u32 cor, const char *s, int maxw) { char b[600]; corta(s, tam, maxw, b, sizeof b); texto(cx - largura(b, tam) / 2, y, tam, cor, b); }

int paragrafo(int x, int y, int tam, u32 cor, const char *s, int maxw) {
    char lin[600] = ""; int y0 = y, passo = tam * 14 / 10;
    while (*s) {
        if (*s == '\n') { texto(x, y, tam, cor, lin); lin[0] = 0; y += passo; s++; continue; }
        size_t n = strcspn(s, " \n"), l = strlen(lin);
        char t[900]; snprintf(t, sizeof t, "%s%s%.*s", lin, l ? " " : "", (int)(n > 250 ? 250 : n), s);
        if (l && largura(t, tam) > maxw) { texto(x, y, tam, cor, lin); y += passo; lin[0] = 0; continue; }
        snprintf(lin, sizeof lin, "%.599s", t); s += n; if (*s == ' ') s++;
    }
    if (lin[0]) { texto_cabe(x, y, tam, cor, lin, maxw); y += passo; }
    return y - y0;
}

// =====================================================================================================================
//  INICIO E FIM
// =====================================================================================================================
int tela_inicia(void) {
    static const PlSharedFontType tipos[] = { PlSharedFontType_Standard, PlSharedFontType_ChineseSimplified, PlSharedFontType_ExtChineseSimplified, PlSharedFontType_ChineseTraditional, PlSharedFontType_KO };
    for (int i = 0; i < 5; i++) { PlFontData d; if (R_SUCCEEDED(plGetSharedFontByType(&d, tipos[i])) && abre_fonte(&fts[nf], d.address, d.size)) nf++; }
    q = malloc(LARG * ALT * 4);
    if (!nf || !q) return 0;
    if (R_FAILED(framebufferCreate(&fb, nwindowGetDefault(), LARG, ALT, PIXEL_FORMAT_RGBA_8888, 2))) return 0;
    framebufferMakeLinear(&fb); fb_ok = 1;
    return 1;
}
#ifdef TESTE     // so na compilacao de teste (make TESTE=1): fotografa a tela no cartao SD quando existir o arquivo foto.txt
static void foto(void) {
    if (remove("sdmc:/teste/foto.txt")) return;
    FILE *f = fopen("sdmc:/teste/foto.tmp", "wb"); if (!f) return;
    fwrite(q, 4, LARG * ALT, f); fclose(f); remove("sdmc:/teste/foto.raw"); rename("sdmc:/teste/foto.tmp", "sdmc:/teste/foto.raw");
}
#endif
void tela_mostra(void) {
#ifdef TESTE
    foto();
#endif
    u32 passo; u8 *d = framebufferBegin(&fb, &passo);
    if (d) for (int y = 0; y < ALT; y++) memcpy(d + y * passo, q + y * LARG, LARG * 4);
    framebufferEnd(&fb);
}
void tela_fecha(void) { if (fb_ok) framebufferClose(&fb); free(q); for (int i = 0; i < MEM; i++) free(mem[i].px); }
