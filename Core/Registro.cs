// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Registro.cs
//  O que o GameModeSync fez (enviado, baixado, recusado, conflito), no arquivo gamemodesync.log da pasta de dados e na tela
//  (evento AoRegistrar). Passou de 512 KB, vira .old. Nunca escreve senha nem token.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.IO;

namespace GameModeSync
{
    public sealed class Registro
    {
        public sealed record Linha(DateTime Quando, bool Problema, string Texto, bool Transferencia = false);

        readonly string _arquivo;
        readonly object _lock = new();
        readonly LinkedList<Linha> _ultimas = new();
        public event Action<Linha> AoRegistrar;

        public Registro(string arquivo) => _arquivo = arquivo;

        public void Transferencia(string texto) => Escrever(false, texto, true);
        public void Info(string texto) => Escrever(false, texto);
        public void Erro(string texto) => Escrever(true, texto);

        public List<Linha> Ultimas() { lock (_lock) return new List<Linha>(_ultimas); }

        void Escrever(bool problema, string texto, bool transferencia = false)
        {
            var l = new Linha(DateTime.Now, problema, texto, transferencia);
            lock (_lock)
            {
                _ultimas.AddLast(l);
                while (_ultimas.Count > 200) _ultimas.RemoveFirst();
                try
                {
                    var fi = new FileInfo(_arquivo);
                    if (fi.Exists && fi.Length > 512 * 1024) File.Move(_arquivo, _arquivo + ".old", true);
                    File.AppendAllText(_arquivo, $"{l.Quando:yyyy-MM-dd HH:mm:ss} {(problema ? "AVISO" : "INFO ")} {texto}{Environment.NewLine}");
                }
                catch { }
            }
            try { AoRegistrar?.Invoke(l); } catch { }
        }
    }
}
