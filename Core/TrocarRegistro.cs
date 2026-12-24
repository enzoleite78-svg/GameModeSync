// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/TrocarRegistro.cs
//  TROCAR DE REGISTRO (0.16.2, pedido pelo GameModeLauncher): a pasta ligada ao registro A passa para o registro B (que já
//  existe na nuvem e está livre aqui) ou para um novo.
//  - Uma gravação só no estado.json: a pasta nunca fica sem dono. Se algo falhar antes, A continua como estava.
//  - B começa SEM base: saves diferentes viram conflito e perguntam. Nenhum save é apagado; A continua na nuvem.
//  - Recusa: perfis, mapa do Eden, registros das pontes (3DS, Switch, RetroArch, R4, Fulldex), emulador aberto, sincronização rodando.
//  Os textos devolvidos nunca levam caminhos nem mensagens de erro cruas: eles saem do programa (PedidosTroca). O detalhe vai para o registro.
// ======================================================================================================
using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace GameModeSync
{
    public enum FimTroca { Ok, Conflito, Recusado, Erro }
    /// <summary>Ok e Conflito = trocou ("Id" é o registro novo). Recusado e Erro = nada mudou neste aparelho.</summary>
    public sealed record ResultadoTroca(FimTroca Fim, string Texto, string Id = null);

    public sealed partial class Motor
    {
        public static bool IdValido(string id) => id != null && Regex.IsMatch(id, @"\A[a-zA-Z0-9_-]{6,64}\z");

        /// <summary>Passa a pasta de "atual" para "novo" ou, com novo null, para um registro criado com "nomeNovo". Depois sincroniza.</summary>
        public async Task<ResultadoTroca> TrocarRegistroAsync(string atual, string novo, string nomeNovo = null)
        {
            static ResultadoTroca Nao(string texto) => new(FimTroca.Recusado, texto);
            nomeNovo = nomeNovo?.Trim();
            if (!IdValido(atual) || (novo == null ? string.IsNullOrEmpty(nomeNovo) || nomeNovo.Length > 80 || nomeNovo.Any(char.IsControl) : !IdValido(novo) || novo == atual || nomeNovo != null))
                return Nao(L.T("Pedido de troca inválido. Nada mudou."));
            string criado = null, id, nome;
            try
            {
                if (await BloqueioAsync() is not null) return Nao(L.T("Atualize o GameModeSync antes de trocar. Nada mudou."));
                await _cadastro.WaitAsync();
                try
                {
                    using var trava = await Task.Run(() => Ambiente.PegarTrava(TimeSpan.FromSeconds(30)));
                    if (trava == null) return Nao(L.T("Outra sincronização está rodando. Tente de novo daqui a pouco."));
                    Ambiente.ConferirEstado();
                    var l = Ambiente.Jogo(atual);
                    if (l == null) return Nao(L.T("Este jogo não está ligado a uma pasta deste aparelho."));

                    var lista = await JogosDaNuvemAsync();
                    bool Perfis(string x) => lista.Any(j => j.PerfilDe == x || j.Id == x && j.PerfilDe != null);
                    if ((l.Principal ?? atual) != atual || Perfis(atual) || novo != null && (Perfis(novo) || Ambiente.Estado.Jogos.Any(x => x.Principal == novo && x.Id != novo)))
                        return Nao(L.T("Este jogo usa perfis de save. Troque pelo próprio GameModeSync."));
                    if (l.Mapa != null || DaPonte(atual, l, lista) || novo != null && DaPonte(novo, null, lista))
                        return Nao(L.T("Esse registro é usado por outro aparelho ou emulador (3DS, Switch, RetroArch, R4 ou Fulldex). Troque pelo próprio GameModeSync."));
                    if (novo != null)
                    {
                        var (alvo, _) = await LerJogoAsync(novo);
                        if (alvo == null) return Nao(L.T("Esse jogo não existe na nuvem."));
                        if (Ambiente.Jogo(novo) != null) return Nao(L.T("Esse registro já está ligado a outra pasta deste aparelho."));
                        if (JogoMaisNovo(alvo) != null) return Nao(L.T("Atualize o GameModeSync antes de trocar. Nada mudou."));
                        nome = alvo.Nome;
                    }
                    else
                    {
                        nome = nomeNovo;
                        if (lista.Any(j => string.Equals(j.Nome?.Trim(), nome, StringComparison.CurrentCultureIgnoreCase)))
                            return Nao(L.F("Já existe um registro \"{0}\" na nuvem. Escolha ele na lista ou use outro nome.", nome));
                    }
                    if (ConferirPasta(l.Pasta, atual) is string ruim) { Reg.Erro(ruim); return Nao(L.T("A pasta de saves deste jogo não pode ser usada agora. Confira no GameModeSync.")); }
                    var olhada = await Task.Run(() => Pastas.Olhar(l.Pasta, l.IgnorarStates, null));
                    if (olhada.Erro != null) { Reg.Erro(olhada.Erro); return Nao(L.T("A pasta de saves deste jogo não pode ser usada agora. Confira no GameModeSync.")); }
                    ResultadoTroca Aberto() => EmuladorAberto(l) is string prog ? Nao(L.F("Feche o {0} antes de trocar. Nada mudou.", prog)) : null;
                    if (Aberto() is { } a1) return a1;

                    id = novo;
                    if (id == null)
                    {
                        id = Guid.NewGuid().ToString("N")[..12];
                        criado = id;   // antes de gravar: se a resposta da nuvem se perder, a limpeza ainda acha
                        await GravarJogoAsync(CJogo(id), Json.Bytes(new JogoNuvem { Id = id, Nome = nome, Automatico = true, CriadoUtc = DateTime.UtcNow }), "");
                    }
                    if (Aberto() is { } a2) { await DesfazerCriadoAsync(criado); return a2; }

                    var troca = Json.Ler<JogoLocal>(Json.Bytes(l));   // leva programa, modo e cópias; nunca a base
                    troca.Id = troca.PerfilAtivo = troca.Principal = id;
                    troca.NomeConhecido = nome;
                    troca.BaseNumero = null; troca.BaseArquivos = null; troca.UltimaSyncUtc = null;
                    troca.IgnorarReducao = false;   // essa permissão era para o save do registro antigo
                    try
                    {
                        Ambiente.Mudar(s =>
                        {
                            int i = s.Jogos.FindIndex(x => x.Id == atual);
                            if (i < 0 || s.Jogos[i].Pasta != l.Pasta || s.Jogos.Any(x => x.Id == id)) throw new InvalidOperationException("estado mudou durante a troca");
                            s.Jogos[i] = troca;
                        });
                    }
                    catch
                    {
                        // não gravou no disco: a memória volta a dizer o mesmo que o arquivo
                        var jogos = Ambiente.Estado.Jogos; int i = jogos.IndexOf(troca);
                        if (i >= 0) jogos[i] = l;
                        throw;
                    }
                    criado = null;
                    InvalidarJogos();
                    esperando.TryRemove(atual, out _); _falhas.TryRemove(atual, out _); _sugestoes.TryRemove(id, out _);
                    Reg.Info(L.F("A pasta {0} passou do registro {1} para \"{2}\" ({3}). Nada foi apagado.", l.Pasta, atual, nome, id));

                    // as anotações na nuvem são só para os outros aparelhos verem: se falharem, a troca continua valendo
                    var la = new LocalAparelho { Aparelho = EsteAparelho, NomeAparelho = Ambiente.Estado.NomeAparelho, Pasta = l.Pasta, VistoUtc = DateTime.UtcNow };
                    try { await Provedor.GravarAsync($"jogos/{id}/locais/{EsteAparelho}.json", Json.Bytes(la), null); await Provedor.ApagarAsync($"jogos/{atual}/locais/{EsteAparelho}.json"); }
                    catch (Exception ex) { Reg.Erro(L.F("Não consegui anotar a pasta na nuvem: {0}", ex.Message)); }
                }
                finally { _cadastro.Release(); }
            }
            catch (Exception ex)
            {
                Reg.Erro(L.F("Erro: {0}", ex.Message));
                await DesfazerCriadoAsync(criado);
                return new(FimTroca.Erro, L.T("Não consegui trocar agora. Nada mudou: o jogo continua no registro de antes."));
            }

            // ---- a partir daqui já trocou ----
            try
            {
                var r = await SincronizarAsync(id);
                if (r.Ok) return new(FimTroca.Ok, L.F("Agora os saves ficam em \"{0}\".", nome), id);
                var (n, _) = await LerJogoAsync(id);
                if (n != null && Avaliar(n, Ambiente.Jogo(id)).Situacao == Situacao.Conflito)
                    return new(FimTroca.Conflito, L.F("Agora os saves ficam em \"{0}\", mas os daqui são diferentes dos da nuvem. Abra o GameModeSync e escolha qual fica.", nome), id);
            }
            catch (Exception ex) { Reg.Erro(L.F("Erro: {0}", ex.Message)); }
            return new(FimTroca.Ok, L.F("Agora os saves ficam em \"{0}\", mas ainda não sincronizou. Confira no GameModeSync.", nome), id);
        }

        /// <summary>Registros que as pontes acham pelo id, pelo nome ou pela pasta: trocar por fora deixaria a ponte no registro errado.</summary>
        bool DaPonte(string id, JogoLocal l, System.Collections.Generic.List<JogoNuvem> lista)
        {
            var e = Ambiente.Estado;
            bool Mesma(string p) => l != null && !string.IsNullOrWhiteSpace(p) && string.Equals(Path.TrimEndingDirectorySeparator(p), Path.TrimEndingDirectorySeparator(l.Pasta), StringComparison.OrdinalIgnoreCase);
            return new[] { e.Ponte3dsJogo, e.PonteSwitchJogo, e.FulldexJogo, e.RetroArchSaves, e.RetroArchStates, e.R4Jogo }.Contains(id)
                || e.R4Ligacoes.Any(x => x.Jogo == id) || lista.Any(j => j.DestinoDs == id || j.DestinoPokemon == id)
                || lista.Any(j => j.Id == id && j.Nome is ("Saves do Switch" or "Saves do R4"))
                || Mesma(e.R4Destino) || Mesma(e.R4DestinoPokemon);
        }

        /// <summary>Tira da nuvem o registro que esta troca acabou de criar, só se ele continuar sem save nenhum.</summary>
        async Task DesfazerCriadoAsync(string id)
        {
            if (id == null) return;
            try
            {
                var (j, _) = await LerJogoAsync(id);
                if (j == null || j.Atual != null || j.Anteriores.Count > 0) return;
                await Provedor.ApagarPastaAsync($"jogos/{id}");
                InvalidarJogos();
            }
            catch (Exception ex) { Reg.Erro(L.F("Erro: {0}", ex.Message)); }
        }
    }
}
