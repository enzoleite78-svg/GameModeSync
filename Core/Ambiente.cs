// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Ambiente.cs
//  Onde o GameModeSync guarda as coisas NESTE aparelho e as travas que impedem dois motores ao mesmo tempo.
//  - Pasta de dados: GMS_DADOS (testes) > "data" ao lado do .exe (portátil) > %APPDATA%\GameModeSync.
//    O GameModeHub, quando juntar, usa a MESMA pasta (Ambiente.PastaPadrao), então nada se perde.
//  - estado.json (EstadoLocal), backups\, temp\, gamemodesync.log.
//  - Trava de arquivo motor.lock: cada sincronização pega; vale entre o app separado e o GameModeHub.
//  - Trava "dono do automático" (Mutex com o nome da pasta de dados): só um processo roda o automático.
// ======================================================================================================
using System;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;

namespace GameModeSync
{
    public sealed class Ambiente
    {
        public string Pasta { get; }
        public string Programa { get; }
        /// <summary>Versão deste programa (ex.: 0.5.1). Com ela o motor não sincroniza se outro aparelho tiver versão mais nova. null = não confere (testes).</summary>
        public Version VersaoApp { get; set; }
        public Registro Registro { get; }
        readonly object _lock = new();
        EstadoLocal _estado;

        public Ambiente(string pasta, string programa)
        {
            Pasta = Path.GetFullPath(pasta);
            Programa = programa;
            Directory.CreateDirectory(Pasta);
            Registro = new Registro(Path.Combine(Pasta, "gamemodesync.log"));
        }

        /// <summary>Pasta padrão: GMS_DADOS > pasta "data" ao lado do .exe > %APPDATA%\GameModeSync.</summary>
        public static string PastaPadrao()
        {
            var t = Environment.GetEnvironmentVariable("GMS_DADOS");
            if (!string.IsNullOrWhiteSpace(t)) return t.Trim();
            var portatil = Path.Combine(AppContext.BaseDirectory, "data");
            if (Directory.Exists(portatil)) return portatil;
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GameModeSync");
        }

        public string PastaBackups => Path.Combine(Pasta, "backups");

        // ---------------- histórico deste aparelho (historico.json, as 1000 últimas) ----------------
        readonly object _lockHist = new();
        public event Action HistoricoMudou;

        string ArquivoHistorico => Path.Combine(Pasta, "historico.json");

        public void Anotar(EntradaHistorico e)
        {
            lock (_lockHist)
            {
                try
                {
                    var l = LerHistorico();
                    l.Insert(0, e);
                    if (l.Count > 1000) l.RemoveRange(1000, l.Count - 1000);
                    var tmp = ArquivoHistorico + ".tmp";
                    File.WriteAllBytes(tmp, Json.Bytes(l));
                    File.Move(tmp, ArquivoHistorico, true);
                    HistoricoMudou?.Invoke();
                }
                catch (Exception ex) { Registro.Erro(L.F("Não consegui anotar no histórico: {0}", ex.Message)); }
            }
        }

        /// <summary>O histórico (o mais novo primeiro), de um jogo ou de todos (id null).</summary>
        public System.Collections.Generic.List<EntradaHistorico> Historico(string jogoId = null)
        {
            lock (_lockHist)
            {
                var l = LerHistorico();
                return jogoId == null ? l : l.Where(x => x.JogoId == jogoId).ToList();
            }
        }

        System.Collections.Generic.List<EntradaHistorico> LerHistorico()
        {
            try { if (File.Exists(ArquivoHistorico)) return Json.Ler<System.Collections.Generic.List<EntradaHistorico>>(File.ReadAllBytes(ArquivoHistorico)) ?? new(); }
            catch { }
            return new();
        }
        public string PastaTemp => Path.Combine(Pasta, "temp");
        string ArquivoEstado => Path.Combine(Pasta, "estado.json");

        // ---------------- estado local ----------------
        public EstadoLocal Estado
        {
            get
            {
                lock (_lock)
                {
                    // 0.13: outro processo (o serviço do Deck, a janela, o GameModeHub) pode ter gravado: relê se o arquivo mudou
                    if (_estado != null && DateTime.UtcNow - _conferidoUtc > TimeSpan.FromSeconds(1)) { _conferidoUtc = DateTime.UtcNow; if (MudouNoDisco()) _estado = null; }
                    if (_estado != null) return _estado;
                    _lidoUtc = DataDoArquivo();
                    try { if (File.Exists(ArquivoEstado)) _estado = Json.Ler<EstadoLocal>(File.ReadAllBytes(ArquivoEstado)); }
                    catch (Exception ex)
                    {
                        // nunca apagar: guarda o arquivo estragado ao lado e começa um novo
                        Registro.Erro(L.F("estado.json ilegível ({0}); guardei uma cópia em estado.json.estragado", ex.Message));
                        try { File.Copy(ArquivoEstado, ArquivoEstado + ".estragado", true); } catch { }
                    }
                    _estado ??= new EstadoLocal();
                    if (!_estado.R4Migrado)
                    {
                        _estado.R4Destino ??= _estado.R4MelonDsPasta;
                        _estado.R4DestinoPokemon ??= _estado.R4FulldexPasta;
                        _estado.R4Separar = !string.IsNullOrEmpty(_estado.R4DestinoPokemon);
                        _estado.R4Migrado=true;
                    }
                    if (string.IsNullOrEmpty(_estado.Aparelho)) _estado.Aparelho = Guid.NewGuid().ToString("N");
                    if (string.IsNullOrEmpty(_estado.NomeAparelho)) _estado.NomeAparelho = Environment.MachineName;
                    return _estado;
                }
            }
        }

        internal void ConferirEstado()
        {
            lock (_lock) if (_estado!=null && MudouNoDisco()) _estado=null;
        }

        public JogoLocal Jogo(string id) { lock (_lock) return Estado.Jogos.FirstOrDefault(j => j.Id == id); }

        DateTime _lidoUtc, _conferidoUtc;
        DateTime DataDoArquivo() { try { return File.Exists(ArquivoEstado) ? File.GetLastWriteTimeUtc(ArquivoEstado) : DateTime.MinValue; } catch { return DateTime.MinValue; } }
        bool MudouNoDisco() => DataDoArquivo() != _lidoUtc;

        public void Salvar()
        {
            lock (_lock)
            {
                var tmp = ArquivoEstado + ".gms-tmp";
                File.WriteAllBytes(tmp, Json.Bytes(Estado));
                File.Move(tmp, ArquivoEstado, true);
                _lidoUtc = DataDoArquivo();
            }
        }

        /// <summary>
        /// Muda o estado e grava. 0.13: com uma trava entre processos e relendo o arquivo antes, para a mudança de um
        /// processo (ex.: a janela) não apagar a do outro (ex.: o serviço do Deck). Dentro de "mudar", procure o jogo
        /// pelo id em "s" (um objeto guardado de antes pode ser de uma leitura velha).
        /// </summary>
        public void Mudar(Action<EstadoLocal> mudar)
        {
            lock (_lock)
            {
                using var trava = TravaEstado();
                if (_estado != null && MudouNoDisco()) _estado = null;
                mudar(Estado);
                Salvar();
            }
        }

        IDisposable TravaEstado()
        {
            var fim = DateTime.UtcNow.AddSeconds(5);
            while (true)
            {
                try { return new FileStream(Path.Combine(Pasta, "estado.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
                catch (IOException) when (DateTime.UtcNow < fim) { Thread.Sleep(30); }
                catch (Exception) { return null; }   // sem trava (pasta só de leitura?): segue como antes
            }
        }

        // ---------------- travas ----------------
        /// <summary>Trava de arquivo para uma sincronização (entre processos). null = outro está sincronizando.</summary>
        public IDisposable PegarTrava(TimeSpan espera)
        {
            var arq = Path.Combine(Pasta, "motor.lock");
            var fim = DateTime.UtcNow + espera;
            while (true)
            {
                try { return new FileStream(arq, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None, 1, FileOptions.DeleteOnClose); }
                catch (IOException) { if (DateTime.UtcNow > fim) return null; Thread.Sleep(200); }
            }
        }

        /// <summary>Tenta ser o "dono do automático". null = outro processo (app separado ou GameModeHub) já é.</summary>
        public IDisposable TentarSerDono()
        {
            // 0.12.1: no Linux o Mutex com nome só vale dentro da mesma sessão; o serviço (systemd) e a janela (KDE) ficam em
            // sessões diferentes e os DOIS viravam dono. Lá a trava é um arquivo travado (flock), que vale entre sessões.
            if (!OperatingSystem.IsWindows()) return DonoPorArquivo(Pasta);
            var nome = "GameModeSync.Motor." + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Pasta.ToLowerInvariant()))).Substring(0, 16);
            var m = new Mutex(false, nome);
            try { if (m.WaitOne(0)) return new Dono(m); }
            catch (AbandonedMutexException) { return new Dono(m); }
            m.Dispose();
            return null;
        }

        /// <summary>Dono por arquivo travado ("dono.lock" na pasta de dados). Solta sozinho se o processo morrer. null = outro já é.</summary>
        public static IDisposable DonoPorArquivo(string pasta, string arquivo = "dono.lock")
        {
            try { return new FileStream(Path.Combine(pasta, arquivo), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
        }

        sealed class Dono : IDisposable
        {
            Mutex _m;
            public Dono(Mutex m) => _m = m;
            public void Dispose() { try { _m?.ReleaseMutex(); } catch { } _m?.Dispose(); _m = null; }
        }
    }
}
