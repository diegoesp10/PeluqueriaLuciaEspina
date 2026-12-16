using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Galeria;

namespace PeluqueriaLucia.Application.Galeria;

public interface IGaleriaRepositorio
{
    Task<TrabajoGaleria?> ObtenerAsync(int id, CancellationToken ct = default);

    Task<Pagina<TrabajoGaleria>> BuscarAsync(FiltroGaleria filtro, int pagina, int tamano, CancellationToken ct = default);

    Task<ResumenGaleria> ResumirAsync(CancellationToken ct = default);

    Task<IReadOnlyList<TrabajoGaleria>> DeClienteAsync(int clienteId, CancellationToken ct = default);

    /// <summary>
    /// Publicados, con consentimiento, nombre y alguna foto del resultado visible (con <paramref name="soloPasarela"/>,
    /// también un antes visible). Se proyecta en la base de datos para no leer nunca el cliente ni las notas.
    /// </summary>
    Task<Pagina<TrabajoPublico>> PublicosAsync(bool soloPasarela, int pagina, int tamano, CancellationToken ct = default);

    Task<bool> ExisteFotoAsync(Guid id, CancellationToken ct = default);

    /// <summary>La foto no está oculta y su trabajo sale en la galería pública.</summary>
    Task<bool> FotoPublicaAsync(Guid id, CancellationToken ct = default);

    void Agregar(TrabajoGaleria trabajo);

    /// <summary>Los ficheros los borra el servicio después de guardar.</summary>
    void Eliminar(TrabajoGaleria trabajo);
}

/// <summary>Carpeta privada: no se sirven como ficheros estáticos; nombres aleatorios que no dicen nada del cliente.</summary>
public interface IFotosGaleria
{
    /// <summary>Por foto. Las del móvil pesan 2–6 MB; el envío entero tiene su propio tope (Cloudflare corta a 100 MB).</summary>
    public const long TamanoMaximo = 10 * 1024 * 1024;

    /// <summary>Comprueba que sea una foto de verdad, la endereza, le quita los metadatos (GPS…) y guarda sus tamaños.</summary>
    Task<Resultado<FotoGuardada>> GuardarAsync(Stream contenido, CancellationToken ct = default);

    string? RutaFisica(Guid id, TamanoFoto tamano);

    void Eliminar(Guid id);
}

/// <summary>Id es el nombre del fichero; Ancho y Alto, las medidas de la versión grande.</summary>
public sealed record FotoGuardada(Guid Id, int Ancho, int Alto);
