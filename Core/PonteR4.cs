// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/PonteR4.cs
//  CARTÃO R4 (jogos de DS e GBA do flashcard) PELO LEITOR DE CARTÃO DO PC (0.8). O 3DS não lê o microSD desse R4 e o R4
//  não tem Wi-Fi que preste, então a pessoa tira o microSD do R4 e coloca no PC. Mesma ideia do 3DS:
//  - CARTÃO -> NUVEM (sozinho, quando o cartão entra no PC): todos os .sav com conteúdo vão para o jogo "Saves do R4" da
//    nuvem, com o mesmo caminho do cartão (versões guardadas como em qualquer jogo). Save em branco nunca vai.
//    E cada save LIGADO a um arquivo de outro jogo da nuvem (ex.: "RetroArch - Saves" / melonDS/Pokemon.sav) é levado
//    para lá também, quando só o cartão mudou: o PC (RetroArch, Fulldex...) baixa pelo caminho normal.
//  - NUVEM -> CARTÃO (manual, botão "Trazer para o cartão"): o save ligado mais novo na nuvem volta para o cartão. Antes,
//    o save do cartão vai para a nuvem ("Saves do R4") e para uma cópia neste PC; grava ao lado, confere, troca e confere.
//  - Quem mudou: dois saves são "iguais" se o começo bate e o resto do maior é só preenchimento (o R4 guarda 512 KB; o
//    melonDS, 8 KB...). A ligação guarda o "miolo" dos dois na última vez que ficaram iguais (Base): só o cartão mudou ->
//    leva; só a nuvem -> pode trazer; os dois -> conflito, a pessoa escolhe. .dsv (DeSmuME) mantém o rodapé dele; o
//    mGBA põe 16 bytes de relógio no fim de saves de GBA (mantidos).
//  - O cartão só é LIDO, a não ser no "Trazer para o cartão". Teste sem cartão: GMS_R4_TESTE=<pasta que faz o papel do microSD>.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    public sealed class PonteR4
    {
        const int MaxNivel = 8, MaxSaves = 2000, RodapeDsv = 122;
        const long MaxSave = 32L * 1024 * 1024;
        static readonly string[] Ignorar = { "r4imenu", "ttmenu", "_system_", "gamemodehub", "system volume information", "$recycle.bin" };
        static readonly string[] Sinais = { "R4iMenu", "TTMenu", "_system_", "_DS_MENU.DAT", "roms", "GameModeHub", "GBA_Backup" };
        public const string Quem = "Cartão R4";

        readonly Ambiente _amb;
        readonly SemaphoreSlim _uma = new(1, 1);
        public PonteR4(Ambiente amb) { _amb = amb; }
        string PastaBackups => Path.Combine(_amb.Pasta, "ponte-r4", "backup");

        // ================= achar o cartão =================
        public sealed class Cartao { public string Raiz = "", Nome = ""; public long Livre; }

        /// <summary>Cartões de R4 no PC agora (normalmente um só). Só olha unidades removíveis.</summary>
        public static List<Cartao> Cartoes()
        {
            var r = new List<Cartao>();
            if (OperatingSystem.IsAndroid()) return r;
            var teste = Environment.GetEnvironmentVariable("GMS_R4_TESTE");
            if (!string.IsNullOrEmpty(teste))
            {
                if (Directory.Exists(teste)) r.Add(new Cartao { Raiz = Path.GetFullPath(teste), Nome = L.T("Cartão de teste"), Livre = Livre(teste) });
                return r;
            }
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    var linux = !OperatingSystem.IsWindows() && (d.RootDirectory.FullName.StartsWith("/run/media/") || d.RootDirectory.FullName.StartsWith("/media/"));   // 0.13: leitor de cartão no Linux/Deck
                    if ((d.DriveType != DriveType.Removable && !linux) || !d.IsReady) continue;
                    var raiz = d.RootDirectory.FullName;
                    if (!PareceR4(raiz)) continue;
                    var rotulo = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "microSD" : d.VolumeLabel.Trim();
                    r.Add(new Cartao { Raiz = raiz, Nome = $"{rotulo} ({raiz.TrimEnd('\\')})", Livre = d.AvailableFreeSpace });
                }
                catch { }
            }
            return r;
        }

        static long Livre(string pasta) { try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(pasta))).AvailableFreeSpace; } catch { return 0; } }

        static bool PareceR4(string raiz)
        {
            foreach (var s in Sinais) if (Directory.Exists(Path.Combine(raiz, s)) || File.Exists(Path.Combine(raiz, s))) return true;
            try { return Directory.EnumerateFiles(raiz, "*.nds").Any(); } catch { return false; }
        }

        // ================= listar os saves =================
        public sealed class Save
        {
            public string Rel = "", Caminho = "";
            public long Bytes;
            public bool Branco, Gba;
            public string Nome => Path.GetFileNameWithoutExtension(Rel);
            public string Pasta => Rel.Contains('/') ? Rel[..Rel.LastIndexOf('/')] : "";
        }
        public sealed class Leitura { public List<Save> Saves = new(); public List<string> Avisos = new(); }

        /// <summary>Lê o cartão (só leitura): todos os .sav até 8 pastas de fundo, fora as do menu do R4 e as ocultas.</summary>
        public static Leitura Listar(string raiz)
        {
            var l = new Leitura();
            Procurar(raiz, raiz, 1, l);
            l.Saves = l.Saves.OrderBy(s => s.Nome, StringComparer.CurrentCultureIgnoreCase).ThenBy(s => s.Rel, StringComparer.OrdinalIgnoreCase).ToList();
            return l;
        }

        static void Procurar(string raiz, string pasta, int nivel, Leitura l)
        {
            if (l.Saves.Count >= MaxSaves) return;
            string[] arquivos, pastas;
            try { arquivos = Directory.GetFiles(pasta, "*.sav"); pastas = Directory.GetDirectories(pasta); }
            catch (Exception ex) { l.Avisos.Add(L.F("Não consegui ler a pasta {0} ({1}).", Rel(raiz, pasta), ex.Message)); return; }
            foreach (var f in arquivos)
            {
                try
                {
                    var fi = new FileInfo(f);
                    if (fi.Name.StartsWith('.') || fi.Attributes.HasFlag(FileAttributes.Hidden) || fi.Length > MaxSave) continue;
                    var rel = Rel(raiz, f);
                    l.Saves.Add(new Save
                    {
                        Rel = rel, Caminho = f, Bytes = fi.Length, Branco = FimUtil(File.ReadAllBytes(f)) == 0,
                        Gba = rel.Contains("gba", StringComparison.OrdinalIgnoreCase) || File.Exists(Path.ChangeExtension(f, ".gba")),
                    });
                    if (l.Saves.Count >= MaxSaves) return;
                }
                catch (Exception ex) { l.Avisos.Add(L.F("Não consegui ler {0} ({1}).", Rel(raiz, f), ex.Message)); }
            }
            foreach (var d in pastas)
            {
                var nome = Path.GetFileName(d);
                if (nome.StartsWith('.') || Ignorar.Contains(nome.ToLowerInvariant())) continue;
                try { if (new DirectoryInfo(d).Attributes.HasFlag(FileAttributes.Hidden)) continue; } catch { continue; }
                if (nivel >= MaxNivel) continue;
                Procurar(raiz, d, nivel + 1, l);
            }
        }

        static string Rel(string raiz, string caminho) => Path.GetRelativePath(raiz, caminho).Replace('\\', '/');

        // ================= comparar saves de tamanhos diferentes =================
        /// <summary>Onde acaba o conteúdo: o fim feito só de 00 (ou só de FF) é preenchimento. 0 = em branco.</summary>
        public static int FimUtil(byte[] b)
        {
            if (b.Length == 0) return 0;
            var f = b[^1];
            if (f != 0x00 && f != 0xFF) return b.Length;
            int i = b.Length;
            while (i > 0 && b[i - 1] == f) i--;
            return i;
        }
        static string Miolo(byte[] b) => Convert.ToHexString(SHA256.HashData(b.AsSpan(0, FimUtil(b))));

        /// <summary>Mesmo save? O começo igual e o resto do maior só preenchimento (00 ou FF).</summary>
        public static bool Equivalentes(byte[] a, byte[] b)
        {
            var n = Math.Min(a.Length, b.Length);
            if (!a.AsSpan(0, n).SequenceEqual(b.AsSpan(0, n))) return false;
            var maior = a.Length > b.Length ? a : b;
            if (maior.Length == n) return true;
            var f = maior[n];
            if (f != 0x00 && f != 0xFF) return false;
            for (int i = n; i < maior.Length; i++) if (maior[i] != f) return false;
            return true;
        }

        /// <summary>Muda o tamanho do save: corta só preenchimento, completa com o byte de preenchimento do destino.</summary>
        static byte[] Ajustar(byte[] dados, int tamanho, byte preencher)
        {
            if (dados.Length == tamanho) return dados;
            if (dados.Length > tamanho)
            {
                if (FimUtil(dados) > tamanho) throw new IOException(L.F("o save tem mais conteúdo ({0} bytes) do que cabe no outro arquivo ({1} bytes): não parece ser o mesmo jogo", FimUtil(dados), tamanho));
                var f = dados[tamanho];
                for (int i = tamanho; i < dados.Length; i++) if (dados[i] != f) throw new IOException(L.T("o fim do save não é só preenchimento"));
                return dados[..tamanho];
            }
            var r = new byte[tamanho];
            dados.CopyTo(r, 0);
            for (int i = dados.Length; i < tamanho; i++) r[i] = preencher;
            return r;
        }

        /// <summary>O save puro: sem o rodapé do DeSmuME (.dsv) e sem os 16 bytes de relógio do mGBA.</summary>
        static byte[] Puro(byte[] b, string caminho, out byte[] rodape)
        {
            rodape = null;
            if (!Path.GetExtension(caminho).Equals(".dsv", StringComparison.OrdinalIgnoreCase))
            {
                if (b.Length > 1024 && b.Length % 1024 == 16) { rodape = b[^16..]; return b[..^16]; }
                return b;
            }
            if (b.Length <= RodapeDsv || Encoding.ASCII.GetString(b, b.Length - 16, 16) != "|-DESMUME SAVE-|")
                throw new IOException(L.T("o arquivo .dsv não tem o rodapé do DeSmuME"));
            rodape = b[^RodapeDsv..];
            return b[..^RodapeDsv];
        }

        // ================= cartão -> nuvem =================
        /// <summary>O jogo "Saves do R4" da nuvem (cria na primeira vez).</summary>
        public async Task<string> JogoId(Motor m)
        {
            var id = _amb.Estado.R4Jogo;
            if (!string.IsNullOrEmpty(id) && await m.JogoAsync(id) != null) return id;
            var existente = (await m.JogosDaNuvemAsync()).FirstOrDefault(j => j.PerfilDe==null && j.Nome == "Saves do R4");
            id = existente?.Id ?? await m.CriarJogoSoNaNuvemAsync("Saves do R4");
            _amb.Mudar(s => s.R4Jogo = id);
            return id;
        }

        /// <summary>Todos os saves com conteúdo do cartão vão para "Saves do R4" (só o que mudou vira versão nova).</summary>
        public async Task<(string erro, int mudados)> GuardarNaNuvem(Motor m, Cartao c, IEnumerable<Save> saves)
        {
            var enviar = saves.Where(s => !s.Branco).Select(s => s.Rel).ToList();
            if (enviar.Count == 0) return (null, 0);
            var id = await JogoId(m);
            var (erro, _, mudados) = await m.MudarNaNuvemAsync(id, c.Raiz, enviar, Array.Empty<string>(), Quem, "r4");
            return (erro, mudados);
        }

        // ================= ligações =================
        public R4Ligacao Ligacao(string rel) => _amb.Estado.R4Ligacoes.FirstOrDefault(l => l.Rel.Equals(rel, StringComparison.OrdinalIgnoreCase));
        public void Ligar(string rel, string jogo, string caminho,bool automatica=false) => _amb.Mudar(s =>
        {
            s.R4Ligacoes.RemoveAll(l => l.Rel.Equals(rel, StringComparison.OrdinalIgnoreCase));
            s.R4Ligacoes.Add(new R4Ligacao { Rel = rel, Jogo = jogo, Caminho = caminho, Automatica=automatica });
        });
        public void Desligar(string rel) => _amb.Mudar(s => s.R4Ligacoes.RemoveAll(l => l.Rel.Equals(rel, StringComparison.OrdinalIgnoreCase)));
        void GuardarBase(R4Ligacao l, string b) { if (l.Base == b) return; _amb.Mudar(s => { var x = s.R4Ligacoes.FirstOrDefault(y => y.Rel == l.Rel); if (x != null) x.Base = b; }); l.Base = b; }

        public sealed class Sugestao { public string Jogo, NomeJogo, Caminho; public bool Novo; }

        /// <summary>Arquivos de save da nuvem parecidos com o do cartão (pelas palavras do nome) e, se houver o jogo dos saves do RetroArch, um arquivo novo lá.</summary>
        public async Task<List<Sugestao>> Sugestoes(Motor m, Save s)
        {
            var r = new List<(int pontos, Sugestao s)>();
            var minhas = Palavras(s.Nome);
            var jogos = await m.JogosDaNuvemAsync();
            foreach (var j in jogos.Where(j => j.Id != _amb.Estado.R4Jogo))
                foreach (var a in j.Atual?.Arquivos ?? new())
                {
                    var ext = Path.GetExtension(a.Caminho).ToLowerInvariant();
                    if (ext is not (".sav" or ".srm" or ".dsv")) continue;
                    int pontos = Palavras(Path.GetFileNameWithoutExtension(a.Caminho)).Count(minhas.Contains)
                        + (NomeFulldex(s.Nome) is { } nf && Path.GetFileName(a.Caminho).Equals(nf, StringComparison.OrdinalIgnoreCase) ? 2 : 0);
                    if (pontos > 0) r.Add((pontos, new Sugestao { Jogo = j.Id, NomeJogo = j.Nome, Caminho = a.Caminho }));
                }
            var lista = r.OrderByDescending(x => x.pontos).ThenBy(x => x.s.Caminho.Length).Select(x => x.s).Take(8).ToList();
            var ra = jogos.FirstOrDefault(j => j.Id == _amb.Estado.RetroArchSaves) ?? jogos.FirstOrDefault(j => j.Nome == "RetroArch - Saves");
            if (ra != null)
            {
                var novo = (s.Gba ? "mGBA/" : "melonDS/") + s.Nome + (s.Gba ? ".srm" : ".sav");
                if (!lista.Any(x => x.Jogo == ra.Id && x.Caminho.Equals(novo, StringComparison.OrdinalIgnoreCase)) && !(ra.Atual?.Arquivos.Any(a => a.Caminho.Equals(novo, StringComparison.OrdinalIgnoreCase)) ?? false))
                    lista.Add(new Sugestao { Jogo = ra.Id, NomeJogo = ra.Nome, Caminho = novo, Novo = true });
                else if (!lista.Any(x => x.Jogo == ra.Id && x.Caminho.Equals(novo, StringComparison.OrdinalIgnoreCase)))
                    lista.Insert(0, new Sugestao { Jogo = ra.Id, NomeJogo = ra.Nome, Caminho = novo });
            }
            return lista;
        }

        static HashSet<string> Palavras(string nome) =>
            System.Text.RegularExpressions.Regex.Split(nome.ToLowerInvariant(), @"[^\p{L}\p{N}]+").Where(p => p.Length > 0 && p is not ("version" or "the" or "usa" or "eur" or "rev" or "pokemon" or "pokémon" or "hack" or "x" or "sav" or "de" or "da" or "do")).ToHashSet();

        public sealed class Situacao
        {
            public Save Save; public R4Ligacao Lig;
            /// <summary>igual | paranuvem | paracartao | conflito | erro</summary>
            public string Estado = "", Texto = "";
        }

        /// <summary>Compara o save do cartão com o arquivo ligado na nuvem (só lê). Iguais = guarda como novo ponto de partida.</summary>
        public async Task<Situacao> Comparar(Motor m, Save s, R4Ligacao l)
        {
            var r = new Situacao { Save = s, Lig = l };
            try
            {
                var cartao = await File.ReadAllBytesAsync(s.Caminho);
                var bruto = await m.LerArquivoDaNuvemAsync(l.Jogo, l.Caminho);
                if (bruto == null)
                {
                    if (FimUtil(cartao) == 0) { r.Estado = "igual"; r.Texto = L.T("Os dois sem save ainda."); }
                    else { r.Estado = "paranuvem"; r.Texto = L.T("Ainda não está na nuvem."); }
                    return r;
                }
                var nuvem = Puro(bruto, l.Caminho, out _);
                if (Equivalentes(cartao, nuvem))
                {
                    GuardarBase(l, Miolo(cartao) + "|" + Miolo(nuvem));
                    r.Estado = "igual"; r.Texto = L.T("Igual no cartão e na nuvem.");
                    return r;
                }
                bool cartaoBranco = FimUtil(cartao) == 0, nuvemBranca = FimUtil(nuvem) == 0;
                var partes = (l.Base ?? "").Split('|');
                bool mudouCartao = partes.Length != 2 || partes[0] != Miolo(cartao), mudouNuvem = partes.Length != 2 || partes[1] != Miolo(nuvem);
                if (cartaoBranco && !nuvemBranca) { r.Estado = "paracartao"; r.Texto = L.T("No cartão está em branco; a nuvem tem save."); }
                else if (nuvemBranca && !cartaoBranco) { r.Estado = "paranuvem"; r.Texto = L.T("Na nuvem está em branco; o cartão tem save."); }
                else if (mudouCartao && !mudouNuvem) { r.Estado = "paranuvem"; r.Texto = L.T("Você jogou no 3DS: o cartão está mais novo."); }
                else if (mudouNuvem && !mudouCartao) { r.Estado = "paracartao"; r.Texto = L.T("Você jogou em outro lugar: a nuvem está mais nova."); }
                else { r.Estado = "conflito"; r.Texto = partes.Length == 2 ? L.T("Mudou nos dois lugares. Escolha qual vale.") : L.T("Os dois são diferentes. Escolha qual vale."); }
            }
            catch (Exception ex) { r.Estado = "erro"; r.Texto = L.F("Não consegui comparar ({0}).", ex.Message); }
            return r;
        }

        /// <summary>Cartão -> arquivo ligado na nuvem, no formato dele (tamanho e rodapé). A versão antiga fica na nuvem.</summary>
        public async Task<(bool ok, string texto)> LevarParaNuvem(Motor m, Save s, R4Ligacao l)
        {
            await _uma.WaitAsync();
            var temp = Path.Combine(_amb.PastaTemp, "r4-" + Guid.NewGuid().ToString("N"));
            try
            {
                var cartao = await File.ReadAllBytesAsync(s.Caminho);
                if (FimUtil(cartao) == 0) return (false, L.T("O save do cartão está em branco: não mando para a nuvem."));
                var bruto = await m.LerArquivoDaNuvemAsync(l.Jogo, l.Caminho);
                byte[] novo;
                if (bruto != null)
                {
                    var nuvem = Puro(bruto, l.Caminho, out var rodape);
                    if (Equivalentes(cartao, nuvem)) { GuardarBase(l, Miolo(cartao) + "|" + Miolo(nuvem)); return (true, L.T("A nuvem já tem esse save.")); }
                    novo = Ajustar(cartao, nuvem.Length, nuvem.Length > 0 ? nuvem[^1] : (byte)0xFF);
                    if (rodape != null) novo = novo.Concat(rodape).ToArray();
                }
                else
                {
                    if (Path.GetExtension(l.Caminho).Equals(".dsv", StringComparison.OrdinalIgnoreCase)) return (false, L.T("Para um save .dsv (DeSmuME), abra o jogo uma vez no emulador antes, para o arquivo existir."));
                    novo = cartao;
                }
                var arq = Pastas.Dentro(temp, l.Caminho);
                Directory.CreateDirectory(Path.GetDirectoryName(arq));
                await File.WriteAllBytesAsync(arq, novo);
                var (erro, versao, _) = await m.MudarNaNuvemAsync(l.Jogo, temp, new[] { l.Caminho }, Array.Empty<string>(), Quem, "r4");
                if (erro != null) return (false, erro);
                GuardarBase(l, Miolo(cartao) + "|" + Miolo(Puro(novo, l.Caminho, out _)));
                return (true, L.F("Save levado para a nuvem (versão {0}).", versao));
            }
            catch (Exception ex) { return (false, L.F("Não consegui levar para a nuvem ({0}).", ex.Message)); }
            finally { try { Directory.Delete(temp, true); } catch { } _uma.Release(); }
        }

        /// <summary>
        /// Nuvem -> cartão (só pelo botão). O save fica no tamanho do arquivo do cartão. Antes: o save do cartão vai para a
        /// nuvem ("Saves do R4") e para uma cópia neste PC; grava ao lado, confere, troca e confere de novo.
        /// </summary>
        public async Task<(bool ok, string texto)> TrazerParaCartao(Motor m, Cartao c, Save s, R4Ligacao l)
        {
            await _uma.WaitAsync();
            try
            {
                var bruto = await m.LerArquivoDaNuvemAsync(l.Jogo, l.Caminho);
                if (bruto == null) return (false, L.T("Esse save não existe mais na nuvem."));
                var nuvem = Puro(bruto, l.Caminho, out _);
                if (FimUtil(nuvem) == 0) return (false, L.T("O save da nuvem está em branco: não coloco no cartão."));
                var destino = Pastas.Dentro(c.Raiz, s.Rel);
                var atual = File.Exists(destino) ? await File.ReadAllBytesAsync(destino) : Array.Empty<byte>();
                if (Equivalentes(atual, nuvem)) { GuardarBase(l, Miolo(atual) + "|" + Miolo(nuvem)); return (true, L.T("O cartão já tem esse save.")); }
                var novo = atual.Length > 0 ? Ajustar(nuvem, atual.Length, atual[^1] is 0x00 or 0xFF ? atual[^1] : (byte)0xFF) : nuvem;
                if (Livre(c.Raiz) < novo.Length * 2L + 65536) return (false, L.T("O cartão está quase cheio."));
                // 1. o que está no cartão fica guardado: na nuvem e neste PC
                string backup = null;
                if (atual.Length > 0)
                {
                    if (FimUtil(atual) > 0)
                    {
                        var (erroN, _) = await GuardarNaNuvem(m, c, new[] { s });
                        if (erroN != null) return (false, L.F("Não consegui guardar antes o save do cartão na nuvem ({0}). Nada foi trocado.", erroN));
                    }
                    backup = Pastas.Dentro(Path.Combine(PastaBackups, DateTime.Now.ToString("yyyyMMdd-HHmmss")), s.Rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(backup));
                    await File.WriteAllBytesAsync(backup, atual);
                    if (!(await File.ReadAllBytesAsync(backup)).AsSpan().SequenceEqual(atual)) return (false, L.T("Não consegui guardar o save que estava no cartão. Nada foi trocado."));
                }
                // 2. grava ao lado, confere, troca, confere de novo
                var temp = destino + ".gms-novo";
                try
                {
                    await File.WriteAllBytesAsync(temp, novo);
                    if (!(await File.ReadAllBytesAsync(temp)).AsSpan().SequenceEqual(novo)) throw new IOException(L.T("o arquivo gravado no cartão saiu diferente"));
                    File.Copy(temp, destino, true);
                    if (!(await File.ReadAllBytesAsync(destino)).AsSpan().SequenceEqual(novo)) throw new IOException(L.T("o save no cartão saiu diferente"));
                    File.Delete(temp);
                }
                catch (Exception ex)
                {
                    try { if (backup != null) File.Copy(backup, destino, true); } catch { }
                    try { File.Delete(temp); } catch { }
                    return (false, L.F("Não consegui gravar no cartão ({0}). O save antigo foi posto de volta.", ex.Message));
                }
                GuardarBase(l, Miolo(novo) + "|" + Miolo(nuvem));
                _amb.Registro.Info(L.F("Cartão R4: {0} trazido da nuvem; o antigo ficou guardado.", s.Rel));
                return (true, L.T("Save colocado no cartão e conferido. O que estava lá ficou guardado na nuvem e neste PC."));
            }
            catch (Exception ex) { return (false, L.F("Não consegui colocar no cartão ({0}).", ex.Message)); }
            finally { _uma.Release(); }
        }

        // ================= ligar sozinho: Pokémon no Fulldex, o resto no melonDS =================
        //  Pedido dele (2026-12-14): saves de Pokémon vão para o Pokémon Fulldex (github.com/mamesj/fulldex), que usa um nome
        //  fixo por jogo oficial (heartgold.sav...) e "hack-<rom>.sav" para hacks e traduções; os outros jogos de DS vão para
        //  o melonDS (pasta "Save files" das configurações dele). As duas pastas viram jogos do GameModeSync (botão em
        //  Configurações). Dúvida (dois arquivos possíveis, ou nenhum) = não liga sozinho: a pessoa escolhe na janela.

        static readonly (string chave, string arquivo)[] JogosFulldex =
        {
            (" black 2 ", "black2"), (" white 2 ", "white2"), (" black2 ", "black2"), (" white2 ", "white2"), (" heartgold ", "heartgold"), (" soulsilver ", "soulsilver"),
            (" platinum ", "platinum"), (" diamond ", "diamond"), (" pearl ", "pearl"), (" black ", "black"), (" white ", "white"), (" emerald ", "emerald"),
            (" firered ", "firered"), (" fire red ", "firered"), (" leafgreen ", "leafgreen"), (" leaf green ", "leafgreen"), (" ruby ", "ruby"), (" sapphire ", "sapphire"),
        };
        static readonly string[] SinaisHack = { "hack", "ptbr", "pt-br", "pt_br", "traducao", "tradução", "traduzido", "translat", "evofix", "romhack", "randomizer", "nuzlocke" };

        /// <summary>O nome que o Fulldex dá ao save de um jogo oficial de Pokémon (null = não é um deles).</summary>
        public static string NomeFulldex(string nome)
        {
            var n = " " + string.Join(" ", System.Text.RegularExpressions.Regex.Split(nome.ToLowerInvariant(), @"[^\p{L}\p{N}]+").Where(p => p.Length > 0 && p is not ("version" or "the" or "usa" or "eur" or "rev"))) + " ";
            foreach (var (chave, arquivo) in JogosFulldex) if (n.Contains(chave)) return arquivo + ".sav";
            return null;
        }

        public static bool EhPokemon(Save s) => (s.Rel.Contains("pokemon", StringComparison.OrdinalIgnoreCase) || s.Rel.Contains("pokémon", StringComparison.OrdinalIgnoreCase));
        /// <summary>Hack ou tradução (pelo nome do save ou da pasta dele no cartão).</summary>
        public static bool EhHack(Save s) => SinaisHack.Any(x => s.Rel.Contains(x, StringComparison.OrdinalIgnoreCase));

        DateTime _semFulldexAte;
        /// <summary>Pasta "saves" do Pokémon Fulldex deste PC (escolhida, guardada ou achada sozinha). null = não achada.</summary>
        public string PastaFulldex()
        {
            var teste = Environment.GetEnvironmentVariable("GMS_FULLDEX_TESTE");
            if (!string.IsNullOrEmpty(teste)) return Directory.Exists(teste) ? teste : null;
            var g = _amb.Estado.R4FulldexPasta;
            if (!string.IsNullOrEmpty(g) && Directory.Exists(g)) return g;
            if (DateTime.Now < _semFulldexAte) return null;
            var exe = AcharPrograma("Pokemon Fulldex.exe", "pokemon");
            if (exe == null || !Directory.Exists(Path.Combine(exe, "saves"))) { _semFulldexAte = DateTime.Now.AddMinutes(10); return null; }
            var p = Path.Combine(exe, "saves");
            _amb.Mudar(s => s.R4FulldexPasta = p);
            return p;
        }

        /// <summary>
        /// Pasta de saves do melonDS (a escolhida aqui ou a "Save files" das configurações do melonDS, no melonDS.toml).
        /// instalado = achou o melonDS (mesmo sem pasta de saves escolhida: aí ele grava ao lado das ROMs, e essa pasta não serve).
        /// </summary>
        public (string pasta, bool instalado) PastaMelonDs()
        {
            var teste = Environment.GetEnvironmentVariable("GMS_MELONDS_TESTE");
            var g = _amb.Estado.R4MelonDsPasta;
            if (string.IsNullOrEmpty(teste) && !string.IsNullOrEmpty(g) && Directory.Exists(g)) return (g, true);
            var tomls = new List<string>();
            if (!string.IsNullOrEmpty(teste)) tomls.Add(Path.Combine(teste, "melonDS.toml"));
            else
            {
                tomls.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "melonDS", "melonDS.toml"));
                var exe = _melonExe ?? (DateTime.Now < _semMelonAte ? null : AcharPrograma("melonDS.exe", "melonds"));
                if (exe == null) _semMelonAte = DateTime.Now.AddMinutes(10);
                else { _melonExe = exe; tomls.Add(Path.Combine(exe, "portable", "melonDS.toml")); tomls.Add(Path.Combine(exe, "melonDS.toml")); }
                if (exe != null && !tomls.Any(File.Exists)) return (null, true);
            }
            bool achou = false;
            foreach (var t in tomls.Where(File.Exists))
            {
                achou = true;
                try
                {
                    foreach (var linha in File.ReadAllLines(t))
                    {
                        var m = System.Text.RegularExpressions.Regex.Match(linha, @"^\s*SaveFilePath\s*=\s*""(.*)""\s*$");
                        if (!m.Success || m.Groups[1].Value.Length == 0) continue;
                        var p = m.Groups[1].Value.Replace("\\\\", "\\").Replace('/', '\\');
                        if (!Path.IsPathRooted(p)) p = Path.Combine(Path.GetDirectoryName(t), p);
                        if (!Directory.Exists(p)) continue;
                        if (string.IsNullOrEmpty(teste)) _amb.Mudar(s => s.R4MelonDsPasta = p);
                        return (p, true);
                    }
                }
                catch { }
            }
            return (null, achou);
        }
        DateTime _semMelonAte;
        string _melonExe;

        /// <summary>Procura um programa portátil em lugares comuns (até 3 pastas de fundo). Devolve a pasta dele.</summary>
        static string AcharPrograma(string exe, string dica)
        {
            var raizes = new List<string>();
            foreach (var d in DriveInfo.GetDrives())
                try { if (d.DriveType == DriveType.Fixed && d.IsReady) foreach (var n in new[] { "ports", "Games", "Emuladores", "Emulators" }) raizes.Add(Path.Combine(d.RootDirectory.FullName, n)); } catch { }
            var casa = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            raizes.AddRange(new[] { Path.Combine(casa, "Downloads"), Path.Combine(casa, "Documents"), Path.Combine(casa, "Desktop"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) });
            foreach (var raiz in raizes.Where(Directory.Exists))
                if (ProcurarExe(raiz, exe, dica, 0) is { } r) return r;
            return null;
        }

        static string ProcurarExe(string pasta, string exe, string dica, int nivel)
        {
            try
            {
                if (File.Exists(Path.Combine(pasta, exe))) return pasta;
                if (nivel >= 3) return null;
                var subs = Directory.GetDirectories(pasta);
                if (subs.Length > 60) subs = subs.Where(s => Path.GetFileName(s).Contains(dica, StringComparison.OrdinalIgnoreCase)).ToArray();
                foreach (var s in subs)
                {
                    var n = Path.GetFileName(s);
                    if (n.StartsWith('.') || n.StartsWith('$') || n.Equals("node_modules", StringComparison.OrdinalIgnoreCase) || n.Equals("update", StringComparison.OrdinalIgnoreCase)) continue;
                    if (ProcurarExe(s, exe, dica, nivel + 1) is { } r) return r;
                }
            }
            catch { }
            return null;
        }

        /// <summary>O jogo do GameModeSync ligado a esta pasta neste aparelho (null = a pasta ainda não é um jogo).</summary>
        public string JogoDaPasta(string pasta)
        {
            if (string.IsNullOrEmpty(pasta)) return null;
            string cheia; try { cheia = Path.GetFullPath(pasta).TrimEnd('\\'); } catch { return null; }
            var local=_amb.Estado.Jogos.FirstOrDefault(j => !string.IsNullOrEmpty(j.Pasta) && string.Equals(Path.GetFullPath(j.Pasta).TrimEnd('\\'), cheia, StringComparison.OrdinalIgnoreCase));
            return local?.Principal ?? local?.Id;
        }

        /// <summary>Põe a pasta do Fulldex ou do melonDS no GameModeSync (liga ao jogo da nuvem de mesmo nome, se já existir). Devolve o erro ou null.</summary>
        bool _regraAnterior;
        public async Task<string> PrepararAsync(Motor m, bool fulldex)
        {
            _regraAnterior=true;
            var pasta = fulldex ? PastaFulldex() : PastaMelonDs().pasta;
            if (pasta == null) return fulldex ? L.T("Não achei a pasta de saves do Pokémon Fulldex.") : L.T("Não achei a pasta de saves do melonDS.");
            if (JogoDaPasta(pasta) != null) return null;
            var nome = fulldex ? "Pokémon Fulldex" : "melonDS";
            var procs = fulldex ? new[] { "Pokemon Fulldex" } : new[] { "melonDS" };
            var naNuvem = (await m.JogosDaNuvemAsync()).FirstOrDefault(j => j.Nome.Equals(nome, StringComparison.OrdinalIgnoreCase) && !_amb.Estado.Jogos.Any(l => l.Id == j.Id));
            string id, erro;
            if (naNuvem != null) { id = naNuvem.Id; erro = await m.LigarAsync(id, pasta, procs); }
            else (id, erro) = await m.CriarJogoAsync(nome, pasta, procs);
            if (erro != null) return erro;
            await m.SincronizarAsync(id);
            return null;
        }

        /// <param name="lista">Lista da nuvem já lida (só para mostrar na tela): sem ela, lê a nuvem de novo.</param>
        public async Task<string> JogoDestino(Motor m,bool pokemon,List<JogoNuvem> lista=null)
        {
            var local=JogoDaPasta(pokemon?_amb.Estado.R4DestinoPokemon:_amb.Estado.R4Destino);
            if (local!=null && (lista!=null ? lista.Any(j=>j.Id==local) : await m.JogoAsync(local)!=null)) return local;
            var jogos=lista ?? await m.JogosDaNuvemAsync();
            var cartao=jogos.FirstOrDefault(j=>j.Id==_amb.Estado.R4Jogo) ??
                jogos.FirstOrDefault(j=>j.PerfilDe==null && j.Nome=="Saves do R4");
            var destino=pokemon?cartao?.DestinoPokemon:cartao?.DestinoDs;
            return jogos.FirstOrDefault(j=>j.Id==destino)?.Id ??
                jogos.FirstOrDefault(j=>j.PerfilDe==null && j.Nome==(pokemon?"Pokémon Fulldex":"melonDS"))?.Id;
        }

        public void DefinirDestino(bool pokemon,string pasta) => _amb.Mudar(e=>
        {
            if (pokemon) { e.R4DestinoPokemon=pasta; e.R4Separar=pasta!=null; }
            else e.R4Destino=pasta;
            e.R4Ligacoes.RemoveAll(x=>x.Automatica);
        });

        public async Task<string> VincularDestino(Motor m,string pasta,bool pokemon,string[] processos)
        {
            var cheia=Path.TrimEndingDirectorySeparator(Path.GetFullPath(pasta));
            foreach(var c in Cartoes())
                if ((cheia+Path.DirectorySeparatorChar).StartsWith(Path.TrimEndingDirectorySeparator(Path.GetFullPath(c.Raiz))+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))
                    throw new IOException(L.T("Escolha uma pasta fora do cartão."));
            var id=JogoDaPasta(pasta);
            var alvo=await JogoDestino(m,pokemon);
            var cartao=await JogoId(m);
            if (id==cartao || (id!=null && alvo!=null && id!=alvo && _amb.Jogo(alvo)==null) ||
                (id!=null && _amb.Jogo(id)?.Mapa!=null))
                throw new IOException(L.T("Esta pasta já está ligada a outro jogo."));
            string erro=null;
            if (id==null)
            {
                id=alvo;
                if (id==null) (id,erro)=await m.CriarJogoAsync(pokemon?"R4 · Pokémon":"R4 · DS",pasta,processos);
                else erro=await m.LigarAsync(id,pasta,processos);
            }
            if (erro!=null) throw new IOException(erro);
            await m.RegistrarDestinoAsync(cartao,id,pokemon);
            DefinirDestino(pokemon,cheia);
            return id;
        }

        Destino PorNome(Save s,string pasta,List<JogoNuvem> jogos)
        {
            var id=JogoDaPasta(pasta);
            var jogo=jogos.FirstOrDefault(j=>j.Id==id);
            if (jogo==null || !Directory.Exists(pasta)) return new(null,null,L.T("Escolha a pasta de destino."));
            var arquivos=(jogo.Atual?.Arquivos.Select(a=>a.Caminho) ?? Enumerable.Empty<string>())
                .Concat(Directory.EnumerateFiles(pasta).Select(Path.GetFileName))
                .Where(c=>Path.GetExtension(c).ToLowerInvariant() is ".sav" or ".dsv" or ".srm")
                .Distinct(StringComparer.Ordinal).ToList();
            var mesmos=arquivos.Where(c=>Path.GetFileNameWithoutExtension(c).Equals(s.Nome,StringComparison.OrdinalIgnoreCase) &&
                (s.Gba ? c.EndsWith(".srm",StringComparison.OrdinalIgnoreCase) : !c.EndsWith(".srm",StringComparison.OrdinalIgnoreCase))).ToList();
            if (mesmos.Count==1) return new(id,mesmos[0],null);
            // 0.14 (revisão): jogo novo (sem save com o mesmo nome no destino) vai como arquivo novo com o nome dele, para a pasta
            // escolhida valer para todos os jogos (pedido dele). Não troca nenhum arquivo que já existe. Fica à mão só quando há
            // dois com o mesmo nome, ou quando a pasta é do DeSmuME (.dsv sem nenhum .sav: o .dsv novo precisaria do rodapé dele).
            bool soDsv=!s.Gba && arquivos.Any(c=>c.EndsWith(".dsv",StringComparison.OrdinalIgnoreCase)) &&
                !arquivos.Any(c=>c.EndsWith(".sav",StringComparison.OrdinalIgnoreCase));
            if (mesmos.Count>1 || soDsv)
                return new(null,null,L.T("Ligar à mão"));
            return new(id,s.Nome+(s.Gba?".srm":".sav"),null);
        }

        public sealed record Destino(string Jogo, string Caminho, string Motivo);

        /// <summary>Para onde vai este save pela regra (Pokémon no Fulldex, o resto do DS no melonDS). Jogo null = não dá para ligar sozinho (Motivo diz por quê).</summary>
        public async Task<Destino> DestinoDe(Motor m, Save s, List<JogoNuvem> jogos = null)
        {
            jogos ??= await m.JogosDaNuvemAsync();
            var estado=_amb.Estado;
            var pasta=estado.R4Separar && EhPokemon(s)?estado.R4DestinoPokemon:estado.R4Destino;
            if (pasta!=null) return PorNome(s,pasta,jogos);
            if (!_regraAnterior) return new(null,null,L.T("Escolha a pasta de destino."));
            if (EhPokemon(s))
            {
                var id = JogoDaPasta(PastaFulldex());
                if (id == null) return new(null, null, L.T("o Pokémon Fulldex ainda não está no GameModeSync"));
                var arquivos = jogos.FirstOrDefault(j => j.Id == id)?.Atual?.Arquivos.Select(a => a.Caminho).Where(c => !c.Contains('/') && c.EndsWith(".sav", StringComparison.OrdinalIgnoreCase)).ToList() ?? new();
                var minhas = Palavras(s.Nome);
                var oficial = NomeFulldex(s.Nome);
                if (!EhHack(s) && oficial != null) return new(id, arquivos.FirstOrDefault(a => a.Equals(oficial, StringComparison.OrdinalIgnoreCase)) ?? oficial, null);
                var hacks = arquivos.Where(a => a.StartsWith("hack-", StringComparison.OrdinalIgnoreCase) && Palavras(Path.GetFileNameWithoutExtension(a)).Any(minhas.Contains)).ToList();
                if (hacks.Count == 1) return new(id, hacks[0], null);
                return new(null, null, hacks.Count > 1 ? L.T("há mais de um save parecido no Fulldex: escolha qual") : L.T("é hack ou tradução e o Fulldex ainda não tem save dele: abra o jogo uma vez no Fulldex"));
            }
            if (s.Gba) return new(null, null, L.T("jogo de GBA: escolha onde guardar"));
            var mel = JogoDaPasta(PastaMelonDs().pasta);
            if (mel == null) return new(null, null, L.T("o melonDS ainda não está no GameModeSync"));
            var lista = jogos.FirstOrDefault(j => j.Id == mel)?.Atual?.Arquivos.Select(a => a.Caminho).Where(c => c.EndsWith(".sav", StringComparison.OrdinalIgnoreCase)).ToList() ?? new();
            var igual = lista.FirstOrDefault(c => Path.GetFileNameWithoutExtension(c).Equals(s.Nome, StringComparison.OrdinalIgnoreCase));
            return new(mel, igual ?? s.Nome + ".sav", null);
        }

        /// <summary>Liga pela regra os saves do cartão que ainda não têm ligação. Devolve quantos ligou e os que ficaram para a pessoa escolher.</summary>
        public async Task<(int ligados, List<(Save save, string motivo)> semDestino)> LigarSozinho(Motor m, IEnumerable<Save> saves)
        {
            var sem = new List<(Save, string)>();
            int n = 0;
            if (!_amb.Estado.R4LigarSozinho) return (0, sem);
            List<JogoNuvem> jogos = null;
            var lista=saves.ToList();
            var repetidos=lista.GroupBy(s=>s.Nome,StringComparer.OrdinalIgnoreCase).Where(g=>g.Count()>1)
                .Select(g=>g.Key).ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (var s in lista.Where(x => !x.Branco))
            {
                var anterior=Ligacao(s.Rel);
                if (anterior!=null && !anterior.Automatica) continue;
                if ((_amb.Estado.R4Destino!=null || _amb.Estado.R4DestinoPokemon!=null) && repetidos.Contains(s.Nome))
                {
                    if (anterior!=null) Desligar(s.Rel);
                    sem.Add((s,L.T("Ligar à mão")));
                    continue;
                }
                if (anterior!=null) continue;
                jogos ??= await m.JogosDaNuvemAsync();
                var d = await DestinoDe(m, s, jogos);
                if (d.Jogo == null) { sem.Add((s, d.Motivo)); continue; }
                Ligar(s.Rel, d.Jogo, d.Caminho,true);
                _amb.Registro.Info(L.F("Cartão R4: {0} ligado sozinho a {1}", s.Rel, d.Caminho));
                n++;
            }
            return (n, sem);
        }

        // ================= o cartão entrou no PC =================
        /// <summary>
        /// Sozinho, quando o cartão entra: guarda todos os saves na nuvem e leva os ligados que só mudaram no cartão.
        /// Devolve um resumo para o aviso (ou null se nada mudou) e o que precisa da pessoa (nuvem mais nova, conflito).
        /// </summary>
        public async Task<(string resumo, List<Situacao> atencao)> CartaoEntrou(Motor m, Cartao c)
        {
            var leitura = await Task.Run(() => Listar(c.Raiz));
            var partes = new List<string>();
            var atencao = new List<Situacao>();
            var (erro, mudados) = await GuardarNaNuvem(m, c, leitura.Saves);
            if (erro != null) partes.Add(L.F("Não consegui guardar na nuvem ({0}).", erro));
            else if (mudados > 0) partes.Add(L.F("{0} save(s) do cartão guardados na nuvem.", mudados));
            var (ligados, semDestino) = await LigarSozinho(m, leitura.Saves);
            if (ligados > 0) partes.Add(L.F("{0} save(s) ligados pelo nome.", ligados));
            if (semDestino.Count > 0) partes.Add(L.F("{0} save(s) para ligar à mão na aba Cartão R4.", semDestino.Count));
            foreach (var s in leitura.Saves)
            {
                var l = Ligacao(s.Rel);
                if (l == null) continue;
                var sit = await Comparar(m, s, l);
                if (sit.Estado == "paranuvem")
                {
                    var (ok, texto) = await LevarParaNuvem(m, s, l);
                    partes.Add(ok ? L.F("{0}: levado para a nuvem.", s.Nome) : $"{s.Nome}: {texto}");
                }
                else if (sit.Estado is "paracartao" or "conflito" or "erro") atencao.Add(sit);
            }
            if (atencao.Count > 0) partes.Add(L.F("{0} save(s) precisam de você: abra \"Saves do cartão R4\" em Configurações.", atencao.Count));
            if (partes.Count > 0) _amb.Registro.Info(L.T("Cartão R4") + ": " + string.Join(" ", partes));
            return (partes.Count == 0 ? null : string.Join("\n", partes), atencao);
        }
    }
}
