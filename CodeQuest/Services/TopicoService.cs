using CodeQuest.Common;
using CodeQuest.Data;
using CodeQuest.Models;
using Microsoft.EntityFrameworkCore;

namespace CodeQuest.Services;

/// <summary>Dados editáveis de um tópico (RF05).</summary>
public readonly record struct DadosTopico(string Nome, int Prioridade);

/// <summary>CRUD de tópicos de estudo (RF05): criar, editar, priorizar e arquivar.</summary>
public interface ITopicoService
{
    /// <summary>Todos os tópicos do módulo, incluindo arquivados (tela de gestão, RF05).</summary>
    Task<IReadOnlyList<Topico>> ListarAsync(int moduloId, CancellationToken ct = default);

    Task<Resultado<Topico>> CriarAsync(int moduloId, DadosTopico dados, CancellationToken ct = default);

    Task<Resultado<Topico>> EditarAsync(int moduloId, int topicoId, DadosTopico dados, CancellationToken ct = default);

    Task<Resultado<Topico>> ArquivarAsync(int moduloId, int topicoId, bool arquivado, CancellationToken ct = default);
}

public sealed class TopicoService : ITopicoService
{
    private const int PrioridadeMinima = 1;
    private const int PrioridadeMaxima = 3;

    private readonly AppDbContext _db;

    public TopicoService(AppDbContext db) => _db = db;

    public async Task<IReadOnlyList<Topico>> ListarAsync(int moduloId, CancellationToken ct = default) =>
        await _db.Topicos.Where(t => t.ModuloId == moduloId)
            .OrderBy(t => t.Ordem).ThenBy(t => t.Id).ToListAsync(ct);

    public async Task<Resultado<Topico>> CriarAsync(int moduloId, DadosTopico dados, CancellationToken ct = default)
    {
        var erro = Validar(dados);
        if (erro is not null) return Resultado.Falha<Topico>(erro);

        var modulo = await _db.Modulos.FirstOrDefaultAsync(m => m.Id == moduloId, ct);
        if (modulo is null)
            return Resultado.Falha<Topico>("Módulo não encontrado.");

        if (await ErroNomeRepetidoAsync(modulo.Id, dados.Nome, ct) is { } repetido)
            return Resultado.Falha<Topico>(repetido);

        // Entra no fim do módulo e fora do currículo, para o seeder não arquivar no próximo boot.
        var ultimaOrdem = await _db.Topicos.Where(t => t.ModuloId == modulo.Id).MaxAsync(t => (int?)t.Ordem, ct) ?? 0;
        var topico = new Topico
        {
            ModuloId = modulo.Id,
            Nome = dados.Nome.Trim(),
            Prioridade = dados.Prioridade,
            DoCurriculo = false,
            Ordem = ultimaOrdem + 1,
        };
        _db.Topicos.Add(topico);
        await _db.SaveChangesAsync(ct);
        return Resultado.Ok(topico);
    }

    public async Task<Resultado<Topico>> EditarAsync(int moduloId, int topicoId, DadosTopico dados, CancellationToken ct = default)
    {
        var erro = Validar(dados);
        if (erro is not null) return Resultado.Falha<Topico>(erro);

        var topico = await _db.Topicos.FirstOrDefaultAsync(t => t.Id == topicoId && t.ModuloId == moduloId, ct);
        if (topico is null)
            return Resultado.Falha<Topico>("Tópico não encontrado.");

        // Só confere quando o nome muda, para dar para editar a prioridade de um repetido antigo.
        if (!MesmoNome(topico.Nome, dados.Nome)
            && await ErroNomeRepetidoAsync(moduloId, dados.Nome, ct) is { } repetido)
            return Resultado.Falha<Topico>(repetido);

        topico.Nome = dados.Nome.Trim();
        topico.Prioridade = dados.Prioridade;
        await _db.SaveChangesAsync(ct);
        return Resultado.Ok(topico);
    }

    public async Task<Resultado<Topico>> ArquivarAsync(int moduloId, int topicoId, bool arquivado, CancellationToken ct = default)
    {
        var topico = await _db.Topicos.FirstOrDefaultAsync(t => t.Id == topicoId && t.ModuloId == moduloId, ct);
        if (topico is null)
            return Resultado.Falha<Topico>("Tópico não encontrado.");

        topico.Arquivado = arquivado;
        topico.ArquivadoPeloSeeder = false; // daqui em diante vale a escolha do usuário
        await _db.SaveChangesAsync(ct);
        return Resultado.Ok(topico);
    }

    /// <summary>O mapa acha o tópico pelo nome, então dois iguais no módulo deixariam ambos inacessíveis.</summary>
    private async Task<string?> ErroNomeRepetidoAsync(int moduloId, string nome, CancellationToken ct)
    {
        var topicos = await _db.Topicos.Where(t => t.ModuloId == moduloId).ToListAsync(ct);
        return topicos.FirstOrDefault(t => MesmoNome(t.Nome, nome)) switch
        {
            null => null,
            { Arquivado: true } t => $"\"{t.Nome}\" já existe neste módulo, mas está arquivado. Desarquive em \"Gerenciar tópicos\".",
            var t => $"\"{t.Nome}\" já existe neste módulo.",
        };
    }

    private static bool MesmoNome(string a, string b) =>
        string.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase);

    private static string? Validar(DadosTopico dados)
    {
        if (string.IsNullOrWhiteSpace(dados.Nome))
            return "Nome é obrigatório.";
        if (dados.Prioridade is < PrioridadeMinima or > PrioridadeMaxima)
            return $"Prioridade deve estar entre {PrioridadeMinima} e {PrioridadeMaxima}.";
        return null;
    }
}
