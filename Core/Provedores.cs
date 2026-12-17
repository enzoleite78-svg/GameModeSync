// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Provedores.cs
//  A "nuvem" vista pelo motor: um lugar onde guardar arquivos por caminho ("jogos/abc/jogo.json").
//  - IProvedor: o que toda nuvem precisa saber fazer. Google Drive entra na etapa 3 (ProvedorGoogle).
//  - ProvedorPasta: uma pasta do PC faz o papel da nuvem. Serve para os testes e, de verdade, para uma pasta do
//    Google Drive para computador, OneDrive, Dropbox ou Syncthing.
//  Etiqueta: "versão" de um arquivo na nuvem. Gravar com a etiqueta esperada evita que dois aparelhos se atropelem
//  (se outro gravou no meio, dá ConflitoNaNuvem em vez de sobrescrever).
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    public sealed record Lido(byte[] Dados, string Etiqueta);

    /// <summary>Outro aparelho mudou o arquivo entre a leitura e a gravação.</summary>
    public sealed class ConflitoNaNuvemException : Exception
    {
        public ConflitoNaNuvemException(string caminho) : base(L.F("Outro aparelho mudou {0} ao mesmo tempo.", caminho)) { }
    }

    public interface IProvedor
    {
        /// <summary>Nome para a tela, ex.: "Pasta D:\Nuvem" ou "Google Drive".</summary>
        string Nome { get; }
        /// <summary>null se o arquivo não existe.</summary>
        Task<Lido> LerAsync(string caminho, CancellationToken ct = default);
        /// <summary>
        /// etiquetaEsperada: null = grava sempre; "" = só se ainda não existir; outra = só se a etiqueta atual for essa.
        /// Se não bater, ConflitoNaNuvemException. Devolve a etiqueta nova.
        /// </summary>
        Task<string> GravarAsync(string caminho, byte[] dados, string etiquetaEsperada, CancellationToken ct = default);
        Task EnviarArquivoAsync(string caminho, string arquivoLocal, CancellationToken ct = default);
        Task BaixarArquivoAsync(string caminho, string destinoLocal, CancellationToken ct = default);
        /// <summary>Nomes (sem caminho) do que existe dentro de uma pasta da nuvem. Vazio se a pasta não existe.</summary>
        Task<List<(string Nome,long Bytes)>> ListarComTamanhoAsync(string pasta, CancellationToken ct = default);
        Task<List<string>> ListarAsync(string pasta, CancellationToken ct = default);
        Task ApagarAsync(string caminho, CancellationToken ct = default);
        /// <summary>Manda uma pasta inteira para a LIXEIRA da nuvem (nunca apaga de vez). Não existe = não faz nada.</summary>
        Task ApagarPastaAsync(string pasta, CancellationToken ct = default);
    }

    public sealed class ProvedorPasta : IProvedor
    {
        readonly string _raiz;
        public ProvedorPasta(string pasta)
        {
            if (string.IsNullOrWhiteSpace(pasta)) throw new ArgumentException(L.T("Escolha a pasta da nuvem."));
            _raiz = Path.Combine(Path.GetFullPath(pasta), "GameModeSync");
            Directory.CreateDirectory(_raiz);
            PastaEscolhida = Path.GetFullPath(pasta);
        }

        public string PastaEscolhida { get; }
        public string Nome => L.F("Pasta {0}", PastaEscolhida);

        string Local(string caminho) => Pastas.Dentro(_raiz, caminho);

        public Task<Lido> LerAsync(string caminho, CancellationToken ct = default)
        {
            var f = Local(caminho);
            if (!File.Exists(f)) return Task.FromResult<Lido>(null);
            var d = LerTudo(f);
            return Task.FromResult(new Lido(d, Etiqueta(d)));
        }

        public Task<string> GravarAsync(string caminho, byte[] dados, string etiquetaEsperada, CancellationToken ct = default)
        {
            var f = Local(caminho);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            using (TravarPasta(Path.GetDirectoryName(f)))
            {
                if (etiquetaEsperada != null)
                {
                    var atual = File.Exists(f) ? Etiqueta(LerTudo(f)) : "";
                    if (atual != etiquetaEsperada) throw new ConflitoNaNuvemException(caminho);
                }
                var tmp = f + "." + Guid.NewGuid().ToString("N").Substring(0, 8) + ".gms-tmp";
                File.WriteAllBytes(tmp, dados);
                File.Move(tmp, f, true);
            }
            return Task.FromResult(Etiqueta(dados));
        }

        public async Task EnviarArquivoAsync(string caminho, string arquivoLocal, CancellationToken ct = default)
        {
            var f = Local(caminho);
            Directory.CreateDirectory(Path.GetDirectoryName(f));
            var tmp = f + ".gms-tmp";
            await using (var de = File.OpenRead(arquivoLocal))
            await using (var para = new FileStream(tmp, FileMode.Create, FileAccess.Write))
                await de.CopyToAsync(para, ct);
            File.Move(tmp, f, true);
        }

        public async Task BaixarArquivoAsync(string caminho, string destinoLocal, CancellationToken ct = default)
        {
            var f = Local(caminho);
            if (!File.Exists(f)) throw new FileNotFoundException(L.F("Não achei na nuvem: {0}", caminho));
            await using var de = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            await using var para = new FileStream(destinoLocal, FileMode.Create, FileAccess.Write);
            await de.CopyToAsync(para, ct);
        }

        public Task<List<(string Nome,long Bytes)>> ListarComTamanhoAsync(string pasta, CancellationToken ct = default)
        {
            var dir = string.IsNullOrEmpty(pasta) ? _raiz : Local(pasta);
            var itens = new List<(string,long)>();
            if (Directory.Exists(dir))
                foreach (var f in new DirectoryInfo(dir).EnumerateFiles())
                {
                    ct.ThrowIfCancellationRequested();
                    if (!f.Name.EndsWith(".gms-tmp") && !f.Name.EndsWith(".gms-trava")) itens.Add((f.Name,f.Length));
                }
            return Task.FromResult(itens);
        }

        public Task<List<string>> ListarAsync(string pasta, CancellationToken ct = default)
        {
            var d = string.IsNullOrEmpty(pasta) ? _raiz : Local(pasta);
            if (!Directory.Exists(d)) return Task.FromResult(new List<string>());
            var nomes = Directory.EnumerateFileSystemEntries(d).Select(Path.GetFileName)
                .Where(n => !n.EndsWith(".gms-tmp") && !n.EndsWith(".gms-trava")).ToList();
            return Task.FromResult(nomes);
        }

        public Task ApagarAsync(string caminho, CancellationToken ct = default)
        {
            var f = Local(caminho);
            if (File.Exists(f)) File.Delete(f);
            return Task.CompletedTask;
        }

        /// <summary>"Lixeira" da pasta: GameModeSync\lixeira\<nome>-<data>. Nada é apagado de vez.</summary>
        public Task ApagarPastaAsync(string pasta, CancellationToken ct = default)
        {
            var d = Local(pasta);
            if (!Directory.Exists(d)) return Task.CompletedTask;
            var lixeira = Path.Combine(Path.GetDirectoryName(_raiz.TrimEnd('\\', '/')), "GameModeSync-lixeira");
            Directory.CreateDirectory(lixeira);
            Directory.Move(d, Path.Combine(lixeira, Path.GetFileName(d) + "-" + DateTime.Now.ToString("yyyyMMdd-HHmmss")));
            return Task.CompletedTask;
        }

        static byte[] LerTudo(string f)
        {
            using var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var ms = new MemoryStream(); s.CopyTo(ms); return ms.ToArray();
        }

        static string Etiqueta(byte[] d) => Convert.ToHexString(SHA256.HashData(d)).Substring(0, 32);

        static IDisposable TravarPasta(string pasta)
        {
            var arq = Path.Combine(pasta, ".gms-trava");
            var fim = DateTime.UtcNow.AddSeconds(15);
            while (true)
            {
                try { return new FileStream(arq, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
                catch (IOException) { if (DateTime.UtcNow > fim) throw new IOException(L.T("A pasta da nuvem está ocupada por outro aparelho. Tente de novo.")); Thread.Sleep(150); }
            }
        }
    }
}
