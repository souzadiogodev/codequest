using System.ComponentModel;
using System.Text.Json.Serialization;
using CodeQuest.Common;
using CodeQuest.Data;
using CodeQuest.Models;
using CodeQuest.Services;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace CodeQuest.Mcp;

[JsonConverter(typeof(JsonStringEnumConverter<AcaoNaTrilha>))]
public enum AcaoNaTrilha
{
    [JsonStringEnumMemberName("acrescentar")] Acrescentar,
    [JsonStringEnumMemberName("focar")] Focar,
    [JsonStringEnumMemberName("tirar_foco")] TirarFoco,
}

/// <summary>As ferramentas que o Claude enxerga. As descrições dizem QUANDO usar cada uma.</summary>
[McpServerToolType]
public sealed class FerramentasDeEstudo(
    ExecutorDeFerramenta executor, IMapaService mapa, AppDbContext db, PastaDeEstudos pasta)
{
    [McpServerTool(Name = "ver_mapa", Title = "Ver mapa", ReadOnly = true, OpenWorld = false)]
    [Description("Mostra a trilha com o que o aluno já sabe de cada conceito: situação, o que entendeu, o que faltou e quando revisar. " +
        "Use antes de ensinar um assunto, para partir do que ele já mostrou, ou quando ele perguntar como está. " +
        "Para começar uma aula, use iniciar_aula.")]
    public Task<string> VerMapa(
        [Description("Nome do tópico, para ver só ele. Omita para ver o mapa inteiro.")] string? topico = null,
        CancellationToken ct = default) => executor.ExecutarAsync(async () =>
            Textos.Mapa(Exigir(await mapa.VerMapaAsync(topico, ct))), ct);

    [McpServerTool(Name = "iniciar_aula", Title = "Iniciar aula", Destructive = false, Idempotent = true, OpenWorld = false)]
    [Description("Abre a aula e devolve tudo para conduzi-la: roteiro do professor, ficha do aluno, último diário, revisões de hoje e o próximo tópico. " +
        "Use no começo de toda conversa de estudo (\"bora estudar\", \"vamos continuar\", uma dúvida da matéria), antes de ensinar. " +
        "Se a aula anterior ficou sem fechar, avisa e continua nela.")]
    public Task<string> IniciarAula(CancellationToken ct = default) => executor.ExecutarAsync(async () =>
    {
        // Lê os arquivos antes de abrir: se a pasta estiver errada, não sobra aula aberta à toa.
        var (professor, ficha, diario) = (pasta.LerProfessor(), pasta.LerFicha(), pasta.UltimoDiario());
        var abertura = await mapa.AbrirAulaAsync(diario?.Numero ?? 0, ct);
        return Textos.Inicio(abertura, await mapa.OQueEstudarHojeAsync(ct), professor, ficha, diario);
    }, ct);

    [McpServerTool(Name = "ler_material", Title = "Ler material", ReadOnly = true, OpenWorld = false)]
    [Description("Lê um arquivo de aula dos professores do aluno, em páginas de cerca de 20 mil caracteres. " +
        "Use antes de ensinar um tópico de módulo que tem material, para seguir o que ele viu em aula, e para pegar questões do guia de exame. " +
        "Os nomes aparecem em iniciar_aula e ver_mapa. Só para a conversa: não publique nem copie o conteúdo para outro lugar.")]
    public Task<string> LerMaterial(
        [Description("Nome exato do arquivo, como aparece em iniciar_aula. Sem pasta.")] string arquivo,
        [Description("Página, a partir de 1. A resposta diz quantas existem.")] int pagina = 1,
        CancellationToken ct = default) => executor.ExecutarAsync(() =>
    {
        var nome = MaterialDeAula.Achar(Obrigatorio(arquivo, "arquivo")) ?? throw new McpException(
            $"\"{arquivo}\" não é material da trilha. Disponíveis: {string.Join("; ", MaterialDeAula.PorModulo.SelectMany(m => m.Arquivos).Distinct())}.");
        var paginas = Paginador.Dividir(pasta.LerMaterial(nome));
        if (pagina < 1 || pagina > paginas.Count)
            throw new McpException($"{nome} tem {paginas.Count} página(s); a {pagina} não existe.");
        return Task.FromResult(Textos.PaginaDeMaterial(nome, pagina, paginas));
    }, ct);

    [McpServerTool(Name = "registrar_conceito", Title = "Registrar conceito", Destructive = false, OpenWorld = false)]
    [Description("Grava o que o aluno MOSTROU saber de um conceito e agenda a revisão. " +
        "Use logo que cada conceito termina, na aula ou na revisão, sem deixar para o fim. " +
        "Só registre depois que ele responder ou resolver algo: \"entendi\" não vale. Exige aula aberta.")]
    public Task<string> RegistrarConceito(
        [Description("Nome exato do tópico da trilha. Se existir em dois módulos, use \"Módulo / Tópico\".")] string topico,
        [Description("O conceito, menor que o tópico. Ex.: \"ROLLBACK dentro do CATCH\". Numa revisão, repita o nome que está no mapa.")] string conceito,
        [Description("NaoPegou: não conseguiu. ComAjuda: conseguiu com dica ou correção. Sozinho: conseguiu sem ajuda. Na dúvida, use o menor.")] ResultadoEstudo resultado,
        [Description("O que ele respondeu, com as palavras ou o código dele.")] string resposta,
        [Description("O que ele entendeu.")] string entendeu,
        [Description("O erro concreto, ex.: \"achou que ROLLBACK desfaz só o último comando\". Vazio se não faltou nada.")] string faltou,
        [Description("true só quando os conceitos principais do tópico já foram vistos: a trilha passa para o próximo.")] bool topicoConcluido = false,
        CancellationToken ct = default) => executor.ExecutarAsync(async () =>
    {
        var registrado = Exigir(await mapa.RegistrarAsync(
            new NovoRegistro(topico, conceito, resultado, resposta, entendeu, faltou, topicoConcluido), ct));
        return $"Registrado: \"{registrado.Nome}\" está como {Textos.Situacao(registrado.Situacao)}, revisar em {registrado.RevisarEm:yyyy-MM-dd}."
            + (topicoConcluido ? $" Tópico \"{topico}\" concluído." : string.Empty);
    }, ct);

    [McpServerTool(Name = "ajustar_trilha", Title = "Ajustar trilha", Destructive = false, OpenWorld = false)]
    [Description("Muda a trilha: acrescenta um tópico ou põe um módulo na frente dos outros. " +
        "Use só quando o aluno pedir ou concordar, confirmando antes o módulo e a prioridade. " +
        "Não existe pular tópico. Arquivar ou mudar prioridade é na tela \"Gerenciar tópicos\" do CodeQuest.")]
    public Task<string> AjustarTrilha(
        [Description("acrescentar: cria tópico no fim do módulo (exige modulo e topico). focar: o módulo vem primeiro até acabar (exige modulo). tirar_foco: volta à ordem normal.")] AcaoNaTrilha acao,
        [Description("Nome exato do módulo.")] string? modulo = null,
        [Description("Nome do tópico novo.")] string? topico = null,
        [Description("1 essencial, 2 importante, 3 depois. Padrão 2.")] int? prioridade = null,
        CancellationToken ct = default) => executor.ExecutarAsync(async () =>
    {
        switch (acao)
        {
            case AcaoNaTrilha.Acrescentar:
                var criado = Exigir(await mapa.AcrescentarTopicoAsync(Obrigatorio(modulo, "modulo"),
                    Obrigatorio(topico, "topico"), prioridade ?? MapaService.PrioridadePadrao, ct));
                return $"Tópico \"{criado.Nome}\" acrescentado no fim de \"{criado.Modulo.Nome}\", prioridade {criado.Prioridade}.";
            case AcaoNaTrilha.Focar:
                Exigir(await mapa.DefinirFocoAsync(Obrigatorio(modulo, "modulo"), ct));
                return $"Foco em \"{modulo}\". {Textos.Proximo(await mapa.OQueEstudarHojeAsync(ct))}";
            case AcaoNaTrilha.TirarFoco:
                Exigir(await mapa.DefinirFocoAsync(null, ct));
                return $"Sem foco. {Textos.Proximo(await mapa.OQueEstudarHojeAsync(ct))}";
            default:
                throw new McpException("Ação inválida.");
        }
    }, ct);

    [McpServerTool(Name = "encerrar_aula", Title = "Encerrar aula", OpenWorld = false)]
    [Description("Grava o diário da aula, substitui a ficha do aluno (a anterior fica guardada em fichas/) e fecha a aula. " +
        "Use quando ele se despedir ou disser \"fecha por hoje\", depois de registrar todos os conceitos. " +
        "Também serve para fechar uma aula anterior que ficou aberta.")]
    public Task<string> EncerrarAula(
        [Description("Diário completo da aula em Markdown, no modelo do roteiro, com \"Situação: fechada\".")] string diario,
        [Description("Ficha INTEIRA reescrita em Markdown, no máximo 1 página. Substitui a atual.")] string ficha,
        CancellationToken ct = default) => executor.ExecutarAsync(async () =>
    {
        Obrigatorio(diario, "diario");
        Obrigatorio(ficha, "ficha");

        // Falha até a gravação dos arquivos desfaz os dois lados.
        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        var aula = Exigir(await mapa.EncerrarAulaAsync(ct));
        using var arquivos = pasta.GravarFechamento(aula.Numero, diario, ficha);
        // Daqui em diante os arquivos valem: se o commit falhar, não dá para saber se o banco o aplicou,
        // e desfazer poderia perder o diário de uma aula fechada. Repetir a chamada é seguro.
        arquivos.Confirmar();
        try
        {
            await transacao.CommitAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            throw new McpException("Diário e ficha foram gravados, mas o banco não confirmou o fechamento da aula. " +
                "Chame `encerrar_aula` de novo com os mesmos textos; se a resposta for \"Nenhuma aula aberta\", ela já estava fechada.", ex);
        }
        return $"Aula {aula.Numero} fechada. Diário e ficha gravados."
            + (arquivos.Copia is null ? string.Empty : $" Já havia um diário fechado com esse número; ficou guardado em diarios/{arquivos.Copia}.");
    }, ct);

    private static T Exigir<T>(Resultado<T> resultado) where T : class
    {
        Exigir((Resultado)resultado);
        return resultado.Valor!;
    }

    private static void Exigir(Resultado resultado)
    {
        if (!resultado.Sucesso) throw new McpException(resultado.Erro!);
    }

    private static string Obrigatorio(string? valor, string nome) =>
        string.IsNullOrWhiteSpace(valor) ? throw new McpException($"Falta `{nome}`.") : valor;
}
