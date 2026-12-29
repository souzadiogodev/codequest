using CodeQuest.Auth;
using CodeQuest.Common;
using CodeQuest.Data;
using CodeQuest.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CodeQuest.Mcp;

/// <summary>
/// Servidor MCP por stdio: liga a conversa com o Claude ao mapa do CodeQuest. Usa o
/// <see cref="IMapaService"/> direto no banco; não aplica migration nem seed (isso é da API).
/// </summary>
public static class Programa
{
    private const string Instrucoes =
        "CodeQuest guarda a trilha e o mapa de estudo do aluno. Para estudar, comece por `iniciar_aula` e siga o roteiro que ela devolve.";

    public static async Task Main(string[] args)
    {
        // O stdout é do protocolo: qualquer texto solto nele derruba a conexão. O transporte abre
        // o próprio stream, então desviar o Console só afeta quem escrevesse nele por engano.
        Console.SetOut(Console.Error);

        // Builder vazio: sem appsettings.json nem log no console padrão, que iria para o stdout.
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { Args = args });
        builder.Configuration.AddEnvironmentVariables();
        builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);

        var configuracao = ConfiguracaoMcp.Ler(builder.Configuration);
        builder.Services.AddSingleton(configuracao);
        builder.Services.AddSingleton(new PastaDeEstudos(configuracao.PastaDeEstudos));
        builder.Services.AddSingleton<ExecutorDeFerramenta>();
        builder.Services.AddDbContext<AppDbContext>(o => o.UseNpgsql(configuracao.Conexao));
        builder.Services.AddSingleton<IRelogio, RelogioSistema>();
        builder.Services.AddScoped<IUsuarioAtual, UsuarioPorLogin>();
        builder.Services.AddScoped<IMapaService, MapaService>();

        builder.Services
            .AddMcpServer(o =>
            {
                o.ServerInfo = new() { Name = "codequest", Version = "1.0.0" };
                o.ServerInstructions = Instrucoes;
            })
            .WithStdioServerTransport()
            .WithTools<FerramentasDeEstudo>();

        await builder.Build().RunAsync();
    }
}
