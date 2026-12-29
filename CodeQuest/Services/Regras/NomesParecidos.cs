using System.Globalization;
using System.Text;

namespace CodeQuest.Services.Regras;

/// <summary>Sugere nomes quando o pedido não bate com nenhum. Ignora caixa, acento e pontuação. Função pura.</summary>
public static class NomesParecidos
{
    public const int Maximo = 5;

    private const int TamanhoMinimoPalavra = 3; // "de", "e", "x" não dizem nada sobre o assunto
    private const double SemelhancaMinima = 0.68; // "transacao" e "transacoes" dão 0,7; "culinaria" e "binaria", 0,67

    public static IReadOnlyList<string> Buscar(string pedido, IEnumerable<string> nomes)
    {
        var palavras = Palavras(pedido);
        return nomes
            .Select(nome => (Nome: nome, Pontos: Palavras(nome).Sum(n => palavras.Max(p => (double?)Semelhanca(p, n)) ?? 0)))
            .Where(x => x.Pontos > 0)
            .OrderByDescending(x => x.Pontos).ThenBy(x => x.Nome.Length)
            .Select(x => x.Nome)
            .Distinct()
            .Take(Maximo)
            .ToList();
    }

    /// <summary>De 0 a 1. Abaixo do mínimo vale 0, salvo quando uma palavra começa com a outra.</summary>
    private static double Semelhanca(string a, string b)
    {
        var valor = 1 - (double)Distancia(a, b) / Math.Max(a.Length, b.Length);
        var prefixo = a.StartsWith(b, StringComparison.Ordinal) || b.StartsWith(a, StringComparison.Ordinal);
        return prefixo || valor >= SemelhancaMinima ? valor : 0;
    }

    private static List<string> Palavras(string texto)
    {
        var limpo = new StringBuilder();
        foreach (var c in texto.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            limpo.Append(char.IsLetterOrDigit(c) ? char.ToLowerInvariant(c) : ' ');
        }
        return limpo.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(p => p.Length >= TamanhoMinimoPalavra).Distinct().ToList();
    }

    /// <summary>Distância de Levenshtein.</summary>
    private static int Distancia(string a, string b)
    {
        var linha = Enumerable.Range(0, b.Length + 1).ToArray();
        for (var i = 1; i <= a.Length; i++)
        {
            var diagonal = linha[0];
            linha[0] = i;
            for (var j = 1; j <= b.Length; j++)
            {
                var custo = Math.Min(Math.Min(linha[j], linha[j - 1]) + 1, diagonal + (a[i - 1] == b[j - 1] ? 0 : 1));
                diagonal = linha[j];
                linha[j] = custo;
            }
        }
        return linha[b.Length];
    }
}
