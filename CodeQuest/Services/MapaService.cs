using CodeQuest.Auth;
using CodeQuest.Common;
using CodeQuest.Data;
using CodeQuest.Models;
using CodeQuest.Services.Regras;
using Microsoft.EntityFrameworkCore;

namespace CodeQuest.Services;

/// <summary>Um conceito no mapa.</summary>
public sealed record ConceitoDoMapa(int Id, string Nome, SituacaoConceito Situacao, string Entendeu, string Faltou,
    DateOnly? RevisarEm);

/// <summary>Um tópico no mapa, com os conceitos já registrados.</summary>
public sealed record TopicoDoMapa(int Id, string Nome, int Prioridade, DateTime? EstudadoEm,
    IReadOnlyList<ConceitoDoMapa> Conceitos);

/// <summary>Um módulo no mapa, com a contagem de conceitos por situação.</summary>
public sealed record ModuloDoMapa(int Id, string Nome, int Ordem, bool EmFoco, int Domina, int Parcial, int NaoPegou,
    IReadOnlyList<TopicoDoMapa> Topicos);

/// <summary>Conceito com revisão vencida.</summary>
public sealed record RevisaoDoDia(string Modulo, string Topico, string Conceito, SituacaoConceito Situacao,
    string Entendeu, string Faltou, DateOnly RevisarEm);

/// <summary>Próximo tópico da trilha.</summary>
public sealed record ProximoTopico(int Id, string Modulo, string Topico, int Prioridade);

/// <summary>O que estudar hoje.</summary>
/// <param name="Revisoes">As mais atrasadas, até <see cref="MapaService.MaxRevisoesPorDia"/>.</param>
/// <param name="TotalRevisoesPendentes">Todas as vencidas, inclusive as que não couberam.</param>
/// <param name="Proximo">Próximo da trilha, null quando ela acabou.</param>
/// <param name="ProximoIa">Próximo do módulo paralelo, null quando ele acabou ou já é o foco.</param>
public sealed record EstudoDoDia(IReadOnlyList<RevisaoDoDia> Revisoes, int TotalRevisoesPendentes,
    ProximoTopico? Proximo, ProximoTopico? ProximoIa);

/// <summary>Dados de um registro de estudo.</summary>
/// <param name="Topico">Nome do tópico ou, se ele existir em mais de um módulo, "Módulo / Tópico".</param>
/// <param name="Resposta">O que o aluno respondeu. Obrigatória: "entendi" não é prova.</param>
/// <param name="TopicoConcluido">Se o tópico inteiro foi concluído. Registrar conceito sozinho não conclui.</param>
public sealed record NovoRegistro(string Topico, string Conceito, ResultadoEstudo Resultado, string Resposta,
    string Entendeu, string Faltou, bool TopicoConcluido = false);

/// <summary>A aula em andamento e se ela já vinha aberta de antes (ficou sem fechar).</summary>
public sealed record AberturaDeAula(Aula Aula, bool JaEstavaAberta);

/// <summary>Mapa do conhecimento: o que o player sabe de cada conceito, o que revisar e o que vem a seguir.</summary>
public interface IMapaService
{
    /// <summary>Mapa inteiro ou só de um tópico. Falha se o tópico pedido não existir.</summary>
    Task<Resultado<IReadOnlyList<ModuloDoMapa>>> VerMapaAsync(string? topico = null, CancellationToken ct = default);

    Task<EstudoDoDia> OQueEstudarHojeAsync(CancellationToken ct = default);

    /// <summary>Registra o resultado de um conceito na aula aberta e agenda a revisão.</summary>
    Task<Resultado<Conceito>> RegistrarAsync(NovoRegistro dados, CancellationToken ct = default);

    /// <summary>Cria um tópico no fim do módulo.</summary>
    Task<Resultado<Topico>> AcrescentarTopicoAsync(string modulo, string nome,
        int prioridade = MapaService.PrioridadePadrao, CancellationToken ct = default);

    /// <summary>Põe um módulo na frente dos outros; null tira o foco.</summary>
    Task<Resultado> DefinirFocoAsync(string? modulo, CancellationToken ct = default);

    /// <summary>Abre uma aula ou devolve a que ficou aberta.</summary>
    /// <param name="ultimoDiario">Número do último diário em <c>.md</c>; a contagem continua dele.</param>
    Task<AberturaDeAula> AbrirAulaAsync(int ultimoDiario = 0, CancellationToken ct = default);

    /// <summary>Encerra a aula aberta.</summary>
    Task<Resultado<Aula>> EncerrarAulaAsync(CancellationToken ct = default);
}

public sealed class MapaService : IMapaService
{
    /// <summary>Teto diário: voltar de uma pausa não pode virar uma fila enorme.</summary>
    public const int MaxRevisoesPorDia = 3;

    public const int PrioridadePadrao = 2;

    private readonly AppDbContext _db;
    private readonly IRelogio _relogio;
    private readonly IUsuarioAtual _usuario;

    public MapaService(AppDbContext db, IRelogio relogio, IUsuarioAtual usuario)
    {
        _db = db;
        _relogio = relogio;
        _usuario = usuario;
    }

    /// <summary>Tópicos que ainda fazem parte da trilha do usuário.</summary>
    private IQueryable<Topico> TopicosAtivos => _db.Topicos.Where(t => !t.Arquivado && !t.Modulo.Arquivado);

    public async Task<Resultado<IReadOnlyList<ModuloDoMapa>>> VerMapaAsync(string? topico = null,
        CancellationToken ct = default)
    {
        var topicos = await TopicosAtivos.AsNoTracking().Include(t => t.Modulo).ToListAsync(ct);
        if (!string.IsNullOrWhiteSpace(topico))
        {
            var achado = AcharTopico(topicos, topico);
            if (achado.Valor is not { } escolhido)
                return Resultado.Falha<IReadOnlyList<ModuloDoMapa>>(achado.Erro!);
            topicos = [escolhido];
        }

        var playerId = await _usuario.ObterPlayerIdAsync(ct);
        var conceitos = (await _db.Conceitos.AsNoTracking().Where(c => c.PlayerId == playerId).ToListAsync(ct))
            .ToLookup(c => c.TopicoId);

        IReadOnlyList<ModuloDoMapa> mapa = topicos
            .GroupBy(t => t.ModuloId)
            .OrderBy(g => g.First().Modulo.Ordem).ThenBy(g => g.Key)
            .Select(g =>
            {
                var modulo = g.First().Modulo;
                var situacoes = g.SelectMany(t => conceitos[t.Id]).Select(c => c.Situacao).ToList();
                return new ModuloDoMapa(modulo.Id, modulo.Nome, modulo.Ordem, modulo.EmFoco,
                    situacoes.Count(s => s == SituacaoConceito.Domina),
                    situacoes.Count(s => s == SituacaoConceito.Parcial),
                    situacoes.Count(s => s == SituacaoConceito.NaoPegou),
                    g.OrderBy(t => t.Ordem).ThenBy(t => t.Id)
                        .Select(t => new TopicoDoMapa(t.Id, t.Nome, t.Prioridade, t.EstudadoEm,
                            conceitos[t.Id].OrderBy(c => c.Id)
                                .Select(c => new ConceitoDoMapa(c.Id, c.Nome, c.Situacao, c.Entendeu, c.Faltou, c.RevisarEm))
                                .ToList()))
                        .ToList());
            })
            .ToList();
        return Resultado.Ok(mapa);
    }

    public async Task<EstudoDoDia> OQueEstudarHojeAsync(CancellationToken ct = default)
    {
        var playerId = await _usuario.ObterPlayerIdAsync(ct);
        var hoje = _relogio.Hoje;

        var vencidas = _db.Conceitos.Where(c => c.PlayerId == playerId && c.RevisarEm <= hoje
            && !c.Topico!.Arquivado && !c.Topico.Modulo.Arquivado);
        var total = await vencidas.CountAsync(ct);
        var revisoes = await vencidas
            .OrderBy(c => c.RevisarEm).ThenBy(c => c.Id)
            .Take(MaxRevisoesPorDia)
            .Select(c => new RevisaoDoDia(c.Topico!.Modulo.Nome, c.Topico.Nome, c.Nome, c.Situacao,
                c.Entendeu, c.Faltou, c.RevisarEm!.Value))
            .ToListAsync(ct);

        // O próximo é sempre o primeiro não concluído: um desvio não muda o caminho.
        var pendentes = TopicosAtivos.Where(t => t.EstudadoEm == null);
        var proximo = await PrimeiroAsync(
            pendentes.Where(t => t.Modulo.EmFoco || t.Modulo.Nome != TrilhaSenior.ModuloParalelo), ct);
        var proximoIa = await PrimeiroAsync(
            pendentes.Where(t => !t.Modulo.EmFoco && t.Modulo.Nome == TrilhaSenior.ModuloParalelo), ct);

        return new EstudoDoDia(revisoes, total, proximo, proximoIa);
    }

    private static Task<ProximoTopico?> PrimeiroAsync(IQueryable<Topico> topicos, CancellationToken ct) =>
        topicos
            .OrderByDescending(t => t.Modulo.EmFoco)
            .ThenBy(t => t.Prioridade).ThenBy(t => t.Modulo.Ordem).ThenBy(t => t.Ordem).ThenBy(t => t.Id)
            .Select(t => new ProximoTopico(t.Id, t.Modulo.Nome, t.Nome, t.Prioridade))
            .FirstOrDefaultAsync(ct);

    public async Task<Resultado<Conceito>> RegistrarAsync(NovoRegistro dados, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(dados.Conceito))
            return Resultado.Falha<Conceito>("Conceito é obrigatório.");
        if (string.IsNullOrWhiteSpace(dados.Resposta))
            return Resultado.Falha<Conceito>("Resposta é obrigatória: registre o que ele respondeu, \"entendi\" não é prova.");
        if (!Enum.IsDefined(dados.Resultado))
            return Resultado.Falha<Conceito>("Resultado inválido.");

        var achado = AcharTopico(await TopicosAtivos.Include(t => t.Modulo).ToListAsync(ct), dados.Topico);
        if (achado.Valor is not { } topico)
            return Resultado.Falha<Conceito>(achado.Erro!);

        var playerId = await _usuario.ObterPlayerIdAsync(ct);
        var aula = await AulaAbertaAsync(playerId, ct);
        if (aula is null)
            return Resultado.Falha<Conceito>("Nenhuma aula aberta. Abra uma aula antes de registrar.");

        var normalizado = Conceito.Normalizar(dados.Conceito);
        var conceito = await _db.Conceitos.FirstOrDefaultAsync(
            c => c.PlayerId == playerId && c.TopicoId == topico.Id && c.NomeNormalizado == normalizado, ct);
        if (conceito is null)
        {
            conceito = new Conceito
            {
                PlayerId = playerId,
                TopicoId = topico.Id,
                Nome = dados.Conceito.Trim(),
                NomeNormalizado = normalizado,
            };
            _db.Conceitos.Add(conceito);
        }

        var agora = _relogio.Agora;
        var estado = PoliticaDominio.Avaliar(dados.Resultado, conceito.PrimeiroAcertoEm, _relogio.Hoje);
        conceito.Situacao = estado.Situacao;
        conceito.RevisarEm = estado.RevisarEm;
        conceito.PrimeiroAcertoEm = estado.PrimeiroAcertoEm;
        conceito.Entendeu = dados.Entendeu?.Trim() ?? string.Empty;
        conceito.Faltou = dados.Faltou?.Trim() ?? string.Empty;
        conceito.AtualizadoEm = agora;
        conceito.Registros.Add(new RegistroEstudo
        {
            AulaId = aula.Id,
            Data = agora,
            Resultado = dados.Resultado,
            Resposta = dados.Resposta.Trim(),
            Entendeu = conceito.Entendeu,
            Faltou = conceito.Faltou,
        });

        if (dados.TopicoConcluido)
            topico.EstudadoEm ??= agora;

        await _db.SaveChangesAsync(ct);
        return Resultado.Ok(conceito);
    }

    public async Task<Resultado<Topico>> AcrescentarTopicoAsync(string modulo, string nome,
        int prioridade = PrioridadePadrao, CancellationToken ct = default)
    {
        var achado = await AcharModuloAsync(modulo, ct);
        if (achado.Valor is not { } alvo)
            return Resultado.Falha<Topico>(achado.Erro!);

        // Mesma regra de criação da tela. Instanciado aqui para o MCP só precisar registrar o IMapaService.
        return await new TopicoService(_db).CriarAsync(alvo.Id, new DadosTopico(nome, prioridade), ct);
    }

    public async Task<Resultado> DefinirFocoAsync(string? modulo, CancellationToken ct = default)
    {
        Modulo? alvo = null;
        if (modulo is not null)
        {
            var achado = await AcharModuloAsync(modulo, ct);
            if (!achado.Sucesso) return achado;
            alvo = achado.Valor;
        }

        foreach (var atual in await _db.Modulos.Where(m => m.EmFoco).ToListAsync(ct))
            atual.EmFoco = false;
        if (alvo is not null)
            alvo.EmFoco = true;

        await _db.SaveChangesAsync(ct);
        return Resultado.Ok();
    }

    public async Task<AberturaDeAula> AbrirAulaAsync(int ultimoDiario = 0, CancellationToken ct = default)
    {
        var playerId = await _usuario.ObterPlayerIdAsync(ct);
        if (await AulaAbertaAsync(playerId, ct) is { } aberta)
            return new AberturaDeAula(aberta, JaEstavaAberta: true);

        var ultima = await _db.Aulas.Where(a => a.PlayerId == playerId).MaxAsync(a => (int?)a.Numero, ct) ?? 0;
        var aula = new Aula
        {
            PlayerId = playerId,
            Numero = Math.Max(ultima, ultimoDiario) + 1,
            AbertaEm = _relogio.Agora,
        };
        _db.Aulas.Add(aula);
        await _db.SaveChangesAsync(ct);
        return new AberturaDeAula(aula, JaEstavaAberta: false);
    }

    public async Task<Resultado<Aula>> EncerrarAulaAsync(CancellationToken ct = default)
    {
        var aula = await AulaAbertaAsync(await _usuario.ObterPlayerIdAsync(ct), ct);
        if (aula is null)
            return Resultado.Falha<Aula>("Nenhuma aula aberta.");

        aula.EncerradaEm = _relogio.Agora;
        await _db.SaveChangesAsync(ct);
        return Resultado.Ok(aula);
    }

    private Task<Aula?> AulaAbertaAsync(int playerId, CancellationToken ct) =>
        _db.Aulas.FirstOrDefaultAsync(a => a.PlayerId == playerId && a.EncerradaEm == null, ct);

    private async Task<Resultado<Modulo>> AcharModuloAsync(string nome, CancellationToken ct)
    {
        var modulos = await _db.Modulos.Where(m => !m.Arquivado).OrderBy(m => m.Ordem).ToListAsync(ct);
        return modulos.FirstOrDefault(m => MesmoNome(m.Nome, nome)) is { } modulo
            ? Resultado.Ok(modulo)
            : Resultado.Falha<Modulo>($"Módulo \"{nome}\" não encontrado. Módulos: {string.Join("; ", modulos.Select(m => m.Nome))}.");
    }

    private static Resultado<Topico> AcharTopico(IReadOnlyList<Topico> topicos, string nome)
    {
        var achados = topicos
            .Where(t => MesmoNome(t.Nome, nome) || MesmoNome(NomeCompleto(t), nome))
            .ToList();
        return achados.Count switch
        {
            1 => Resultado.Ok(achados[0]),
            0 => Resultado.Falha<Topico>(NaoEncontrado(topicos, nome)),
            _ => Resultado.Falha<Topico>(
                $"Há mais de um tópico \"{nome}\". Use um destes: {string.Join("; ", achados.Select(NomeCompleto))}."),
        };
    }

    private static string NaoEncontrado(IReadOnlyList<Topico> topicos, string nome)
    {
        var parecidos = NomesParecidos.Buscar(nome, topicos.Select(t => t.Nome));
        return $"Tópico \"{nome}\" não encontrado. " + (parecidos.Count == 0
            ? "Veja os nomes no mapa."
            : $"Parecidos: {string.Join("; ", parecidos)}.");
    }

    private static string NomeCompleto(Topico t) => $"{t.Modulo.Nome} / {t.Nome}";

    private static bool MesmoNome(string a, string? b) =>
        string.Equals(a, b?.Trim(), StringComparison.OrdinalIgnoreCase);
}
