using CodeQuest.Auth;
using CodeQuest.Data;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol;

namespace CodeQuest.Mcp;

/// <summary>Aqui não há requisição HTTP nem JWT: o player é o da conta em <c>CODEQUEST_LOGIN</c>.</summary>
public sealed class UsuarioPorLogin(AppDbContext db, ConfiguracaoMcp config) : IUsuarioAtual
{
    private int? _playerId;

    public async Task<int> ObterPlayerIdAsync(CancellationToken ct = default) =>
        await ObterPlayerIdOuNuloAsync(ct)
        ?? throw new McpException(
            $"A conta \"{config.Login}\" não existe no CodeQuest. Crie a conta no app ou corrija {ConfiguracaoMcp.VariavelLogin}.");

    public async Task<int?> ObterPlayerIdOuNuloAsync(CancellationToken ct = default) =>
        _playerId ??= await db.Players
            .Where(p => p.Usuario!.Login == config.Login)
            .Select(p => (int?)p.Id)
            .FirstOrDefaultAsync(ct);
}
