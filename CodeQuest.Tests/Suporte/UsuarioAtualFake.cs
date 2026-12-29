using CodeQuest.Auth;

namespace CodeQuest.Tests.Suporte;

public sealed class UsuarioAtualFake(int playerId) : IUsuarioAtual
{
    public Task<int> ObterPlayerIdAsync(CancellationToken ct = default) => Task.FromResult(playerId);
    public Task<int?> ObterPlayerIdOuNuloAsync(CancellationToken ct = default) => Task.FromResult<int?>(playerId);
}
