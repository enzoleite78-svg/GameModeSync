// ======================================================================================================
//  ARQUIVO: GameModeSync/Core/Idioma.cs
//  IDIOMAS do GameModeSync: Português (Brasil), English e Español.
//  Como usar no código: L.T(texto em português) e L.F(texto com {0}, valores). O próprio texto em português é a
//  "chave"; as traduções ficam em Traducoes.cs. Texto sem tradução aparece em português (nunca some).
//  O teste [10] (Testes/Program.cs) lê todo o código e reclama de qualquer L.T/L.F sem inglês ou espanhol.
// ======================================================================================================
using System;
using System.Collections.Generic;
using System.Globalization;

namespace GameModeSync
{
    public static class L
    {
        /// <summary>Idiomas que o app tem: código e nome (no próprio idioma).</summary>
        public static readonly (string Codigo, string Nome)[] Disponiveis = { ("pt", "Português (Brasil)"), ("en", "English"), ("es", "Español") };

        /// <summary>"pt", "en" ou "es".</summary>
        public static string Atual { get; private set; } = "pt";
        public static CultureInfo Cultura { get; private set; } = new("pt-BR");

        /// <summary>Escolhe o idioma: "pt", "en", "es" ou "auto"/null (o do Windows; se não for nenhum dos três, inglês).</summary>
        public static void Usar(string codigo)
        {
            if (string.IsNullOrWhiteSpace(codigo) || codigo == "auto")
            {
                var w = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
                codigo = w is "pt" or "es" ? w : "en";
            }
            Atual = codigo is "en" or "es" ? codigo : "pt";
            Cultura = new CultureInfo(Atual switch { "en" => "en-US", "es" => "es-ES", _ => "pt-BR" });
        }

        public static string T(string pt)
        {
            if (Atual == "pt" || pt == null) return pt;
            if (Traducoes.Tabela.TryGetValue(pt, out var t))
            {
                var r = Atual == "en" ? t.En : t.Es;
                if (!string.IsNullOrEmpty(r)) return r;
            }
            return pt;
        }

        public static string F(string pt, params object[] args) => string.Format(Cultura, T(pt), args);

        /// <summary>Data e hora curtas no jeito do idioma (13/12/2026 03:32 · 12/13/2026 3:32 AM).</summary>
        public static string Data(DateTime d) => d.ToString("g", Cultura);

        /// <summary>"agora", "há 5 min", "há 2 h", "há 3 dias".</summary>
        public static string Ha(DateTime quandoUtc)
        {
            var s = DateTime.UtcNow - quandoUtc;
            if (s.TotalMinutes < 1) return L.T("agora mesmo");
            if (s.TotalHours < 1) return L.F("há {0} min", (int)s.TotalMinutes);
            if (s.TotalDays < 1) return L.F("há {0} h", (int)s.TotalHours);
            return (int)s.TotalDays == 1 ? L.T("há 1 dia") : L.F("há {0} dias", (int)s.TotalDays);
        }
    }

    /// <summary>Uma tradução: inglês e espanhol de um texto em português.</summary>
    public readonly record struct Trad(string En, string Es);

    public static partial class Traducoes
    {
        public static readonly Dictionary<string, Trad> Tabela = new(StringComparer.Ordinal);
        static void A(string pt, string en, string es) => Tabela[pt] = new Trad(en, es);
    }
}
