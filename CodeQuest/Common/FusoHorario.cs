namespace CodeQuest.Common;

/// <summary>
/// Converte entre instante (sempre UTC, como o Postgres exige) e dia do calendário de São Paulo.
/// É o único lugar que faz essa conta: streak, missões, revisão e painel precisam concordar
/// sobre quando o dia vira. Em UTC, "hoje" já seria amanhã a partir das 21h no Brasil.
/// </summary>
public static class FusoHorario
{
    private static readonly TimeZoneInfo SaoPaulo = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    /// <summary>Dia de São Paulo em que o instante UTC aconteceu.</summary>
    public static DateOnly DiaDe(DateTime instanteUtc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(instanteUtc, SaoPaulo));

    /// <summary>Instante UTC em que o dia começa em São Paulo.</summary>
    public static DateTime InicioDoDiaUtc(DateOnly dia) =>
        TimeZoneInfo.ConvertTimeToUtc(dia.ToDateTime(TimeOnly.MinValue), SaoPaulo);
}
