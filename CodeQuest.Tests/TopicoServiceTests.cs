using CodeQuest.Data;
using CodeQuest.Models;
using CodeQuest.Services;
using CodeQuest.Tests.Suporte;
using Xunit;

namespace CodeQuest.Tests;

/// <summary>Nome único no módulo: o mapa acha o tópico pelo nome.</summary>
public sealed class TopicoServiceTests : IDisposable
{
    private readonly AppDbContext _db = DbContextFactory.Criar();
    private readonly TopicoService _topicos;
    private readonly Modulo _modulo = new()
    {
        Nome = "A",
        Topicos = [new() { Nome = "a1", Ordem = 1 }, new() { Nome = "a2", Ordem = 2 }, new() { Nome = "a3", Ordem = 3, Arquivado = true }],
    };
    private readonly Modulo _outro = new() { Nome = "B" };

    public TopicoServiceTests()
    {
        _db.Modulos.AddRange(_modulo, _outro);
        _db.SaveChanges();
        _topicos = new TopicoService(_db);
    }

    public void Dispose() => _db.Dispose();

    private int Id(string nome) => _db.Topicos.Single(t => t.Nome == nome).Id;

    [Theory]
    [InlineData(" A1 ", "já existe")]
    [InlineData("a3", "arquivado")]
    public async Task Criar_NomeRepetidoNoModulo_ERecusado(string nome, string trecho)
    {
        var resultado = await _topicos.CriarAsync(_modulo.Id, new DadosTopico(nome, 2));

        Assert.False(resultado.Sucesso);
        Assert.Contains(trecho, resultado.Erro);
    }

    [Fact]
    public async Task Criar_MesmoNomeEmOutroModulo_EAceito() =>
        Assert.True((await _topicos.CriarAsync(_outro.Id, new DadosTopico("a1", 2))).Sucesso);

    [Fact]
    public async Task Editar_ParaNomeDeOutroTopico_ERecusado()
    {
        Assert.False((await _topicos.EditarAsync(_modulo.Id, Id("a2"), new DadosTopico("A1", 2))).Sucesso);
        Assert.Equal("a2", _db.Topicos.Single(t => t.Ordem == 2).Nome);
    }

    [Fact]
    public async Task Editar_CaixaEPrioridadeDoProprioNome_EAceito()
    {
        var resultado = await _topicos.EditarAsync(_modulo.Id, Id("a1"), new DadosTopico("A1", 3));

        Assert.True(resultado.Sucesso, resultado.Erro);
        Assert.Equal(("A1", 3), (resultado.Valor!.Nome, resultado.Valor.Prioridade));
    }
}
