// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/RedeDeCasa.cs
//  O SERVIDOR DA REDE DE CASA fora da tela (0.13): o mesmo que o app do Windows liga nas abas 3DS/Switch/RetroArch,
//  agora também no Linux/Steam Deck, rodando no serviço (o "dono"). Junta o Servidor e as pontes do 3DS, do Switch,
//  do RetroArch e do Fulldex. A janela do Deck lê como ele está pela API local (/api/rede), porque o código de
//  pareamento só existe na memória do processo que ligou o servidor.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace GameModeSync
{
    /// <summary>Como o servidor da rede de casa está agora (vai para a janela pela API).</summary>
    public sealed record EstadoRede(bool Ligado, bool Rodando, string Erro, int Porta, string Codigo, List<string> Enderecos,
        string Jogo3ds, int PendentesRetroArch, bool Dono);

    public sealed class RedeDeCasa : IDisposable
    {
        readonly Ambiente _amb;
        readonly Func<Motor> _motor;
        Servidor _servidor;
        Ponte3ds _ponte3ds;
        PonteRetroArch _ponteRA;
        public string Erro { get; private set; }
        DateTime _deNovo;

        /// <summary>Chegou um save de um aparelho (nome, resumo).</summary>
        public event Action<string, string> Recebido;
        public event Action<string> AoParear;

        public RedeDeCasa(Ambiente amb, Func<Motor> motor) { _amb = amb; _motor = motor; }

        public bool Rodando => _servidor?.Rodando == true;
        public PonteRetroArch RetroArch => _ponteRA;

        /// <summary>Liga, troca de porta ou desliga conforme as Configurações. Pode chamar sempre (só faz o que falta).</summary>
        public void Conferir()
        {
            var e = _amb.Estado;
            if (!e.ServidorLigado) { if (Rodando) _servidor.Desligar(); Erro = null; _deNovo = DateTime.MinValue; return; }
            if (_servidor == null)
            {
                _ponte3ds = new Ponte3ds(_amb, _motor);
                _ponte3ds.Recebido += (n, r) => Recebido?.Invoke(n, r);
                var sw = new PonteSwitch(_amb, _motor);
                sw.Recebido += (n, r) => Recebido?.Invoke(n, r);
                _ponteRA = new PonteRetroArch(_amb, _motor);
                _ponteRA.Recebido += (n, r) => Recebido?.Invoke(n ?? "RetroArch", r);
                _servidor = new Servidor(_amb, p =>
                    p.Caminho.StartsWith("/3ds/") ? _ponte3ds.Responder(p)
                    : p.Caminho.StartsWith("/switch/") ? sw.Responder(p)
                    : Task.FromResult<Servidor.Resposta>(null), Ponte3ds.Uploads.Concat(PonteSwitch.Uploads));
                _servidor.Propria = _ponteRA;
                _servidor.Fulldex = new PonteFulldex(_amb, _motor);
                _servidor.AoParear += n => AoParear?.Invoke(n);
                if (_ponteRA.Pendentes > 0) _ = _ponteRA.MandarAgora();
            }
            if ((!_servidor.Rodando && DateTime.UtcNow >= _deNovo) || (_servidor.Rodando && _servidor.Porta != e.ServidorPorta))
            {
                if (_servidor.Rodando) _servidor.Desligar();
                var erro = _servidor.Ligar(e.ServidorPorta);
                if (erro != null && erro != Erro) _amb.Registro.Erro(erro);
                Erro = erro;
                _deNovo = erro == null ? DateTime.MinValue : DateTime.UtcNow.AddMinutes(1);   // porta ocupada: tenta de novo a cada minuto
            }
        }

        public void NovoCodigo() => _servidor?.NovoCodigoAgora();

        public EstadoRede Estado(bool dono)
        {
            var e = _amb.Estado;
            var id = _ponte3ds?.JogoId();
            return new EstadoRede(e.ServidorLigado, Rodando, Erro, Rodando ? _servidor.Porta : e.ServidorPorta, Rodando ? _servidor.Codigo : null,
                Servidor.Enderecos(), id, _ponteRA?.Pendentes ?? 0, dono);
        }

        public void Dispose() { _servidor?.Dispose(); _servidor = null; }
    }
}
