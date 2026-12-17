// ARQUIVO: rede.h  —  conversa com o GameModeSync do PC (HTTP simples, uma conexao reaproveitada). Ver rede.c.
#pragma once
#include <switch.h>
#include <stdio.h>

extern char g_ip[64], g_porta[8], g_token[128], g_pc[64];       // guardados em config.txt

typedef int (*Andou)(size_t bytes);      // chamado durante a transferencia; devolver 0 cancela
typedef struct {
    const char *metodo, *caminho;
    FILE *envia; u64 tam;                // corpo (NULL = sem corpo)
    const char *texto;                   // corpo curto em texto (alternativa a envia)
    FILE *recebe; u8 *sha;               // corpo da resposta 200 vai para este arquivo (e o SHA-256 para sha)
    Andou andou;
    int espera_ms;                       // quanto esperar a resposta (0 = 20 s)
    char *resp; size_t nresp;            // corpo da resposta em memoria (malloc; quem chama libera)
} Pedido;

int  http(Pedido *p);                    // codigo HTTP, 0 = sem conexao, -1 = cancelado
void rede_solta(void);                   // fecha a conexao
extern char pcs[16][96], enderecos[16][80];
void usa_pc(int i);
int servidor_certo(void);
int  procura_pc(int segundos, const char *nome, int (*andou)(void));   // escuta o "estou aqui" do PC; 1 = achou (g_ip, g_porta, g_pc)
void codifica(const char *s, char *out, size_t tam);                   // texto para URL (%XX)
void hex(const u8 *b, int n, char *out);
