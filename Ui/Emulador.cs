// ARQUIVO: Ui/Emulador.cs — ligação manual de pastas ao motor.
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
namespace GameModeSync.Ui;

public sealed partial class PainelSync
{
    void RetroPastas(StackPanel p)
    {
        var m=Motor;
        var ponte=new PonteRetroArch(Ambiente,()=>m);
        p.Children.Add(Estilo.Txt(L.T("No RetroArch, use a mesma opção de organizar por core para saves e states em todos os aparelhos. Confira em Configurações → Diretórios."),13));
        foreach(var topo in new[]{"saves","states"})
            p.Children.Add(CartaoEmulador(topo=="saves"?L.T("Pasta de saves do RetroArch"):L.T("Pasta de states do RetroArch"),
                criar=>ponte.JogoId(m,topo,criar),"RetroArch / "+topo,["retroarch"],topo));
    }

    void DestinosR4(StackPanel p)
    {
        var m=Motor;
        var r4=R4;
        var amb=Ambiente;
        Border Destino(bool separado) => CartaoEmulador(separado?"Pokémon":"Nintendo DS",
            _=>r4.JogoDestino(m,separado),L.T("Escolha a pasta de destino."),
            ["melonDS","DeSmuME","retroarch","mgba","Pokemon Fulldex"],separado?"pokemon":"r4");
        p.Children.Add(Destino(false));
        var separar=Estilo.Marcar(L.T("Pokémon numa pasta separada"),amb.Estado.R4Separar);
        void Mudar(bool v)
        {
            if (!v) r4.DefinirDestino(true,null);
            else amb.Mudar(e=>e.R4Separar=true);
            AbrirAba(_aba);
        }
        AoMudar(separar,Mudar);
        p.Children.Add(separar);
        if (amb.Estado.R4Separar) p.Children.Add(Destino(true));
    }

    Border Eden() => CartaoEmulador("Eden",
        criar=>new PonteSwitch(Ambiente,()=>Motor).JogoId(Motor,criar),
        L.T("Escolha a pasta do Eden, nand ou a do perfil."),["eden","eden-cmd"],"eden");

    async Task<(string pasta,string mapa)> EscolherEden(string pasta,Versao versao)
    {
        var perfis=MapaPastas.Perfis(pasta);
        var usuarios=MapaPastas.Usuarios(versao);
        if (perfis.Length==0) throw new IOException(L.T("Nenhum perfil encontrado. Abra um jogo no Eden e confira a pasta."));
        if (usuarios.Length==0) throw new IOException(L.T("Envie um save de usuário pelo Switch primeiro."));
        if (perfis.Length==1 && usuarios.Length==1) return (perfis[0],MapaPastas.Prefixo+usuarios[0]);
        var p=new StackPanel();
        var usuario=new ComboBox{ ItemsSource=usuarios,SelectedIndex=0 };
        var perfil=new ComboBox{ ItemsSource=perfis.Select(Path.GetFileName).ToArray(),SelectedIndex=0 };
        p.Children.Add(Estilo.Txt(L.T("Usuário do Switch")));
        p.Children.Add(usuario);
        p.Children.Add(Estilo.Txt(L.T("Perfil do Eden")));
        p.Children.Add(perfil);
        var janela=Estilo.Janela(Dono,"Switch  →  Eden",p,520);
        bool ok=false;
        p.Children.Add(Estilo.Botao(L.T("Ligar"),()=>{ok=true; janela.Close();},true));
        await Task.Yield(); janela.ShowDialog();
        return ok ? (perfis[perfil.SelectedIndex],MapaPastas.Prefixo+usuarios[usuario.SelectedIndex]) : (null,null);
    }

    Border Azahar() => CartaoEmulador("Azahar / Citra",
        criar=>new Ponte3ds(Ambiente,()=>Motor).ProcurarAsync(criar),
        L.T("Escolha a pasta sdmc/Nintendo 3DS/<números>/<números>/title/00040000 do Azahar."),
        ["azahar","citra","lime3ds","citra-qt"],"3ds");

    Border CartaoEmulador(string titulo,Func<bool,Task<string>> jogoId,string dica,string[] processos,string tipo)
    {
        var painel=new StackPanel();
        var caixa=Estilo.Caixa(painel);
        var m=Motor;
        void Texto(string s,bool forte=false) => painel.Children.Add(Estilo.Txt(s,forte?16:13,forte?null:Estilo.Fraco,forte));
        Button Botao(string s,Func<Task> fazer,bool principal=false) => Estilo.Botao(s,async ()=>
        {
            caixa.IsEnabled=false;
            try { if (m==Motor) await fazer(); }
            catch(Exception ex) { Estilo.Avisar(Dono,titulo,ex.Message,true); }
            finally { caixa.IsEnabled=true; }
        },principal);
        Task<bool> Confirmar(string s) => Task.FromResult(Estilo.Perguntar(Dono,titulo,s));
        async Task Mostrar(bool trocar=false)
        {
            painel.Children.Clear();
            Texto(L.T("Jogar também no emulador")+"  ·  "+titulo,true);
            if (m==null) { Texto(L.T("Escolha primeiro onde guardar os saves (aba Configurações).")); return; }
            var id=await jogoId(false);
            var local=id==null ? null : m.Ambiente.Jogo(id);
            bool cartao=tipo is "r4" or "pokemon", pokemon=tipo=="pokemon";
            var r4=R4;
            var destino=pokemon?m.Ambiente.Estado.R4DestinoPokemon:m.Ambiente.Estado.R4Destino;
            if (local!=null && !trocar && (!cartao || destino!=null))
            {
                Texto("✓  "+local.Pasta);
                if (tipo=="eden" && local.Mapa!=null)
                {
                    var mapa=new MapaPastas(local.Mapa);
                    Texto(mapa.Usuario+"  →  "+Path.GetFileName(local.Pasta));
                    if (Directory.Exists(local.Pasta)) Texto(mapa.Resumo(local.Pasta,(await m.JogoAsync(id))?.Atual));
                }
                painel.Children.Add(Estilo.Linha(
                    Botao(L.T("Trocar pasta…"),()=>Mostrar(true)),
                    Botao(L.T("Abrir pasta"),()=>{ AbrirPasta(local.Pasta); return Task.CompletedTask; }),
                    Botao(L.T("Desligar"),async ()=>
                    {
                        if (!await Confirmar(L.T("Desligar a pasta neste aparelho? Os saves serão mantidos."))) return;
                        await m.DesligarAsync(id);
                        if (cartao) r4.DefinirDestino(pokemon,null);
                        await Mostrar();
                    })));
            }
            else
            {
                if (tipo is not ("saves" or "states")) Texto(dica);
                if (id==null && !cartao) Texto(tipo=="eden"?L.T("Envie um save de usuário pelo Switch primeiro."):L.T("O jogo será criado na nuvem ao ligar."));
                string inicial=tipo=="eden" && local!=null ? Path.GetDirectoryName(local.Pasta) : local?.Pasta ?? (cartao?destino:null) ?? "";
                var entrada=Estilo.Campo(inicial);
                entrada.ToolTip=L.T("Ou escreva (ou cole) o caminho da pasta:");
                var campo=new DockPanel();
                var buscar=Estilo.Botao(L.T("Escolher pasta…"),()=>
                {
                    var atual=Pastas.Limpar(entrada.Text);
                    var selecionada=EscolherPasta(Dono,titulo,Directory.Exists(atual)?atual:null);
                    if (selecionada!=null) entrada.Text=selecionada;
                });
                buscar.Margin=new System.Windows.Thickness(8,4,0,10);
                DockPanel.SetDock(buscar,Dock.Right);
                campo.Children.Add(buscar);
                campo.Children.Add(entrada);
                var ligar=Botao(L.T("Ligar"),async ()=>
                {
                    var pasta=Pastas.Limpar(entrada.Text);
                    if (Pastas.Proibida(pasta) is string problema) throw new IOException(problema);
                    if (!Directory.Exists(pasta)) throw new IOException(L.T("A pasta não existe."));
                    string mapa=null;
                    if (tipo=="eden")
                    {
                        (pasta,mapa)=await EscolherEden(pasta,id==null ? null : (await m.JogoAsync(id))?.Atual);
                        if (pasta==null) return;
                    }
                    if (tipo is "saves" or "states" && id!=null &&
                        PonteRetroArch.OrganizacaoDiferente(pasta,(await m.JogoAsync(id))?.Atual) &&
                        !await Confirmar(L.T("Só um dos lados usa subpastas. Confira a organização por core. Ligar mesmo assim?"))) return;
                    if (tipo=="3ds" && !Ponte3ds.Pasta3ds(pasta) && !await Confirmar(L.T("A pasta não termina em title/00040000. Ligar mesmo assim?"))) return;
                    if (!await Confirmar((mapa==null ? "" : new MapaPastas(mapa).Usuario+"  →  "+pasta+"\n\n")+L.T("Desative outras sincronizações nesta pasta. Se os saves forem diferentes, o app pergunta qual fica e faz uma cópia antes de trocar. Ligar?"))) return;
                    var alvo=cartao ? await r4.VincularDestino(m,pasta,pokemon,processos) : await jogoId(true);
                    var erro=cartao ? null : await m.LigarAsync(alvo,pasta,processos,mapa);
                    if (erro!=null) throw new IOException(erro);
                    await Mostrar();
                    await Sincronizar(alvo,titulo,Escolha.Auto);
                    if (cartao && PonteR4.Cartoes().FirstOrDefault() is { } sd)
                    {
                        var leitura=await Task.Run(()=>PonteR4.Listar(sd.Raiz));
                        var (_,pendentes)=await r4.LigarSozinho(m,leitura.Saves);
                        if (pendentes.Count>0) Texto(L.T("Ligar à mão")+"  ·  "+string.Join(", ",pendentes.Select(x=>x.save.Rel)));
                    }
                },true);
                var linha=new DockPanel();
                DockPanel.SetDock(ligar,Dock.Right);
                ligar.Margin=new System.Windows.Thickness(8,4,0,10);
                ligar.VerticalAlignment=System.Windows.VerticalAlignment.Top;
                linha.Children.Add(ligar);
                linha.Children.Add(campo);
                painel.Children.Add(linha);
                if (trocar) painel.Children.Add(Botao(L.T("Cancelar"),()=>Mostrar()));
            }
            if (id!=null)
                foreach(var l in await m.LocaisAsync(id))
                    if (!l.Sugestao && l.Aparelho!=m.Ambiente.Estado.Aparelho) Texto(l.NomeAparelho+"  ·  "+l.Pasta);
        }
        async Task Iniciar()
        {
            try { await Mostrar(); }
            catch(Exception ex) { Texto(ex.Message); }
        }
        _=Iniciar();
        return caixa;
    }
}
