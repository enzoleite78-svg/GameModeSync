// ARQUIVO: GameModeSync/Core/Perfis.cs
// Só o id ativo tem vínculo local. As pontes continuam apontando para o id raiz.
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GameModeSync;

public sealed partial class Motor
{
    public static string Rotulo(JogoNuvem n) => n.Perfil ?? L.T("Principal");
    static string Raiz(JogoNuvem n) => n.PerfilDe ?? n.Id;
    public async Task<List<JogoNuvem>> PerfisAsync(string id)
    {
        var n = await JogoAsync(id);
        if (n == null) return [];
        return (await JogosDaNuvemAsync()).Where(x=>Raiz(x)==Raiz(n)).OrderBy(x=>x.PerfilDe!=null).ThenBy(Rotulo).ToList();
    }

    static string ValidarNome(IEnumerable<JogoNuvem> perfis,string nome,string ignorar=null)
    {
        if (string.IsNullOrWhiteSpace(nome) || nome.Length>48 || nome.Any(char.IsControl) ||
            perfis.Any(x=>x.Id!=ignorar && string.Equals(Rotulo(x),nome,StringComparison.OrdinalIgnoreCase)))
            return L.T("Escolha um nome de save diferente, com até 48 caracteres.");
        return null;
    }

    public async Task<string> RenomearPerfilAsync(string id,string nome)
    {
        nome=nome?.Trim();
        var (n,et)=await LerJogoAsync(id);
        if (n?.PerfilDe==null) return L.T("O Principal não pode ser removido ou renomeado.");
        var erro=ValidarNome(await PerfisAsync(id),nome,id);
        if (erro!=null) return erro;
        n.Perfil=nome;
        await Provedor.GravarAsync(CJogo(id),Json.Bytes(n),et);
        return null;
    }

    public async Task<(string id,string erro)> CriarPerfilAsync(string id,string nome,bool copiar=true)
    {
        var l=Ambiente.Jogo(id);
        if (l==null) return (null,L.T("Este jogo não está ligado a uma pasta deste aparelho."));
        if (EmuladorAberto(l) is string aberto) return (null,L.F("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.",aberto));
        if (await BloqueioAsync() is string bloqueio) return (null,bloqueio);
        using var trava=await Task.Run(()=>Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
        if (trava==null || Ambiente.Jogo(id)!=l) return (null,L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."));
        nome=nome?.Trim();
        var perfis=await PerfisAsync(id);
        var erro=ValidarNome(perfis,nome);
        if (erro!=null) return (null,erro);
        var raiz=perfis.Single(x=>x.PerfilDe==null);
        var novo=new JogoNuvem { Id=Guid.NewGuid().ToString("N")[..12],Nome=raiz.Nome, PerfilDe=raiz.Id, Perfil=nome,
            Automatico=raiz.Automatico, CriadoUtc=DateTime.UtcNow, Formato=2, VersaoApp=Minha?.ToString(3) };
        if (copiar)
        {
            var r=Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa);
            if (!r.TemSave || r.PokemonRuim) return (null,r.Erro ?? L.T("Confira o save atual antes de trocar."));
            var copia=Json.Ler<JogoLocal>(Json.Bytes(l));
            copia.Id=novo.Id;
            var resultado=await EnviarAsync(copia,novo,"",false,default,"perfil");
            if (!resultado.Ok) return (null,resultado.Mensagem);
        }
        else await Provedor.GravarAsync(CJogo(novo.Id),Json.Bytes(novo),"");
        return (novo.Id,null);
    }

    public async Task<string> TirarPerfilAsync(string id)
    {
        if ((await JogoAsync(id))?.PerfilDe==null) return L.T("O Principal não pode ser removido ou renomeado.");
        if (Ambiente.Jogo(id)!=null) return L.T("Troque de save antes de remover o ativo.");
        return await ExcluirDaNuvemAsync(id);
    }

    public async Task<Resultado> TrocarPerfilAsync(string id,string perfil)
    {
        var l=Ambiente.Jogo(id);
        if (l==null || id==perfil || !System.Text.RegularExpressions.Regex.IsMatch(perfil??"", @"\A[a-zA-Z0-9_-]{6,64}\z"))
            return new(false,L.T("Confira o save atual antes de trocar."));
        if (await BloqueioAsync() is string bloqueio) return new(false,bloqueio);
        using var trava=await Task.Run(()=>Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
        if (trava==null || Ambiente.Jogo(id)!=l) return new(false,L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."));
        var temp=Path.Combine(Ambiente.PastaTemp,Guid.NewGuid().ToString("N"));
        try
        {
            void Fechado()
            {
                if (EmuladorAberto(l) is string aberto) throw new IOException(L.F("Feche o {0} antes: com ele aberto o save seria sobrescrito quando ele fechar.",aberto));
            }
            Fechado();
            var (atual,et)=await LerJogoAsync(id);
            var (alvo,tag)=await LerJogoAsync(perfil);
            if (atual==null || alvo==null || alvo.Id!=perfil || Raiz(atual)!=Raiz(alvo) || Ambiente.Jogo(perfil)!=null ||
                JogoMaisNovo(atual)!=null || JogoMaisNovo(alvo)!=null)
                return new(false,L.T("Confira o save atual antes de trocar."));
            var r=Pastas.Olhar(l.Pasta,l.IgnorarStates,l.Mapa);
            var (s,d)=Decidir(l,r,atual);
            if (s==Situacao.Enviar)
            {
                Fechado();
                var envio=await EnviarAsync(l,atual,et,false,default,"perfil");
                if (!envio.Ok) return envio;
            }
            else if (s!=Situacao.EmDia && s!=Situacao.SemSave) return new(false,d);
            if (r.Erro!=null || (r.Arquivos.Count!=0 && !Pastas.Iguais(r.Arquivos,Filtrar(l,atual.Atual?.Arquivos) ?? [])))
                return new(false,L.T("Confira o save atual antes de trocar."));
            Directory.CreateDirectory(temp);
            if (alvo.Atual is Versao v)
            {
                var montagem=await MontarVersaoAsync(alvo,Filtrar(l,v),temp,null,default);
                if (montagem.erro!=null) return new(false,montagem.erro);
            }
            var destino=Pastas.Olhar(temp);
            if (destino.Erro!=null || destino.PokemonRuim || (alvo.Atual!=null && !destino.TemSave))
                return new(false,L.T("Confira o save atual antes de trocar."));
            if ((await LerJogoAsync(perfil)).etiqueta!=tag || Ambiente.Jogo(id)!=l)
                return new(false,L.T("Outro aparelho está mexendo neste jogo agora. Tente de novo."));
            Fechado();
            string CaminhoLocal(string rel)
            {
                var caminho=Pastas.Dentro(l.Pasta,rel);
                int raiz=Path.TrimEndingDirectorySeparator(Path.GetFullPath(l.Pasta)).Length;
                for(var d=new FileInfo(caminho).Directory; d!=null && d.FullName.Length>raiz; d=d.Parent)
                    if (d.LinkTarget!=null || (d.Exists && d.Attributes.HasFlag(FileAttributes.ReparsePoint)))
                        throw new IOException(L.T("Caminho inválido."));
                return caminho;
            }
            foreach(var a in destino.Arquivos) CaminhoLocal(a.Caminho);
            var copia=r.Vazia ? null : Backup(l,atual.Nome,"antes-de-trocar-perfil");
            void Verificar(string pasta,Retrato esperado)
            {
                var conferir=Pastas.Olhar(pasta,l.IgnorarStates,l.Mapa);
                if (conferir.Erro!=null || !Pastas.Iguais(conferir.Arquivos,esperado.Arquivos))
                    throw new IOException(L.T("O save mudou durante o download. Confira antes de continuar."));
            }
            if (copia!=null) Verificar(copia,r);
            Verificar(l.Pasta,r);
            var novo=Json.Ler<JogoLocal>(Json.Bytes(l));
            novo.Id=novo.PerfilAtivo=perfil;
            novo.Principal=Raiz(alvo);
            novo.BaseNumero=alvo.Atual?.Numero;
            novo.BaseArquivos=destino.Arquivos;
            novo.NomeConhecido=alvo.Nome;
            novo.UltimaSyncUtc=DateTime.UtcNow;
            var retirados=new List<string>();
            var instalados=new List<string>();
            try
            {
                foreach(var a in r.Arquivos)
                {
                    Fechado();
                    var caminho=CaminhoLocal(a.Caminho);
                    if (Pastas.Hash(caminho).sha!=a.Sha256) throw new IOException(a.Caminho);
                    File.Delete(caminho); // só arquivos já confirmados no perfil e na cópia local
                    retirados.Add(a.Caminho);
                }
                foreach(var a in destino.Arquivos)
                {
                    Fechado();
                    var caminho=CaminhoLocal(a.Caminho);
                    Directory.CreateDirectory(Path.GetDirectoryName(caminho));
                    File.Copy(Pastas.Dentro(temp,a.Caminho),caminho,false);
                    instalados.Add(a.Caminho);
                }
                Verificar(l.Pasta,destino);
                Ambiente.Mudar(e=>{ int i=e.Jogos.FindIndex(x=>x.Id==l.Id); if (i>=0) e.Jogos[i]=novo; else e.Jogos.Add(novo); });
            }
            catch
            {
                foreach(var rel in instalados)
                {
                    var arq=CaminhoLocal(rel);
                    if (File.Exists(arq) && Pastas.Hash(arq).sha==destino.Arquivos.Single(a=>a.Caminho==rel).Sha256) File.Delete(arq);
                }
                foreach(var rel in retirados)
                    if (!File.Exists(CaminhoLocal(rel))) File.Copy(Pastas.Dentro(copia,rel),CaminhoLocal(rel));
                Ambiente.Mudar(e=>{ int i=e.Jogos.FindIndex(x=>x.Id==novo.Id); if (i>=0) e.Jogos[i]=l; });
                throw;
            }
            Reg.Info(alvo.Nome+" · "+Rotulo(alvo));
            var aviso=AvisoState(l,alvo.Atual);
            if (aviso!=null) Reg.Erro(aviso);
            return new(true,alvo.Nome+" · "+Rotulo(alvo)+(aviso==null?"":"\n"+aviso));
        }
        catch(Exception ex) { Reg.Erro(ex.Message); return new(false,ex.Message); }
        finally { if(Directory.Exists(temp)) Directory.Delete(temp,true); }
    }
}
