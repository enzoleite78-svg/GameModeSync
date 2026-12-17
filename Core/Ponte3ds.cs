// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Ponte3ds.cs
//  PONTE DO 3DS: o app GameModeHub-3DS (o mesmo de sempre) conversa com o GameModeSync pela rede de casa.
//  - 3DS -> NUVEM: o save exportado no 3DS (backup do Checkpoint) chega em partes (/3ds/enviar), fica numa área de espera
//    e, no /3ds/confirmar, vai DIRETO PARA A NUVEM como versão nova do jogo do Azahar/Citra (Motor.SubstituirNaNuvemAsync),
//    na pasta "<título>/data/00000001/". Nenhuma pasta deste PC é mexida aqui: o Azahar/Citra de cada PC baixa da nuvem
//    pelo caminho normal (com cópia antes e só com o emulador fechado).
//  - NUVEM -> 3DS (manual, quando você quer jogar no 3DS): /3ds/jogos e /3ds/baixar leem um "espelho" da versão MAIS NOVA da
//    nuvem (atualizado na hora do pedido), em <dados>\ponte-3ds\espelho. O app do 3DS grava numa pasta nova do Checkpoint
//    (GMH-PC...) e você restaura pelo Checkpoint.
//  - O jogo da nuvem usado é o que está ligado à pasta "...\title\00040000" do Azahar/Lime3DS/Citra neste PC (ou o escolhido
//    em Ponte3dsJogo). Mesmas regras do GameModeHub: caminhos validados (até 4 níveis, sem ".."), 64 MB por arquivo,
//    512 arquivos, recusa save em branco por cima de save com conteúdo.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace GameModeSync
{
    public sealed class Ponte3ds
    {
        public static readonly string[] Rotas = { "/3ds/estado", "/3ds/jogos", "/3ds/baixar", "/3ds/enviar", "/3ds/confirmar" };
        public static readonly string[] Uploads = { "/3ds/enviar" };
        static readonly Regex NomeValido = new(@"^[A-Za-z0-9._\- ]{1,64}$", RegexOptions.Compiled);

        readonly Func<Motor> _motor;
        readonly Ambiente _amb;
        readonly SemaphoreSlim _uma = new(1, 1);
        DateTime _espelhoEm = DateTime.MinValue;
        string _espelhoDe;

        public Ponte3ds(Ambiente amb, Func<Motor> motor) { _amb = amb; _motor = motor; }

        string Base => Path.Combine(_amb.Pasta, "ponte-3ds");
        string Espelho => Path.Combine(Base, "espelho");
        string Recebendo(string titulo) => Path.Combine(Base, "recebendo", titulo);
        string ArquivoNomes => Path.Combine(Base, "nomes.json");

        /// <summary>
        /// O jogo da nuvem do 3DS: o escolhido; senão o jogo deste PC cuja pasta é a "title\00040000" de um emulador de 3DS.
        /// null = ainda não tem (a mensagem explica o que fazer).
        /// </summary>
        public string JogoId()
        {
            var e = _amb.Estado;
            if (!string.IsNullOrEmpty(e.Ponte3dsJogo)) return _amb.Jogo(e.Ponte3dsJogo)?.Principal ?? e.Ponte3dsJogo;
            var local=e.Jogos.FirstOrDefault(j => Pasta3ds(j.Pasta));
            return local?.Principal ?? local?.Id;
        }

        public static bool Pasta3ds(string pasta) =>
            ("/"+pasta?.Replace('\\','/').TrimEnd('/')).EndsWith("/title/00040000",StringComparison.OrdinalIgnoreCase);

        public async Task<string> ProcurarAsync(bool criar)
        {
            var m=_motor();
            var id=JogoId();
            if (id==null || await m.JogoAsync(id)==null)
            {
                var jogos=(await m.JogosDaNuvemAsync()).Where(j=>j.PerfilDe==null).ToList();
                id=jogos.FirstOrDefault(j=>j.Nome=="Saves do 3DS")?.Id;
                if (id==null)
                    foreach(var j in jogos)
                        if ((await m.LocaisAsync(j.Id)).Any(l=>!l.Sugestao && Pasta3ds(l.Pasta)))
                        { id=j.Id; break; }
                if (id==null && criar) id=await m.CriarJogoSoNaNuvemAsync("Saves do 3DS");
            }
            if (id!=null && _amb.Estado.Ponte3dsJogo!=id) _amb.Mudar(e=>e.Ponte3dsJogo=id);
            return id;
        }

        public static string SemJogo => L.T("O GameModeSync ainda não tem o jogo do 3DS: adicione o Azahar ou o Citra (Jogos → Procurar jogos neste PC).");

        public async Task<Servidor.Resposta> Responder(Servidor.Pedido p)
        {
            var m = _motor();
            if (m == null) return Servidor.Erro(L.T("Escolha primeiro onde guardar os saves no GameModeSync."), 503);
            var id = JogoId() ?? await ProcurarAsync(false);
            if (id == null) return Servidor.Erro(SemJogo, 409);
            await _uma.WaitAsync();
            try
            {
                switch (p.Caminho)
                {
                    case "/3ds/estado" when p.Metodo == "GET": return await EstadoConsole.Ler(m,id,p,true);
                    case "/3ds/jogos": return await Listar(m, id);
                    case "/3ds/baixar": return await Baixar(m, id, p.Q("id"), p.Q("nome"));
                    case "/3ds/enviar":
                        if (p.Metodo != "POST") return Servidor.Erro(L.T("use POST"), 405);
                        return await Receber(m, id, p);
                    case "/3ds/confirmar":
                        if (p.Metodo != "POST") return Servidor.Erro(L.T("use POST"), 405);
                        return await Confirmar(m, id, p.Q("id"),p);
                    default: return null;
                }
            }
            finally { _uma.Release(); }
        }

        // ---------------- espelho da nuvem ----------------
        async Task<string> AtualizarEspelho(Motor m, string id, bool forcar)
        {
            if (!forcar && _espelhoDe == id && DateTime.UtcNow - _espelhoEm < TimeSpan.FromSeconds(20)) return null;
            if (_espelhoDe != id && Directory.Exists(Espelho)) { try { Directory.Delete(Espelho, true); } catch { } }
            var erro = await m.EspelharAsync(id, Espelho);
            if (erro == null) { _espelhoEm = DateTime.UtcNow; _espelhoDe = id; }
            return erro;
        }

        static string PastaDados(string raiz, string titulo) => Path.Combine(raiz, titulo, "data", "00000001");

        /// <summary>"00055d00" (8 dígitos) ou o código curto do Checkpoint ("55D"/"0x55D") -> pasta do título no espelho.</summary>
        static string AcharTitulo(string raiz, string codigo)
        {
            if (!Directory.Exists(raiz) || string.IsNullOrWhiteSpace(codigo)) return null;
            codigo = codigo.Trim();
            if (codigo.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) codigo = codigo[2..];
            if (codigo.Length == 0 || codigo.Length > 8 || !Regex.IsMatch(codigo, "^[0-9A-Fa-f]+$")) return null;
            var v = uint.Parse(codigo, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            foreach (var d in Directory.GetDirectories(raiz))
            {
                var nome = Path.GetFileName(d);
                if (!uint.TryParse(nome, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var baixo)) continue;
                if (codigo.Length == 8 ? baixo == v : (baixo >> 8) == v || baixo == v) return nome;
            }
            return null;
        }

        static string[] PartesDoCaminho(string nome)
        {
            if (string.IsNullOrEmpty(nome) || nome.Length > 240) return null;
            var partes = nome.Split('/');
            if (partes.Length > 4) return null;
            foreach (var p in partes)
                if (!NomeValido.IsMatch(p) || p == "." || p == ".." || p.EndsWith(".") || p.EndsWith(" ")) return null;
            return partes;
        }

        async Task<Servidor.Resposta> Listar(Motor m, string id)
        {
            var erro = await AtualizarEspelho(m, id, true);
            if (erro != null) return Servidor.Erro(L.F("Não consegui ler a nuvem: {0}", erro), 502);
            var nomes = Nomes();
            var jogos = new List<object>();
            if (Directory.Exists(Espelho))
                foreach (var d in Directory.GetDirectories(Espelho).OrderBy(x => x, StringComparer.Ordinal))
                {
                    var titulo = Path.GetFileName(d);
                    var dados = PastaDados(Espelho, titulo);
                    if (!Directory.Exists(dados) || !uint.TryParse(titulo, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var baixo)) continue;
                    var arqs = Directory.GetFiles(dados, "*", SearchOption.AllDirectories).Take(512).Select(f => new FileInfo(f)).ToList();
                    jogos.Add(new
                    {
                        id = titulo, curto = (baixo >> 8).ToString("X5"), subpastas = Directory.GetDirectories(dados).Length > 0,
                        arquivos = arqs.Select(a => new { nome = Path.GetRelativePath(dados, a.FullName).Replace('\\', '/'), tamanho = a.Length }),
                        nome = nomes.TryGetValue(titulo, out var n) ? n : "",
                        modificado = arqs.Count == 0 ? "" : arqs.Max(a => a.LastWriteTime).ToString("yyyy-MM-dd HH:mm"),
                    });
                }
            return Servidor.Json(new { ok = true, emulador = "GameModeSync (nuvem)", erro = "", jogos });
        }

        async Task<Servidor.Resposta> Baixar(Motor m, string id, string codigo, string nome)
        {
            var partes = PartesDoCaminho(nome);
            if (partes == null) return Servidor.Erro(L.T("nome de arquivo inválido"));
            var erro = await AtualizarEspelho(m, id, false);
            if (erro != null) return Servidor.Erro(L.F("Não consegui ler a nuvem: {0}", erro), 502);
            var titulo = AcharTitulo(Espelho, codigo);
            if (titulo == null) return Servidor.Erro(L.T("esse jogo não tem save na nuvem"), 404);
            var baseDir = PastaDados(Espelho, titulo);
            var f = Path.GetFullPath(Path.Combine(new[] { baseDir }.Concat(partes).ToArray()));
            if (!f.StartsWith(Path.GetFullPath(baseDir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) || !File.Exists(f))
                return Servidor.Erro(L.T("arquivo não existe"), 404);
            return new Servidor.Resposta(200, await File.ReadAllBytesAsync(f), "application/octet-stream");
        }

        async Task<Servidor.Resposta> Receber(Motor m, string id, Servidor.Pedido p)
        {
            var partes = PartesDoCaminho(p.Q("nome"));
            if (partes == null) return Servidor.Erro(L.T("nome de arquivo inválido"));
            if (p.ArquivoCorpo == null) return Servidor.Erro(L.T("arquivo vazio"));
            var titulo = await Titulo(m, id, p.Q("id"));
            if (titulo == null) return Servidor.Erro(L.T("jogo não encontrado: abra o jogo uma vez no Azahar ou no Citra (e deixe sincronizar) para a pasta do save existir"), 404);
            var st = Recebendo(titulo);
            if (p.Q("limpar") == "1" && Directory.Exists(st)) Directory.Delete(st, true);
            Directory.CreateDirectory(st);
            var destino = Path.GetFullPath(Path.Combine(new[] { st }.Concat(partes).ToArray()));
            if (!destino.StartsWith(Path.GetFullPath(st) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return Servidor.Erro(L.T("nome de arquivo inválido"));
            if (Directory.GetFiles(st, "*", SearchOption.AllDirectories).Length >= 512) return Servidor.Erro(L.T("arquivos demais neste save"));
            Directory.CreateDirectory(Path.GetDirectoryName(destino));
            File.Move(p.ArquivoCorpo, destino, true);
            p.ArquivoCorpo = null;
            GuardarNome(titulo, p.Q("jogo"));
            return Servidor.Json(new { ok = true });
        }

        /// <summary>O título (8 dígitos) do código que o 3DS manda: primeiro na nuvem; senão nas pastas de 3DS deste PC.</summary>
        async Task<string> Titulo(Motor m, string id, string codigo)
        {
            await AtualizarEspelho(m, id, false);
            var t = AcharTitulo(Espelho, codigo);
            if (t != null) return t;
            var local = _amb.Jogo(id)?.Pasta;
            return local != null ? AcharTitulo(local, codigo) : null;
        }

        async Task<Servidor.Resposta> Confirmar(Motor m, string id, string codigo,Servidor.Pedido p)
        {
            var titulo = await Titulo(m, id, codigo);
            if (titulo == null) return Servidor.Erro(L.T("jogo não encontrado"), 404);
            var st = Recebendo(titulo);
            if (!Directory.Exists(st) || Directory.GetFiles(st, "*", SearchOption.AllDirectories).Length == 0) return Servidor.Erro(L.T("nenhum arquivo recebido"));
            var nomeJogo = Nomes().TryGetValue(titulo, out var nn) && nn.Length > 0 ? nn : titulo;
            var (erro, versao) = await m.SubstituirNaNuvemAsync(id, $"{titulo}/data/00000001", st, "Nintendo 3DS", "3ds");
            if (erro != null) return Servidor.Json(new { ok = false, erro, resumo = erro }, Pastas.Olhar(st).EmBranco ? 400 : 409);
            EstadoConsole.Registrar(m,p,titulo,st);
            try { Directory.Delete(st, true); } catch { }
            _espelhoEm = DateTime.MinValue;
            var resumo = L.F("{0} foi para a nuvem (versão {1}). O Azahar/Citra dos PCs baixa sozinho.", nomeJogo, versao);
            Recebido?.Invoke(nomeJogo, resumo);
            return Servidor.Json(new { ok = true, resumo });
        }

        /// <summary>Um save do 3DS chegou e foi para a nuvem (nome do jogo, resumo) — a tela avisa.</summary>
        public event Action<string, string> Recebido;

        // ---------------- nomes dos jogos (o 3DS manda o nome do Checkpoint) ----------------
        public Dictionary<string, string> Nomes()
        {
            try { return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(ArquivoNomes)) ?? new(); }
            catch { return new(); }
        }

        void GuardarNome(string titulo, string jogo)
        {
            jogo = new string((jogo ?? "").Where(c => c >= 0x20 && c < 0x7F).ToArray()).Trim();
            if (jogo.Length == 0) return;
            if (jogo.Length > 60) jogo = jogo[..60];
            try { var n = Nomes(); n[titulo] = jogo; Directory.CreateDirectory(Base); File.WriteAllText(ArquivoNomes, JsonSerializer.Serialize(n)); }
            catch { }
        }
    }
}
