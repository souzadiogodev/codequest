namespace CodeQuest.Common;

/// <summary>
/// Abstração do tempo (DIP). Permite que as regras de streak/revisão sejam testáveis
/// sem depender de DateTime.Now — basta injetar um relógio falso nos testes.
/// </summary>
public interface IRelogio
{
    /// <summary>Instante atual, em UTC.</summary>
    DateTime Agora { get; }

    /// <summary>Dia atual em São Paulo (ver <see cref="FusoHorario"/>).</summary>
    DateOnly Hoje { get; }
}

/// <summary>
/// Implementação real baseada no relógio do sistema. <c>Agora</c> é <b>UTC</b>: o Postgres persiste os
/// <c>DateTime</c> como <c>timestamptz</c> e só aceita <c>Kind=Utc</c> — usar horário local
/// estoura na escrita. Todos os defaults dos models (<c>DateTime.UtcNow</c>) seguem a mesma convenção.
/// Só <c>Hoje</c> usa o fuso de São Paulo, porque é o dia de quem estuda.
/// </summary>
public sealed class RelogioSistema : IRelogio
{
    public DateTime Agora => DateTime.UtcNow;
    public DateOnly Hoje => FusoHorario.DiaDe(Agora);
}
