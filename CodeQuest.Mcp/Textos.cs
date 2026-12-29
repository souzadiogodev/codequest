using System.Text;
using CodeQuest.Common;
using CodeQuest.Models;
using CodeQuest.Services;

namespace CodeQuest.Mcp;

/// <summary>Respostas em Markdown curto: mais legível para o modelo do que JSON com texto escapado.</summary>
internal static class Textos
{
    public static string Situacao(SituacaoConceito situacao) => situacao switch
    {
        SituacaoConceito.NaoPegou => "não pegou",
        SituacaoConceito.Parcial => "parcial",
        SituacaoConceito.Domina => "domina",
        _ => situacao.ToString(),
    };

    public static string Mapa(IReadOnlyList<ModuloDoMapa> modulos)
    {
        var sb = new StringBuilder();
        foreach (var m in modulos)
        {
            sb.AppendLine($"## {m.Nome}{(m.EmFoco ? " (em foco)" : "")}: domina {m.Domina}, parcial {m.Parcial}, não pegou {m.NaoPegou}");
            if (MaterialDeAula.DoModulo(m.Nome) is { Count: > 0 } material)
                sb.AppendLine($"Material: {string.Join("; ", material)}");
            foreach (var t in m.Topicos)
            {
                sb.Append($"- {t.Nome} (prioridade {t.Prioridade}");
                sb.AppendLine(t.EstudadoEm is { } em ? $", concluído em {FusoHorario.DiaDe(em):yyyy-MM-dd})" : ")");
                foreach (var c in t.Conceitos)
                    sb.AppendLine($"  - {c.Nome}: {Situacao(c.Situacao)}, revisar em {c.RevisarEm:yyyy-MM-dd}. {Detalhe(c.Entendeu, c.Faltou)}");
            }
        }
        return sb.Length == 0 ? "A trilha está vazia. Suba a API do CodeQuest uma vez para criá-la." : sb.ToString();
    }

    public static string Inicio(AberturaDeAula abertura, EstudoDoDia hoje, string professor, string ficha, Diario? diario)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"# Aula {abertura.Aula.Numero}");
        if (abertura.JaEstavaAberta)
            sb.AppendLine($"ATENÇÃO: esta aula já estava aberta desde {FusoHorario.DiaDe(abertura.Aula.AbertaEm):yyyy-MM-dd}, sem fechar. " +
                "Se for a mesma conversa ou o mesmo dia, continue. Se não, recupere com ele o que faltou em poucas perguntas, " +
                "feche com `encerrar_aula` e chame `iniciar_aula` de novo.");

        sb.AppendLine().AppendLine($"## Revisar hoje ({hoje.Revisoes.Count} de {hoje.TotalRevisoesPendentes} pendentes)");
        foreach (var r in hoje.Revisoes)
            sb.AppendLine($"- {r.Conceito} ({r.Modulo} / {r.Topico}): {Situacao(r.Situacao)}, vencida em {r.RevisarEm:yyyy-MM-dd}. {Detalhe(r.Entendeu, r.Faltou)}");
        if (hoje.Revisoes.Count == 0) sb.AppendLine("Nada vencido.");

        sb.AppendLine().AppendLine("## Trilha").AppendLine(Proximo(hoje));

        sb.AppendLine().AppendLine("## Material de aula por módulo (ler com `ler_material`)");
        foreach (var (modulo, arquivos) in MaterialDeAula.PorModulo)
            sb.AppendLine($"- {modulo}: {string.Join("; ", arquivos)}");

        Secao(sb, "Roteiro do professor (professor.md)", professor);
        Secao(sb, "Ficha do aluno (ficha.md)", ficha);
        Secao(sb, diario is null ? "Último diário" : $"Último diário (aula {diario.Numero})", diario?.Texto ?? "Nenhum: é a primeira aula.");
        return sb.ToString();
    }

    public static string PaginaDeMaterial(string arquivo, int pagina, IReadOnlyList<string> paginas)
    {
        var continua = pagina < paginas.Count ? $" Continua na página {pagina + 1}." : string.Empty;
        return $"{arquivo}, página {pagina} de {paginas.Count}.{continua}\n\n{paginas[pagina - 1]}";
    }

    public static string Proximo(EstudoDoDia hoje)
    {
        var proximo = $"Próximo: {Descrever(hoje.Proximo) ?? "nenhum, a trilha acabou"}.";
        return hoje.ProximoIa is null ? proximo : $"{proximo} Próximo de IA (uma aula por semana): {Descrever(hoje.ProximoIa)}.";
    }

    private static string? Descrever(ProximoTopico? t) => t is null ? null : $"{t.Topico} ({t.Modulo}, prioridade {t.Prioridade})";

    private static string Detalhe(string entendeu, string faltou) => string.Join(" ",
        new[] { ("Entendeu", entendeu), ("Faltou", faltou) }
            .Where(p => p.Item2.Length > 0)
            .Select(p => $"{p.Item1}: {p.Item2}"));

    private static void Secao(StringBuilder sb, string titulo, string texto) =>
        sb.AppendLine().AppendLine($"<<< {titulo} >>>").AppendLine(texto.Trim()).AppendLine($"<<< fim: {titulo} >>>");
}
