using CodeQuest.Models;

namespace CodeQuest.Services.Regras;

/// <summary>Estado do conceito depois de um registro.</summary>
public readonly record struct EstadoDominio(SituacaoConceito Situacao, DateOnly RevisarEm, DateOnly? PrimeiroAcertoEm);

/// <summary>
/// Quando um conceito é dominado e quando volta para revisão. Ninguém domina no mesmo dia em que
/// aprendeu, e errar ou precisar de ajuda na revisão rebaixa. Função pura.
/// </summary>
public static class PoliticaDominio
{
    public const int DiasAposErro = 1;
    public const int DiasParaConfirmar = 3;
    public const int DiasAposDominar = 30;

    public static EstadoDominio Avaliar(ResultadoEstudo resultado, DateOnly? primeiroAcertoEm, DateOnly hoje)
    {
        switch (resultado)
        {
            case ResultadoEstudo.NaoPegou:
                return new(SituacaoConceito.NaoPegou, hoje.AddDays(DiasAposErro), null);
            case ResultadoEstudo.ComAjuda:
                return new(SituacaoConceito.Parcial, hoje.AddDays(DiasParaConfirmar), null);
            case ResultadoEstudo.Sozinho:
                var primeiro = primeiroAcertoEm ?? hoje;
                var podeConfirmarEm = primeiro.AddDays(DiasParaConfirmar);
                return hoje >= podeConfirmarEm
                    ? new(SituacaoConceito.Domina, hoje.AddDays(DiasAposDominar), primeiro)
                    : new(SituacaoConceito.Parcial, podeConfirmarEm, primeiro);
            default:
                throw new ArgumentOutOfRangeException(nameof(resultado));
        }
    }
}
