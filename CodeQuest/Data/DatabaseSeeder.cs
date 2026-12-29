using CodeQuest.Models;
using CodeQuest.Services.Loja;
using Microsoft.EntityFrameworkCore;

namespace CodeQuest.Data;

/// <summary>Popula o banco com os dados globais iniciais (módulos, tópicos, loja). Item 0.3 do backlog.
/// O Player não é semeado: cada um nasce no registro do seu usuário.</summary>
public interface ISeeder
{
    Task ExecutarAsync(CancellationToken ct = default);
}

/// <summary>
/// Seed idempotente em modo SINCRONIZAÇÃO: alinha o banco ao plano a cada boot — insere o que
/// falta e corrige ordem/preços, mas nunca apaga dados do jogador. Módulos e tópicos fora da trilha
/// são arquivados e itens fora do catálogo são desativados (histórico e FKs preservados).
/// Aplica as migrations pendentes antes de semear.
/// </summary>
public sealed class DatabaseSeeder : ISeeder
{
    private readonly AppDbContext _db;

    public DatabaseSeeder(AppDbContext db) => _db = db;

    /// <summary>Catálogo da loja — seção 2 do plano ("Gold e loja"). Descanso comprado é sem culpa.</summary>
    private static readonly (string Nome, int CustoGold)[] Catalogo =
    [
        ("30 min de jogo", 60),
        ("1 hora de jogo", 100),
        ("Noite livre", 250),
        (ItensLojaConhecidos.PocaoDeStreak, 400),
        ("Sábado livre inteiro", 600),
    ];

    public async Task ExecutarAsync(CancellationToken ct = default)
    {
        await _db.Database.MigrateAsync(ct);

        await SincronizarArvoreAsync(ct);
        await SincronizarLojaAsync(ct);

        await _db.SaveChangesAsync(ct);
    }

    /// <summary>
    /// Alinha módulos e tópicos à <see cref="TrilhaSenior"/>. O que é escolha ou progresso do usuário
    /// (status, foco, prioridade, tópico arquivado à mão, tópico criado por ele) nunca é sobrescrito.
    /// </summary>
    private async Task SincronizarArvoreAsync(CancellationToken ct)
    {
        var modulos = await _db.Modulos.Include(m => m.Topicos).ToListAsync(ct);

        // Nada trava: a trilha tem ordem sugerida, não pré-requisito.
        _db.ModuloPrereqs.RemoveRange(await _db.ModuloPrereqs.ToListAsync(ct));

        foreach (var daTrilha in TrilhaSenior.Modulos)
        {
            // Casa por NOME: por Ordem, "Fundamentos C#" concluído viraria "C# a fundo" concluído.
            var modulo = modulos.FirstOrDefault(m => MesmoNome(m.Nome, daTrilha.Nome));
            if (modulo is null)
            {
                modulo = new Modulo { Nome = daTrilha.Nome, Status = StatusModulo.Liberado };
                _db.Modulos.Add(modulo);
            }

            modulo.Ordem = daTrilha.Ordem;
            modulo.Arquivado = false;
            SincronizarTopicos(modulo, daTrilha.Topicos);
        }

        foreach (var fora in modulos.Where(m => !TrilhaSenior.Modulos.Any(t => MesmoNome(t.Nome, m.Nome))))
        {
            fora.Arquivado = true;
            SincronizarTopicos(fora, []);
        }
    }

    /// <summary>Insere os tópicos que faltam, atualiza a posição, arquiva os do currículo que saíram e
    /// reativa os que voltaram.</summary>
    private static void SincronizarTopicos(Modulo modulo, TopicoTrilha[] daTrilha)
    {
        foreach (var orfao in modulo.Topicos.Where(
            t => t.DoCurriculo && !t.Arquivado && !daTrilha.Any(n => MesmoNome(n.Nome, t.Nome))))
        {
            orfao.Arquivado = true;
            orfao.ArquivadoPeloSeeder = true;
        }

        for (var i = 0; i < daTrilha.Length; i++)
        {
            var ordem = i + 1;
            var topico = modulo.Topicos.FirstOrDefault(t => MesmoNome(t.Nome, daTrilha[i].Nome));
            if (topico is null)
            {
                modulo.Topicos.Add(new Topico { Nome = daTrilha[i].Nome, Prioridade = daTrilha[i].Prioridade, Ordem = ordem });
                continue;
            }

            if (topico.DoCurriculo)
                topico.Ordem = ordem;
            if (topico.ArquivadoPeloSeeder)
            {
                topico.Arquivado = false;
                topico.ArquivadoPeloSeeder = false;
            }
        }
    }

    private static bool MesmoNome(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private async Task SincronizarLojaAsync(CancellationToken ct)
    {
        var itens = await _db.ItensLoja.ToListAsync(ct);

        // Upsert por nome; o preço vem sempre do catálogo do plano.
        foreach (var (nome, custo) in Catalogo)
        {
            var item = itens.FirstOrDefault(
                i => string.Equals(i.Nome, nome, StringComparison.OrdinalIgnoreCase));
            if (item is null)
            {
                _db.ItensLoja.Add(new ItemLoja { Nome = nome, CustoGold = custo });
            }
            else
            {
                item.CustoGold = custo;
                item.Ativo = true;
            }
        }

        // Itens fora do catálogo saem de linha (Ativo = false) — compras antigas continuam íntegras
        // porque CompraLoja guarda o preço pago na época e a FK permanece válida.
        foreach (var fora in itens.Where(
            i => !Catalogo.Any(c => string.Equals(c.Nome, i.Nome, StringComparison.OrdinalIgnoreCase))))
        {
            fora.Ativo = false;
        }
    }
}
