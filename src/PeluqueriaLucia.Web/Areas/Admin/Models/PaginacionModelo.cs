namespace PeluqueriaLucia.Web.Areas.Admin.Models;

public sealed record PaginacionModelo(int Numero, int TotalPaginas, int TotalElementos, Func<int, string> Enlace);
