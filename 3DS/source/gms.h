#pragma once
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
#include <time.h>

#define MAX_ITENS 256           // pastas (jogos ou backups) listadas
#define MAX_NOME 128            // nome de uma pasta do Checkpoint
#define MAX_ARQ (16 * 1024 * 1024)
#define MAX_ARQS 128            // arquivos por save (inclui subpastas)
#define MAX_REL 160             // caminho relativo dentro do save, ex.: "sub/arq.bin"
#define MAX_CACHE 48            // quantos icones ficam na memoria ao mesmo tempo
#define MAX_TITULOS 1024        // titulos instalados lidos do 3DS (para achar o icone de cada jogo)

extern char g_ip[32],g_porta[8],g_token[128];
extern C2D_TextBuf tb,tbm;
extern char nomes[MAX_ARQS][MAX_REL];
extern int g_nn,g_estourou;
extern int g_espera;            // ms esperando a resposta do PC (o envio para a nuvem pede mais)
int espera_fd(int fd, short ev, int ms);
int http(const char *metodo, const char *caminho, const void *corpo, size_t ncorpo, unsigned char **saida, size_t *nsaida);
int json_str(const char *j, const char *campo, char *out, size_t tam);
void codifica(const char *s, char *out, size_t tam);
float largura(const char *str, float s);
void texto(float x, float y, float s, u32 clr, const char *str);
void texto_direita(float xdir, float y, float s, u32 clr, const char *str);
void texto_cabe(float x, float y, float s, u32 clr, const char *str, float maxw);
int quebra(const char *str, float s, float maxw, char out[][160], int maxl);
int le_arquivo(const char *caminho, unsigned char **d, size_t *n);
void junta(const char *base, const char *rel, int nivel);
void hash_save(const void *dados,size_t n,u8 saida[32]);
int assinatura(const char *dir,char *saida);
