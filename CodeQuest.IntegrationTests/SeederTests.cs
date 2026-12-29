using CodeQuest.Data;
using CodeQuest.IntegrationTests.Suporte;
using CodeQuest.Models;
using CodeQuest.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace CodeQuest.IntegrationTests;

[Collection(CodeQuestCollection.Nome)]
public class SeederTests
{
    private const string MigrationAntesDaTrilha = "20260919140149_AddRefreshToken";

    private readonly Func<AppDbContext> _abrir;

    public SeederTests(CodeQuestApiFactory factory) => _abrir = factory.CriarBancoIsolado();

    /// <summary>Cada boot usa um contexto novo, como na aplicação.</summary>
    private async Task BootAsync()
    {
        await using var db = _abrir();
        await new DatabaseSeeder(db).ExecutarAsync();
    }

    private async Task<List<string>> RetratoAsync()
    {
        await using var db = _abrir();
        var modulos = await db.Modulos.OrderBy(m => m.Id).ToListAsync();
        var topicos = await db.Topicos.OrderBy(t => t.Id).ToListAsync();
        return modulos.Select(m => $"M {m.Id} {m.Nome} {m.Ordem} {m.Status} {m.NotaBoss} {m.Arquivado} {m.EmFoco}")
            .Concat(topicos.Select(t =>
                $"T {t.Id} {t.ModuloId} {t.Nome} {t.Ordem} {t.Prioridade} {t.Arquivado} {t.ArquivadoPeloSeeder} {t.DoCurriculo} {t.EstudadoEm}"))
            .ToList();
    }

    [Fact]
    public async Task BancoNovo_RecebeATrilhaInteiraLiberadaENaOrdem()
    {
        await BootAsync();

        await using var db = _abrir();
        var modulos = await db.Modulos.Include(m => m.Topicos).OrderBy(m => m.Ordem).ToListAsync();
        Assert.Equal(TrilhaSenior.Modulos.Select(m => (m.Ordem, m.Nome)), modulos.Select(m => (m.Ordem, m.Nome)));
        Assert.All(modulos, m => Assert.Equal(StatusModulo.Liberado, m.Status));
        Assert.All(modulos, m => Assert.False(m.Arquivado || m.EmFoco));
        foreach (var (esperado, real) in TrilhaSenior.Modulos.Zip(modulos))
        {
            Assert.Equal(
                esperado.Topicos.Select(t => (t.Nome, t.Prioridade)),
                real.Topicos.OrderBy(t => t.Ordem).Select(t => (t.Nome, t.Prioridade)));
            Assert.All(real.Topicos, t => Assert.True(t.DoCurriculo && !t.Arquivado));
        }
        Assert.Empty(await db.ModuloPrereqs.ToListAsync());
    }

    [Fact]
    public async Task SegundoBoot_NaoDuplicaNemAltera()
    {
        await BootAsync();
        var antes = await RetratoAsync();

        await BootAsync();

        Assert.Equal(antes, await RetratoAsync());
    }

    [Fact]
    public async Task EscolhasDoUsuario_SobrevivemAoBoot()
    {
        await BootAsync();
        int criadoId;
        await using (var db = _abrir())
        {
            var modulo = await db.Modulos.Include(m => m.Topicos).FirstAsync(m => m.Nome == "Testes");
            modulo.EmFoco = true;
            modulo.Status = StatusModulo.Concluido;
            var topicos = modulo.Topicos.OrderBy(t => t.Ordem).ToList();
            topicos[0].Prioridade = 3;
            topicos[1].Arquivado = true;
            await db.SaveChangesAsync();

            var criado = await new TopicoService(db).CriarAsync(modulo.Id, new DadosTopico("Teste de mutação", 1));
            criadoId = criado.Valor!.Id;
        }
        var antes = await RetratoAsync();

        await BootAsync();

        Assert.Equal(antes, await RetratoAsync());
        await using var verificacao = _abrir();
        var sobrevivente = await verificacao.Topicos.FindAsync(criadoId);
        Assert.False(sobrevivente!.DoCurriculo);
        Assert.False(sobrevivente.Arquivado);
        Assert.Equal(7, sobrevivente.Ordem); // o módulo tem 6: entrou no fim
    }

    /// <summary>Simula a trilha mudando entre boots: o banco fica com nomes que a trilha não tem,
    /// o seeder arquiva, e depois os nomes voltam a bater.</summary>
    [Fact]
    public async Task ModuloQueSaiEVolta_ReativaSoOsTopicosQueOSeederArquivou()
    {
        await BootAsync();
        int moduloId, arquivadoAMaoId;
        await using (var db = _abrir())
        {
            var modulo = await db.Modulos.Include(m => m.Topicos).FirstAsync(m => m.Nome == "Testes");
            moduloId = modulo.Id;
            arquivadoAMaoId = modulo.Topicos.First(t => t.Ordem == 2).Id;
            await new TopicoService(db).ArquivarAsync(moduloId, arquivadoAMaoId, arquivado: true);
            modulo.Nome = "Fora da trilha";
            await db.SaveChangesAsync();
        }

        await BootAsync(); // saiu

        await using (var db = _abrir())
        {
            var modulo = await db.Modulos.Include(m => m.Topicos).FirstAsync(m => m.Id == moduloId);
            Assert.True(modulo.Arquivado);
            Assert.All(modulo.Topicos, t => Assert.True(t.Arquivado));
            Assert.False(modulo.Topicos.Single(t => t.Id == arquivadoAMaoId).ArquivadoPeloSeeder);
            // O boot recriou "Testes"; tira do caminho para o original voltar.
            (await db.Modulos.FirstAsync(m => m.Nome == "Testes")).Nome = "Recriado";
            modulo.Nome = "Testes";
            await db.SaveChangesAsync();
        }

        await BootAsync(); // voltou

        await using var depois = _abrir();
        var devolta = await depois.Modulos.Include(m => m.Topicos).FirstAsync(m => m.Id == moduloId);
        Assert.False(devolta.Arquivado);
        Assert.All(devolta.Topicos, t => Assert.Equal(t.Id == arquivadoAMaoId, t.Arquivado));
        Assert.All(devolta.Topicos, t => Assert.False(t.ArquivadoPeloSeeder));
    }

    [Fact]
    public async Task BancoAntigo_ArquivaModuloEPreservaOHistorico()
    {
        // Banco como estava antes desta fase: módulo 1 concluído, com exercício respondido.
        await using (var db = _abrir())
        {
            await db.GetService<IMigrator>().MigrateAsync(MigrationAntesDaTrilha);
            await db.Database.ExecuteSqlRawAsync("""
                INSERT INTO "Modulos" ("Id", "Nome", "Ordem", "Status", "NotaBoss") VALUES
                    (1001, 'Fundamentos C#', 1, 'Concluido', 90), (1002, 'POO', 2, 'Liberado', NULL);
                INSERT INTO "ModuloPrereqs" ("ModuloId", "RequerModuloId") VALUES (1002, 1001);
                INSERT INTO "Topicos" ("Id", "ModuloId", "Nome", "NivelEstimado", "Prioridade", "Arquivado")
                    VALUES (1001, 1001, 'Strings', 85, 2, false);
                INSERT INTO "Exercicios" ("Id", "TopicoId", "Dificuldade", "Formato", "EnunciadoJson", "GabaritoJson", "CriadoEm")
                    VALUES (1001, 1001, 'Easy', 'Codigo', '{{}}', '{{}}', now());
                INSERT INTO "Tentativas" ("Id", "ExercicioId", "Resposta", "Nota", "Data")
                    VALUES (1001, 1001, 'minha resposta', 85, now());
                """);
        }

        await BootAsync();

        await using var depois = _abrir();
        var antigo = await depois.Modulos.Include(m => m.Topicos).FirstAsync(m => m.Id == 1001);
        Assert.Equal(("Fundamentos C#", StatusModulo.Concluido, 90, true),
            (antigo.Nome, antigo.Status, antigo.NotaBoss, antigo.Arquivado));
        var topico = Assert.Single(antigo.Topicos);
        Assert.True(topico.Arquivado);
        Assert.Equal(85, topico.NivelEstimado);
        Assert.Equal("minha resposta", (await depois.Tentativas.SingleAsync()).Resposta);
        Assert.Empty(await depois.ModuloPrereqs.ToListAsync());

        // O módulo novo na mesma posição não herda a conclusão do antigo.
        var novo = await depois.Modulos.SingleAsync(m => m.Nome == "C# a fundo");
        Assert.Equal((1, StatusModulo.Liberado, null, false), (novo.Ordem, novo.Status, novo.NotaBoss, novo.Arquivado));
    }
}
