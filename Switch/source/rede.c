// =====================================================================================================================
//  ARQUIVO: rede.c
//  HTTP/1.1 com Content-Length, do jeito que o servidor do PC fala (GameModeSync/Core/Servidor.cs).
//  A conexao fica aberta entre um pedido e outro: saves com centenas de arquivos pequenos ficam muito mais rapidos.
//  O PC avisa "estou aqui" por UDP na porta 5051 a cada 2,5 s (Core/Servidor.cs): GMH_SERVER|ip|porta|nome|mac.
// =====================================================================================================================
#define _GNU_SOURCE      // strcasestr
#include "rede.h"
#include <arpa/inet.h>
#include <errno.h>
#include <fcntl.h>
#include <netinet/in.h>
#include <netinet/tcp.h>
#include <poll.h>
#include <stdlib.h>
#include <string.h>
#include <strings.h>
#include <sys/socket.h>
#include <unistd.h>

char g_ip[64], g_porta[8], g_token[128], g_pc[64];
static int fd = -1;
static u8 buf[64 * 1024];

void rede_solta(void) { if (fd >= 0) close(fd); fd = -1; }

static int pronto(int f, short ev, int ms) { struct pollfd p = { f, ev, 0 }; return poll(&p, 1, ms) > 0 && (p.revents & ev); }

static int liga(void) {
    struct sockaddr_in a = { 0 };
    a.sin_family = AF_INET; a.sin_port = htons((u16)atoi(g_porta));
    if (inet_pton(AF_INET, g_ip, &a.sin_addr) != 1 || (fd = socket(AF_INET, SOCK_STREAM, IPPROTO_TCP)) < 0) return 0;
    fcntl(fd, F_SETFL, fcntl(fd, F_GETFL, 0) | O_NONBLOCK);
    int um = 1; setsockopt(fd, IPPROTO_TCP, TCP_NODELAY, &um, sizeof um);
    if (connect(fd, (struct sockaddr *)&a, sizeof a) < 0) {
        int e = 0; socklen_t n = sizeof e;
        if ((errno != EINPROGRESS && errno != EAGAIN) || !pronto(fd, POLLOUT, 5000) || getsockopt(fd, SOL_SOCKET, SO_ERROR, &e, &n) < 0 || e) { rede_solta(); return 0; }
    }
    return 1;
}

static int manda(const void *d, size_t n) {
    const u8 *p = d;
    while (n) {
        ssize_t w = send(fd, p, n, 0);
        if (w < 0 && (errno == EAGAIN || errno == EWOULDBLOCK)) { if (!pronto(fd, POLLOUT, 15000)) return 0; continue; }
        if (w <= 0) return 0;
        p += w; n -= (size_t)w;
    }
    return 1;
}

// uma tentativa. -2 = a conexao antiga tinha caido antes de o PC responder (vale tentar de novo)
static int tenta(Pedido *p, int reusada) {
    char cab[5000];
    u64 corpo = p->envia ? p->tam : p->texto ? strlen(p->texto) : 0;
    int n = snprintf(cab, sizeof cab, "%s %s HTTP/1.1\r\nHost: %s:%s\r\nX-GMH-Token: %s\r\nContent-Type: %s\r\nContent-Length: %llu\r\n\r\n",
                     p->metodo, p->caminho, g_ip, g_porta, !strcmp(p->caminho,"/ping") ? "" : g_token, p->texto ? "application/x-www-form-urlencoded" : "application/octet-stream", (unsigned long long)corpo);
    if (n >= (int)sizeof cab) return 0;
    if (!manda(cab, (size_t)n)) return reusada ? -2 : 0;
    if (p->texto && !manda(p->texto, strlen(p->texto))) return 0;
    if (p->envia) {
        rewind(p->envia);
        for (u64 falta = corpo; falta;) {
            size_t l = fread(buf, 1, falta > sizeof buf ? sizeof buf : (size_t)falta, p->envia);
            if (!l) return 0;
            if (!manda(buf, l)) return reusada && falta == corpo ? -2 : 0;
            falta -= l;
            if (p->andou && !p->andou(l)) return -1;
        }
    }
    // cabecalho da resposta
    size_t len = 0; char *fim = NULL; int espera = p->espera_ms ? p->espera_ms : 20000;
    while (!fim) {
        if (len >= 8000) return 0;
        int ok = 0;
        for (int t = 0; t < espera && !(ok = pronto(fd, POLLIN, 200)); t += 200) if (p->andou && !p->andou(0)) return -1;
        if (!ok) return 0;
        ssize_t r = recv(fd, buf + len, 8000 - len, 0);
        if (r <= 0) return len == 0 && reusada ? -2 : 0;
        len += (size_t)r; buf[len] = 0;
        fim = strstr((char *)buf, "\r\n\r\n");
    }
    int status = 0; sscanf((char *)buf, "HTTP/1.%*d %d", &status);
    char *cl = strcasestr((char *)buf, "Content-Length:");
    if (!status || !cl || cl > fim) return 0;
    u64 total = strtoull(cl + 15, NULL, 10), tem = 0;
    size_t sobra = len - (size_t)(fim + 4 - (char *)buf);
    if (sobra > total) return 0;
    int arq = p->recebe && status == 200;
    if (!arq) { if (total > 32 * 1024 * 1024 || !(p->resp = malloc(total + 1))) return 0; }
    Sha256Context sha; sha256ContextCreate(&sha);
    memmove(buf, fim + 4, sobra);
    for (;;) {
        if (sobra) {
            if (arq) { if (fwrite(buf, 1, sobra, p->recebe) != sobra) return 0; sha256ContextUpdate(&sha, buf, sobra); } else memcpy(p->resp + tem, buf, sobra);
            tem += sobra;
            if (p->andou && !p->andou(arq ? sobra : 0)) return -1;
        }
        if (tem >= total) break;
        if (!pronto(fd, POLLIN, 20000)) return 0;
        ssize_t r = recv(fd, buf, total - tem > sizeof buf ? sizeof buf : (size_t)(total - tem), 0);
        if (r <= 0) return 0;
        sobra = (size_t)r;
    }
    if (arq) { if (p->sha) sha256ContextGetHash(&sha, p->sha); } else { p->resp[total] = 0; p->nresp = total; }
    return status;
}

int http(Pedido *p) {
    p->resp = NULL; p->nresp = 0;
    for (int vez = 0; vez < 2; vez++) {
        int reusada = fd >= 0;
        if (!reusada && !liga()) return 0;
        int r = tenta(p, reusada);
        if (r > 0) return r;
        free(p->resp); p->resp = NULL; rede_solta();
        if (r != -2) return r;
    }
    return 0;
}

char pcs[16][96], enderecos[16][80];
static char ips[16][64], portas[16][8];
void usa_pc(int i) {
    rede_solta();
    strcpy(g_ip, ips[i]); strcpy(g_porta, portas[i]); snprintf(g_pc, sizeof g_pc, "%.63s", pcs[i]);
}
int servidor_certo(void) {
    rede_solta();
    Pedido p = { .metodo = "GET", .caminho = "/ping", .espera_ms = 2000 };
    int ok = http(&p) == 200 && p.resp && strstr(p.resp, "\"app\":\"GameModeSync\"");
    free(p.resp); rede_solta(); return ok;
}

int procura_pc(int segundos, const char *nome, int (*andou)(void)) {
    int u = socket(AF_INET, SOCK_DGRAM, IPPROTO_UDP);
    if (u < 0) return 0;
    int um = 1; setsockopt(u, SOL_SOCKET, SO_REUSEADDR, &um, sizeof um);
    struct sockaddr_in a = { 0 }; a.sin_family = AF_INET; a.sin_port = htons(5051); a.sin_addr.s_addr = htonl(INADDR_ANY);
    if (bind(u, (struct sockaddr *)&a, sizeof a) < 0) { close(u); return 0; }
    int achou = 0;
    for (int t = 0; t < segundos * 10 && achou < 16; t++) {
        if (andou && !andou()) break;
        if (!pronto(u, POLLIN, 100)) continue;
        char m[400]; struct sockaddr_in de; socklen_t nd = sizeof de;
        ssize_t n = recvfrom(u, m, sizeof m - 1, 0, (struct sockaddr *)&de, &nd);
        if (n <= 0) continue;
        m[n] = 0;
        char ip[64], porta[8], pc[64];
        if (sscanf(m, "GMH_SERVER|%63[^|]|%7[0-9]|%63[^|]", ip, porta, pc) != 3) continue;
        if (nome && nome[0] && strcmp(nome, pc) != 0) continue;
        // vale o endereco de quem mandou: o PC pode ter varias placas de rede e anunciar uma que o Switch nao alcanca
        u32 d = ntohl(de.sin_addr.s_addr);      // so rede de casa (10.x, 172.16-31.x, 192.168.x, 169.254.x): o servidor do PC recusa o resto, como VPN
        if (d >> 24 != 10 && d >> 20 != 0xAC1 && d >> 16 != 0xC0A8 && d >> 16 != 0xA9FE) continue;
        char real[64] = ""; inet_ntop(AF_INET, &de.sin_addr, real, sizeof real);
        snprintf(g_ip, sizeof g_ip, "%s", real[0] ? real : ip); snprintf(g_porta, sizeof g_porta, "%s", porta); snprintf(g_pc, sizeof g_pc, "%s", pc);
        int repetido = 0;
        for (int i=0; i<achou; i++) if (!strcmp(ips[i],g_ip) && !strcmp(portas[i],porta)) repetido = 1;
        if (repetido || !servidor_certo()) continue;
        strcpy(ips[achou],g_ip); strcpy(portas[achou],porta); strcpy(pcs[achou],pc);
        snprintf(enderecos[achou],80,"%s:%s",g_ip,porta);
        achou++;
        if (nome && *nome) break;
    }
    close(u);
    if (achou) usa_pc(0);
    return achou;
}

void codifica(const char *s, char *out, size_t tam) {
    static const char *h = "0123456789ABCDEF"; size_t i = 0;
    for (; *s && i + 4 < tam; s++) {
        u8 c = (u8)*s;
        if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '.' || c == '-' || c == '_') out[i++] = (char)c;
        else { out[i++] = '%'; out[i++] = h[c >> 4]; out[i++] = h[c & 15]; }
    }
    out[i] = 0;
}
void hex(const u8 *b, int n, char *out) { for (int i = 0; i < n; i++) sprintf(out + i * 2, "%02X", b[i]); }
