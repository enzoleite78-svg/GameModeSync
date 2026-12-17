// ARQUIVO: sha256.c — SHA-256 (FIPS 180-4) para o Checkpoint.
// O serviço FSUSER_UpdateSha256Context não está implementado no Azahar.
#include "gms.h"

static u32 direita(u32 x, unsigned n) { return (x>>n)|(x<<(32-n)); }

static void comprimir(u32 estado[8],const u8 *bloco) {
    static const u32 k[64]={
        0x428a2f98u,0x71374491u,0xb5c0fbcfu,0xe9b5dba5u,0x3956c25bu,0x59f111f1u,0x923f82a4u,0xab1c5ed5u,
        0xd807aa98u,0x12835b01u,0x243185beu,0x550c7dc3u,0x72be5d74u,0x80deb1feu,0x9bdc06a7u,0xc19bf174u,
        0xe49b69c1u,0xefbe4786u,0x0fc19dc6u,0x240ca1ccu,0x2de92c6fu,0x4a7484aau,0x5cb0a9dcu,0x76f988dau,
        0x983e5152u,0xa831c66du,0xb00327c8u,0xbf597fc7u,0xc6e00bf3u,0xd5a79147u,0x06ca6351u,0x14292967u,
        0x27b70a85u,0x2e1b2138u,0x4d2c6dfcu,0x53380d13u,0x650a7354u,0x766a0abbu,0x81c2c92eu,0x92722c85u,
        0xa2bfe8a1u,0xa81a664bu,0xc24b8b70u,0xc76c51a3u,0xd192e819u,0xd6990624u,0xf40e3585u,0x106aa070u,
        0x19a4c116u,0x1e376c08u,0x2748774cu,0x34b0bcb5u,0x391c0cb3u,0x4ed8aa4au,0x5b9cca4fu,0x682e6ff3u,
        0x748f82eeu,0x78a5636fu,0x84c87814u,0x8cc70208u,0x90befffau,0xa4506cebu,0xbef9a3f7u,0xc67178f2u
    };
    u32 w[64];
    for(int i=0;i<16;i++,bloco+=4)
        w[i]=(u32)bloco[0]<<24 | (u32)bloco[1]<<16 | (u32)bloco[2]<<8 | bloco[3];
    for(int i=16;i<64;i++) {
        u32 x=w[i-15],y=w[i-2];
        w[i]=w[i-16]+w[i-7]+(direita(x,7)^direita(x,18)^(x>>3))+(direita(y,17)^direita(y,19)^(y>>10));
    }
    u32 a=estado[0],b=estado[1],c=estado[2],d=estado[3],e=estado[4],f=estado[5],g=estado[6],h=estado[7];
    for(int i=0;i<64;i++) {
        u32 t=h+(direita(e,6)^direita(e,11)^direita(e,25))+((e&f)^(~e&g))+k[i]+w[i];
        u32 s=(direita(a,2)^direita(a,13)^direita(a,22))+((a&b)^(b&c)^(c&a));
        h=g; g=f; f=e; e=d+t; d=c; c=b; b=a; a=t+s;
    }
    estado[0]+=a; estado[1]+=b; estado[2]+=c; estado[3]+=d;
    estado[4]+=e; estado[5]+=f; estado[6]+=g; estado[7]+=h;
}

void hash_save(const void *dados,size_t n,u8 saida[32]) {
    u32 estado[8]={
        0x6a09e667u,0xbb67ae85u,0x3c6ef372u,0xa54ff53au,0x510e527fu,0x9b05688cu,0x1f83d9abu,0x5be0cd19u
    };
    const u8 *p=dados;
    u64 bits=(u64)n*8;
    while(n>=64) { comprimir(estado,p); n-=64; p+=64; }
    u8 fim[128]={0};
    size_t tamanho=n>=56?128:64;
    memcpy(fim,p,n); fim[n]=0x80;
    for(int i=0;i<8;i++) fim[tamanho-1-i]=(u8)(bits>>(8*i));
    comprimir(estado,fim);
    if(tamanho==128) comprimir(estado,fim+64);
    for(int i=0;i<32;i++) saida[i]=(u8)(estado[i/4]>>(24-8*(i%4)));
}
