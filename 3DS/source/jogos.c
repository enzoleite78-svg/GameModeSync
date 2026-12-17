// ARQUIVO: jogos.c
#include "gms.h"
int le_arquivo(const char *caminho, unsigned char **d, size_t *n) {
    FILE *f = fopen(caminho, "rb");
    if (!f) return 0;
    fseek(f, 0, SEEK_END); long tam = ftell(f); fseek(f, 0, SEEK_SET);
    if (tam < 0 || tam > MAX_ARQ) { fclose(f); return 0; }
    *d = malloc((size_t)tam + 1);
    if (!*d) { fclose(f); return 0; }
    *n = fread(*d, 1, (size_t)tam, f);
    fclose(f);
    if (*n != (size_t)tam) { free(*d); *d=NULL; return 0; }
    return 1;
}

// Junta os arquivos de uma pasta, inclusive subpastas (ate 4 niveis), como caminhos relativos "sub/arq.bin".
char nomes[MAX_ARQS][MAX_REL];
int g_nn, g_estourou;
void junta(const char *base, const char *rel, int nivel) {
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

static int cmp_bloco(const void *a,const void *b) { return memcmp(a,b,32); }
int assinatura(const char *dir,char *saida) {
    g_nn=g_estourou=0; junta(dir,"",0);
    if (!g_nn || g_estourou) return 0;
    static u8 blocos[MAX_ARQS][32];
    for (int i=0;i<g_nn;i++) {
        char arq[800]; snprintf(arq,sizeof arq,"%s/%s",dir,nomes[i]);
        unsigned char *d; size_t n;
        if (!le_arquivo(arq,&d,&n)) return 0;
        u8 entrada[MAX_REL+32]; size_t t=strlen(nomes[i])+1;
        memcpy(entrada,nomes[i],t);
        hash_save(d,n,entrada+t);
        free(d);
        hash_save(entrada,t+32,blocos[i]);
    }
    qsort(blocos,g_nn,32,cmp_bloco); u8 h[32];
    hash_save(blocos,g_nn*32,h);
    for(int i=0;i<32;i++) sprintf(saida+i*2,"%02x",h[i]);
    return 1;
}

