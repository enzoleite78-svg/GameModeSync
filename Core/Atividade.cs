// ARQUIVO: GameModeSync/Core/Atividade.cs
using System;
using System.Collections.Generic;
using System.Linq;

namespace GameModeSync;

public sealed class Atividade
{
    public record Item(DateTime Hora, string JogoId, string Texto, bool Problema);
    public record Dia(string Titulo, List<Item> Itens);
    public Dictionary<string,string> Jogos { get; } = new();
    readonly List<Item> linhas = new();

    public Atividade(Ambiente ambiente)
    {
        var historico = ambiente.Historico();
        foreach (var j in ambiente.Estado.Jogos.ToArray())
            if (!string.IsNullOrEmpty(j.NomeConhecido)) Jogos[j.Id] = j.NomeConhecido;
        foreach (var h in historico)
        {
            if (h.JogoId == null) continue;
            string nome = h.NomeJogo ?? Jogos.GetValueOrDefault(h.JogoId) ?? h.JogoId;
            Jogos.TryAdd(h.JogoId,nome);
            string de = h.DeQuem ?? "—";
            string destino = h.Destino == "Pasta" ? L.T("Pasta") : h.Destino ?? (h.Tipo == "baixado" ? ambiente.Estado.NomeAparelho : L.T("Nuvem"));
            string texto = h.Tipo == "baixado"
                ? L.F("{0} baixado de {1} → {2}, {3} (versão {4})",nome,de,destino,Pastas.Tamanho(h.Bytes),h.Versao)
                : L.F("{0} enviado de {1} → {2}, {3} (versão {4})",nome,de,destino,Pastas.Tamanho(h.Bytes),h.Versao);
            linhas.Add(new(h.QuandoUtc.ToLocalTime(),h.JogoId,texto,false));
        }
        foreach (var l in ambiente.Registro.Ultimas().Where(x => !x.Transferencia))
        {
            var id = Jogos.FirstOrDefault(j => l.Texto.Contains("\"" + j.Value + "\"") ||
                l.Texto.Contains("\"" + j.Key + "\"") || l.Texto.StartsWith(j.Value+": ",StringComparison.Ordinal)).Key;
            string texto = id == null ? l.Texto : l.Texto.Replace("\"" + id + "\"","\"" + Jogos[id] + "\"");
            linhas.Add(new(l.Quando,id,texto,l.Problema));
        }
    }

    public IEnumerable<Dia> Dias(bool problemas = false, string jogo = null)
    {
        var hoje = DateTime.Today;
        return linhas.Where(x => (!problemas || x.Problema) && (jogo == null || x.JogoId == jogo))
            .OrderByDescending(x => x.Hora).GroupBy(x => x.Hora.Date)
            .Select(g => new Dia(g.Key == hoje ? L.T("Hoje") : g.Key == hoje.AddDays(-1) ? L.T("Ontem") : g.Key.ToString("d"),g.ToList()));
    }
}
