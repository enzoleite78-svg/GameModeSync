// ARQUIVO: rede.c
#include "gms.h"
int espera_fd(int fd, short ev, int ms) {
    struct pollfd p = { fd, ev, 0 };
    int r = poll(&p, 1, ms);
    return r > 0 && (p.revents & ev);
}

int g_espera = 10000;

static int envia_tudo(int fd, const void *d, size_t n) {
    const char *p = d;
    while (n) {
        if (!espera_fd(fd, POLLOUT, 10000)) return 0;
        ssize_t w = send(fd, p, n, 0);
        if (w <= 0) return 0;
        p += w; n -= (size_t)w;
    }
    return 1;
}

// Faz uma requisicao. Devolve o codigo HTTP (>0) ou 0 se falhou. *saida e malloc (o chamador libera).
int http(const char *metodo, const char *caminho, const void *corpo, size_t ncorpo, unsigned char **saida, size_t *nsaida) {
    if (saida) *saida = NULL;
    if (nsaida) *nsaida = 0;
    int fd = socket(AF_INET, SOCK_STREAM, 0);
    if (fd < 0) return 0;
    struct sockaddr_in a; memset(&a, 0, sizeof a);
    a.sin_family = AF_INET; a.sin_port = htons((u16)atoi(g_porta));
    if (inet_pton(AF_INET, g_ip, &a.sin_addr) != 1) { close(fd); return 0; }
    fcntl(fd, F_SETFL, fcntl(fd, F_GETFL, 0) | O_NONBLOCK);
    int rc = connect(fd, (struct sockaddr *)&a, sizeof a);
    if (rc < 0 && errno != EINPROGRESS && errno != EWOULDBLOCK && errno != EALREADY) { close(fd); return 0; }
    if (rc < 0 && !espera_fd(fd, POLLOUT, 6000)) { close(fd); return 0; }

    char cab[1536];
    int n = snprintf(cab, sizeof cab, "%s %s HTTP/1.1\r\nHost: %s:%s\r\nX-GMH-Token: %s\r\nContent-Type: application/octet-stream\r\nContent-Length: %u\r\nConnection: close\r\n\r\n",
                     metodo, caminho, g_ip, g_porta, !strcmp(caminho,"/ping") ? "" : g_token, (unsigned)ncorpo);
    if (n<0 || n>=(int)sizeof cab || !envia_tudo(fd, cab, (size_t)n) || (ncorpo && !envia_tudo(fd, corpo, ncorpo))) { close(fd); return 0; }

    size_t cap = 8192, len = 0;
    unsigned char *buf = malloc(cap + 1);
    if (!buf) { close(fd); return 0; }
    long fim_cab = -1, tam_corpo = -1; int status = 0;
    for (;;) {
        if (fim_cab >= 0 && tam_corpo >= 0 && len >= (size_t)(fim_cab + tam_corpo)) break;
        if (!espera_fd(fd, POLLIN, g_espera)) break;
        if (len == cap) {
            if (cap >= (size_t)MAX_ARQ + 8192) break;
            cap *= 2; unsigned char *nb = realloc(buf, cap + 1);
            if (!nb) { free(buf); close(fd); return 0; }
            buf = nb;
        }
        ssize_t r = recv(fd, buf + len, cap - len, 0);
        if (r <= 0) break;
        len += (size_t)r; buf[len] = 0;
        if (fim_cab < 0) {   // achou o fim do cabecalho: le o status e o Content-Length
            char *e = strstr((char *)buf, "\r\n\r\n");
            if (e) {
                fim_cab = (long)(e - (char *)buf) + 4;
                sscanf((char *)buf, "HTTP/1.%*d %d", &status);
                char *cl = strcasestr((char *)buf, "Content-Length:");
                tam_corpo = (cl && cl < e) ? atol(cl + 15) : 0;
            }
        }
    }
    close(fd);
    if (fim_cab < 0 || status == 0 || tam_corpo < 0 || len != (size_t)(fim_cab+tam_corpo)) { free(buf); return 0; }
    size_t nb = len - (size_t)fim_cab;
    if (saida) { memmove(buf, buf + fim_cab, nb); buf[nb] = 0; *saida = buf; if (nsaida) *nsaida = nb; }
    else free(buf);
    return status;
}

// pega "campo":"valor" de um JSON simples (sem aninhamento)
int json_str(const char *j, const char *campo, char *out, size_t tam) {
    char chave[64]; snprintf(chave, sizeof chave, "\"%s\":\"", campo);
    const char *p = strstr(j, chave);
    if (!p) return 0;
    p += strlen(chave);
    size_t i = 0;
    while (*p && *p != '"' && i + 1 < tam) { if (*p == '\\' && p[1]) p++; out[i++] = *p++; }
    out[i] = 0;
    return 1;
}

// codifica um texto para ir na URL (%XX); "/" tambem e codificado (caminhos relativos viajam como %2F)
void codifica(const char *s, char *out, size_t tam) {
    static const char *hex = "0123456789ABCDEF";
    size_t i = 0;
    for (; *s && i + 4 < tam; s++) {
        unsigned char c = (unsigned char)*s;
        if ((c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z') || c == '.' || c == '-' || c == '_') out[i++] = (char)c;
        else { out[i++] = '%'; out[i++] = hex[c >> 4]; out[i++] = hex[c & 15]; }
    }
    out[i] = 0;
}

// =====================================================================================================================
