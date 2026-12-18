using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.Res;
using Android.Graphics;
using Android.Graphics.Drawables;
using Android.OS;
using Android.Views;
using Android.Widget;

namespace GameModeSync.Celular;

[Activity(MainLauncher = true, Exported = true, Label = "GameModeSync",
    LaunchMode = Android.Content.PM.LaunchMode.SingleTop)]
public sealed partial class MainActivity : Activity
{
    Nucleo App => Sistema.App;
    Ambiente Amb => App.Ambiente;
    EstadoLocal E => Amb.Estado;
    Motor M => App.Motor;
    LinearLayout raiz, corpo, caixa;
    ProgressBar progresso;
    ScrollView rolagem;
    int aba, geracao, carregando;
    bool ocupado, pularUso, nome;
    string foco;
    bool Escuro => (Resources.Configuration.UiMode & UiMode.NightMask) == UiMode.NightYes;
    Color Cor(string claro, string escuro) => Color.ParseColor(Escuro ? escuro : claro);
    Color Tinta => Cor("#173238", "#E4F3F4");
    Color Destaque => Cor("#006B69", "#72DED1");
    int D(int v) => (int)(Resources.DisplayMetrics.Density * v);

    protected override void OnCreate(Bundle state)
    {
        base.OnCreate(state);
        RequestWindowFeature(WindowFeatures.NoTitle);
        Sistema.Iniciar();
        aba = state?.GetInt("aba") ?? 0;
        foco = Intent.GetStringExtra("jogo");
        raiz = Coluna();
        raiz.SetFitsSystemWindows(true);
        raiz.SetBackgroundColor(Cor("#EFF5F5", "#10191D"));
        SetContentView(raiz);
        int barras = (int)(WindowInsetsControllerAppearance.LightNavigationBars | WindowInsetsControllerAppearance.LightStatusBars);
        Window.InsetsController?.SetSystemBarsAppearance(Escuro ? 0 : barras, barras);
        nome = state?.GetBoolean("nome") ?? false;
        pularUso = state?.GetBoolean("pularUso") ?? false;
    }

    protected override void OnSaveInstanceState(Bundle state)
    {
        state.PutInt("aba", aba);
        state.PutBoolean("nome", nome);
        state.PutBoolean("pularUso", pularUso);
        base.OnSaveInstanceState(state);
    }

    protected override void OnNewIntent(Intent intent)
    {
        base.OnNewIntent(intent);
        foco = intent.GetStringExtra("jogo");
        aba = 0;
    }

    protected override void OnResume()
    {
        base.OnResume();
        Agendar();
        bool pedido = Sistema.PedidoBloco;
        Sistema.PedidoBloco = false;
        if (ocupado) return;   // a ação em andamento redesenha quando terminar
        Redesenhar();
        if (pedido && Uso.Arquivos && M != null) Executar(Todos);
    }

    // 0.15.2: trocar de aba e mostrar a tela nunca espera uma ação nem a nuvem.
    async void Redesenhar()
    {
        try { await Desenhar(); }
        catch (Exception ex) { Amb.Registro.Erro(ex.Message); Aviso(ex.Message); }
    }

    async void Depois(Task t, int g)
    {
        try { await t; }
        catch (Exception ex) when (g == geracao) { Amb.Registro.Erro(ex.Message); Aviso(ex.Message); }
        catch { }
    }

    void Carregando(bool sim)
    {
        carregando = Math.Max(0, carregando + (sim ? 1 : -1));
        if (progresso != null) progresso.Visibility = ocupado || carregando > 0 ? ViewStates.Visible : ViewStates.Invisible;
    }

    async void Executar(Func<Task> acao)
    {
        if (ocupado) { Aviso(L.T("Aguarde: ainda trabalhando…")); return; }
        ocupado = true;
        try
        {
            Carregando(true);
            using var dono = await Task.Run(Amb.TentarSerDono);
            if (dono == null)
            {
                Aviso(L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."));
                return;
            }
            await acao();
        }
        catch (Exception ex)
        {
            Amb.Registro.Erro(ex.Message);
            Aviso(ex.Message);
        }
        finally
        {
            ocupado = false;
            Carregando(false);
        }
    }

    LinearLayout Coluna() => new(this) { Orientation = Android.Widget.Orientation.Vertical };

    GradientDrawable Fundo(Color cor)
    {
        var f = new GradientDrawable();
        f.SetColor(cor);
        f.SetCornerRadius(D(15));
        return f;
    }

    void Cartao(string titulo)
    {
        caixa = Coluna();
        caixa.SetPadding(D(16), D(12), D(16), D(14));
        caixa.Background = Fundo(Cor("#FFFFFF", "#1D2B31"));
        corpo.AddView(caixa, new LinearLayout.LayoutParams(-1, -2) { BottomMargin = D(14) });
        Texto(titulo, 19, Tinta);
    }

    void Texto(string s, int tamanho = 15, Color? cor = null)
    {
        if (string.IsNullOrWhiteSpace(s)) return;
        var t = new TextView(this) { Text = s, TextSize = tamanho };
        t.SetTextColor(cor ?? Cor("#405C63","#B6CACE"));
        if (cor.HasValue) t.SetTypeface(Typeface.DefaultBold, TypefaceStyle.Bold);
        t.SetPadding(0, D(4), 0, D(6));
        caixa.AddView(t);
    }

    Button Botao(string s, Func<Task> acao, bool principal = false, LinearLayout linha = null)
    {
        var b = new Button(this) { Text = s, TextSize = 14 };
        b.SetAllCaps(false);
        b.SetTextColor(principal ? Cor("#FFFFFF","#07302F") : Destaque);
        b.Background = Fundo(principal ? Destaque : Cor("#E3F3F1", "#254044"));
        b.SetPadding(D(12), D(5), D(12), D(5));
        if (acao != null) b.Click += (_,_) => Executar(acao);
        (linha ?? caixa).AddView(b, new LinearLayout.LayoutParams(linha == null ? -1 : -2, -2)
            { TopMargin = D(6), RightMargin = linha == null ? 0 : D(5) });
        return b;
    }

    EditText Campo(string dica, string valor = "", bool senha = false)
    {
        var t = new EditText(this) { Hint = dica, Text = valor, TextSize = 16, SaveEnabled = false };
        t.SetSingleLine(true);
        if (senha) t.InputType = Android.Text.InputTypes.ClassText | Android.Text.InputTypes.TextVariationPassword;
        t.SetTextColor(Tinta);
        caixa.AddView(t);
        return t;
    }

    void Aviso(string texto) => Toast.MakeText(this, texto, ToastLength.Long).Show();

    Task<bool> Perguntar(string texto)
    {
        var resposta = new TaskCompletionSource<bool>();
        var dialogo = new AlertDialog.Builder(this).SetTitle("GameModeSync").SetMessage(texto)
            .SetPositiveButton(L.T("Continuar"), (_,_) => resposta.TrySetResult(true))
            .SetNegativeButton(L.T("Cancelar"), (_,_) => resposta.TrySetResult(false)).Create();
        dialogo.CancelEvent += (_,_) => resposta.TrySetResult(false);
        dialogo.Show();
        return resposta.Task;
    }

    async Task Desenhar()
    {
        if (IsDestroyed || IsFinishing) return;
        int g = ++geracao;
        carregando = 0;
        raiz.RemoveAllViews();
        raiz.AddView(new TextView(this) { Text = "GameModeSync", TextSize = 23, Typeface = Typeface.DefaultBold,
            Gravity = GravityFlags.CenterVertical }.ComCor(Destaque, D(18)));
        bool inicio = !Uso.Arquivos || M == null || nome;
        if (!inicio)
        {
            var abas = new HorizontalScrollView(this);
            var linha = new LinearLayout(this);
            linha.SetPadding(D(14), 0, D(9), 0);
            abas.AddView(linha);
            raiz.AddView(abas);
            string[] nomes = [L.T("Jogos"), L.T("Emuladores"), L.T("Atividade"), L.T("Configurações")];
            for (int i = 0; i < nomes.Length; i++)
            {
                int n = i;
                var b = Botao(nomes[i], null, n == aba, linha);
                b.Click += (_,_) => { aba = n; Redesenhar(); };
                if (aba == n) abas.Post(() => abas.ScrollTo(Math.Max(0,b.Left - D(90)), 0));
            }
        }
        progresso = new ProgressBar(this, null, Android.Resource.Attribute.ProgressBarStyleHorizontal) { Indeterminate = true };
        progresso.Visibility = ocupado ? ViewStates.Visible : ViewStates.Invisible;
        raiz.AddView(progresso, -1, D(10));
        rolagem = new ScrollView(this);
        corpo = Coluna();
        corpo.SetPadding(D(14), D(4), D(14), D(28));
        rolagem.AddView(corpo);
        raiz.AddView(rolagem, -1, -1);
        if (!Uso.Arquivos) { Permissoes(true); return; }
        if (M == null && !Uso.Permitido && !pularUso) { Permissoes(false); return; }
        if (M == null) { Nuvem(); return; }
        if (nome) { Nome(); return; }
        switch (aba)
        {
            case 0: Depois(Jogos(g), g); break;     // a nuvem chega depois: quem chamou não espera
            case 1: Depois(Emuladores(g), g); break;
            case 2:
                Cartao(L.T("Atividade"));
                foreach (var dia in new Atividade(Amb).Dias())
                {
                    Texto(dia.Titulo, 16, Destaque);
                    foreach (var item in dia.Itens) Texto($"{item.Hora:HH:mm}   {item.Texto}", 14,
                        item.Problema ? Cor("#B72131","#FF9096") : null);
                }
                break;
            case 3: Configuracoes(); break;
        }
    }
}

static class Cabecalho
{
    public static TextView ComCor(this TextView t, Color cor, int margem)
    {
        t.SetTextColor(cor);
        t.SetPadding(margem, margem, margem, margem / 3);
        return t;
    }
}
