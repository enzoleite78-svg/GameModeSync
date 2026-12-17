// ARQUIVO: GameModeSync/Core/SavePokemon.cs
// Leitura de saves de DS. As posições são relativas a cada partição, em little endian.
// Referências dos formatos e da lista de nomes no README.
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync;

public sealed record ResumoPokemon(string Jogo,string Treinador,int Horas,int Minutos,int Insignias,List<string> Time)
{
    public override string ToString() => Jogo + " · " + L.F("Treinador {0} • {1} • {2} insígnias",Treinador,$"{Horas}:{Minutos:00}",Insignias)
        + (Time.Count == 0 ? "" : " • " + string.Join(", ",Time));
}

public static class SavePokemon
{
    static readonly string[] especies = Nomes();
    static string[] Nomes()
    {
        using var r = new StreamReader(typeof(SavePokemon).Assembly.GetManifestResourceStream("Especies.txt"));
        return r.ReadToEnd().Split(['\r','\n'],StringSplitOptions.RemoveEmptyEntries);
    }

    static ushort U(byte[] b,int i) => BinaryPrimitives.ReadUInt16LittleEndian(b.AsSpan(i));
    static uint D(byte[] b,int i) => BinaryPrimitives.ReadUInt32LittleEndian(b.AsSpan(i));
    static ushort Crc(ReadOnlySpan<byte> dados)
    {
        ushort crc = 65535;
        foreach (byte x in dados)
        {
            crc ^= (ushort)(x << 8);
            for (int i=0;i<8;i++) crc = (ushort)((crc << 1) ^ ((crc & 32768) != 0 ? 0x1021 : 0));
        }
        return crc;
    }

    // Tamanhos dos blocos de Unova. Cada um começa na página de 256 bytes seguinte.
    static readonly int[] bw = [992,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,2496,1332,104,156,4920,1988,3412,44,1624,2708,428,1004,92,480,168,1120,5120,676,732,844,1004,248,764,148,860,460,360,236,432,28,1236,52,60,428,2960,156,2128,40,644,16,92,364,64,252];
    static readonly int[] b2 = [992,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,4080,2540,1332,176,168,4920,1988,3412,148,1624,2708,428,1004,92,480,168,1120,5120,676,224,844,1248,248,764,148,860,468,480,240,436,1244,52,60,428,2960,172,2128,644,16,168,364,128,252,5800,1176,96,252,996,240];

    static bool Unova(byte[] b,int inicio,int tabela,int[] blocos,out bool identificado)
    {
        int t = inicio + tabela, tam = 2*(blocos.Length+1);
        bool ok = Crc(b.AsSpan(t,tam)) == U(b,t+tam+14);
        var iguais = new HashSet<ushort>();
        int pos=inicio;
        for(int i=0;i<blocos.Length;i++)
        {
            int n=blocos[i];
            ushort soma = U(b,pos+n+2);
            if (soma == U(b,t+i*2) && soma is not (0 or 65535)) iguais.Add(soma);
            ok = ok && soma == U(b,t+i*2) && Crc(b.AsSpan(pos,n)) == soma;
            pos += (n+259) & ~255;
        }
        identificado = iguais.Count >= 4;
        return ok;
    }

    public static ResumoPokemon Ler(byte[] dados) => Examinar(dados,out _);
    public static string Alerta => L.T("O save de Pokémon parece corrompido. Confira antes de enviar.");
    public static bool Corrompido(string caminho)
    {
        Arquivo(caminho,out bool ruim);
        return ruim;
    }
    public static bool Candidato(long tamanho) => tamanho is >= 524288 and <= 524800;
    public static ResumoPokemon Arquivo(string arquivo,out bool corrompido)
    {
        corrompido=false;
        if (!Candidato(new FileInfo(arquivo).Length)) return null;
        return Examinar(File.ReadAllBytes(arquivo),out corrompido);
    }

    static ResumoPokemon Examinar(byte[] b,out bool ruim)
    {
        ruim=false;
        if (b == null || !Candidato(b.Length)) return null;
        foreach (var (fim,jogo) in new[] { (0xc100,"Diamond/Pearl"),(0xcf2c,"Platinum"),(0xf628,"HeartGold/SoulSilver") })
        {
            int melhor=-1;
            ulong contador=0;
            foreach(int pos in new[]{0,0x40000})
            {
                int f=pos+fim;
                if (D(b,f-8) is not (0x20060623 or 0x20070903)) continue;
                ruim=true;
                if (Crc(b.AsSpan(pos,fim-(fim==0xf628 ? 16 : 20))) != U(b,f-2)) continue;
                ulong atual=((ulong)D(b,f-20)<<32) | D(b,f-16);
                if (melhor<0 || atual>contador) { melhor=pos; contador=atual; }
            }
            if (melhor<0) continue;
            ruim=false;
            int tr=melhor+(fim==0xcf2c ? 0x68 : 0x64);
            return Resumo(b,jogo,tr,tr+34,b[tr+26] | (fim==0xf628 ? b[tr+31]<<8 : 0),melhor+(fim==0xcf2c ? 0xa0 : 0x98),false);
        }
        foreach (bool dois in new[]{false,true})
        {
            int t=dois ? 0x25f00 : 0x23f00;
            var blocos=dois ? b2 : bw;
            int melhor=-1;
            uint contador=0;
            foreach (int pos in new[]{0,t+256})
            {
                if (!Unova(b,pos,t,blocos,out bool reconhecido)) { ruim |= reconhecido; continue; }
                uint atual=D(b,pos+t+2*(blocos.Length+1));
                if (melhor<0 || unchecked((int)(atual-contador))>0) { melhor=pos; contador=atual; }
            }
            if (melhor<0) continue;
            ruim=false;
            string jogo=b[melhor+0x1941f] switch {20=>"White",21=>"Black",22=>"White 2",23=>"Black 2",_=>dois?"Black 2/White 2":"Black/White"};
            return Resumo(b,jogo,melhor+0x19404,melhor+0x19424,b[melhor+(dois?0x21104:0x21204)],melhor+0x18e08,true);
        }
        return null;
    }

    static ResumoPokemon Resumo(byte[] b,string jogo,int nome,int tempo,int flags,int time,bool quinta)
    {
        var texto=new StringBuilder();
        const string alfabeto="0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyzÀÁÂÃÄÅÆÇÈÉÊËÌÍÎÏÐÑÒÓÔÕÖ×ØÙÚÛÜÝÞßàáâãäåæçèéêëìíîïðñòóôõö÷øùúûüýþÿ";
        for(int i=0;i<8;i++)
        {
            int c=U(b,nome+i*2);
            if (c is 0 or 65535) break;
            int k=c-0x121;
            texto.Append(quinta ? (char)c : (uint)k<alfabeto.Length ? alfabeto[k] : c==0x1de ? ' ' : '?');
        }
        var equipe=new List<string>();
        if (b[time-4]>6 || b[tempo+2]>=60) return null;
        for(int i=0;i<b[time-4];i++)
        {
            int p=time+i*(quinta?220:236);
            uint pid=D(b,p), s=U(b,p+6);
            // A espécie é a primeira palavra do bloco A. O nível fica na extensão de batalha.
            int slot="000000112323112323112323"[(int)((pid>>13)&31)%24]-'0';
            ushort Proxima(ref uint seed)
            {
                seed=unchecked(seed*0x41c64e6d+0x6073);
                return (ushort)(seed>>16);
            }
            int soma=0, especie=0;
            for(int w=0;w<64;w++)
            {
                int valor=U(b,p+8+2*w)^Proxima(ref s);
                soma+=valor;
                if(w==slot*16) especie=valor;
            }
            if ((ushort)soma!=U(b,p+6) || especie<1 || especie>(quinta?649:493)) continue;
            for(int w=0;w<2;w++) Proxima(ref pid);
            int nivel=b[p+140]^(byte)Proxima(ref pid);
            if(nivel is >=1 and <=100) equipe.Add(especies[especie-1]+" "+nivel);
        }
        return new(jogo,texto.ToString(),U(b,tempo),b[tempo+2],BitOperations.PopCount((uint)flags),equipe);
    }
}

public sealed partial class Motor
{
    public async Task<string> ResumoPokemonAsync(JogoNuvem n, Versao v)
    {
        if (v == null) return null;
        var candidatos = v.Arquivos.Where(a => SavePokemon.Candidato(a.Tamanho)).ToList();
        if (candidatos.Count == 0) return null;
        var tmp=Path.Combine(Ambiente.PastaTemp,Guid.NewGuid().ToString("N"));
        try
        {
            var pular=v.Arquivos.Except(candidatos).Select(a=>a.Caminho).ToHashSet();
            if ((await MontarVersaoAsync(n,v,tmp,pular,CancellationToken.None)).erro!=null) return null;
            return Pastas.Olhar(tmp).Pokemon;
        }
        catch (Exception) { return null; }
        finally { if (Directory.Exists(tmp)) Directory.Delete(tmp,true); }
    }
}
