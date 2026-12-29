using CodeQuest.Data;
using CodeQuest.Mcp;
using Xunit;

namespace CodeQuest.Tests;

public class MaterialDeAulaTests
{
    [Fact]
    public void Achar_AceitaTodoMaterialDaTrilha_ComPdfVirandoTxt()
    {
        foreach (var nome in TrilhaSenior.Modulos.SelectMany(m => m.Material))
            Assert.Equal(nome.Replace(".pdf", ".txt"), MaterialDeAula.Achar(nome));
        Assert.Equal("PANET.AulaPratica1.md", MaterialDeAula.Achar(" panet.aulapratica1.MD "));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ficha.md")]
    [InlineData("../ficha.md")]
    [InlineData("material/PANET.AulaPratica1.md")]
    [InlineData("./PANET.AulaPratica1.md")]
    [InlineData("..\\material\\PANET.AulaPratica1.md")]
    [InlineData("PANET.AulaPratica1.md/../../ficha.md")]
    [InlineData("C:\\Windows\\win.ini")]
    [InlineData("PANET.AulaPratica1.txt")] // só .pdf vira .txt
    public void Achar_RecusaQualquerOutroCaminho(string pedido) => Assert.Null(MaterialDeAula.Achar(pedido));

    [Fact]
    public void DoModulo_SemMaterial_DevolveVazio()
    {
        Assert.Equal(["PANET.AulaPratica1.md", "PANET.AulaPratica2.md"], MaterialDeAula.DoModulo("Revisão dos fundamentos"));
        Assert.Empty(MaterialDeAula.DoModulo("System design"));
        Assert.Empty(MaterialDeAula.DoModulo("não existe"));
    }

    [Theory]
    [InlineData("", 1)]
    [InlineData("0123456789", 1)] // limite exato
    [InlineData("0123456789a", 2)] // sem quebra de linha: corta no limite
    [InlineData("0123456\n89abc", 2)]
    [InlineData("a\n23456789bcd", 2)] // quebra cedo demais não vira página minúscula
    [InlineData("012345678😀abc", 2)]
    public void Paginador_JuntarAsPaginasDevolveOOriginal(string texto, int esperadas)
    {
        var paginas = Paginador.Dividir(texto, tamanho: 10);

        Assert.Equal(esperadas, paginas.Count);
        Assert.Equal(texto, string.Concat(paginas));
        Assert.All(paginas, p => Assert.True(p.Length <= 10 && (p.Length == 0 || !char.IsHighSurrogate(p[^1]))));
    }

    [Fact]
    public void Paginador_CortaNoFimDaLinha() =>
        Assert.Equal(["0123456\n", "89abc"], Paginador.Dividir("0123456\n89abc", tamanho: 10));
}
