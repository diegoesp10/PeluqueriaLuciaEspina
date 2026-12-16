using PeluqueriaLucia.Domain.Gastos;
using PeluqueriaLucia.Domain.Visitas;
using PeluqueriaLucia.Application.Comun;

namespace PeluqueriaLucia.Application.Abstracciones;

public sealed record ArchivoImagen(Stream Contenido, string NombreOriginal, long Tamano);

public interface IFotosSorteos
{
    public const long TamanoMaximo = 5 * 1024 * 1024;
    Task<Resultado<Guid>> GuardarAsync(Stream contenido, CancellationToken ct);
    string? RutaFisica(Guid id);
    void Eliminar(Guid id);
}

public interface IAlmacenImagenes
{
    Task<string> GuardarAsync(Stream contenido, string extension, CancellationToken ct = default);

    void Eliminar(string? rutaPublica);
}

public sealed record ArchivoGenerado(byte[] Contenido, string TipoContenido, string NombreArchivo);

public interface IExportadorVisitas
{
    ArchivoGenerado Exportar(IReadOnlyList<Visita> visitas, IReadOnlyList<Gasto> gastos, string descripcionPeriodo);
}
