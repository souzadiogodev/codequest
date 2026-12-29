using System.Net;
using CodeQuest.Auth;
using CodeQuest.Common;
using CodeQuest.Data;
using CodeQuest.IntegrationTests.Suporte;
using CodeQuest.Models;
using CodeQuest.Services;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Xunit;

namespace CodeQuest.IntegrationTests;

[Collection(CodeQuestCollection.Nome)]
public class MapaTests
{
    private readonly CodeQuestApiFactory _factory;

    public MapaTests(CodeQuestApiFactory factory) => _factory = factory;

    private sealed class PlayerFixo(int id) : IUsuarioAtual
    {
        public Task<int> ObterPlayerIdAsync(CancellationToken ct = default) => Task.FromResult(id);
        public Task<int?> ObterPlayerIdOuNuloAsync(CancellationToken ct = default) => Task.FromResult<int?>(id);
    }

    private sealed class RelogioParado(DateTime agora) : IRelogio
    {
        public DateTime Agora => agora;
        public DateOnly Hoje => FusoHorario.DiaDe(agora);
    }

    private async Task<(HttpClient Cliente, int PlayerId)> EntrarAsync()
    {
        var (cliente, _) = await _factory.RegistrarELogarAsync();
        await using var db = _factory.CriarDbContext();
        // Coleção roda em sequência: o último player criado é o deste teste.
        return (cliente, await db.Players.MaxAsync(p => p.Id));
    }

    [Fact]
    public async Task Ver_SemToken_RetornaUnauthorized() =>
        Assert.Equal(HttpStatusCode.Unauthorized, (await _factory.CreateClient().GetAsync("/api/mapa")).StatusCode);

    [Fact]
    public async Task Ver_UsuarioNovo_TrazATrilhaInteiraSemConceitos()
    {
        var (cliente, _) = await EntrarAsync();

        var mapa = await cliente.ObterJsonAsync<List<ModuloDoMapa>>("/api/mapa");

        Assert.All(TrilhaSenior.Modulos, m => Assert.Contains(mapa!, x => x.Nome == m.Nome));
        Assert.All(mapa!.SelectMany(m => m.Topicos), t => Assert.Empty(t.Conceitos));
    }

    /// <summary>Fluxo completo no Postgres: aula, registro, revisão vencida e leitura pela API.</summary>
    [Fact]
    public async Task RegistradoNoServico_ApareceNaApiSoParaODono()
    {
        var (_, topico) = await _factory.CriarModuloComTopicoAsync();
        var (modulo, nome) = await NomearAsync(topico.Id);
        var (cliente, playerId) = await EntrarAsync();
        var (outro, _) = await EntrarAsync();

        await using (var db = _factory.CriarDbContext())
        {
            var mapa = new MapaService(db, new RelogioParado(DateTime.UtcNow), new PlayerFixo(playerId));
            await mapa.AbrirAulaAsync();
            var registro = await mapa.RegistrarAsync(new NovoRegistro(nome, "ROLLBACK no CATCH", ResultadoEstudo.NaoPegou,
                "desfaz só o último comando", "abre transação", "achou que desfaz só o último"));
            Assert.True(registro.Sucesso, registro.Erro);
            Assert.True((await mapa.EncerrarAulaAsync()).Sucesso);
        }
        await using (var db = _factory.CriarDbContext())
        {
            var amanha = new MapaService(db, new RelogioParado(DateTime.UtcNow.AddDays(1)), new PlayerFixo(playerId));
            var hoje = await amanha.OQueEstudarHojeAsync();
            Assert.Equal("ROLLBACK no CATCH", Assert.Single(hoje.Revisoes).Conceito);
            Assert.NotNull(hoje.Proximo);
            Assert.Equal(TrilhaSenior.ModuloParalelo, hoje.ProximoIa!.Modulo);
        }

        var meu = (await cliente.ObterJsonAsync<List<ModuloDoMapa>>("/api/mapa"))!.Single(m => m.Nome == modulo);
        var dele = (await outro.ObterJsonAsync<List<ModuloDoMapa>>("/api/mapa"))!.Single(m => m.Nome == modulo);
        Assert.Equal(1, meu.NaoPegou);
        Assert.Equal("achou que desfaz só o último", meu.Topicos[0].Conceitos[0].Faltou);
        Assert.Equal(0, dele.NaoPegou);
    }

    [Fact]
    public async Task Banco_RecusaConceitoRepetidoESegundaAulaAberta()
    {
        var (_, topico) = await _factory.CriarModuloComTopicoAsync();
        var (_, playerId) = await EntrarAsync();
        Conceito Novo(string nome) => new()
        {
            PlayerId = playerId, TopicoId = topico.Id, Nome = nome, NomeNormalizado = Conceito.Normalizar(nome),
        };
        await using (var db = _factory.CriarDbContext())
        {
            db.AddRange(Novo("Índice"), new Aula { PlayerId = playerId, Numero = 1 });
            await db.SaveChangesAsync();
        }

        await using var repetido = _factory.CriarDbContext();
        repetido.Add(Novo("ÍNDICE"));
        await RecusaPorUnicidadeAsync(repetido);

        await using var segunda = _factory.CriarDbContext();
        segunda.Add(new Aula { PlayerId = playerId, Numero = 2 });
        await RecusaPorUnicidadeAsync(segunda);
    }

    private static async Task RecusaPorUnicidadeAsync(AppDbContext db)
    {
        var erro = await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.UniqueViolation, Assert.IsType<PostgresException>(erro.InnerException).SqlState);
    }

    /// <summary>O helper chama todo tópico de "Tópico 1"; aqui o nome precisa ser único.</summary>
    private async Task<(string Modulo, string Topico)> NomearAsync(int topicoId)
    {
        await using var db = _factory.CriarDbContext();
        var topico = await db.Topicos.Include(t => t.Modulo).SingleAsync(t => t.Id == topicoId);
        topico.Nome = $"Tópico {Guid.NewGuid():N}";
        await db.SaveChangesAsync();
        return (topico.Modulo.Nome, topico.Nome);
    }
}
