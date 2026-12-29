using CodeQuest.Common;
using CodeQuest.Data;
using CodeQuest.Models;
using CodeQuest.Services;
using CodeQuest.Services.Regras;
using CodeQuest.Tests.Suporte;
using Xunit;

namespace CodeQuest.Tests;

/// <summary>O dia vira à meia-noite de São Paulo (03:00 UTC), no relógio, no streak e no painel.</summary>
public class FusoHorarioTests
{
    private static readonly DateOnly Dia10 = new(2027, 1, 10);

    /// <summary>22h do dia 10 em São Paulo; em UTC já é dia 11.</summary>
    private static readonly DateTime Dia10As22h = new(2027, 1, 11, 1, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData("2027-01-10T02:59:59Z", 9)]
    [InlineData("2027-01-10T03:00:00Z", 10)]
    [InlineData("2027-01-11T01:00:00Z", 10)] // 22h
    [InlineData("2027-01-11T02:59:59Z", 10)]
    [InlineData("2027-01-11T03:00:00Z", 11)]
    public void DiaDe_ViraAMeiaNoiteDeSaoPaulo(string instante, int diaEsperado)
    {
        var utc = DateTimeOffset.Parse(instante).UtcDateTime;

        Assert.Equal(new DateOnly(2027, 1, diaEsperado), FusoHorario.DiaDe(utc));
    }

    [Fact]
    public void InicioDoDiaUtc_DevolveInstanteUtc()
    {
        var inicio = FusoHorario.InicioDoDiaUtc(Dia10);

        Assert.Equal(new DateTime(2027, 1, 10, 3, 0, 0), inicio);
        Assert.Equal(DateTimeKind.Utc, inicio.Kind); // o Postgres recusa outro Kind
    }

    [Fact]
    public async Task Streak_EstudarDeManhaEAs22h_ContaUmDiaSo()
    {
        using var db = DbContextFactory.Criar();
        var player = await CriarPlayerAsync(db);
        var relogio = new RelogioFake { Agora = new(2027, 1, 10, 12, 0, 0, DateTimeKind.Utc) };
        var game = new GameService(db, new ReguladorNivel(), new CalculadoraRecompensa(), new PoliticaStreak(),
            relogio, new UsuarioAtualFake(player.Id));

        await game.AdicionarXpAsync(10);
        relogio.Agora = Dia10As22h;
        await game.AdicionarXpAsync(10);

        Assert.Equal(1, player.StreakDias);
        Assert.Equal(Dia10, player.UltimoDiaAtivo);
    }

    /// <summary>A versão antiga gravava o dia em UTC: às 22h do dia 10, salvava dia 11.</summary>
    [Fact]
    public async Task Streak_UltimoDiaGravadoEmUtc_NaoZeraNemVoltaODia()
    {
        using var db = DbContextFactory.Criar();
        var player = await CriarPlayerAsync(db);
        player.StreakDias = 5;
        player.UltimoDiaAtivo = Dia10.AddDays(1);
        var game = new GameService(db, new ReguladorNivel(), new CalculadoraRecompensa(), new PoliticaStreak(),
            new RelogioFake { Agora = Dia10As22h }, new UsuarioAtualFake(player.Id));

        await game.AdicionarXpAsync(10);

        Assert.Equal(5, player.StreakDias);
        Assert.Equal(Dia10.AddDays(1), player.UltimoDiaAtivo);
    }

    [Fact]
    public async Task Painel_AtividadeAs22h_CaiNoMesmoDiaNasQuatroFontes()
    {
        using var db = DbContextFactory.Criar();
        var player = await CriarPlayerAsync(db);
        db.Missoes.Add(new Missao { PlayerId = player.Id, Titulo = "M", Status = StatusMissao.Concluida, ConcluidaEm = Dia10As22h });
        db.SessoesFoco.Add(new SessaoFoco { PlayerId = player.Id, MinutosPlanejados = 25, MinutosReais = 25, Data = Dia10As22h });
        db.Tentativas.Add(new Tentativa { ExercicioId = 1, Resposta = "r", Nota = 80, Data = Dia10As22h });
        db.Testes.Add(new Teste { TopicoId = 1, QuestoesJson = "{}", Nota = 80, Data = Dia10As22h });
        await db.SaveChangesAsync();
        var painel = new DashboardService(db, new RelogioFake { Agora = Dia10As22h }, new UsuarioAtualFake(player.Id));

        var atividade = await painel.ObterAtividadeAsync(dias: 2);

        Assert.Equal([new(Dia10.AddDays(-1), 0), new(Dia10, 4)], atividade);
    }

    [Fact]
    public async Task Painel_InicioDoPeriodo_EMeiaNoiteDeSaoPaulo()
    {
        using var db = DbContextFactory.Criar();
        var player = await CriarPlayerAsync(db);
        var inicio = new DateTime(2027, 1, 10, 3, 0, 0, DateTimeKind.Utc);
        db.Tentativas.Add(new Tentativa { ExercicioId = 1, Resposta = "antes", Nota = 80, Data = inicio.AddSeconds(-1) });
        db.Tentativas.Add(new Tentativa { ExercicioId = 1, Resposta = "dentro", Nota = 80, Data = inicio });
        await db.SaveChangesAsync();
        var painel = new DashboardService(db, new RelogioFake { Agora = Dia10As22h }, new UsuarioAtualFake(player.Id));

        var atividade = await painel.ObterAtividadeAsync(dias: 1);

        Assert.Equal([new(Dia10, 1)], atividade);
    }

    private static async Task<Player> CriarPlayerAsync(AppDbContext db)
    {
        var player = new Player { UsuarioId = 1 };
        db.Players.Add(player);
        await db.SaveChangesAsync();
        return player;
    }
}
