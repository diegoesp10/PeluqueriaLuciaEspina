using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Galeria;

namespace PeluqueriaLucia.Application.Galeria;

/// <summary>Trabajos de la galería guardados. En el panel se cargan con sus fotos, su cliente y su servicio.</summary>
public interface IGaleriaRepositorio
{
    Task<TrabajoGaleria?> ObtenerAsync(int id, CancellationToken ct = default);

    /// <summary>Trabajos del filtro, lo más reciente primero.</summary>
    Task<Pagina<TrabajoGaleria>> BuscarAsync(FiltroGaleria filtro, int pagina, int tamano, CancellationToken ct = default);

    Task<ResumenGaleria> ResumirAsync(CancellationToken ct = default);

    /// <summary>Histórico de un cliente: todos sus trabajos, lo más reciente primero.</summary>
    Task<IReadOnlyList<TrabajoGaleria>> DeClienteAsync(int clienteId, CancellationToken ct = default);

    /// <summary>
    /// Lo que enseña la web: trabajos publicados, con consentimiento, con nombre (título o servicio) y con alguna foto del
    /// resultado visible; con <paramref name="soloPasarela"/>, solo los que además tienen un antes visible. Se proyecta en la
    /// base de datos, así nunca se leen el cliente ni las notas.
    /// </summary>
    Task<Pagina<TrabajoPublico>> PublicosAsync(bool soloPasarela, int pagina, int tamano, CancellationToken ct = default);

    /// <summary>La foto existe en algún trabajo (para el panel).</summary>
    Task<bool> ExisteFotoAsync(Guid id, CancellationToken ct = default);

    /// <summary>La foto se puede enseñar en la web: no está oculta y su trabajo sale en la galería pública.</summary>
    Task<bool> FotoPublicaAsync(Guid id, CancellationToken ct = default);

    void Agregar(TrabajoGaleria trabajo);

    /// <summary>Borra el trabajo con sus fotos (los ficheros los borra el servicio después de guardar).</summary>
    void Eliminar(TrabajoGaleria trabajo);
}

/// <summary>
/// Almacén de las fotos de la galería, en una carpeta privada (no se sirven como ficheros estáticos). Cada foto se guarda
/// limpia (sin metadatos, derecha) en tres tamaños con un nombre aleatorio que no dice nada del cliente.
/// </summary>
public interface IFotosGaleria
{
    /// <summary>Por foto. Las del móvil pesan 2–6 MB; el envío entero tiene su propio tope (Cloudflare corta a 100 MB).</summary>
    public const long TamanoMaximo = 10 * 1024 * 1024;

    /// <summary>Comprueba que sea una foto de verdad, la endereza, le quita los metadatos (GPS…) y guarda sus tamaños.</summary>
    Task<Resultado<FotoGuardada>> GuardarAsync(Stream contenido, CancellationToken ct = default);

    /// <summary>Ruta del fichero, o <c>null</c> si no existe.</summary>
    string? RutaFisica(Guid id, TamanoFoto tamano);

    /// <summary>Borra todos sus tamaños. No falla si ya no están.</summary>
    void Eliminar(Guid id);
}

/// <summary>La foto guardada: su identificador (nombre del fichero) y las medidas de la versión grande.</summary>
public sealed record FotoGuardada(Guid Id, int Ancho, int Alto);
