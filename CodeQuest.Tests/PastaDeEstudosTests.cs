using CodeQuest.Mcp;
using Xunit;

namespace CodeQuest.Tests;

public sealed class PastaDeEstudosTests : IDisposable
{
    private readonly string _raiz = Directory.CreateTempSubdirectory("codequest-estudos-").FullName;
    private readonly PastaDeEstudos _pasta;

    public PastaDeEstudosTests()
    {
        _pasta = new PastaDeEstudos(_raiz);
        File.WriteAllText(Caminho("ficha.md"), "antiga");
        Directory.CreateDirectory(Caminho("diarios"));
    }

    public void Dispose() => Directory.Delete(_raiz, recursive: true);

    private string Caminho(string relativo) => Path.Combine(_raiz, relativo);

    private string[] Arquivos() =>
        Directory.GetFiles(_raiz, "*", SearchOption.AllDirectories).Select(a => Path.GetFileName(a)!).Order().ToArray();

    [Theory]
    [InlineData("../fora.md")]
    [InlineData("diarios/../../fora.md")]
    [InlineData("")] // a própria pasta não é arquivo
    public void Resolver_ForaDaPasta_ERecusado(string relativo) =>
        Assert.Throws<UnauthorizedAccessException>(() => _pasta.Resolver(relativo));

    [Fact]
    public void Resolver_AbsolutoOuPastaIrmaComMesmoPrefixo_ERecusado()
    {
        Assert.Throws<UnauthorizedAccessException>(() => _pasta.Resolver(Path.Combine(Path.GetTempPath(), "x.md")));
        Assert.Throws<UnauthorizedAccessException>(() => _pasta.Resolver($"../{Path.GetFileName(_raiz)}-outra/x.md"));
    }

    [Fact]
    public void UltimoDiario_EOMaiorNumero_IgnorandoOutrosArquivos()
    {
        Assert.Null(_pasta.UltimoDiario());
        foreach (var nome in new[] { "aula-009.md", "aula-010.md", "aula-099.md.tmp", "resumo.md" })
            File.WriteAllText(Caminho($"diarios/{nome}"), nome);

        Assert.Equal(new Diario(10, "aula-010.md"), _pasta.UltimoDiario());
    }

    [Fact]
    public void Fechamento_Confirmado_GravaSemDeixarTemporario()
    {
        using (var f = _pasta.GravarFechamento(3, "diário", "nova")) f.Confirmar();

        Assert.Equal("diário", File.ReadAllText(Caminho("diarios/aula-003.md")));
        Assert.Equal("nova", File.ReadAllText(Caminho("ficha.md")));
        Assert.Equal("antiga", File.ReadAllText(Caminho("fichas/aula-003.md")));
        Assert.Equal(["aula-003.md", "aula-003.md", "ficha.md"], Arquivos());
    }

    [Fact]
    public void FichaAnterior_RepetirOFechamentoNaoPerdeAOriginal()
    {
        void Fechar(string ficha) { using var f = _pasta.GravarFechamento(3, "diário", ficha); f.Confirmar(); }

        Fechar("nova");
        Fechar("nova"); // mesma chamada repetida
        Assert.Equal("antiga", File.ReadAllText(Caminho("fichas/aula-003.md")));
        Assert.Single(Directory.GetFiles(Caminho("fichas")));

        Fechar("outra"); // repetida com outro texto: a intermediária também fica
        Assert.Equal("antiga", File.ReadAllText(Caminho("fichas/aula-003.md")));
        Assert.Equal("nova", File.ReadAllText(Caminho("fichas/aula-003.anterior.md")));
        Assert.Equal("outra", File.ReadAllText(Caminho("ficha.md")));
    }

    [Fact]
    public void Fechamento_SemFichaAinda_GravaSemGuardar()
    {
        File.Delete(Caminho("ficha.md"));

        using (var f = _pasta.GravarFechamento(1, "diário", "primeira")) f.Confirmar();

        Assert.Equal(["aula-001.md", "ficha.md"], Arquivos());
    }

    [Fact]
    public void Fechamento_NaoConfirmado_VoltaAoQueEra()
    {
        _pasta.GravarFechamento(3, "diário", "nova").Dispose();

        Assert.Equal("antiga", File.ReadAllText(Caminho("ficha.md")));
        Assert.Equal(["ficha.md"], Arquivos());
    }

    [Fact]
    public void Diario_AbertoECompletado_FechadoViraCopia()
    {
        File.WriteAllText(Caminho("diarios/aula-001.md"), "# Aula 001\r\nSituação: aberta\r\nTema:");
        File.WriteAllText(Caminho("diarios/aula-002.md"), "# Aula 002\nSituação: fechada\n");

        foreach (var (numero, texto) in new[] { (1, "completo"), (2, "outro"), (2, "outro"), (2, "terceiro") })
            using (var f = _pasta.GravarFechamento(numero, texto, "nova")) f.Confirmar();

        Assert.Equal("completo", File.ReadAllText(Caminho("diarios/aula-001.md")));
        Assert.Equal("terceiro", File.ReadAllText(Caminho("diarios/aula-002.md")));
        Assert.Equal("# Aula 002\nSituação: fechada\n", File.ReadAllText(Caminho("diarios/aula-002.anterior.md")));
        Assert.Equal("outro", File.ReadAllText(Caminho("diarios/aula-002.anterior-2.md")));
        Assert.Equal(5, Directory.GetFiles(_raiz).Length + Directory.GetFiles(Caminho("diarios")).Length); // repetir o mesmo texto não criou cópia
        Assert.Equal(2, _pasta.UltimoDiario()!.Numero);
    }

    [Fact]
    public void Fechamento_NaoConfirmadoSobreDiarioFechado_TiraACopia()
    {
        File.WriteAllText(Caminho("diarios/aula-002.md"), "Situação: fechada");

        _pasta.GravarFechamento(2, "outro", "nova").Dispose();

        Assert.Equal("Situação: fechada", File.ReadAllText(Caminho("diarios/aula-002.md")));
        Assert.Equal(["aula-002.md", "ficha.md"], Arquivos());
    }
}
