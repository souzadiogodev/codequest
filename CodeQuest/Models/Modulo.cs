namespace CodeQuest.Models;

/// <summary>Área da árvore de habilidades (RF06). Seed com os módulos de <c>TrilhaSenior</c>.</summary>
public class Modulo
{
    public int Id { get; set; }
    public string Nome { get; set; } = string.Empty;

    /// <summary>Posição na árvore.</summary>
    public int Ordem { get; set; }

    public StatusModulo Status { get; set; } = StatusModulo.Bloqueado;

    /// <summary>Nota do boss fight (0–100), null enquanto não enfrentado (RN08).</summary>
    public int? NotaBoss { get; set; }

    /// <summary>Saiu da trilha: some das telas, mas o histórico fica no banco.</summary>
    public bool Arquivado { get; set; }

    /// <summary>Módulo que o usuário pôs na frente dos outros. O seeder nunca altera.</summary>
    public bool EmFoco { get; set; }

    // Navegação
    public ICollection<Topico> Topicos { get; set; } = new List<Topico>();

    /// <summary>Módulos que este módulo exige como pré-requisito.</summary>
    public ICollection<ModuloPrereq> PreRequisitos { get; set; } = new List<ModuloPrereq>();
}
