namespace PeluqueriaLucia.Application.Comun;

public sealed record Pagina<T>(IReadOnlyList<T> Elementos, int Numero, int Tamano, int TotalElementos)
{
    public int TotalPaginas => TotalElementos == 0 ? 1 : (int)Math.Ceiling(TotalElementos / (double)Tamano);

    public bool HayAnterior => Numero > 1;

    public bool HaySiguiente => Numero < TotalPaginas;

    public static int Normalizar(int numero) => Math.Max(1, numero);
}
