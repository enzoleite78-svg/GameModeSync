// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/PedidosTroca.cs
//  O PEDIDO DE TROCA QUE VEM DE FORA (0.16.2, GameModeLauncher). Contrato, tudo dentro da pasta de dados:
//    GameModeSync.exe --trocar-pasta <idAtual> <idNovo>       --pedido <código>
//    GameModeSync.exe --trocar-pasta <idAtual> --nova "<nome>" --pedido <código>      (código: 8 a 64 letras e números)
//  - recursos.json {"formato":1,"versao":"0.16.2","trocarPasta":1}: gravado ao abrir; diz o que ESTA versão aceita.
//  - pedidos\troca-<código>.json: uma cópia do programa deixa para a outra que já está aberta. O launcher nunca grava aqui.
//  - respostas\troca-<código>.json {"formato":1,"pedido","situacao":"ok|conflito|recusado|erro","texto","id"}: o launcher só lê.
//  Um código vale uma vez; pedido com mais de 5 minutos não é mais atendido; respostas somem depois de 1 dia.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GameModeSync
{
    public sealed class PedidoTroca
    {
        public int Formato { get; set; } = 1;
        public string Pedido { get; set; }
        public string Atual { get; set; }
        public string Novo { get; set; }
        public string Nome { get; set; }
        public DateTime QuandoUtc { get; set; }
    }

    public sealed class RespostaTroca
    {
        public int Formato { get; set; } = 1;
        public string Pedido { get; set; }
        public string Situacao { get; set; }
        public string Texto { get; set; }
        /// <summary>O registro que ficou com a pasta (só quando trocou).</summary>
        public string Id { get; set; }
    }

    public sealed class RecursosApp
    {
        public int Formato { get; set; } = 1;
        public string Versao { get; set; }
        public int TrocarPasta { get; set; } = 1;
    }

    public static class PedidosTroca
    {
        public const string Argumento = "--trocar-pasta";
        public static readonly TimeSpan Validade = TimeSpan.FromMinutes(5);

        static bool CodigoValido(string c) => c != null && Regex.IsMatch(c, @"\A[A-Za-z0-9]{8,64}\z");
        static string Arquivo(Ambiente amb, string pasta, string codigo) => Path.Combine(amb.Pasta, pasta, "troca-" + codigo + ".json");

        /// <summary>Lê a linha de comando. codigo null = nem dá para responder. pedido null com código = pedido torto (responder "recusado").</summary>
        public static (string codigo, PedidoTroca pedido) DaLinha(string[] args)
        {
            int i = Array.IndexOf(args, Argumento), p = Array.IndexOf(args, "--pedido");
            var codigo = p >= 0 && p + 1 < args.Length && CodigoValido(args[p + 1]) ? args[p + 1] : null;
            if (codigo == null || i < 0) return (null, null);
            // depois de --trocar-pasta: <idAtual> <idNovo>   ou   <idAtual> --nova <nome>
            var r = new PedidoTroca { Pedido = codigo, QuandoUtc = DateTime.UtcNow };
            if (i + 2 >= args.Length || !Motor.IdValido(args[i + 1])) return (codigo, null);
            r.Atual = args[i + 1];
            if (args[i + 2] == "--nova")
            {
                if (i + 3 >= args.Length || args[i + 3] == "--pedido" || string.IsNullOrWhiteSpace(args[i + 3])) return (codigo, null);
                r.Nome = args[i + 3];
            }
            else if (!args[i + 2].StartsWith('-') && Motor.IdValido(args[i + 2])) r.Novo = args[i + 2];
            else return (codigo, null);
            return (codigo, r);
        }

        static void Gravar(string arq, byte[] dados)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(arq));
            var tmp = arq + "." + Guid.NewGuid().ToString("N")[..8] + ".tmp";
            File.WriteAllBytes(tmp, dados);
            File.Move(tmp, arq, true);
        }

        public static void Anunciar(Ambiente amb, Version versao)
        {
            try { Gravar(Path.Combine(amb.Pasta, "recursos.json"), Json.Bytes(new RecursosApp { Versao = versao.ToString(3) })); }
            catch (Exception ex) { amb.Registro.Erro(L.F("Erro: {0}", ex.Message)); }
        }

        /// <summary>Deixa o pedido para quem for atender. Código que já teve resposta não entra de novo.</summary>
        public static void Deixar(Ambiente amb, PedidoTroca p)
        {
            if (!File.Exists(Arquivo(amb, "respostas", p.Pedido))) Gravar(Arquivo(amb, "pedidos", p.Pedido), Json.Bytes(p));
        }

        public static void Responder(Ambiente amb, string codigo, ResultadoTroca r)
        {
            if (!CodigoValido(codigo)) return;
            var arq = Arquivo(amb, "respostas", codigo);
            if (!File.Exists(arq)) Gravar(arq, Json.Bytes(new RespostaTroca { Pedido = codigo, Situacao = r.Fim.ToString().ToLowerInvariant(), Texto = r.Texto, Id = r.Id }));
        }

        /// <summary>Atende os pedidos deixados, um por vez. "trocar" faz a troca. Devolve quantos atendeu.</summary>
        public static async Task<int> AtenderAsync(Ambiente amb, Func<PedidoTroca, Task<ResultadoTroca>> trocar)
        {
            Limpar(amb);
            int feitos = 0;
            foreach (var arq in Lista(amb, "pedidos"))
            {
                var codigo = Path.GetFileNameWithoutExtension(arq)["troca-".Length..];
                try
                {
                    if (!CodigoValido(codigo)) { File.Delete(arq); continue; }
                    if (!File.Exists(Arquivo(amb, "respostas", codigo)))
                    {
                        PedidoTroca p = null;
                        try { p = Json.Ler<PedidoTroca>(File.ReadAllBytes(arq)); } catch (System.Text.Json.JsonException) { }
                        var idade = DateTime.UtcNow - (p?.QuandoUtc ?? DateTime.MinValue);
                        ResultadoTroca r;
                        if (p == null || p.Pedido != codigo) r = new(FimTroca.Recusado, L.T("Pedido de troca inválido. Nada mudou."));
                        else if (idade > Validade || idade < -Validade) r = new(FimTroca.Recusado, L.T("O pedido de troca demorou demais e foi cancelado. Peça de novo."));
                        else
                        {
                            try { r = await trocar(p); }
                            catch (Exception ex) { amb.Registro.Erro(L.F("Erro: {0}", ex.Message)); r = new(FimTroca.Erro, L.T("Não consegui terminar a troca. Confira no GameModeSync.")); }
                            feitos++;
                        }
                        Responder(amb, codigo, r);
                    }
                    File.Delete(arq);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { amb.Registro.Erro(L.F("Erro: {0}", ex.Message)); }
            }
            return feitos;
        }

        static List<string> Lista(Ambiente amb, string pasta)
        {
            var d = Path.Combine(amb.Pasta, pasta);
            return Directory.Exists(d) ? Directory.GetFiles(d, "troca-*.json").OrderBy(File.GetLastWriteTimeUtc).ToList() : new();
        }

        static void Limpar(Ambiente amb)
        {
            foreach (var a in Lista(amb, "respostas"))
                try { if (DateTime.UtcNow - File.GetLastWriteTimeUtc(a) > TimeSpan.FromDays(1)) File.Delete(a); } catch { }
        }
    }
}
