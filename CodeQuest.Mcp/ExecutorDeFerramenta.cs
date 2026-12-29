using Microsoft.Extensions.Logging;
using ModelContextProtocol;
using Npgsql;

namespace CodeQuest.Mcp;

/// <summary>
/// Casca comum das ferramentas. Só a mensagem de <see cref="McpException"/> chega ao Claude, então
/// é aqui que falha de configuração, banco e arquivo vira texto que diz o que fazer. Roda uma por
/// vez: o Claude pode chamar várias em paralelo, e elas mexem na mesma aula.
/// </summary>
public sealed class ExecutorDeFerramenta(ConfiguracaoMcp config, ILogger<ExecutorDeFerramenta> log)
{
    private readonly SemaphoreSlim _vez = new(1, 1);

    public async Task<string> ExecutarAsync(Func<Task<string>> acao, CancellationToken ct)
    {
        if (config.Erro is not null)
            throw new McpException(config.Erro);

        await _vez.WaitAsync(ct);
        try
        {
            return await acao();
        }
        catch (Exception ex) when (ex is not (McpException or OperationCanceledException))
        {
            log.LogError(ex, "Falha na ferramenta.");
            throw new McpException(Explicar(ex), ex);
        }
        finally
        {
            _vez.Release();
        }
    }

    private static string Explicar(Exception ex)
    {
        // O EF embrulha a falha do Npgsql em InvalidOperationException ou DbUpdateException.
        for (var atual = ex; atual is not null; atual = atual.InnerException)
        {
            switch (atual)
            {
                case PostgresException { SqlState: PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification }:
                    return $"O banco recusou o usuário ou a senha. Confira {ConfiguracaoMcp.VariavelConexao}.";
                case PostgresException
                {
                    SqlState: PostgresErrorCodes.InvalidCatalogName or PostgresErrorCodes.UndefinedTable or PostgresErrorCodes.UndefinedColumn
                }:
                    return "O banco não existe ou está desatualizado. Suba a API do CodeQuest uma vez: ela cria e atualiza o banco.";
                case PostgresException:
                    return "O banco recusou a operação. Nada foi gravado; o detalhe está no log do servidor MCP.";
                case NpgsqlException:
                    return "Banco fora do ar. Suba o Docker (`docker compose up -d` na pasta do CodeQuest) e tente de novo. Nada foi gravado.";
                case IOException or UnauthorizedAccessException:
                    return $"Falha ao ler ou gravar na pasta de estudos: {atual.Message}";
            }
        }
        return "Erro inesperado no CodeQuest. O detalhe está no log do servidor MCP.";
    }
}
