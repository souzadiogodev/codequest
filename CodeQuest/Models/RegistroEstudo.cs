namespace CodeQuest.Models;

/// <summary>Cada vez que um conceito foi estudado ou revisado. Histórico: só insere, nunca altera.</summary>
public class RegistroEstudo
{
    public int Id { get; set; }

    public int ConceitoId { get; set; }
    public Conceito? Conceito { get; set; }

    public int AulaId { get; set; }
    public Aula? Aula { get; set; }

    public DateTime Data { get; set; }

    public ResultadoEstudo Resultado { get; set; }

    /// <summary>O que o aluno respondeu: a prova do resultado.</summary>
    public string Resposta { get; set; } = string.Empty;

    public string Entendeu { get; set; } = string.Empty;
    public string Faltou { get; set; } = string.Empty;
}
