using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Threading.Tasks;
using Android.Content;
using Android.Graphics;

namespace GameModeSync.Celular;

public sealed partial class MainActivity
{
    // 0.15.2: a última lista fica guardada e aparece na hora; a da nuvem chega depois e só então redesenha.
    record Lista(Motor Motor, List<EstadoJogo> Jogos, Dictionary<string, string> Pokemon, string Bloqueio);
    static Lista ultima;
    bool mostrarOutros;

    async Task Manual(Func<Task<Resultado>> fazer, bool abrirJogos = false)
    {
        if (File.Exists(Sistema.Marcador) && !await Perguntar(Sistema.Interrompido)) return;
        bool perguntar = !Uso.Permitido;
        if (perguntar && !await Perguntar(L.T("Feche o emulador antes. Está fechado?"))) return;
        Uso.Confirmado.Value = perguntar;
        try
        {
            File.WriteAllText(Sistema.Marcador, "");
            var r = await Task.Run(fazer);
            Aviso(r.Mensagem);
            if (abrirJogos) aba = 0;
        }
        finally { File.Delete(Sistema.Marcador); Uso.Confirmado.Value = false; }
        ultima = null;
        await Desenhar();
    }

    Color Selo(string cor) => cor switch
    {
        "verde" => Cor("#117444","#74E3B0"),
        "vermelho" => Cor("#AE263E","#FF8D99"),
        "amarelo" => Cor("#915800","#FFD073"),
        "azul" => Cor("#115BA3","#84CCFF"),
        _ => Cor("#526368","#BCC9C9")
    };

    Task Todos() => Manual(async () =>
    {
        var (ok, problemas) = await App.SincronizarTodos();
        return new Resultado(problemas == 0, L.F("{0} em dia · {1} para conferir", ok, problemas));
    });

    async Task<Lista> Buscar()
    {
        if (M.SemRede) App.MontarMotor();
        var m = M;
        if (m == null) return null;
        var tBloqueio = m.BloqueioAsync();
        var jogos = await m.VerTodosAsync(sugestoes: false);   // as pastas anotadas por outros aparelhos: só ao escolher a pasta
        var bloqueio = await tBloqueio;
        var pokemon = new Dictionary<string, string>();
        foreach (var j in jogos.Where(j => j.Local != null && j.Nuvem?.Atual != null && j.Situacao is Situacao.Conflito or Situacao.Estranho or Situacao.PastaVazia))
            pokemon[j.Id] = await m.ResumoPokemonAsync(j.Nuvem, j.Nuvem.Atual);
        return new(m, jogos, pokemon, bloqueio);
    }

    async Task Jogos(int g)
    {
        var guardada = ultima?.Motor == M ? ultima : null;
        if (guardada != null) MontarJogos(guardada, true);
        else
        {
            Cabeca();
            Texto(L.T("Carregando os jogos da nuvem…"), 15, Destaque);
        }
        Carregando(true);
        Lista nova;
        try { nova = await Task.Run(Buscar); }
        finally { if (g == geracao) Carregando(false); }
        if (g != geracao) return;
        if (nova == null) { corpo.RemoveAllViews(); Nuvem(); return; }
        ultima = nova;
        int y = rolagem.ScrollY;
        corpo.RemoveAllViews();
        MontarJogos(nova, false);
        rolagem.Post(() => rolagem.ScrollTo(0, y));
        foco = null;
    }

    void Cabeca()
    {
        Cartao(L.T("Jogos"));
        Botao(L.T("Sincronizar tudo"), Todos, true);
        Botao(L.T("Adicionar jogo…"), AdicionarJogo);
        if (File.Exists(Sistema.Marcador)) Texto(Sistema.Interrompido, 15, Selo("vermelho"));
        if (!E.Jogos.Any()) Texto(L.T("Ligue suas pastas na aba Emuladores ou escolha a pasta de um jogo da nuvem aqui embaixo."));
    }

    void MontarJogos(Lista lista, bool velha)
    {
        Cabeca();
        if (velha) Texto(L.T("Atualizando…"), 13);
        if (lista.Bloqueio is string bloqueio)
        {
            Texto(L.T("App desatualizado"), 16, Selo("vermelho"));
            Texto(bloqueio);
            Atualizacao();
        }
        var ordem = lista.Jogos.OrderByDescending(j => j.Id == foco).ThenBy(j => j.Grupo).ThenBy(j => j.Nome).ToList();
        foreach (var j in ordem.Where(j => j.Local != null)) CartaoJogo(j, lista, velha);
        var outros = ordem.Where(j => j.Local == null).ToList();
        if (outros.Count == 0) return;
        if (outros.Any(j => j.Id == foco)) mostrarOutros = true;
        Cartao(L.F("Na nuvem, não neste aparelho ({0})", outros.Count));
        Texto(L.T("Jogos dos outros aparelhos. Para jogar um deles aqui também, escolha a pasta de saves dele neste celular."));
        Botao(mostrarOutros ? L.T("Esconder") : L.T("Mostrar"), () =>
        {
            mostrarOutros = !mostrarOutros;
            geracao++;   // só redesenha o que já tem: não vai à nuvem
            int y = rolagem.ScrollY;
            corpo.RemoveAllViews();
            MontarJogos(lista, velha);
            rolagem.Post(() => rolagem.ScrollTo(0, y));
            return Task.CompletedTask;
        });
        if (mostrarOutros) foreach (var j in outros) CartaoJogo(j, lista, velha);
    }

    void CartaoJogo(EstadoJogo j, Lista lista, bool velha)
    {
        Cartao(j.Nome);
        var (cor, selo) = App.Selo(j);
        Texto("●  " + selo, 15, Selo(cor));
        Texto(j.Detalhe);
        if (velha) return;   // botões só com a situação de agora
        if (j.Local == null)
        {
            if (j.Situacao == Situacao.NaoLigado)
                Botao(L.T("Escolher pasta neste aparelho…"), () => LigarDaNuvem(j));
            return;
        }
        if (j.Nuvem?.Atual != null && j.Situacao is Situacao.Conflito or Situacao.Estranho or Situacao.PastaVazia)
            Comparar(j, lista.Pokemon.GetValueOrDefault(j.Id));
        else Botao(L.T("Sincronizar agora"), () => Manual(() => App.Sincronizar(j.Id)));
        Botao(L.T("Opções…"), () => Opcoes(j));
        if (j.Nuvem?.Anteriores.Count > 0)
            Botao(L.T("Versões"), () =>
            {
                geracao++;
                corpo.RemoveAllViews();
                Cartao(j.Nome);
                Botao(L.T("Fechar"), Desenhar);
                foreach (var v in j.Nuvem.Anteriores)
                {
                    Cartao($"#{v.Numero} · {v.NomeAparelho}");
                    Texto(L.Data(v.QuandoUtc.ToLocalTime()) + " · " + Pastas.Tamanho(v.Bytes));
                    Texto(v.Nota);
                    Botao(L.T("Voltar para esta"), async () =>
                    {
                        if (await Perguntar(L.F("Voltar para a versão {0} ({1}, de {2})?\n\nO save atual deste aparelho vai para as cópias de segurança e a versão {0} vira a mais nova em todos os aparelhos.",
                            v.Numero, L.Data(v.QuandoUtc.ToLocalTime()), v.NomeAparelho)))
                            await Manual(() => M.RestaurarAsync(j.Id, v.Numero));
                    });
                }
                rolagem.ScrollTo(0, 0);
                return Task.CompletedTask;
            });
    }

    void Comparar(EstadoJogo j, string pokemonNuvem)
    {
        var r = j.Retrato;
        var v = j.Nuvem.Atual;
        string local = L.T("Neste aparelho") + " · " + Pastas.Tamanho(r.Bytes) + " · " +
            (r.MaisNovoUtc is DateTime data ? L.Data(data.ToLocalTime()) : "—") + "\n" + r.Pokemon;
        string nuvem = L.T("Na nuvem") + " · " + v.NomeAparelho + " · " + Pastas.Tamanho(v.Bytes) +
            " · " + L.Data(v.QuandoUtc.ToLocalTime()) + "\n" + pokemonNuvem;
        Texto(local, 15, Destaque);
        Texto(nuvem, 15, Selo("azul"));
        void Opcao(Escolha escolha, string texto, string aviso) => Botao(texto, async () =>
        {
            if (await Perguntar(aviso + "\n\n" + local + "\n" + nuvem + "\n" + L.T("Continuar?")))
                await Manual(() => App.Sincronizar(j.Id, escolha));
        });
        if (r.TemSave && !r.PokemonRuim) Opcao(Escolha.FicarComEste, L.T("Ficar com o deste aparelho"),
            L.T("O save DESTE aparelho vai para a nuvem e para os outros aparelhos.\nO da nuvem não se perde: continua em \"Versões\"."));
        Opcao(Escolha.FicarComNuvem, L.T("Ficar com o da nuvem"),
            L.T("O save da NUVEM vem para este aparelho.\nAntes, o deste aparelho é copiado para as cópias de segurança."));
        Opcao(Escolha.GuardarOsDois, L.T("Guardar os dois"),
            L.T("O save da NUVEM vem para este aparelho, e o deste aparelho fica guardado numa cópia separada que nunca é apagada sozinha (pasta \"Cópias de segurança\")."));
    }

    // ---------- ligar um jogo que veio de outro aparelho a uma pasta deste celular ----------
    static readonly string[] PalavrasDeEmulador = ["emu", "retroarch", "azahar", "citra", "lime3ds", "eden", "yuzu", "suyu", "sudachi",
        "citron", "dolphin", "ppsspp", "melon", "drastic", "lemuroid", "sx2", "mgba", "duckstation", "flycast", "redream", "cemu",
        "vita3k", "skyline", "winlator", "mupen", "snes9x", "epsxe", "fpse", "myboy", "pizzaboy", "gba"];

    static readonly HashSet<string> ExtensoesDeRom = [".iso", ".chd", ".cso", ".rvz", ".wbfs", ".gcm", ".nsp", ".xci", ".nca", ".3ds", ".cci",
        ".cia", ".cxi", ".nds", ".gba", ".gb", ".gbc", ".sfc", ".smc", ".nes", ".n64", ".z64", ".v64", ".md", ".gen", ".pbp", ".cue", ".wua", ".wux", ".rpx", ".apk"];

    async Task<string> EscolherApp()
    {
        var pm = PackageManager;
        var intent = new Intent(Intent.ActionMain).AddCategory(Intent.CategoryLauncher);
        var apps = pm.QueryIntentActivities(intent, 0)
            .Select(r => (pacote: r.ActivityInfo.PackageName, nome: r.LoadLabel(pm)?.ToString() ?? r.ActivityInfo.PackageName))
            .Where(a => a.pacote != PackageName).DistinctBy(a => a.pacote).OrderBy(a => a.nome, StringComparer.CurrentCultureIgnoreCase).ToList();
        bool Emulador((string pacote, string nome) a) => PalavrasDeEmulador.Any(p =>
            a.pacote.Contains(p, StringComparison.OrdinalIgnoreCase) || a.nome.Contains(p, StringComparison.OrdinalIgnoreCase));
        var lista = apps.Where(Emulador).ToList();
        bool todos = lista.Count == 0;
        while (true)
        {
            var mostrar = todos ? apps : lista;
            var nomes = mostrar.Select(a => a.nome).ToList();
            if (!todos) nomes.Add(L.T("Outro app…"));
            var escolha = new TaskCompletionSource<int>();
            var dlg = new Android.App.AlertDialog.Builder(this).SetTitle(L.T("Qual emulador usa esta pasta?"))
                .SetNegativeButton(L.T("Cancelar"), (_,_) => escolha.TrySetResult(-1))
                .SetItems(nomes.ToArray(), (_,e) => escolha.TrySetResult(e.Which)).Create();
            dlg.CancelEvent += (_,_) => escolha.TrySetResult(-1);
            dlg.Show();
            int n = await escolha.Task;
            if (n < 0) return null;
            if (n < mostrar.Count) return mostrar[n].pacote;
            todos = true;
        }
    }

    // ---------- escolher pasta + emulador (ligar jogo da nuvem, adicionar jogo novo, trocar pasta) ----------
    record Escolhida(string Pasta, string Pacote, string NomeApp, int Arquivos);

    string NomeDoApp(string pacote)
    {
        try { return PackageManager.GetApplicationLabelFormatted(PackageManager.GetApplicationInfo(pacote, 0))?.ToString() ?? pacote; }
        catch { return pacote; }
    }

    async Task<Escolhida> EscolherPastaEApp(string inicio, string pacote = null)
    {
        var pasta = await Escolher(inicio is string s && Directory.Exists(s) && s.StartsWith(Raiz + "/") ? s : Raiz);
        if (pasta == null) return null;
        if (E.Provedor == "pasta" && Sobrepoe(pasta, E.ProvedorPasta))
            throw new IOException(L.T("Não misture a nuvem e os saves na mesma pasta."));
        var lista = await Task.Run(() => new DirectoryInfo(pasta).EnumerateFiles("*", SearchOption.AllDirectories).Take(5001).ToList());
        int arquivos = lista.Count;
        long bytes = lista.Sum(f => f.Length);
        // pasta grande demais quase sempre é a das ROMs: avisa antes (o app enviaria tudo para a nuvem)
        bool roms = lista.Any(f => ExtensoesDeRom.Contains(f.Extension.ToLowerInvariant()));
        if ((roms || bytes > 200L * 1024 * 1024 || arquivos > 1000) && !await Perguntar(L.F("Atenção: esta pasta tem {0} arquivo(s), {1} no total. Parece ter mais que saves (ROMs?). O app sincroniza a pasta INTEIRA.\n\nEscolha só a pasta onde o emulador grava os saves. Usar esta mesmo assim?", arquivos > 5000 ? "5000+" : arquivos.ToString(), Pastas.Tamanho(bytes))))
            return null;
        pacote ??= await EscolherApp();
        if (pacote == null) return null;
        return new(pasta, pacote, NomeDoApp(pacote), arquivos);
    }

    async Task LigarDaNuvem(EstadoJogo j)
    {
        var sugestao = await Task.Run(() => M.SugestaoAsync(j.Id));
        if (sugestao != null) Aviso(L.F("Outro aparelho já anotou a pasta deste jogo aqui: {0}", sugestao));
        var e = await EscolherPastaEApp(sugestao);
        if (e == null) return;
        if (!await Perguntar(L.F("Ligar \"{0}\" a esta pasta?\n\n{1}\nEmulador: {2}\n{3}\n\n", j.Nome, e.Pasta, e.NomeApp,
                e.Arquivos == 0 ? L.T("A pasta está vazia: o save da nuvem vem para ela.") : L.F("A pasta já tem {0} arquivo(s). Se forem diferentes da nuvem, o app pergunta qual fica e faz uma cópia antes de trocar.", e.Arquivos))
            + L.T("Desative outras sincronizações nesta pasta. Ligar?"))) return;
        await Manual(async () =>
        {
            var erro = await M.LigarAsync(j.Id, e.Pasta, [e.Pacote]);
            if (erro != null) throw new IOException(erro);
            return await App.Sincronizar(j.Id);
        }, true);
    }

    // ---------- 0.15.3: jogo novo pelo celular ----------
    Task<string> PedirTexto(string titulo, string valor = "")
    {
        var resposta = new TaskCompletionSource<string>();
        var campo = new Android.Widget.EditText(this) { Text = valor, TextSize = 17 };
        campo.SetSingleLine(true);
        campo.SetSelection(campo.Text.Length);
        var moldura = new Android.Widget.FrameLayout(this);
        moldura.SetPadding(D(22), D(6), D(22), 0);
        moldura.AddView(campo);
        var dlg = new Android.App.AlertDialog.Builder(this).SetTitle(titulo).SetView(moldura)
            .SetPositiveButton(L.T("Continuar"), (_,_) => resposta.TrySetResult(campo.Text.Trim()))
            .SetNegativeButton(L.T("Cancelar"), (_,_) => resposta.TrySetResult(null)).Create();
        dlg.CancelEvent += (_,_) => resposta.TrySetResult(null);
        dlg.Show();
        return resposta.Task;
    }

    async Task AdicionarJogo()
    {
        var nome = await PedirTexto(L.T("Nome do jogo (como vai aparecer em todos os aparelhos)"));
        if (string.IsNullOrWhiteSpace(nome)) return;
        if (ultima?.Jogos.Any(x => string.Equals(x.Nome, nome, StringComparison.CurrentCultureIgnoreCase)) == true &&
            !await Perguntar(L.F("Já existe um jogo \"{0}\" na nuvem. Para usar o mesmo save dele, toque em \"Escolher pasta neste aparelho…\" no cartão dele. Criar outro jogo com o mesmo nome mesmo assim?", nome))) return;
        var e = await EscolherPastaEApp(null);
        if (e == null) return;
        if (!await Perguntar(L.F("Criar \"{0}\" na nuvem com esta pasta?\n\n{1}\nEmulador: {2}\n{3} arquivo(s)\n\nO save deste celular vai para a nuvem e os outros aparelhos podem ligar o jogo depois. Desative outras sincronizações nesta pasta.", nome, e.Pasta, e.NomeApp, e.Arquivos))) return;
        await Manual(async () =>
        {
            var (id, erro) = await M.CriarJogoAsync(nome, e.Pasta, [e.Pacote]);
            if (erro != null) throw new IOException(erro);
            foco = id;
            return await App.Sincronizar(id);
        }, true);
    }

    // ---------- 0.15.3: opções de um jogo ligado ----------
    static readonly string[] PacotesDaAbaEmuladores = ["com.retroarch", "com.retroarch.aarch64", "com.retroarch.ra32", "me.magnum.melonds"];

    Task<int> EscolherItem(string titulo, string[] itens)
    {
        var escolha = new TaskCompletionSource<int>();
        var dlg = new Android.App.AlertDialog.Builder(this).SetTitle(titulo)
            .SetNegativeButton(L.T("Cancelar"), (_,_) => escolha.TrySetResult(-1))
            .SetItems(itens, (_,e) => escolha.TrySetResult(e.Which)).Create();
        dlg.CancelEvent += (_,_) => escolha.TrySetResult(-1);
        dlg.Show();
        return escolha.Task;
    }

    async Task Opcoes(EstadoJogo j)
    {
        var l = j.Local;
        bool daAba = l.Processos.Any(p => PacotesDaAbaEmuladores.Contains(p));
        bool auto = j.Nuvem?.Automatico ?? true;
        var acoes = new List<(string texto, Func<Task> fazer)>();
        void Acao(string texto, Func<Task> fazer) => acoes.Add((texto, fazer));
        Acao(L.T("Abrir pasta"), async () => await Escolher(l.Pasta, true));
        if (!daAba)
        {
            Acao(L.T("Trocar pasta…"), async () =>
            {
                var e = await EscolherPastaEApp(System.IO.Path.GetDirectoryName(l.Pasta), l.Processos.FirstOrDefault());
                if (e == null || e.Pasta == l.Pasta) return;
                if (!await Perguntar(L.F("Trocar a pasta de \"{0}\"?\n\nDe: {1}\nPara: {2}\n\nNada é apagado da pasta antiga. Se a pasta nova tiver saves diferentes da nuvem, o app pergunta qual fica.", j.Nome, l.Pasta, e.Pasta))) return;
                await Manual(async () =>
                {
                    var erro = await M.LigarAsync(j.Id, e.Pasta, l.Processos);
                    if (erro != null) throw new IOException(erro);
                    return await App.Sincronizar(j.Id);
                });
            });
            Acao(L.F("Trocar emulador ({0})…", string.Join(", ", l.Processos.Select(NomeDoApp))), async () =>
            {
                var pacote = await EscolherApp();
                if (pacote == null) return;
                M.TrocarProcessos(j.Id, [pacote]);
                Aviso(L.F("Emulador: {0}", NomeDoApp(pacote)));
                ultima = null;
                await Desenhar();
            });
            Acao(L.T("Renomear…"), async () =>
            {
                var nome = await PedirTexto(L.T("Novo nome (muda em todos os aparelhos)"), j.Nome);
                if (string.IsNullOrWhiteSpace(nome) || nome == j.Nome) return;
                var erro = await Task.Run(() => M.AlterarAsync(j.Id, nome: nome));
                if (erro != null) throw new IOException(erro);
                ultima = null;
                await Desenhar();
            });
        }
        Acao(auto ? L.T("Desligar o automático deste jogo") : L.T("Ligar o automático deste jogo"), async () =>
        {
            var erro = await Task.Run(() => M.AlterarAsync(j.Id, automatico: !auto));
            if (erro != null) throw new IOException(erro);
            Aviso(auto ? L.T("Automático desligado: este jogo só sincroniza quando você tocar.") : L.T("Automático ligado."));
            ultima = null;
            await Desenhar();
        });
        if (!daAba)
            Acao(L.T("Soltar deste aparelho"), async () =>
            {
                if (!await Perguntar(L.F("Soltar \"{0}\" deste celular?\n\nNada é apagado: nem a pasta {1}, nem a nuvem. Os outros aparelhos continuam normalmente.", j.Nome, l.Pasta))) return;
                await M.DesligarAsync(j.Id);
                ultima = null;
                await Desenhar();
            });
        int n = await EscolherItem(j.Nome + (daAba ? "\n" + L.T("A pasta deste se muda na aba Emuladores.") : ""), acoes.Select(a => a.texto).ToArray());
        if (n >= 0) await acoes[n].fazer();
    }
}
