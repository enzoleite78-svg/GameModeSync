// ARQUIVO: tela.h  —  desenho em software (1280x720), texto com a fonte do proprio Switch e icones JPEG. Ver tela.c e jpeg.c.
#pragma once
#include <switch.h>

#define LARG 1280
#define ALT 720
#define COR(r, g, b) ((u32)(r) | ((u32)(g) << 8) | ((u32)(b) << 16) | 0xFF000000u)

int  tela_inicia(void);                 // 0 = nao achou a fonte do sistema
void tela_fecha(void);
void tela_mostra(void);                 // manda o desenho para a TV/tela do console

void limpa(u32 cor);
void caixa(int x, int y, int w, int h, int raio, u32 cor, int alfa);             // alfa 0..255
void contorno(int x, int y, int w, int h, int raio, int grossura, u32 cor);
void imagem(const u32 *px, int lado, int x, int y, int raio);                    // quadrada, cantos redondos

int  largura(const char *s, int tam);
int  texto(int x, int y, int tam, u32 cor, const char *s);                       // y = topo da linha; devolve a largura
void texto_cabe(int x, int y, int tam, u32 cor, const char *s, int maxw);        // corta com "..."
void texto_meio(int cx, int y, int tam, u32 cor, const char *s, int maxw);
int  paragrafo(int x, int y, int tam, u32 cor, const char *s, int maxw);         // quebra por palavras; devolve a altura usada

u32 *jpeg_abre(const u8 *d, size_t n, int *w, int *h);                           // RGBA (malloc) ou NULL; so JPEG comum (baseline)
u32 *reduz(const u32 *px, int w, int h, int lado);                               // para um quadrado lado x lado (malloc)
