namespace CodeQuest.Models;

/// <summary>Tópico de estudo dentro de um módulo (RF05, RF07).</summary>
public class Topico
{
    public int Id { get; set; }

    public int ModuloId { get; set; }
    public Modulo Modulo { get; set; } = null!;

    public string Nome { get; set; } = string.Empty;

    /// <summary>Nível estimado 0–100, atualizado por testes/exercícios (RN07).</summary>
    public int NivelEstimado { get; set; }

    /// <summary>1 alta, 2 normal, 3 baixa.</summary>
    public int Prioridade { get; set; } = 2;

    public bool Arquivado { get; set; }

    /// <summary>Se quem arquivou foi o seeder, porque o tópico saiu da trilha. Só esses ele reativa
    /// quando o tópico volta; o que o usuário arquivou à mão continua arquivado.</summary>
    public bool ArquivadoPeloSeeder { get; set; }

    /// <summary>Se veio da trilha. Tópico criado pelo usuário é <c>false</c> e o seeder não mexe nele.</summary>
    public bool DoCurriculo { get; set; } = true;

    /// <summary>Posição de estudo dentro do módulo.</summary>
    public int Ordem { get; set; }

    /// <summary>Quando o tópico foi concluído no estudo, null enquanto não foi.</summary>
    public DateTime? EstudadoEm { get; set; }

    // Navegação
    public ICollection<Exercicio> Exercicios { get; set; } = new List<Exercicio>();
    public ICollection<Teste> Testes { get; set; } = new List<Teste>();
    public ICollection<Duvida> Duvidas { get; set; } = new List<Duvida>();
}
