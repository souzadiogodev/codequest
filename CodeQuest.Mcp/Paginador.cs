namespace CodeQuest.Mcp;

/// <summary>Divide texto longo em páginas, cortando em fim de linha para não partir frase nem código.</summary>
public static class Paginador
{
    public const int TamanhoDaPagina = 20_000;

    /// <summary>Juntar as páginas devolve o texto original. Texto vazio tem uma página vazia.</summary>
    public static IReadOnlyList<string> Dividir(string texto, int tamanho = TamanhoDaPagina)
    {
        var paginas = new List<string>();
        var inicio = 0;
        while (texto.Length - inicio > tamanho)
        {
            // Só recua até a metade: uma linha enorme é cortada no limite em vez de gerar página minúscula.
            var quebra = texto.LastIndexOf('\n', inicio + tamanho - 1, tamanho / 2);
            var fim = quebra >= 0 ? quebra + 1 : inicio + tamanho;
            if (quebra < 0 && char.IsHighSurrogate(texto[fim - 1])) fim--; // não separa um emoji ao meio
            paginas.Add(texto[inicio..fim]);
            inicio = fim;
        }
        paginas.Add(texto[inicio..]);
        return paginas;
    }
}
