// =====================================================================================================================
//  ARQUIVO: jpeg.c
//  Leitor pequeno de JPEG comum (baseline, Huffman), para os icones dos jogos. Progressivo nao e aceito (devolve NULL e o
//  programa mostra a inicial do nome). Todo acesso confere o fim do arquivo: um icone estragado nao pode travar o programa.
// =====================================================================================================================
#include "tela.h"
#include <math.h>
#include <stdlib.h>
#include <string.h>

typedef struct { u8 tam[16]; u8 val[256]; int ok; } Huff;
typedef struct {
    const u8 *p, *fim; u32 bits; int nbits; int marca;
    u8 q[4][64]; int qok[4]; Huff dc[4], ac[4];
    int w, h, nc, hm, vm, ri;
    struct { int id, h, v, q, td, ta, pred, larg, alt; u8 *px; } c[3];
} J;

static const u8 ZZ[64] = { 0,1,8,16,9,2,3,10,17,24,32,25,18,11,4,5,12,19,26,33,40,48,41,34,27,20,13,6,7,14,21,28,
    35,42,49,56,57,50,43,36,29,22,15,23,30,37,44,51,58,59,52,45,38,31,39,46,53,60,61,54,47,55,62,63 };

static int bit(J *j) {
    if (!j->nbits) {
        int b = 0;
        if (j->p < j->fim && !j->marca) {
            b = *j->p++;
            if (b == 0xFF) {
                int m = j->p < j->fim ? *j->p : 0xD9;
                if (m == 0) j->p++; else { j->marca = 1; j->p--; b = 0; }     // marcador: o resto sao zeros
            }
        }
        j->bits = (u32)b; j->nbits = 8;
    }
    j->nbits--;
    return (j->bits >> j->nbits) & 1;
}
static int recebe(J *j, int n) { int v = 0; while (n--) v = (v << 1) | bit(j); return v; }
static int estende(int v, int n) { return n && v < (1 << (n - 1)) ? v - (1 << n) + 1 : v; }

static int simbolo(J *j, const Huff *h) {
    int cod = 0, prim = 0, ind = 0;
    for (int i = 0; i < 16; i++) {
        cod |= bit(j);
        int n = h->tam[i];
        if (cod - prim < n) return h->val[(ind + cod - prim) & 255];
        ind += n; prim = (prim + n) << 1; cod <<= 1;
    }
    return -1;
}

static void idct(const float *e, u8 *s, int passo) {
    static float C[8][8]; static int pronto;
    if (!pronto) {
        for (int x = 0; x < 8; x++) for (int u = 0; u < 8; u++) C[x][u] = (u ? 0.5f : 0.35355339f) * cosf((2 * x + 1) * u * 3.14159265f / 16);
        pronto = 1;
    }
    float t[64];
    for (int v = 0; v < 8; v++) for (int x = 0; x < 8; x++) { float a = 0; for (int u = 0; u < 8; u++) a += C[x][u] * e[v * 8 + u]; t[v * 8 + x] = a; }
    for (int x = 0; x < 8; x++) for (int y = 0; y < 8; y++) {
        float a = 128.5f; for (int v = 0; v < 8; v++) a += C[y][v] * t[v * 8 + x];
        s[y * passo + x] = a < 0 ? 0 : a > 255 ? 255 : (u8)a;
    }
}

static int bloco(J *j, int k, u8 *s) {
    float f[64] = { 0 };
    const u8 *q = j->q[j->c[k].q];
    int t = simbolo(j, &j->dc[j->c[k].td]);
    if (t < 0 || t > 11) return 0;
    j->c[k].pred += estende(recebe(j, t), t);
    f[0] = (float)(j->c[k].pred * q[0]);
    for (int i = 1; i < 64; i++) {
        int rs = simbolo(j, &j->ac[j->c[k].ta]);
        if (rs < 0) return 0;
        int r = rs >> 4, n = rs & 15;
        if (!n) { if (r == 15) { i += 15; continue; } break; }
        i += r; if (i > 63) return 0;
        f[ZZ[i]] = (float)(estende(recebe(j, n), n) * q[i]);
    }
    idct(f, s, j->c[k].larg);
    return 1;
}

static int varredura(J *j) {
    int mx = (j->w + 8 * j->hm - 1) / (8 * j->hm), my = (j->h + 8 * j->vm - 1) / (8 * j->vm), falta = j->ri;
    for (int k = 0; k < j->nc; k++) {
        j->c[k].larg = mx * j->c[k].h * 8; j->c[k].alt = my * j->c[k].v * 8;
        j->c[k].px = calloc(1, (size_t)j->c[k].larg * j->c[k].alt);
        if (!j->c[k].px || !j->qok[j->c[k].q] || !j->dc[j->c[k].td].ok || !j->ac[j->c[k].ta].ok) return 0;
    }
    for (int y = 0; y < my; y++) for (int x = 0; x < mx; x++) {
        if (j->ri && falta == 0) {     // ponto de recomeco (RSTn)
            j->nbits = 0; j->marca = 0;
            while (j->p + 1 < j->fim && !(j->p[0] == 0xFF && j->p[1] >= 0xD0 && j->p[1] <= 0xD7)) j->p++;
            if (j->p + 1 >= j->fim) return 0;
            j->p += 2; falta = j->ri;
            for (int k = 0; k < j->nc; k++) j->c[k].pred = 0;
        }
        for (int k = 0; k < j->nc; k++) for (int v = 0; v < j->c[k].v; v++) for (int h = 0; h < j->c[k].h; h++)
            if (!bloco(j, k, j->c[k].px + (size_t)(y * j->c[k].v + v) * 8 * j->c[k].larg + (x * j->c[k].h + h) * 8)) return 0;
        falta--;
    }
    return 1;
}

static u8 lim(float v) { return v < 0 ? 0 : v > 255 ? 255 : (u8)(v + 0.5f); }

u32 *jpeg_abre(const u8 *d, size_t n, int *w, int *h) {
    if (n < 4 || d[0] != 0xFF || d[1] != 0xD8) return NULL;
    J *j = calloc(1, sizeof *j); u32 *out = NULL; int ok = 0;
    if (!j) return NULL;
    j->p = d + 2; j->fim = d + n;
    while (j->p + 4 <= j->fim) {
        if (*j->p != 0xFF) { j->p++; continue; }
        int m = j->p[1];
        if (m == 0xFF) { j->p++; continue; }
        if (m == 0xD9) break;
        int t = (j->p[2] << 8) | j->p[3];
        const u8 *s = j->p + 4, *e = j->p + 2 + t;
        if (t < 2 || e > j->fim) break;
        if (m == 0xDB) {
            while (s < e) { int pq = *s >> 4, i = *s & 15; s++; if (pq || i > 3 || s + 64 > e) goto sai; memcpy(j->q[i], s, 64); j->qok[i] = 1; s += 64; }
        } else if (m == 0xC4) {
            while (s + 17 <= e) {
                int tc = *s >> 4, i = *s & 15, soma = 0; s++;
                if (tc > 1 || i > 3) goto sai;
                Huff *x = tc ? &j->ac[i] : &j->dc[i];
                memcpy(x->tam, s, 16); s += 16;
                for (int k = 0; k < 16; k++) soma += x->tam[k];
                if (soma > 256 || s + soma > e) goto sai;
                memcpy(x->val, s, soma); s += soma; x->ok = 1;
            }
        } else if (m == 0xC0 || m == 0xC1) {
            if (t < 11 || s[0] != 8 || j->nc) goto sai;
            j->h = (s[1] << 8) | s[2]; j->w = (s[3] << 8) | s[4]; j->nc = s[5];
            if (j->w < 1 || j->h < 1 || j->w > 1024 || j->h > 1024 || (j->nc != 1 && j->nc != 3) || t < 8 + 3 * j->nc) goto sai;
            for (int k = 0; k < j->nc; k++) {
                j->c[k].id = s[6 + k * 3]; j->c[k].h = s[7 + k * 3] >> 4; j->c[k].v = s[7 + k * 3] & 15; j->c[k].q = s[8 + k * 3];
                if (j->c[k].h < 1 || j->c[k].h > 2 || j->c[k].v < 1 || j->c[k].v > 2 || j->c[k].q > 3) goto sai;
                if (j->c[k].h > j->hm) j->hm = j->c[k].h;
                if (j->c[k].v > j->vm) j->vm = j->c[k].v;
            }
            if (j->nc == 1) j->c[0].h = j->c[0].v = j->hm = j->vm = 1;
        } else if (m >= 0xC2 && m <= 0xCF && m != 0xC8 && m != 0xCC) goto sai;     // progressivo e outros
        else if (m == 0xDD && t >= 4) j->ri = (s[0] << 8) | s[1];
        else if (m == 0xDA) {
            if (!j->nc || s[0] != j->nc || t < 6 + 2 * j->nc) goto sai;
            for (int k = 0; k < j->nc; k++) {
                if (s[1 + k * 2] != j->c[k].id) goto sai;
                j->c[k].td = s[2 + k * 2] >> 4; j->c[k].ta = s[2 + k * 2] & 15;
                if (j->c[k].td > 3 || j->c[k].ta > 3) goto sai;
            }
            j->p = e; ok = varredura(j); break;
        }
        j->p = e;
    }
    if (ok && (out = malloc((size_t)j->w * j->h * 4))) {
        for (int y = 0; y < j->h; y++) for (int x = 0; x < j->w; x++) {
            float v[3] = { 0, 128, 128 };
            for (int k = 0; k < j->nc; k++) v[k] = j->c[k].px[(size_t)(y * j->c[k].v / j->vm) * j->c[k].larg + x * j->c[k].h / j->hm];
            out[y * j->w + x] = COR(lim(v[0] + 1.402f * (v[2] - 128)), lim(v[0] - 0.344136f * (v[1] - 128) - 0.714136f * (v[2] - 128)), lim(v[0] + 1.772f * (v[1] - 128)));
        }
        *w = j->w; *h = j->h;
    }
sai:
    for (int k = 0; k < 3; k++) free(j->c[k].px);
    free(j);
    return out;
}

// media da area (reduz sem serrilhar)
u32 *reduz(const u32 *px, int w, int h, int lado) {
    u32 *o = malloc((size_t)lado * lado * 4);
    if (!o) return NULL;
    for (int y = 0; y < lado; y++) for (int x = 0; x < lado; x++) {
        int x0 = x * w / lado, x1 = (x + 1) * w / lado, y0 = y * h / lado, y1 = (y + 1) * h / lado;
        if (x1 <= x0) x1 = x0 + 1;
        if (y1 <= y0) y1 = y0 + 1;
        u32 r = 0, g = 0, b = 0, n = 0;
        for (int j = y0; j < y1 && j < h; j++) for (int i = x0; i < x1 && i < w; i++) { u32 c = px[j * w + i]; r += c & 255; g += (c >> 8) & 255; b += (c >> 16) & 255; n++; }
        o[y * lado + x] = n ? COR(r / n, g / n, b / n) : 0;
    }
    return o;
}
