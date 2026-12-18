using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Android.Content;
using Android.Provider;
using Android.Widget;

namespace GameModeSync.Celular;

public sealed partial class MainActivity
{
    void Permissoes(bool arquivos)
    {
        var titulo = arquivos ? L.T("Acesso a todos os arquivos") : L.T("Acesso ao uso");
        Cartao(titulo);
        Texto(arquivos
            ? L.T("Para ler e gravar saves, permita o acesso e volte ao app. As pastas Android/data continuam bloqueadas.")
            : L.T("Opcional. Permite esperar o emulador fechar. Sem isso, só há sincronização manual. O uso fica no celular."));
        Botao(titulo, () =>
        {
            var i = new Intent(arquivos ? Settings.ActionManageAppAllFilesAccessPermission : Settings.ActionUsageAccessSettings,
                Android.Net.Uri.Parse("package:" + PackageName));
            try { StartActivity(i); }
            catch (ActivityNotFoundException)
            {
                StartActivity(new Intent(arquivos ? Settings.ActionManageAllFilesAccessPermission : Settings.ActionUsageAccessSettings));
            }
            return Task.CompletedTask;
        }, true);
        if (!arquivos && M == null)
            Botao(L.T("Continuar"), () => { pularUso = true; return Desenhar(); });
    }

    void Nome()
    {
        Cartao(L.T("Nome do aparelho"));
        var campo = Campo(L.T("Nome do aparelho"), E.NomeAparelho);
        Botao(L.T("Salvar"), async () =>
        {
            var valor = campo.Text.Trim();
            if (valor.Length == 0) return;
            Amb.Mudar(e => e.NomeAparelho = valor);
            nome = false;
            await Task.Run(M.AnunciarAparelhoAsync);
            await Desenhar();
        }, true);
    }

    Task<bool> Trocar(string provedor) => E.Jogos.Count == 0 ? Task.FromResult(true) :
        Perguntar(L.F("Este aparelho tem {0} jogo(s) ligado(s) à nuvem atual.\n\nAo trocar para {1}, eles ficam soltos aqui (NADA é apagado: nem as pastas de saves, nem a nuvem antiga). Depois é só adicionar de novo na nuvem nova.\n\nContinuar?", E.Jogos.Count, provedor));

    async Task Montar()
    {
        nome = M == null;
        Amb.Mudar(e => { e.RetroArchSaves = null; e.RetroArchStates = null; });
        await Task.Run(App.MontarMotor);
        await Desenhar();
    }

    void Nuvem()
    {
        Cartao(L.T("Onde guardar"));
        Texto(App.AvisoNuvem ?? M?.Provedor.Nome);
        if (App.Login == null) Texto(L.T("Google Drive em breve"));
        else Botao(L.T("Entrar no Google"), async () =>
        {
            if (!await Trocar("Google Drive")) return;
            var erro = await Task.Run(() => App.Login.EntrarAsync(Navegador.Abrir));
            if (!string.IsNullOrEmpty(erro)) { Aviso(erro); return; }
            Amb.Mudar(e => { e.Jogos.Clear(); e.Provedor = "google"; e.ProvedorPasta = null; });
            await Montar();
        });
        Botao(L.T("Escolher pasta…"), async () =>
        {
            var pasta = await Escolher(Raiz);
            if (pasta == null) return;
            if (E.Jogos.Any(j => Sobrepoe(pasta, j.Pasta)) || PastasDeEmulador.Any(p => Sobrepoe(pasta, p))) throw new IOException(L.T("Não misture a nuvem e os saves na mesma pasta."));
            if (E.Provedor == "pasta" && pasta == E.ProvedorPasta) { await Montar(); return; }
            if (!await Trocar(pasta)) return;
            _ = new ProvedorPasta(pasta);
            Amb.Mudar(e => { e.Jogos.Clear(); e.Provedor = "pasta"; e.ProvedorPasta = pasta; });
            await Montar();
        });
        Cartao("WebDAV");
        var url = Campo("https://");
        var usuario = Campo(L.T("Usuário WebDAV"));
        var senha = Campo(L.T("Senha de app"), senha:true);
        Botao(L.T("Salvar"), async () =>
        {
            var conta = new ProvedorWebDav.Conta(url.Text.Trim(), usuario.Text.Trim(), senha.Text);
            senha.Text = "";
            if (await ProvedorWebDav.ConfigurarAsync(Amb, Sistema.Dav, conta, () => Trocar("WebDAV")))
                await Montar();
        });
    }

    void Configuracoes()
    {
        Nome();
        if (!Uso.Permitido) Permissoes(false);
        Cartao(L.T("Automático"));
        var automatico = new CheckBox(this) { Text = L.T("Automático"), Enabled = Uso.Permitido,
            Checked = Uso.Permitido && E.AutomaticoLigado };
        automatico.SetTextColor(Tinta);
        caixa.AddView(automatico);
        Texto(L.T("Minutos (mínimo 15)"));
        var min = Campo("15", E.MinutosAutomatico.ToString());
        min.InputType = Android.Text.InputTypes.ClassNumber;
        Botao(L.T("Salvar"), async () =>
        {
            if (!int.TryParse(min.Text, out int minutos)) { Aviso(L.T("Minutos (mínimo 15)")); return; }
            Amb.Mudar(e => { e.AutomaticoLigado = Uso.Permitido && automatico.Checked; e.MinutosAutomatico = Math.Max(15, minutos); });
            Agendar();
            await Desenhar();
        });
        Cartao(L.T("Idioma"));
        var linha = new LinearLayout(this);
        caixa.AddView(linha);
        foreach (var (codigo,_) in L.Disponiveis)
            Botao(codigo.ToUpperInvariant(), () =>
            {
                Amb.Mudar(e => e.Idioma = codigo);
                L.Usar(codigo);
                return Desenhar();
            }, codigo == L.Atual, linha);
        Nuvem();
        Cartao("GameModeSync  " + Sistema.Versao);
        Atualizacao();
        Botao(L.T("Copiar registro de erros"), () =>
        {
            var erros = new Atividade(Amb).Dias(true).SelectMany(d => d.Itens).Take(50);
            ((ClipboardManager)GetSystemService(ClipboardService)).PrimaryClip =
                ClipData.NewPlainText("GameModeSync", string.Join("\n", erros.Select(x => $"{x.Hora:g} {x.Texto}")));
            Aviso(L.T("Registro copiado"));
            return Task.CompletedTask;
        });
        Botao(L.T("Política de privacidade"), () =>
        {
            Navegador.Abrir($"https://github.com/{Atualizacoes.Repo}/blob/main/PRIVACIDADE.md");
            return Task.CompletedTask;
        });
    }

    partial void Agendar();
    partial void Atualizacao();
}
