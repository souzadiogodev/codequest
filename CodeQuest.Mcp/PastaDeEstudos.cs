using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace CodeQuest.Mcp;

/// <summary>Um diário de aula em <c>.md</c>.</summary>
public sealed record Diario(int Numero, string Texto);

/// <summary>
/// Arquivos do professor em <c>CODEQUEST_ESTUDOS_DIR</c>. Nada fora dessa pasta é lido ou gravado, e
/// a gravação vai para um temporário que troca de lugar com o original, para nunca deixar arquivo pela metade.
/// </summary>
public sealed partial class PastaDeEstudos(string raiz)
{
    private const string Ficha = "ficha.md";

    [GeneratedRegex(@"^aula-(\d+)\.md$", RegexOptions.IgnoreCase)]
    private static partial Regex NomeDeDiario { get; }

    [GeneratedRegex(@"^\s*Situação:\s*aberta\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline)]
    private static partial Regex SituacaoAberta { get; }

    public string LerProfessor() => Ler("professor.md");

    public string LerFicha() => Ler(Ficha);

    /// <param name="arquivo">Nome já conferido por <see cref="MaterialDeAula.Achar"/>.</param>
    public string LerMaterial(string arquivo) => Ler(Path.Combine("material", arquivo));

    public Diario? UltimoDiario()
    {
        var pasta = Resolver("diarios");
        if (!Directory.Exists(pasta)) return null;

        var ultimo = Directory.EnumerateFiles(pasta)
            .Select(a => (Arquivo: a, Nome: NomeDeDiario.Match(Path.GetFileName(a))))
            .Where(a => a.Nome.Success)
            .Select(a => (a.Arquivo, Numero: int.Parse(a.Nome.Groups[1].Value, CultureInfo.InvariantCulture)))
            .OrderByDescending(a => a.Numero)
            .FirstOrDefault();
        return ultimo.Arquivo is null ? null : new Diario(ultimo.Numero, File.ReadAllText(ultimo.Arquivo));
    }

    /// <summary>
    /// Grava o diário da aula e a ficha, guardando a ficha anterior em <c>fichas/aula-NNN.md</c>. Se <see cref="Fechamento.Confirmar"/> não for chamado, o
    /// descarte devolve tudo ao que era. Só chame com a aula aberta no banco. Se já houver um diário
    /// fechado com esse número, ele vira cópia (<c>aula-NNN.anterior.md</c>): recusar prenderia a aula aberta.
    /// </summary>
    public Fechamento GravarFechamento(int numero, string diario, string ficha)
    {
        var caminhoDiario = Resolver(Path.Combine("diarios", $"aula-{numero:D3}.md"));
        Directory.CreateDirectory(Path.GetDirectoryName(caminhoDiario)!);
        var copia = PrecisaDeCopia(caminhoDiario, diario) ? NomeLivreParaCopia(caminhoDiario) : null;
        var fichaGuardada = OndeGuardarFicha(numero, ficha);
        var fechamento = new Fechamento(copia,
            new[] { caminhoDiario, Resolver(Ficha), copia, fichaGuardada }.OfType<string>().ToArray());
        try
        {
            if (copia is not null) File.Copy(caminhoDiario, copia);
            if (fichaGuardada is not null) File.Copy(Resolver(Ficha), fichaGuardada);
            Trocar(caminhoDiario, diario);
            Trocar(Resolver(Ficha), ficha);
            return fechamento;
        }
        catch
        {
            fechamento.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Onde guardar a ficha atual, ou null se não precisa. Quando o fechamento é repetido, a atual já é a
    /// nova: a anterior de verdade está guardada e não pode ser sobrescrita.
    /// </summary>
    private string? OndeGuardarFicha(int numero, string nova)
    {
        if (!File.Exists(Resolver(Ficha))) return null;

        var caminho = Resolver(Path.Combine("fichas", $"aula-{numero:D3}.md"));
        Directory.CreateDirectory(Path.GetDirectoryName(caminho)!);
        if (!File.Exists(caminho)) return caminho;

        var atual = LerFicha();
        return atual == nova || atual == File.ReadAllText(caminho) ? null : NomeLivreParaCopia(caminho);
    }

    /// <summary>Diário aberto é rascunho desta aula, e texto igual é repetição da mesma chamada.</summary>
    private static bool PrecisaDeCopia(string caminho, string novo)
    {
        if (!File.Exists(caminho)) return false;
        var atual = File.ReadAllText(caminho);
        return atual != novo && !SituacaoAberta.IsMatch(atual);
    }

    private static string NomeLivreParaCopia(string caminho)
    {
        var nome = Path.ChangeExtension(caminho, ".anterior.md");
        for (var i = 2; File.Exists(nome); i++)
            nome = Path.ChangeExtension(caminho, $".anterior-{i}.md");
        return nome;
    }

    /// <summary>Caminho completo, recusando o que cair fora da pasta (<c>..</c> ou caminho absoluto).</summary>
    public string Resolver(string relativo)
    {
        var pasta = Path.TrimEndingDirectorySeparator(Path.GetFullPath(raiz));
        var completo = Path.GetFullPath(relativo, pasta);
        return completo.StartsWith(pasta + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            ? completo
            : throw new UnauthorizedAccessException($"\"{relativo}\" fica fora da pasta de estudos.");
    }

    private string Ler(string relativo)
    {
        var caminho = Resolver(relativo);
        return File.Exists(caminho)
            ? File.ReadAllText(caminho)
            : throw new FileNotFoundException($"{relativo} não encontrado em {raiz}. Confira {ConfiguracaoMcp.VariavelPasta}.");
    }

    private static void Trocar(string caminho, string texto)
    {
        var temporario = $"{caminho}.{Guid.NewGuid():N}.tmp";
        try
        {
            File.WriteAllText(temporario, texto, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(temporario, caminho, overwrite: true);
        }
        finally
        {
            File.Delete(temporario); // só ainda existe se a troca falhou
        }
    }

    /// <summary>Gravação que pode ser desfeita até ser confirmada.</summary>
    public sealed class Fechamento : IDisposable
    {
        private readonly List<(string Caminho, string? Antes)> _originais;
        private bool _confirmado;

        internal Fechamento(string? copia, string[] caminhos)
        {
            Copia = copia is null ? null : Path.GetFileName(copia);
            _originais = caminhos.Select(c => (c, File.Exists(c) ? File.ReadAllText(c) : null)).ToList();
        }

        /// <summary>Nome da cópia do diário que já estava fechado, null quando não havia.</summary>
        public string? Copia { get; }

        public void Confirmar() => _confirmado = true;

        public void Dispose()
        {
            if (_confirmado) return;
            foreach (var (caminho, antes) in _originais)
            {
                if (antes is null) File.Delete(caminho);
                else Trocar(caminho, antes);
            }
        }
    }
}
