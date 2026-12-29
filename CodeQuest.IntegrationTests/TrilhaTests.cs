using System.Net;
using CodeQuest.Common;
using CodeQuest.Data;
using CodeQuest.Dtos;
using CodeQuest.IntegrationTests.Suporte;
using CodeQuest.Models;
using CodeQuest.Services.Regras;
using Xunit;

namespace CodeQuest.IntegrationTests;

/// <summary>Trilha vista pela API: ordem de estudo e módulos arquivados fora de todas as telas.</summary>
[Collection(CodeQuestCollection.Nome)]
public class TrilhaTests
{
    private readonly CodeQuestApiFactory _factory;

    public TrilhaTests(CodeQuestApiFactory factory) => _factory = factory;

    /// <summary>Tópico ativo dentro de módulo arquivado: é o caso do tópico criado pelo usuário.</summary>
    private async Task<(Modulo Modulo, Topico Topico)> CriarModuloArquivadoAsync()
    {
        var (modulo, topico) = await _factory.CriarModuloComTopicoAsync(nivelTopico: PoliticaArvore.NivelMinimoTopico);
        await using var db = _factory.CriarDbContext();
        (await db.Modulos.FindAsync(modulo.Id))!.Arquivado = true;
        await db.SaveChangesAsync();
        return (modulo, topico);
    }

    [Fact]
    public async Task ModuloArquivado_NaoApareceNasListas()
    {
        var (modulo, topico) = await CriarModuloArquivadoAsync();
        var (cliente, _) = await _factory.RegistrarELogarAsync();

        var arvore = await cliente.ObterJsonAsync<List<ModuloDto>>("/api/arvore");
        var radar = await cliente.ObterJsonAsync<List<NivelPorModuloDto>>("/api/dashboard/radar");
        var topicos = await cliente.ObterJsonAsync<List<TopicoDto>>("/api/exercicios/topicos");

        Assert.DoesNotContain(arvore!, m => m.Id == modulo.Id);
        Assert.DoesNotContain(radar!, r => r.Modulo == modulo.Nome);
        Assert.DoesNotContain(topicos!, t => t.Id == topico.Id);
    }

    [Fact]
    public async Task ModuloArquivado_RecusaExercicioTesteEBoss()
    {
        var (modulo, topico) = await CriarModuloArquivadoAsync();
        var (cliente, _) = await _factory.RegistrarELogarAsync();

        var exercicio = await cliente.PostarJsonAsync("/api/exercicios/gerar",
            new GerarExercicioRequest(topico.Id, Dificuldade.Easy, FormatoExercicio.Codigo));
        var teste = await cliente.PostarJsonAsync("/api/testes", new IniciarTesteRequest(topico.Id, Dificuldade.Easy));
        var boss = await cliente.PostAsync($"/api/arvore/modulos/{modulo.Id}/boss", null);

        foreach (var resposta in new[] { exercicio, teste, boss })
        {
            Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
            Assert.Contains("encontrado", await resposta.Content.ReadAsStringAsync());
        }
    }

    [Fact]
    public async Task MissoesDoDia_UsuarioNovo_SaemDoComecoDaTrilhaESemRevisaoDeModuloArquivado()
    {
        var (_, topico) = await CriarModuloArquivadoAsync();
        await using (var db = _factory.CriarDbContext())
        {
            db.Tentativas.Add(new Tentativa
            {
                Exercicio = new Exercicio { TopicoId = topico.Id, EnunciadoJson = "{}", GabaritoJson = "{}" },
                Resposta = "errada",
                Nota = 10,
                Revisao = new Revisao { Ciclo = 1, AgendadaPara = FusoHorario.DiaDe(DateTime.UtcNow).AddDays(-1) },
            });
            await db.SaveChangesAsync();
        }
        var (cliente, _) = await _factory.RegistrarELogarAsync();

        var missoes = await cliente.ObterJsonAsync<List<MissaoDto>>("/api/missoes/dia");

        var esperadas = TrilhaSenior.Modulos[0].Topicos.Take(3).Select(t => $"Praticar {t.Nome}").Order();
        Assert.Equal(esperadas, missoes!.Select(m => m.Titulo).Order());
    }

    [Fact]
    public async Task Topicos_SeguemAOrdemDeEstudoNasTresListas()
    {
        var (cliente, _) = await _factory.RegistrarELogarAsync();
        var daTrilha = TrilhaSenior.Modulos.Single(m => m.Nome == "SQL Server e EF Core");
        var esperada = daTrilha.Topicos.Select(t => t.Nome).ToList();

        var modulo = (await cliente.ObterJsonAsync<List<ModuloDto>>("/api/arvore"))!.Single(m => m.Nome == daTrilha.Nome);
        var gestao = await cliente.ObterJsonAsync<List<TopicoGestaoDto>>($"/api/modulos/{modulo.Id}/topicos");
        var seletor = await cliente.ObterJsonAsync<List<TopicoDto>>("/api/exercicios/topicos");

        var ids = modulo.Topicos.Select(t => t.Id).ToHashSet();
        Assert.Equal(esperada, modulo.Topicos.Select(t => t.Nome));
        Assert.Equal(esperada, gestao!.Select(t => t.Nome));
        Assert.Equal(esperada, seletor!.Where(t => ids.Contains(t.Id)).Select(t => t.Nome));
    }
}
