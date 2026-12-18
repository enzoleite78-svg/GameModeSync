// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Pastas.cs
//  Olha uma pasta de saves: lista os arquivos com SHA-256 (Retrato), diz se está vazia ou "em branco" (todos os bytes
//  0x00 ou 0xFF, como um memory card nunca usado), compara dois retratos e recusa pastas perigosas (C:\, a pasta do
//  usuário inteira, Windows...). Também copia pastas (backups) sem nunca seguir atalhos para fora.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace GameModeSync
{
    public sealed class Retrato
    {
        public string Pokemon { get; init; }
        public bool PokemonRuim { get; init; }
        public string Pasta { get; init; }
        public string Erro { get; init; }
        public List<ArquivoInfo> Arquivos { get; init; } = new();
        public long Bytes { get; init; }
        public DateTime? MaisNovoUtc { get; init; }
        /// <summary>Tem arquivos, mas nenhum com dado.</summary>
        public bool EmBranco { get; init; }
        public bool Vazia => Erro == null && Arquivos.Count == 0;
        /// <summary>Tem pelo menos um arquivo com dado de verdade.</summary>
        public bool TemSave => Erro == null && Arquivos.Count > 0 && !EmBranco;
    }

    public static class Pastas
    {
        public const int MaxArquivos = 20000;
        public const long MaxBytes = 4L << 30;   // 4 GB por jogo

        /// <summary>Arquivos que nunca entram na nuvem (lixo do sistema e de outros sincronizadores).</summary>
        static readonly string[] Ignorados = { "desktop.ini", "thumbs.db", ".ds_store", "steam_autocloud.vdf", ".stfolder", ".stignore", ".syncthing" };

        public static bool Ignorado(string caminhoRelativo)
        {
            var nome = caminhoRelativo.Split('/').Last().ToLowerInvariant();
            if (Ignorados.Contains(nome)) return true;
            if (nome.EndsWith(".gms-tmp") || nome.StartsWith("~$")) return true;
            return caminhoRelativo.Split('/').Any(p => p.Equals(".stfolder", StringComparison.OrdinalIgnoreCase) || p.Equals(".stversions", StringComparison.OrdinalIgnoreCase));
        }

        public static bool EhState(string caminho) => System.Text.RegularExpressions.Regex.IsMatch(
            caminho ?? "", @"\.(?:state(?:\d+|\.auto)?|ss\d+|st\d+|mln|savestate|zs[0-9t]|sgm|ds\d+|p2s|ppst|bst)$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        record Resumo(long Tamanho, long Data, (string sha, bool branco) Valor);
        static readonly System.Collections.Generic.Dictionary<string, Resumo> _resumos = new();

        static (string, bool) HashParaLista(FileInfo arquivo, bool semCache)
        {
            var caminho = arquivo.FullName;
            var data = arquivo.LastWriteTimeUtc;
            var tamanho = arquivo.Length;
            // Em FAT a mesma data pode representar duas gravações recentes.
            if (semCache || data >= DateTime.UtcNow.AddSeconds(-3))
            {
                lock (_resumos) _resumos.Remove(caminho);
                return Hash(caminho);
            }
            lock (_resumos)
                if (_resumos.TryGetValue(caminho, out var r) && r.Tamanho == tamanho && r.Data == data.Ticks)
                    return r.Valor;

            var valor = Hash(caminho);
            var depois = new FileInfo(caminho);
            if (depois.Length == tamanho && depois.LastWriteTimeUtc == data)
                lock (_resumos)
                {
                    if (_resumos.Count >= 20_000) _resumos.Clear();
                    _resumos[caminho] = new(tamanho, data.Ticks, valor);
                }
            return valor;
        }

        // Por padrão toda conferência, inclusive de pontes e perfis, relê o conteúdo.
        public static Retrato Olhar(string pasta,bool ignorarStates=false,string mapa=null, bool semCache = true)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(pasta) || !Directory.Exists(pasta)) return new Retrato { Pasta = pasta, Erro = L.T("A pasta não existe.") };
                var raiz = Path.GetFullPath(pasta);
                string pokemon = null; bool pokemonRuim = false;
                var filtro=new MapaPastas(mapa);
                var lista = new List<ArquivoInfo>();
                long bytes = 0; DateTime? novo = null; bool algumComDado = false;
                var op = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = false, MaxRecursionDepth = 16, AttributesToSkip = FileAttributes.ReparsePoint };
                foreach (var arq in Directory.EnumerateFiles(raiz, "*", op))
                {
                    var rel = Path.GetRelativePath(raiz, arq).Replace('\\', '/');
                    if (filtro.ParaNuvem(rel)==null || Ignorado(rel) || (ignorarStates && EhState(rel))) continue;
                    if (lista.Count >= MaxArquivos) return new Retrato { Pasta = pasta, Erro = L.F("A pasta tem mais de {0} arquivos: não parece uma pasta de saves.", MaxArquivos) };
                    var fi = new FileInfo(arq);
                    var (sha, branco) = HashParaLista(fi, semCache);
                    if (SavePokemon.Candidato(fi.Length))
                    {
                        var resumo = SavePokemon.Arquivo(arq,out var ruim);
                        pokemonRuim |= ruim;
                        if (resumo != null) pokemon = (pokemon == null ? "" : pokemon + "\n") + resumo;
                    }
                    if (!branco) algumComDado = true;
                    bytes += fi.Length;
                    if (bytes > MaxBytes) return new Retrato { Pasta = pasta, Erro = L.T("A pasta passa de 4 GB: não parece uma pasta de saves.") };
                    if (novo == null || fi.LastWriteTimeUtc > novo) novo = fi.LastWriteTimeUtc;
                    lista.Add(new ArquivoInfo { Caminho = rel, Tamanho = fi.Length, Sha256 = sha });
                }
                lista.Sort((a, b) => string.CompareOrdinal(a.Caminho.ToLowerInvariant(), b.Caminho.ToLowerInvariant()));
                return new Retrato { Pasta = pasta, Pokemon = pokemon, PokemonRuim = pokemonRuim, Arquivos = lista, Bytes = bytes, MaisNovoUtc = novo, EmBranco = lista.Count > 0 && !algumComDado };
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return new Retrato { Pasta = pasta, Erro = L.F("Não consegui ler a pasta ({0}).", ex.Message) };
            }
        }

        /// <summary>SHA-256 do arquivo e, na mesma leitura, se ele está "em branco".</summary>
        public static (string sha, bool emBranco) Hash(string arquivo)
        {
            using var f = new FileStream(arquivo, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            return Hash(f, f.Length);
        }

        /// <summary>
        /// Em branco = todos os bytes iguais a 0x00 ou todos iguais a 0xFF. Arquivo de 0 byte conta como em branco.
        /// Saves de GBA (mGBA/Fulldex) têm 16 bytes de relógio no fim: se o tamanho é "potência de 2 + 16", esses 16 não contam.
        /// </summary>
        public static (string sha, bool emBranco) Hash(Stream s, long tamanho, Stream copiarPara = null)
        {
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long ignorarDepois = tamanho > 16 && EhPotenciaDe2(tamanho - 16) ? tamanho - 16 : long.MaxValue;
            var buf = new byte[64 * 1024];
            int lidos, primeiro = -1; long pos = 0; bool branco = true;
            while ((lidos = s.Read(buf, 0, buf.Length)) > 0)
            {
                if (lidos > tamanho - pos) throw new InvalidDataException();
                sha.AppendData(buf, 0, lidos);
                copiarPara?.Write(buf, 0, lidos);
                if (branco)
                {
                    int conta = (int)Math.Max(0, Math.Min(lidos, ignorarDepois - pos));
                    if (conta > 0)
                    {
                        if (primeiro < 0) { primeiro = buf[0]; if (primeiro != 0x00 && primeiro != 0xFF) branco = false; }
                        if (branco && buf.AsSpan(0, conta).IndexOfAnyExcept((byte)primeiro) >= 0) branco = false;
                    }
                }
                pos += lidos;
            }
            if (pos != tamanho) throw new InvalidDataException();
            return (Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant(), branco);
        }

        static bool EhPotenciaDe2(long n) => n >= 512 && (n & (n - 1)) == 0;

        /// <summary>Mesmos arquivos (caminho, sem diferenciar maiúsculas) com o mesmo conteúdo?</summary>
        public static bool Iguais(IReadOnlyCollection<ArquivoInfo> a, IReadOnlyCollection<ArquivoInfo> b)
        {
            if (a == null || b == null) return a == b;
            if (a.Count != b.Count) return false;
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var x in a) d[x.Caminho] = x.Sha256;
            return b.All(x => d.TryGetValue(x.Caminho, out var s) && s == x.Sha256);
        }

        /// <summary>null = pode usar; senão, o motivo de não poder.</summary>
        /// <summary>
        /// Arruma um caminho COLADO: tira espaços e aspas (o "Copiar como caminho" do Explorador põe aspas), troca
        /// %APPDATA% e afins pelo caminho de verdade, troca / por \ e tira a barra do fim. Vazio = "".
        /// </summary>
        public static string Limpar(string colado)
        {
            var s = (colado ?? "").Trim().Trim('"', '\'').Trim();
            if (s.Length == 0) return "";
            s = Environment.ExpandEnvironmentVariables(s);
            if (s.StartsWith("~" + Path.DirectorySeparatorChar) || s.StartsWith("~/"))
                s = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), s[2..]);
            if (OperatingSystem.IsWindows()) s = s.Replace('/', '\\');
            var raiz = Path.GetPathRoot(s) ?? "";
            while (s.Length > raiz.Length && (s.EndsWith('\\') || s.EndsWith('/'))) s = s[..^1];
            return s;
        }

        public static string Proibida(string pasta)
        {
            if (string.IsNullOrWhiteSpace(pasta)) return L.T("Escolha uma pasta.");
            if (pasta.Contains("..")) return L.T("O caminho não pode ter \"..\".");
            string cheia;
            try { cheia = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pasta)); } catch { return L.T("Caminho inválido."); }
            if (!Path.IsPathRooted(pasta)) return L.T("Use o caminho completo da pasta.");
            if (Path.GetPathRoot(cheia)?.TrimEnd('\\', '/') == cheia.TrimEnd('\\', '/')) return L.T("Não dá para usar a raiz de um disco inteiro.");
            var perigosas = new List<string>();
            void Add(Environment.SpecialFolder f) { try { var p = Environment.GetFolderPath(f); if (!string.IsNullOrEmpty(p)) perigosas.Add(Path.TrimEndingDirectorySeparator(p)); } catch { } }
            Add(Environment.SpecialFolder.UserProfile); Add(Environment.SpecialFolder.Windows); Add(Environment.SpecialFolder.ProgramFiles);
            Add(Environment.SpecialFolder.ProgramFilesX86); Add(Environment.SpecialFolder.ApplicationData); Add(Environment.SpecialFolder.LocalApplicationData);
            Add(Environment.SpecialFolder.MyDocuments); Add(Environment.SpecialFolder.Desktop); Add(Environment.SpecialFolder.CommonApplicationData);
            try { perigosas.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")); } catch { }
            if (perigosas.Any(p => p.Equals(cheia, StringComparison.OrdinalIgnoreCase)))
                return L.T("Essa pasta é grande demais (é uma pasta do sistema ou a sua pasta inteira). Escolha a pasta de saves do jogo ou do emulador.");
            return null;
        }

        /// <summary>Copia a pasta inteira (só arquivos que entram na nuvem). Devolve quantos arquivos.</summary>
        public static int Copiar(string origem, string destino)
        {
            int n = 0;
            var raiz = Path.GetFullPath(origem);
            var op = new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 16, AttributesToSkip = FileAttributes.ReparsePoint };
            foreach (var arq in Directory.EnumerateFiles(raiz, "*", op))
            {
                var rel = Path.GetRelativePath(raiz, arq);
                if (Ignorado(rel.Replace('\\', '/'))) continue;
                var alvo = Path.Combine(destino, rel);
                Directory.CreateDirectory(Path.GetDirectoryName(alvo));
                using (var de = new FileStream(arq, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var para = new FileStream(alvo, FileMode.Create, FileAccess.Write))
                    de.CopyTo(para);
                File.SetLastWriteTimeUtc(alvo, File.GetLastWriteTimeUtc(arq));
                n++;
            }
            return n;
        }

        /// <summary>Junta pasta + caminho relativo da nuvem, recusando qualquer coisa que saia da pasta.</summary>
        public static string Dentro(string pasta, string relativo)
        {
            if (string.IsNullOrEmpty(relativo) || relativo.StartsWith("/") || relativo.StartsWith("\\") || relativo.Contains(':'))
                throw new InvalidDataException(L.F("Caminho inválido dentro do save: {0}", relativo));
            var partes = relativo.Split('/', '\\');
            if (partes.Any(p => p.Length == 0 || p == "." || p == "..")) throw new InvalidDataException(L.F("Caminho inválido dentro do save: {0}", relativo));
            var raiz = Path.TrimEndingDirectorySeparator(Path.GetFullPath(pasta)) + Path.DirectorySeparatorChar;
            var cheio = Path.GetFullPath(Path.Combine(raiz, Path.Combine(partes)));
            if (!cheio.StartsWith(raiz, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException(L.F("Caminho fora da pasta: {0}", relativo));
            return cheio;
        }

        public static string Tamanho(long b) => b >= 1L << 30 ? (b / (double)(1L << 30)).ToString("0.#", L.Cultura) + " GB" : b >= 1 << 20 ? (b / (double)(1 << 20)).ToString("0.#", L.Cultura) + " MB" : b >= 1024 ? (b / 1024.0).ToString("0.#", L.Cultura) + " KB" : b + " bytes";
    }
}
