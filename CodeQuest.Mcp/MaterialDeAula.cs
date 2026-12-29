using CodeQuest.Data;

namespace CodeQuest.Mcp;

/// <summary>
/// Quais arquivos de <c>material/</c> podem ser lidos: só os citados em <see cref="TrilhaSenior"/>.
/// Os <c>.pdf</c> da trilha estão na pasta convertidos em <c>.txt</c>.
/// </summary>
public static class MaterialDeAula
{
    public static readonly IReadOnlyList<(string Modulo, IReadOnlyList<string> Arquivos)> PorModulo = TrilhaSenior.Modulos
        .Where(m => m.Material.Length > 0)
        .Select(m => (m.Nome, (IReadOnlyList<string>)m.Material.Select(NomeNaPasta).ToList()))
        .ToList();

    public static IReadOnlyList<string> DoModulo(string modulo) => PorModulo
        .FirstOrDefault(m => string.Equals(m.Modulo, modulo, StringComparison.OrdinalIgnoreCase)).Arquivos ?? [];

    /// <summary>O nome como está na pasta, ou null se o pedido não for exatamente um dos permitidos.</summary>
    public static string? Achar(string pedido)
    {
        var nome = NomeNaPasta(pedido.Trim());
        return PorModulo.SelectMany(m => m.Arquivos)
            .FirstOrDefault(a => string.Equals(a, nome, StringComparison.OrdinalIgnoreCase));
    }

    private static string NomeNaPasta(string nome) =>
        nome.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase) ? nome[..^4] + ".txt" : nome;
}
