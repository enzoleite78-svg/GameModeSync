// ARQUIVO: tela.c
#include "gms.h"
C2D_TextBuf tb, tbm;   // tb: textos do quadro atual (limpo a cada quadro); tbm: so para medir larguras

// Largura em pixels de um texto na escala s
float largura(const char *str, float s) {
    C2D_Text t; float w = 0, h = 0;
    C2D_TextBufClear(tbm);
    if (C2D_TextParse(&t, tbm, str)) C2D_TextGetDimensions(&t, s, s, &w, &h);
    return w;
}

void texto(float x, float y, float s, u32 clr, const char *str) {
    C2D_Text t;
    if (!C2D_TextParse(&t, tb, str)) return;     // buffer cheio: ignora
    C2D_TextOptimize(&t);
    C2D_DrawText(&t, C2D_WithColor, x, y, 0.5f, s, s, clr);
}

void texto_direita(float xdir, float y, float s, u32 clr, const char *str) { texto(xdir - largura(str, s), y, s, clr, str); }

// Escreve em no maximo maxw pixels: primeiro encolhe um pouco a letra, depois corta com "..."
void texto_cabe(float x, float y, float s, u32 clr, const char *str, float maxw) {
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
int quebra(const char *str, float s, float maxw, char out[][160], int maxl) {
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
