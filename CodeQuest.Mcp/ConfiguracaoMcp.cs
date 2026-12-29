using Microsoft.Extensions.Configuration;

namespace CodeQuest.Mcp;

/// <summary>
/// Configuração vinda do ambiente. O que falta não derruba o processo (o Claude só mostraria
/// "servidor falhou"): vira <see cref="Erro"/>, devolvido em cada ferramenta.
/// </summary>
public sealed record ConfiguracaoMcp(string Conexao, string Login, string PastaDeEstudos, string? Erro)
{
    public const string VariavelConexao = "ConnectionStrings__CodeQuest";
    public const string VariavelLogin = "CODEQUEST_LOGIN";
    public const string VariavelPasta = "CODEQUEST_ESTUDOS_DIR";

    public static ConfiguracaoMcp Ler(IConfiguration config)
    {
        var conexao = config.GetConnectionString("CodeQuest") ?? string.Empty;
        var login = config[VariavelLogin] ?? string.Empty;
        var pasta = config[VariavelPasta] ?? string.Empty;

        var faltando = new[] { (VariavelConexao, conexao), (VariavelLogin, login), (VariavelPasta, pasta) }
            .Where(v => string.IsNullOrWhiteSpace(v.Item2))
            .Select(v => v.Item1)
            .ToList();
        return new ConfiguracaoMcp(conexao, login.Trim().ToLowerInvariant(), pasta, faltando.Count == 0
            ? null
            : $"Falta configurar no registro do servidor MCP: {string.Join(", ", faltando)}.");
    }
}
