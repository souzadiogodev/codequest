using System.Data.Common;
using CodeQuest.Common;
using CodeQuest.Data;
using CodeQuest.IntegrationTests.Suporte;
using CodeQuest.Mcp;
using CodeQuest.Models;
using CodeQuest.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Npgsql;
using Xunit;

namespace CodeQuest.IntegrationTests;

/// <summary>
/// O executável de verdade, por stdio: se algo escrevesse no stdout, estes testes quebrariam.
/// Cada teste tem banco e pasta de estudos próprios.
/// </summary>
[Collection(CodeQuestCollection.Nome)]
public sealed class McpTests : IAsyncLifetime
{
    private const string Login = "aluno";
    private const string Topico = "Transações e TRY/CATCH";

    private readonly Func<AppDbContext> _abrir;
    private readonly string _pasta = Directory.CreateTempSubdirectory("codequest-mcp-").FullName;
    private string _conexao = "";
    private McpClient? _cliente;

    public McpTests(CodeQuestApiFactory factory) => _abrir = factory.CriarBancoIsolado();

    public async Task InitializeAsync()
    {
        await using var db = _abrir();
        await new DatabaseSeeder(db).ExecutarAsync();
        db.Usuarios.Add(new Usuario { Login = Login, SenhaHash = "x", Player = new Player { Nome = Login } });
        await db.SaveChangesAsync();
        _conexao = db.Database.GetConnectionString()!;

        await File.WriteAllTextAsync(Arquivo("professor.md"), "ROTEIRO DO PROFESSOR");
        await File.WriteAllTextAsync(Arquivo("ficha.md"), "FICHA ANTIGA");
    }

    public async Task DisposeAsync()
    {
        if (_cliente is not null) await _cliente.DisposeAsync();
        Directory.Delete(_pasta, recursive: true);
    }

    private string Arquivo(string relativo) => Path.Combine(_pasta, relativo);

    private async Task<McpClient> ConectarAsync(string? conexao = null, string login = Login)
    {
        if (_cliente is not null) await _cliente.DisposeAsync();
        return _cliente = await McpClient.CreateAsync(new StdioClientTransport(new StdioClientTransportOptions
        {
            Name = "codequest",
            Command = "dotnet",
            Arguments = [typeof(Programa).Assembly.Location],
            EnvironmentVariables = new Dictionary<string, string?>
            {
                [ConfiguracaoMcp.VariavelConexao] = conexao ?? _conexao,
                [ConfiguracaoMcp.VariavelLogin] = login,
                [ConfiguracaoMcp.VariavelPasta] = _pasta,
            },
        }));
    }

    private async Task<(bool Erro, string Texto)> ChamarAsync(string ferramenta, object? args = null)
    {
        var cliente = _cliente ?? await ConectarAsync();
        var argumentos = args?.GetType().GetProperties().ToDictionary(p => p.Name, p => p.GetValue(args));
        var resposta = await cliente.CallToolAsync(ferramenta, argumentos);
        return (resposta.IsError is true, string.Join("\n", resposta.Content.OfType<TextContentBlock>().Select(t => t.Text)));
    }

    private async Task<string> OkAsync(string ferramenta, object? args = null)
    {
        var (erro, texto) = await ChamarAsync(ferramenta, args);
        Assert.False(erro, texto);
        return texto;
    }

    private async Task<string> ErroAsync(string ferramenta, object? args = null)
    {
        var (erro, texto) = await ChamarAsync(ferramenta, args);
        Assert.True(erro, texto);
        return texto;
    }

    private static object Registro(string topico = Topico, string resposta = "desfaz só o último comando") => new
    {
        topico, conceito = "ROLLBACK no CATCH", resultado = "NaoPegou", resposta,
        entendeu = "abre transação", faltou = "achou que desfaz só o último",
    };

    [Fact]
    public async Task ListaAs6Ferramentas_ComDescricaoEInstrucaoCurta()
    {
        var cliente = await ConectarAsync();

        var ferramentas = await cliente.ListToolsAsync();

        Assert.Equal(["ajustar_trilha", "encerrar_aula", "iniciar_aula", "ler_material", "registrar_conceito", "ver_mapa"],
            ferramentas.Select(f => f.Name).Order());
        Assert.All(ferramentas, f => Assert.Contains("Use ", f.Description));
        Assert.Contains("iniciar_aula", cliente.ServerInstructions);
        // Os valores aceitos vão no schema, para o modelo não adivinhar.
        Assert.Contains("ComAjuda", ferramentas.Single(f => f.Name == "registrar_conceito").JsonSchema.GetRawText());
        Assert.Contains("tirar_foco", ferramentas.Single(f => f.Name == "ajustar_trilha").JsonSchema.GetRawText());
    }

    [Fact]
    public async Task IniciarAula_DevolveTudo_EAulaSemFecharApareceNaProxima()
    {
        Directory.CreateDirectory(Arquivo("diarios"));
        await File.WriteAllTextAsync(Arquivo("diarios/aula-007.md"), "DIARIO SETE");

        var primeira = await OkAsync("iniciar_aula");
        await ConectarAsync(); // conversa nova
        var segunda = await OkAsync("iniciar_aula");

        foreach (var trecho in new[] { "# Aula 8", "ROTEIRO DO PROFESSOR", "FICHA ANTIGA", "DIARIO SETE",
            "Próximo: Tipos por valor e por referência", "Próximo de IA (uma aula por semana): Como um LLM funciona",
            "- Testes: PANET.AulaTeorica8.md; PANET.AulaPratica6.md" })
            Assert.Contains(trecho, primeira);
        Assert.DoesNotContain("já estava aberta", primeira);
        Assert.Contains("# Aula 8", segunda);
        Assert.Contains("já estava aberta", segunda);
    }

    [Fact]
    public async Task RegistrarELerDeVolta()
    {
        Assert.Contains("aula aberta", await ErroAsync("registrar_conceito", Registro()));
        await OkAsync("iniciar_aula");

        Assert.Contains("não pegou", await OkAsync("registrar_conceito", Registro()));
        Assert.Contains("Resposta", await ErroAsync("registrar_conceito", Registro(resposta: " ")));

        var mapa = await OkAsync("ver_mapa", new { topico = Topico });
        Assert.Contains("ROLLBACK no CATCH: não pegou", mapa);
        Assert.Contains("Faltou: achou que desfaz só o último", mapa);
        Assert.DoesNotContain("Stored procedures", mapa);
        Assert.Contains("Material: Atividade_Prática_Avaliativa_P1_Cadastro_Clientes_SQLServer.txt; PANET.AulaPratica4.md", mapa);
    }

    [Fact]
    public async Task LerMaterial_PaginaOArquivoDaTrilha_ERecusaOResto()
    {
        Directory.CreateDirectory(Arquivo("material"));
        var linhas = string.Concat(Enumerable.Range(1, 3000).Select(i => $"linha {i:D4}\n")); // 33 mil caracteres
        await File.WriteAllTextAsync(Arquivo("material/Guia_Exame_DWNET_2026.2.txt"), linhas);
        await File.WriteAllTextAsync(Arquivo("material/segredo.md"), "SEGREDO");

        var primeira = await OkAsync("ler_material", new { arquivo = "Guia_Exame_DWNET_2026.2.pdf" }); // nome da trilha
        var segunda = await OkAsync("ler_material", new { arquivo = "Guia_Exame_DWNET_2026.2.txt", pagina = 2 });

        Assert.Contains("página 1 de 2. Continua na página 2.", primeira);
        Assert.Contains("linha 0001", primeira);
        Assert.DoesNotContain("linha 3000", primeira);
        Assert.Contains("linha 3000", segunda);
        Assert.DoesNotContain("Continua", segunda);

        foreach (var arquivo in new[] { "segredo.md", "../ficha.md", "ficha.md", "material/Guia_Exame_DWNET_2026.2.txt", Arquivo("ficha.md") })
        {
            var erro = await ErroAsync("ler_material", new { arquivo });
            Assert.Contains("não é material da trilha", erro);
            Assert.DoesNotContain("SEGREDO", erro);
        }
        Assert.Contains("tem 2 página(s)", await ErroAsync("ler_material", new { arquivo = "Guia_Exame_DWNET_2026.2.txt", pagina = 3 }));
        Assert.Contains("não encontrado", await ErroAsync("ler_material", new { arquivo = "PANET.AulaPratica1.md" })); // da trilha, mas fora da pasta
    }

    [Fact]
    public async Task TopicoInexistente_DevolveParecidosSemCriarNada()
    {
        await OkAsync("iniciar_aula");

        var erro = await ErroAsync("registrar_conceito", Registro(topico: "transacao"));

        Assert.Contains(Topico, erro);
        await using var db = _abrir();
        Assert.Empty(await db.Conceitos.ToListAsync());
        Assert.False(await db.Topicos.AnyAsync(t => t.Nome == "transacao"));
    }

    [Fact]
    public async Task AjustarTrilha_RefleteEmIniciarAula()
    {
        await OkAsync("ajustar_trilha", new { acao = "acrescentar", modulo = "Liderança técnica", topico = "Negociar prazo", prioridade = 1 });
        await OkAsync("ajustar_trilha", new { acao = "focar", modulo = "Liderança técnica" });
        Assert.Contains("Próximo: Negociar prazo", await OkAsync("iniciar_aula"));

        await OkAsync("ajustar_trilha", new { acao = "tirar_foco" });
        Assert.Contains("Próximo: Tipos por valor", await OkAsync("iniciar_aula"));

        Assert.Contains("Falta `topico`", await ErroAsync("ajustar_trilha", new { acao = "acrescentar", modulo = "Testes" }));
        Assert.Contains("Liderança técnica", await ErroAsync("ajustar_trilha", new { acao = "focar", modulo = "nada" }));
    }

    [Fact]
    public async Task EncerrarAula_GravaOsDoisEFecha_RecusandoSeFaltarUm()
    {
        await OkAsync("iniciar_aula");
        await ErroAsync("encerrar_aula", new { diario = "D", ficha = " " });
        Assert.Equal("FICHA ANTIGA", await File.ReadAllTextAsync(Arquivo("ficha.md")));

        await OkAsync("encerrar_aula", new { diario = "Situação: fechada\nção", ficha = "FICHA NOVA" });

        Assert.Equal("Situação: fechada\nção", await File.ReadAllTextAsync(Arquivo("diarios/aula-001.md")));
        Assert.Equal("FICHA NOVA", await File.ReadAllTextAsync(Arquivo("ficha.md")));
        Assert.Equal("FICHA ANTIGA", await File.ReadAllTextAsync(Arquivo("fichas/aula-001.md")));
        Assert.Contains("Nenhuma aula aberta", await ErroAsync("encerrar_aula", new { diario = "X", ficha = "X" }));
        Assert.Contains("# Aula 2", await OkAsync("iniciar_aula"));
    }

    [Fact]
    public async Task EncerrarAula_DiarioJaFechado_GuardaCopiaEFecha()
    {
        await OkAsync("iniciar_aula");
        Directory.CreateDirectory(Arquivo("diarios"));
        await File.WriteAllTextAsync(Arquivo("diarios/aula-001.md"), "Situação: fechada");

        Assert.Contains("aula-001.anterior.md", await OkAsync("encerrar_aula", new { diario = "NOVO", ficha = "NOVA" }));

        Assert.Equal("Situação: fechada", await File.ReadAllTextAsync(Arquivo("diarios/aula-001.anterior.md")));
        Assert.Equal("NOVO", await File.ReadAllTextAsync(Arquivo("diarios/aula-001.md")));
        await using var db = _abrir();
        Assert.NotNull((await db.Aulas.SingleAsync()).EncerradaEm);
    }

    /// <summary>Conexão perdida no commit: não dá para saber se o banco aplicou. O diário nunca se perde.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EncerrarAula_FalhaNoCommit_MantemOsArquivosERepetirResolve(bool bancoAplicou)
    {
        await OkAsync("iniciar_aula");
        var opcoes = new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_conexao)
            .AddInterceptors(new CommitQueCai(bancoAplicou)).Options;
        await using (var db = new AppDbContext(opcoes))
        {
            var config = new ConfiguracaoMcp(_conexao, Login, _pasta, null);
            var ferramentas = new FerramentasDeEstudo(
                new ExecutorDeFerramenta(config, NullLogger<ExecutorDeFerramenta>.Instance),
                new MapaService(db, new RelogioSistema(), new UsuarioPorLogin(db, config)), db, new PastaDeEstudos(_pasta));

            var erro = await Assert.ThrowsAsync<McpException>(() => ferramentas.EncerrarAula("DIARIO", "FICHA NOVA"));
            Assert.Contains("não confirmou", erro.Message);
        }

        var (recusou, texto) = await ChamarAsync("encerrar_aula", new { diario = "DIARIO", ficha = "FICHA NOVA" });

        Assert.Equal(bancoAplicou, recusou);
        Assert.Contains(bancoAplicou ? "Nenhuma aula aberta" : "Aula 1 fechada", texto);
        Assert.Equal("DIARIO", await File.ReadAllTextAsync(Arquivo("diarios/aula-001.md")));
        Assert.Equal("FICHA NOVA", await File.ReadAllTextAsync(Arquivo("ficha.md")));
        Assert.Single(Directory.GetFiles(Arquivo("diarios")));
        Assert.Equal("FICHA ANTIGA", await File.ReadAllTextAsync(Arquivo("fichas/aula-001.md"))); // repetir não perde a original
        await using var verificacao = _abrir();
        Assert.NotNull((await verificacao.Aulas.SingleAsync()).EncerradaEm);
    }

    private sealed class CommitQueCai(bool depoisDeAplicar) : DbTransactionInterceptor
    {
        public override ValueTask<InterceptionResult> TransactionCommittingAsync(DbTransaction transaction,
            TransactionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            depoisDeAplicar ? new(result) : throw new NpgsqlException("caiu antes");

        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken cancellationToken = default) => throw new NpgsqlException("caiu depois");
    }

    [Fact]
    public async Task ProblemasDeAmbiente_ViramErroClaro()
    {
        await ConectarAsync(conexao: "Host=localhost;Port=1;Database=x;Username=x;Password=x;Timeout=3");
        Assert.Contains("Suba o Docker", await ErroAsync("ver_mapa"));

        await ConectarAsync(login: "ninguem");
        Assert.Contains("\"ninguem\" não existe", await ErroAsync("ver_mapa"));

        await ConectarAsync(login: "");
        Assert.Contains(ConfiguracaoMcp.VariavelLogin, await ErroAsync("ver_mapa"));

        await ConectarAsync(conexao: _conexao.Replace("isolado_", "sumiu_"));
        Assert.Contains("Suba a API", await ErroAsync("ver_mapa"));
    }

    [Fact]
    public async Task IniciarAula_PastaErrada_NaoAbreAula()
    {
        File.Delete(Arquivo("professor.md"));

        Assert.Contains("professor.md não encontrado", await ErroAsync("iniciar_aula"));

        await using var db = _abrir();
        Assert.Empty(await db.Aulas.ToListAsync());
    }
}
