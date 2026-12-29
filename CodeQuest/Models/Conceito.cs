namespace CodeQuest.Models;

/// <summary>
/// O que o player sabe de um conceito. É menor que um tópico: em "Transações e TRY/CATCH",
/// um conceito é "ROLLBACK dentro do CATCH". Guarda o estado atual; o histórico é <see cref="RegistroEstudo"/>.
/// </summary>
public class Conceito
{
    public int Id { get; set; }

    public int PlayerId { get; set; }
    public Player? Player { get; set; }

    public int TopicoId { get; set; }
    public Topico? Topico { get; set; }

    public string Nome { get; set; } = string.Empty;

    /// <summary>Nome sem diferença de caixa, só para a unicidade por player + tópico.</summary>
    public string NomeNormalizado { get; set; } = string.Empty;

    public SituacaoConceito Situacao { get; set; }

    public string Entendeu { get; set; } = string.Empty;
    public string Faltou { get; set; } = string.Empty;

    /// <summary>Dia do primeiro acerto sozinho da sequência atual; errar ou precisar de ajuda limpa.</summary>
    public DateOnly? PrimeiroAcertoEm { get; set; }

    public DateOnly? RevisarEm { get; set; }

    public DateTime AtualizadoEm { get; set; }

    // Navegação
    public ICollection<RegistroEstudo> Registros { get; set; } = new List<RegistroEstudo>();

    public static string Normalizar(string nome) => nome.Trim().ToUpperInvariant();
}
