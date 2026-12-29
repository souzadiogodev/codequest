using CodeQuest.Data;
using CodeQuest.Models;
using CodeQuest.Services;
using CodeQuest.Tests.Suporte;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace CodeQuest.Tests;

public sealed class MapaServiceTests : IDisposable
{
    private const string Ia = TrilhaSenior.ModuloParalelo;

    private readonly AppDbContext _db = DbContextFactory.Criar();
    private readonly RelogioFake _relogio = new();
    private readonly MapaService _mapa;

    /// <summary>
    /// Trilha pequena: A (a1 essencial, a2 importante), B (b1 e b2 essenciais) e o módulo de IA (ia1).
    /// Sem foco, a ordem é a1, b1, b2, a2. Inserida ao contrário, para o Id não ajudar.
    /// </summary>
    public MapaServiceTests()
    {
        _db.Modulos.AddRange(
            NovoModulo(Ia, 0, ("ia1", 1)), // Ordem 0: só fica fora do próximo por ser o paralelo
            NovoModulo("B", 2, ("b1", 1), ("b2", 1)),
            NovoModulo("A", 1, ("a1", 1), ("a2", 2)));
        _db.SaveChanges();
        _mapa = Para(playerId: 1);
    }

    public void Dispose() => _db.Dispose();

    private MapaService Para(int playerId) => new(_db, _relogio, new UsuarioAtualFake(playerId));

    private static Modulo NovoModulo(string nome, int ordem, params (string Nome, int Prioridade)[] topicos) => new()
    {
        Nome = nome,
        Ordem = ordem,
        Status = StatusModulo.Liberado,
        Topicos = topicos
            .Select((t, i) => new Topico { Nome = t.Nome, Prioridade = t.Prioridade, Ordem = i + 1 })
            .Reverse().ToList(),
    };

    private static NovoRegistro Registro(string topico, string conceito = "c",
        ResultadoEstudo resultado = ResultadoEstudo.Sozinho, bool concluido = false) =>
        new(topico, conceito, resultado, "a resposta dele", "entendeu", "faltou", concluido);

    private async Task ConcluirAsync(params string[] topicos)
    {
        foreach (var nome in topicos)
            (await _db.Topicos.SingleAsync(t => t.Nome == nome)).EstudadoEm = _relogio.Agora;
        await _db.SaveChangesAsync();
    }

    private async Task<string?> ProximoAsync() => (await _mapa.OQueEstudarHojeAsync()).Proximo?.Topico;

    // ---- Registrar ----

    [Fact]
    public async Task Registrar_GravaConceitoEHistorico()
    {
        var aula = (await _mapa.AbrirAulaAsync()).Aula;

        var resultado = await _mapa.RegistrarAsync(Registro("A1", " ROLLBACK no CATCH "));

        Assert.True(resultado.Sucesso, resultado.Erro);
        var conceito = await _db.Conceitos.SingleAsync();
        Assert.Equal(("ROLLBACK no CATCH", SituacaoConceito.Parcial, "entendeu", "faltou"),
            (conceito.Nome, conceito.Situacao, conceito.Entendeu, conceito.Faltou));
        Assert.Equal(_relogio.Hoje, conceito.PrimeiroAcertoEm);
        Assert.Equal(_relogio.Hoje.AddDays(3), conceito.RevisarEm);
        var registro = await _db.RegistrosEstudo.SingleAsync();
        Assert.Equal((conceito.Id, aula.Id, ResultadoEstudo.Sozinho, "a resposta dele"),
            (registro.ConceitoId, registro.AulaId, registro.Resultado, registro.Resposta));
    }

    [Fact]
    public async Task Registrar_NomeRepetidoComOutraCaixa_AtualizaOMesmoEGuardaOHistorico()
    {
        await _mapa.AbrirAulaAsync();
        await _mapa.RegistrarAsync(Registro("a1", "Injeção"));
        _relogio.Agora = _relogio.Agora.AddDays(3);

        await _mapa.RegistrarAsync(Registro("a1", "INJEÇÃO"));

        var conceito = await _db.Conceitos.SingleAsync();
        Assert.Equal(("Injeção", SituacaoConceito.Domina), (conceito.Nome, conceito.Situacao));
        Assert.Equal(2, await _db.RegistrosEstudo.CountAsync());
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public async Task Registrar_SemResposta_ERecusadoSemGravar(string? resposta)
    {
        await _mapa.AbrirAulaAsync();

        var resultado = await _mapa.RegistrarAsync(Registro("a1") with { Resposta = resposta! });

        Assert.False(resultado.Sucesso);
        Assert.Empty(await _db.Conceitos.ToListAsync());
    }

    [Fact]
    public async Task Registrar_SemAulaAberta_ERecusado() =>
        Assert.False((await _mapa.RegistrarAsync(Registro("a1"))).Sucesso);

    [Fact]
    public async Task Registrar_TopicoInexistente_ERecusadoSemCriarNada()
    {
        await _mapa.AbrirAulaAsync();
        var antes = await _db.Topicos.CountAsync();

        var resultado = await _mapa.RegistrarAsync(Registro("não existe"));

        Assert.False(resultado.Sucesso);
        Assert.Equal(antes, await _db.Topicos.CountAsync());
        Assert.Empty(await _db.Conceitos.ToListAsync());
    }

    [Fact]
    public async Task Registrar_NomeEmDoisModulos_PedeOModulo()
    {
        await _mapa.AbrirAulaAsync();
        await _mapa.AcrescentarTopicoAsync("B", "a1");

        var ambiguo = await _mapa.RegistrarAsync(Registro("a1"));
        var exato = await _mapa.RegistrarAsync(Registro("B / a1"));

        Assert.False(ambiguo.Sucesso);
        Assert.Contains("A / a1", ambiguo.Erro);
        Assert.True(exato.Sucesso, exato.Erro);
        Assert.Equal("B", (await _db.Conceitos.Include(c => c.Topico!.Modulo).SingleAsync()).Topico!.Modulo.Nome);
    }

    // ---- Isolamento ----

    [Fact]
    public async Task Players_NaoEnxergamConceitoRevisaoNemAulaUmDoOutro()
    {
        await _mapa.AbrirAulaAsync();
        await _mapa.RegistrarAsync(Registro("a1", resultado: ResultadoEstudo.NaoPegou));
        _relogio.Agora = _relogio.Agora.AddDays(5);
        var outro = Para(playerId: 2);

        Assert.Equal(0, (await outro.OQueEstudarHojeAsync()).TotalRevisoesPendentes);
        Assert.All((await outro.VerMapaAsync()).Valor!, m => Assert.Equal(0, m.NaoPegou));
        Assert.False((await outro.RegistrarAsync(Registro("a1"))).Sucesso); // a aula aberta é do outro
        var aula = await outro.AbrirAulaAsync();
        Assert.False(aula.JaEstavaAberta);
        Assert.True((await outro.RegistrarAsync(Registro("a1"))).Sucesso);
        Assert.Equal(2, await _db.Conceitos.CountAsync());
        Assert.Equal(1, (await _mapa.OQueEstudarHojeAsync()).TotalRevisoesPendentes);
    }

    // ---- Revisões ----

    [Fact]
    public async Task Revisoes_NoMaximo3_DasMaisAtrasadasEComOTotal()
    {
        await _mapa.AbrirAulaAsync();
        var inicio = _relogio.Agora;
        foreach (var (conceito, dia) in new[] { ("d3", 3), ("d0", 0), ("d2", 2), ("d1", 1), ("d9", 9) })
        {
            _relogio.Agora = inicio.AddDays(dia);
            await _mapa.RegistrarAsync(Registro("a1", conceito, ResultadoEstudo.NaoPegou)); // vence no dia seguinte
        }

        _relogio.Agora = inicio.AddDays(9); // d9 só vence amanhã
        var hoje = await _mapa.OQueEstudarHojeAsync();

        Assert.Equal(["d0", "d1", "d2"], hoje.Revisoes.Select(r => r.Conceito));
        Assert.Equal(4, hoje.TotalRevisoesPendentes);
    }

    [Fact]
    public async Task Revisao_VenceNoProprioDia()
    {
        await _mapa.AbrirAulaAsync();
        await _mapa.RegistrarAsync(Registro("a1", resultado: ResultadoEstudo.NaoPegou));
        Assert.Empty((await _mapa.OQueEstudarHojeAsync()).Revisoes);

        _relogio.Agora = _relogio.Agora.AddDays(1);

        Assert.Single((await _mapa.OQueEstudarHojeAsync()).Revisoes);
    }

    // ---- Próximo ----

    [Fact]
    public async Task Proximo_SegueModuloEmFocoPrioridadeModuloEOrdem()
    {
        var visitados = new List<string>();
        while (await ProximoAsync() is { } topico)
        {
            visitados.Add(topico);
            await ConcluirAsync(topico);
        }

        Assert.Equal(["a1", "b1", "b2", "a2"], visitados);
    }

    [Fact]
    public async Task Proximo_TopicoIniciadoContinua_ESoMudaQuandoConcluido()
    {
        await _mapa.AbrirAulaAsync();

        await _mapa.RegistrarAsync(Registro("a1"));
        Assert.Equal("a1", await ProximoAsync());

        await _mapa.RegistrarAsync(Registro("a1", concluido: true));
        Assert.Equal("b1", await ProximoAsync());
        Assert.NotNull((await _db.Topicos.SingleAsync(t => t.Nome == "a1")).EstudadoEm);
    }

    [Fact]
    public async Task Proximo_DesvioNaoAltera()
    {
        await _mapa.AbrirAulaAsync();

        await _mapa.RegistrarAsync(Registro("b2", concluido: true));

        Assert.Equal("a1", await ProximoAsync());
    }

    [Fact]
    public async Task Arquivado_NaoESugeridoNemParaRevisar()
    {
        await _mapa.AbrirAulaAsync();
        await _mapa.RegistrarAsync(Registro("a1", resultado: ResultadoEstudo.NaoPegou));
        await _mapa.RegistrarAsync(Registro("b1", resultado: ResultadoEstudo.NaoPegou));
        _relogio.Agora = _relogio.Agora.AddDays(5);
        (await _db.Topicos.SingleAsync(t => t.Nome == "a1")).Arquivado = true;
        (await _db.Modulos.SingleAsync(m => m.Nome == "B")).Arquivado = true;
        await _db.SaveChangesAsync();

        var hoje = await _mapa.OQueEstudarHojeAsync();

        Assert.Equal("a2", hoje.Proximo!.Topico);
        Assert.Equal(0, hoje.TotalRevisoesPendentes);
        Assert.False((await _mapa.RegistrarAsync(Registro("b1"))).Sucesso);
    }

    // ---- Foco e módulo paralelo ----

    [Fact]
    public async Task Foco_MudaOProximo_EAoTerminarVoltaATrilha()
    {
        Assert.True((await _mapa.DefinirFocoAsync("b")).Sucesso);
        Assert.Equal("b1", await ProximoAsync());

        await ConcluirAsync("b1", "b2");

        Assert.Equal("a1", await ProximoAsync());
    }

    [Fact]
    public async Task Foco_SoUmPorVez_ENuloTira()
    {
        await _mapa.DefinirFocoAsync("B");
        await _mapa.DefinirFocoAsync("A");
        Assert.Equal("A", (await _db.Modulos.SingleAsync(m => m.EmFoco)).Nome);

        await _mapa.DefinirFocoAsync(null);
        Assert.False(await _db.Modulos.AnyAsync(m => m.EmFoco));
    }

    [Fact]
    public async Task Foco_ModuloInexistente_ERecusadoEMantemOAtual()
    {
        await _mapa.DefinirFocoAsync("B");

        Assert.False((await _mapa.DefinirFocoAsync("não existe")).Sucesso);

        Assert.Equal("b1", await ProximoAsync());
    }

    [Fact]
    public async Task ModuloParalelo_TemProximoProprio_ESomeQuandoEstaEmFoco()
    {
        var normal = await _mapa.OQueEstudarHojeAsync();
        Assert.Equal(("a1", "ia1"), (normal.Proximo!.Topico, normal.ProximoIa!.Topico));

        await _mapa.DefinirFocoAsync(Ia);
        var emFoco = await _mapa.OQueEstudarHojeAsync();
        Assert.Equal("ia1", emFoco.Proximo!.Topico);
        Assert.Null(emFoco.ProximoIa);
    }

    // ---- Acrescentar ----

    [Fact]
    public async Task Acrescentar_EntraNoFimComPrioridade2EForaDoCurriculo()
    {
        var resultado = await _mapa.AcrescentarTopicoAsync("a", "a3");

        Assert.True(resultado.Sucesso, resultado.Erro);
        var topico = resultado.Valor!;
        Assert.Equal((3, 2, false), (topico.Ordem, topico.Prioridade, topico.DoCurriculo));
    }

    [Theory]
    [InlineData("A", "A1")] // repetido com outra caixa
    [InlineData("não existe", "novo")]
    [InlineData("A", " ")]
    public async Task Acrescentar_Invalido_ERecusado(string modulo, string nome)
    {
        var antes = await _db.Topicos.CountAsync();

        Assert.False((await _mapa.AcrescentarTopicoAsync(modulo, nome)).Sucesso);

        Assert.Equal(antes, await _db.Topicos.CountAsync());
    }

    // ---- Aula ----

    [Fact]
    public async Task Aula_SoUmaAbertaPorVez_EANumeracaoContinua()
    {
        var primeira = await _mapa.AbrirAulaAsync(ultimoDiario: 7);
        var repetida = await _mapa.AbrirAulaAsync(ultimoDiario: 7);
        Assert.Equal((8, false), (primeira.Aula.Numero, primeira.JaEstavaAberta));
        Assert.Equal((primeira.Aula.Id, true), (repetida.Aula.Id, repetida.JaEstavaAberta));

        Assert.True((await _mapa.EncerrarAulaAsync()).Sucesso);
        Assert.NotNull(primeira.Aula.EncerradaEm);
        Assert.False((await _mapa.EncerrarAulaAsync()).Sucesso);

        Assert.Equal(9, (await _mapa.AbrirAulaAsync()).Aula.Numero);
    }

    // ---- Ver mapa ----

    [Fact]
    public async Task VerMapa_ContaPorSituacaoENaOrdemDaTrilha()
    {
        await _mapa.AbrirAulaAsync();
        await _mapa.RegistrarAsync(Registro("a1", "x", ResultadoEstudo.NaoPegou));
        await _mapa.RegistrarAsync(Registro("a2", "y", ResultadoEstudo.ComAjuda));
        await _mapa.RegistrarAsync(Registro("a2", "z"));

        var mapa = (await _mapa.VerMapaAsync()).Valor!;

        Assert.Equal([Ia, "A", "B"], mapa.Select(m => m.Nome));
        Assert.Equal((0, 2, 1), (mapa[1].Domina, mapa[1].Parcial, mapa[1].NaoPegou));
        Assert.Equal(["a1", "a2"], mapa[1].Topicos.Select(t => t.Nome));
        Assert.Equal(["y", "z"], mapa[1].Topicos[1].Conceitos.Select(c => c.Nome));
    }

    [Fact]
    public async Task VerMapa_DeUmTopico_FiltraOuFalha()
    {
        var filtrado = (await _mapa.VerMapaAsync("B2")).Valor!;

        Assert.Equal("b2", Assert.Single(Assert.Single(filtrado).Topicos).Nome);
        Assert.False((await _mapa.VerMapaAsync("não existe")).Sucesso);
    }
}
