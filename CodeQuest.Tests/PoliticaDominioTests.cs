using CodeQuest.Models;
using CodeQuest.Services.Regras;
using Xunit;

namespace CodeQuest.Tests;

public class PoliticaDominioTests
{
    private static readonly DateOnly Hoje = new(2027, 1, 15);

    [Theory]
    [InlineData(null)]
    [InlineData(10)] // mesmo com acerto antigo: errar na revisão rebaixa
    public void NaoPegou_RevisaAmanhaELimpaOAcerto(int? diasDesdeOPrimeiro) =>
        Assert.Equal(new(SituacaoConceito.NaoPegou, Hoje.AddDays(1), null),
            PoliticaDominio.Avaliar(ResultadoEstudo.NaoPegou, Primeiro(diasDesdeOPrimeiro), Hoje));

    [Theory]
    [InlineData(null)]
    [InlineData(10)]
    public void ComAjuda_FicaParcialELimpaOAcerto(int? diasDesdeOPrimeiro) =>
        Assert.Equal(new(SituacaoConceito.Parcial, Hoje.AddDays(3), null),
            PoliticaDominio.Avaliar(ResultadoEstudo.ComAjuda, Primeiro(diasDesdeOPrimeiro), Hoje));

    [Fact]
    public void Sozinho_PrimeiraVez_FicaParcialEMarcaHoje() =>
        Assert.Equal(new(SituacaoConceito.Parcial, Hoje.AddDays(3), Hoje),
            PoliticaDominio.Avaliar(ResultadoEstudo.Sozinho, null, Hoje));

    [Theory]
    [InlineData(0)] // no mesmo dia ninguém domina
    [InlineData(1)]
    [InlineData(2)]
    public void Sozinho_MenosDe3Dias_ContinuaParcialERevisaNoTerceiroDia(int dias)
    {
        var primeiro = Hoje.AddDays(-dias);

        Assert.Equal(new(SituacaoConceito.Parcial, primeiro.AddDays(3), primeiro),
            PoliticaDominio.Avaliar(ResultadoEstudo.Sozinho, primeiro, Hoje));
    }

    [Theory]
    [InlineData(3)] // limite exato
    [InlineData(4)]
    [InlineData(40)]
    public void Sozinho_3DiasOuMais_Domina(int dias)
    {
        var primeiro = Hoje.AddDays(-dias);

        Assert.Equal(new(SituacaoConceito.Domina, Hoje.AddDays(30), primeiro),
            PoliticaDominio.Avaliar(ResultadoEstudo.Sozinho, primeiro, Hoje));
    }

    [Fact]
    public void ResultadoForaDoEnum_Lanca() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PoliticaDominio.Avaliar((ResultadoEstudo)99, null, Hoje));

    private static DateOnly? Primeiro(int? dias) => dias is { } d ? Hoje.AddDays(-d) : null;
}
