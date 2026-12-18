using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Android.App;

namespace GameModeSync.Celular;

public sealed partial class MainActivity
{
    const string Raiz = "/storage/emulated/0";
    // Pastas que os emuladores usam (ligadas ou não): a nuvem nunca pode ficar dentro delas, nem o contrário.
    static readonly string[] PastasDeEmulador = [Raiz + "/RetroArch", Raiz + "/melonDS", Raiz + "/DraStic"];
    static bool Sobrepoe(string a, string b) => (a + "/").StartsWith(b + "/", StringComparison.OrdinalIgnoreCase)
        || (b + "/").StartsWith(a + "/", StringComparison.OrdinalIgnoreCase);

    async Task<string> Escolher(string pasta, bool abrir = false)
    {
        while (true)
        {
            var pastas = Directory.GetDirectories(pasta).Where(d => !Sobrepoe(d, Raiz + "/Android") &&
                (File.GetAttributes(d) & FileAttributes.ReparsePoint) == 0)
                .OrderBy(d => Path.GetFileName(d).StartsWith(".")).ThenBy(d => d, StringComparer.OrdinalIgnoreCase).ToList();   // pastas ocultas no fim
            var nomes = pastas.Select(Path.GetFileName).ToList();
            if (abrir) nomes.AddRange(Directory.GetFiles(pasta).Select(f => "• " + Path.GetFileName(f)));
            if (pasta != Raiz) nomes.Insert(0, "↑  ..");
            var escolha = new TaskCompletionSource<int>();
            var janela = new AlertDialog.Builder(this).SetTitle(pasta)
                .SetNegativeButton(L.T("Cancelar"), (_,_) => escolha.TrySetResult(-1))
                .SetItems(nomes.ToArray(), (_,e) => escolha.TrySetResult(e.Which));
            if (!abrir && pasta != Raiz)
                janela.SetPositiveButton(L.T("Usar esta pasta"), (_,_) => escolha.TrySetResult(-2));
            var dlg = janela.Create();
            dlg.CancelEvent += (_,_) => escolha.TrySetResult(-1);
            dlg.Show();
            int n = await escolha.Task;
            if (n == -1) return null;
            if (n == -2) return pasta;
            if (pasta != Raiz && n-- == 0) pasta = Path.GetDirectoryName(pasta);
            else if (n < pastas.Count) pasta = pastas[n];
        }
    }

    async Task Emuladores(int g)
    {
        const string saves = Raiz + "/RetroArch/saves", states = Raiz + "/RetroArch/states";
        var ponte = new PonteRetroArch(Amb, () => M);
        // 0.15.2: uma leitura só da nuvem (a lista guardada por 2 min) para a aba inteira
        Carregando(true);
        string[] ids; string ds, pokemon;
        try
        {
            var m = M;
            var lista = await Task.Run(() => m.JogosDaNuvemAsync(false));
            ids = [await ponte.JogoId(m, "saves", false, lista), await ponte.JogoId(m, "states", false, lista)];
            ds = await App.R4.JogoDestino(m, false, lista);
            pokemon = await App.R4.JogoDestino(m, true, lista);
        }
        finally { if (g == geracao) Carregando(false); }
        if (g != geracao) return;
        Cartao("RetroArch");
        Texto(L.T("Em Configurações → Diretório, escolha estas pastas para arquivos de jogo salvo e estados de jogo. Em Salvamento, ajuste a gravação automática de SaveRAM para 10 s."));
        Texto(saves + "\n" + states, 13);
        Botao(L.T("Criar as pastas sugeridas"), async () =>
        {
            Directory.CreateDirectory(saves);
            Directory.CreateDirectory(states);
            Redesenhar();
        });
        Vinculo("RetroArch · saves", ids[0], saves, "saves", ponte);
        Vinculo("RetroArch · states", ids[1], states, "states", ponte);
        Cartao("DS · melonDS");
        Texto(L.T("DraStic em breve. Use o melonDS."));
        Texto(L.T("Escolha uma pasta exclusiva de saves .sav, separada das ROMs e dos arquivos .dsv."));
        if (ds == null) Texto(L.T("Escolha a pasta de destino na aba Cartão R4 do PC ou do Deck primeiro."));
        if (pokemon != null && pokemon != ds) Texto(L.T("Use pastas separadas para DS e Pokémon. O app sincroniza a pasta inteira."));
        if (ds != null) Vinculo("melonDS", ds, Raiz + "/melonDS");
        if (pokemon != null && pokemon != ds) Vinculo("melonDS · Pokémon", pokemon, null);
        foreach (var j in E.Jogos.Where(j => j.Processos.Contains("me.magnum.melonds") && j.Id != ds && j.Id != pokemon))
            Desligar(j);
    }

    void Desligar(JogoLocal jogo)
    {
        Botao(L.T("Abrir pasta"), async () => await Escolher(jogo.Pasta, true));
        Botao(L.T("Desligar") + " · " + Path.GetFileName(jogo.Pasta), async () =>
        {
            if (!await Perguntar(L.T("Desligar a pasta neste aparelho? Os saves serão mantidos."))) return;
            await M.DesligarAsync(jogo.Id);
            await Desenhar();
        });
    }

    void Vinculo(string titulo, string id, string sugestao, string tipo = null, PonteRetroArch ponte = null)
    {
        Cartao(titulo);
        var jogo = Amb.Jogo(id);
        var pasta = jogo?.Pasta ?? (Directory.Exists(sugestao) ? sugestao : null);
        if (id == null) Texto(L.T("O jogo será criado na nuvem ao ligar."));
        if (jogo != null) Texto(jogo.Pasta);
        var seletor = Botao(jogo == null ? L.T("Escolher pasta…") : L.T("Trocar pasta…"), null);
        var ligar = Botao(L.T("Ligar"), async () =>
        {
            if (pasta == null) return;
            if (E.Provedor == "pasta" && Sobrepoe(pasta, E.ProvedorPasta))
                throw new IOException(L.T("Não misture a nuvem e os saves na mesma pasta."));
            if (tipo == null && Directory.EnumerateFiles(pasta, "*", SearchOption.AllDirectories)
                .Any(f => !f.EndsWith(".sav", StringComparison.OrdinalIgnoreCase) && !f.EndsWith(".srm", StringComparison.OrdinalIgnoreCase)))
                throw new IOException(L.T("Escolha uma pasta exclusiva de saves .sav, separada das ROMs e dos arquivos .dsv."));
            if (tipo != null && id != null && PonteRetroArch.OrganizacaoDiferente(pasta, (await M.JogoAsync(id))?.Atual)
                && !await Perguntar(L.T("Só um dos lados usa subpastas. Confira a organização por core. Ligar mesmo assim?"))) return;
            if (!await Perguntar(titulo + "\n" + pasta + "\n\n" +
                L.T("Desative outras sincronizações nesta pasta. Se os saves forem diferentes, o app pergunta qual fica e faz uma cópia antes de trocar. Ligar?"))) return;
            await Manual(async () =>
            {
                string alvo = id ?? await ponte.JogoId(M, tipo);
                string[] pacotes = tipo == null ? ["me.magnum.melonds"] : ["com.retroarch", "com.retroarch.aarch64", "com.retroarch.ra32"];
                var erro = await M.LigarAsync(alvo, pasta, pacotes);
                if (erro != null) throw new IOException(erro);
                return await App.Sincronizar(alvo);
            }, true);
        }, true);
        void Atualizar()
        {
            ligar.Enabled = pasta != null && pasta != jogo?.Pasta;
            ligar.Visibility = ligar.Enabled ? Android.Views.ViewStates.Visible : Android.Views.ViewStates.Gone;
            ligar.Text = L.T("Ligar") + " · " + pasta;
        }
        Atualizar();
        seletor.Click += (_,_) => Executar(async () => { pasta = await Escolher(Raiz) ?? pasta; Atualizar(); });
        if (jogo != null) Desligar(jogo);
    }
}
