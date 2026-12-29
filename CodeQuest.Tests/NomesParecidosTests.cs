using CodeQuest.Data;
using CodeQuest.Services.Regras;
using Xunit;

namespace CodeQuest.Tests;

public class NomesParecidosTests
{
    private static readonly string[] Topicos =
        TrilhaSenior.Modulos.SelectMany(m => m.Topicos).Select(t => t.Nome).ToArray();

    [Theory]
    [InlineData("transacoes", "Transações e TRY/CATCH")] // sem acento
    [InlineData("transação", "Transações e TRY/CATCH")] // singular
    [InlineData("deadlok", "Isolamento, locks e deadlock")] // erro de digitação
    [InlineData("stored procedure", "Stored procedures")]
    [InlineData("RAG", "RAG: do básico à busca híbrida e reordenação")]
    public void Buscar_TrazOMaisParecidoPrimeiro(string pedido, string esperado) =>
        Assert.Equal(esperado, NomesParecidos.Buscar(pedido, Topicos).First());

    [Theory]
    [InlineData("culinária")]
    [InlineData("e")]
    [InlineData("")]
    public void Buscar_SemNadaParecido_DevolveVazio(string pedido) =>
        Assert.Empty(NomesParecidos.Buscar(pedido, Topicos));

    [Fact]
    public void Buscar_LimitaAQuantidade() =>
        Assert.Equal(NomesParecidos.Maximo,
            NomesParecidos.Buscar("teste", Enumerable.Range(0, 20).Select(i => $"Teste {i}")).Count);
}
