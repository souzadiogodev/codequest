namespace CodeQuest.Models;

/// <summary>Uma sessão de estudo na conversa. Só uma fica aberta por player.</summary>
public class Aula
{
    public int Id { get; set; }

    public int PlayerId { get; set; }
    public Player? Player { get; set; }

    /// <summary>Mesmo número do diário em <c>.md</c>.</summary>
    public int Numero { get; set; }

    public DateTime AbertaEm { get; set; }
    public DateTime? EncerradaEm { get; set; }
}
