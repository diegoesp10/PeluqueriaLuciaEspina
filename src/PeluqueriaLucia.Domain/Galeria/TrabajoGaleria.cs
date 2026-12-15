using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;

namespace PeluqueriaLucia.Domain.Galeria;

/// <summary>Lo que escribe el salón de un trabajo. Los textos públicos se leen en la web; la nota interna, solo en el panel.</summary>
/// <param name="Consentimiento">La persona de las fotos ha aceptado que se publiquen. Sin él, el trabajo nunca sale en la web.</param>
/// <param name="NotaConsentimiento">Cómo y cuándo lo dio (firmado en papel, por WhatsApp…), para tenerlo comprobado.</param>
public sealed record DatosTrabajo(
    int ClienteId,
    DateOnly Fecha,
    int? ServicioId,
    string? Titulo,
    string? TituloEn,
    string? Descripcion,
    string? DescripcionEn,
    string? NotaInterna,
    bool Consentimiento,
    string? NotaConsentimiento);

/// <summary>
/// Un trabajo del salón para la galería: las fotos de un servicio hecho a un cliente (antes, después y otras del resultado).
/// Siempre pertenece a un cliente, así su ficha guarda el histórico de lo que se ha hecho. La web solo enseña los trabajos
/// publicados, con consentimiento y con alguna foto del resultado visible, y nunca dice de quién son.
/// </summary>
public sealed class TrabajoGaleria
{
    public const int LongitudTitulo = 120;
    public const int LongitudDescripcion = 600;
    public const int LongitudNotaInterna = 1000;
    public const int LongitudNotaConsentimiento = 300;
    public const int MaximoFotos = 12;

    private static readonly DateOnly FechaMinima = new(2000, 1, 1);

    private readonly List<FotoGaleria> _fotos = [];

    private TrabajoGaleria()
    {
    }

    public int Id { get; private set; }

    public int ClienteId { get; private set; }

    public Cliente? Cliente { get; private set; }

    /// <summary>Servicio del catálogo que se hizo, si se elige. Si se borra del catálogo, el trabajo se queda sin él.</summary>
    public int? ServicioId { get; private set; }

    public Servicio? Servicio { get; private set; }

    /// <summary>Día en que se hizo el trabajo.</summary>
    public DateOnly Fecha { get; private set; }

    /// <summary>Nombre en la web («Balayage miel»). Sin él, la web enseña el nombre del servicio.</summary>
    public string? Titulo { get; private set; }

    public string? TituloEn { get; private set; }

    public string? Descripcion { get; private set; }

    public string? DescripcionEn { get; private set; }

    /// <summary>Solo para el panel: fórmula del color, productos usados… Nunca sale en la web.</summary>
    public string? NotaInterna { get; private set; }

    public bool Consentimiento { get; private set; }

    /// <summary>Cuándo se anotó el consentimiento vigente; null si no lo hay.</summary>
    public DateTime? ConsentimientoEn { get; private set; }

    public string? NotaConsentimiento { get; private set; }

    /// <summary>El salón ha decidido enseñarlo en la web. Solo se puede con consentimiento (también lo impide la base de datos).</summary>
    public bool Publicado { get; private set; }

    /// <summary>Última vez que se publicó.</summary>
    public DateTime? PublicadoEn { get; private set; }

    public DateTime CreadoEn { get; private set; }

    public DateTime ActualizadoEn { get; private set; }

    public IReadOnlyList<FotoGaleria> Fotos => _fotos;

    public IReadOnlyList<FotoGaleria> FotosEnOrden => [.. _fotos.OrderBy(f => f.Orden).ThenBy(f => f.SubidaEn)];

    /// <summary>La foto que representa al trabajo en el panel: la primera del resultado o, si no hay, la primera.</summary>
    public FotoGaleria? Portada => FotosEnOrden.FirstOrDefault(f => f.EsDelResultado) ?? FotosEnOrden.FirstOrDefault();

    /// <summary>Tiene un antes y un resultado que se pueden comparar en la web.</summary>
    public bool EsPasarela => _fotos.Any(f => f.Momento == MomentoFoto.Antes && !f.OcultaEnWeb) && TieneResultadoVisible;

    public bool TieneResultadoVisible => _fotos.Any(f => f.EsDelResultado && !f.OcultaEnWeb);

    /// <summary>Se ve en la web ahora mismo.</summary>
    public bool EnLaWeb => Publicado && MotivoParaNoPublicar is null;

    /// <summary>Por qué no se puede publicar (o ha dejado de verse); null si se puede.</summary>
    public string? MotivoParaNoPublicar =>
        !Consentimiento ? "Falta el consentimiento de la persona de las fotos."
        : !TieneResultadoVisible ? "Falta una foto del resultado (después u otra del resultado) que no esté oculta."
        : Titulo is null && ServicioId is null ? "Ponle un título o elige el servicio: es lo que se lee en la web."
        : null;

    public static TrabajoGaleria Crear(DatosTrabajo datos, DateTime ahora)
    {
        var trabajo = new TrabajoGaleria { CreadoEn = ahora };
        trabajo.Aplicar(datos, ahora);
        return trabajo;
    }

    /// <summary>Comprueba los datos sin crear nada (para no guardar fotos de un formulario que no vale).</summary>
    public static void Comprobar(DatosTrabajo datos, DateTime ahora) => new TrabajoGaleria().Aplicar(datos, ahora);

    public void Editar(DatosTrabajo datos, DateTime ahora)
    {
        Aplicar(datos, ahora);
        Revisar();
    }

    public void Publicar(DateTime ahora)
    {
        if (MotivoParaNoPublicar is { } motivo)
            throw new ReglaDeNegocioException($"No se puede publicar: {char.ToLowerInvariant(motivo[0])}{motivo[1..]}", nameof(Publicado));
        Publicado = true;
        PublicadoEn = ahora;
        ActualizadoEn = ahora;
    }

    /// <summary>Lo quita de la web. Las fotos y el histórico del cliente se quedan.</summary>
    public void Retirar(DateTime ahora)
    {
        Publicado = false;
        ActualizadoEn = ahora;
    }

    public void ComprobarCabida(int cantidad)
    {
        if (cantidad < 1)
            throw new ReglaDeNegocioException("Elige al menos una foto.", nameof(Fotos));
        if (_fotos.Count + cantidad > MaximoFotos)
            throw new ReglaDeNegocioException(
                $"Un trabajo admite hasta {MaximoFotos} fotos; ahora tendría {_fotos.Count + cantidad}. Crea otro trabajo para el resto.", nameof(Fotos));
    }

    /// <summary>Añade las fotos al final, en el orden recibido.</summary>
    public void AgregarFotos(IReadOnlyCollection<FotoNueva> fotos, DateTime ahora)
    {
        ComprobarCabida(fotos.Count);
        if (fotos.Any(f => f.Id == Guid.Empty || f.Ancho < 1 || f.Alto < 1 || !Enum.IsDefined(f.Momento)) ||
            fotos.Select(f => f.Id).Concat(_fotos.Select(f => f.Id)).Distinct().Count() != _fotos.Count + fotos.Count)
            throw new ReglaDeNegocioException("Alguna foto no es válida. Vuelve a subirla.", nameof(Fotos));

        var orden = _fotos.Count;
        foreach (var foto in fotos)
            _fotos.Add(new FotoGaleria(foto, orden++, ahora));
        ActualizadoEn = ahora;
    }

    /// <summary>Quita la foto del trabajo; el fichero lo borra quien llama, una vez guardado.</summary>
    public void QuitarFoto(Guid id, DateTime ahora)
    {
        _fotos.Remove(Foto(id));
        Renumerar(FotosEnOrden);
        Tocar(ahora);
    }

    /// <summary>Sube (−1) o baja (+1) la foto un puesto.</summary>
    public void MoverFoto(Guid id, int desplazamiento, DateTime ahora)
    {
        if (desplazamiento is not (-1 or 1))
            throw new ReglaDeNegocioException("Solo se puede mover un puesto cada vez.", nameof(Fotos));
        var orden = FotosEnOrden.ToList();
        var actual = orden.IndexOf(Foto(id));
        var destino = actual + desplazamiento;
        if (destino < 0 || destino >= orden.Count)
            return;
        (orden[actual], orden[destino]) = (orden[destino], orden[actual]);
        Renumerar(orden);
        ActualizadoEn = ahora;
    }

    public void CambiarMomento(Guid id, MomentoFoto momento, DateTime ahora)
    {
        if (!Enum.IsDefined(momento))
            throw new ReglaDeNegocioException("Elige si la foto es de antes, de después o del resultado.", nameof(Fotos));
        Foto(id).Cambiar(momento);
        Tocar(ahora);
    }

    public void OcultarFoto(Guid id, bool oculta, DateTime ahora)
    {
        Foto(id).Ocultar(oculta);
        Tocar(ahora);
    }

    private FotoGaleria Foto(Guid id) =>
        _fotos.FirstOrDefault(f => f.Id == id) ?? throw new ReglaDeNegocioException("La foto ya no está en este trabajo.", nameof(Fotos));

    private static void Renumerar(IEnumerable<FotoGaleria> enOrden)
    {
        var posicion = 0;
        foreach (var foto in enOrden)
            foto.Colocar(posicion++);
    }

    private void Tocar(DateTime ahora)
    {
        ActualizadoEn = ahora;
        Revisar();
    }

    /// <summary>Un trabajo publicado que deja de cumplir las condiciones (sin consentimiento, sin resultado visible…) sale de la web solo.</summary>
    private void Revisar()
    {
        if (Publicado && MotivoParaNoPublicar is not null)
            Publicado = false;
    }

    private void Aplicar(DatosTrabajo datos, DateTime ahora)
    {
        if (datos.ClienteId < 1)
            throw new ReglaDeNegocioException("Elige el cliente de las fotos.", nameof(ClienteId));
        if (datos.ServicioId is < 1)
            throw new ReglaDeNegocioException("El servicio no es válido.", nameof(ServicioId));
        if (datos.Fecha < FechaMinima || datos.Fecha > DateOnly.FromDateTime(ahora))
            throw new ReglaDeNegocioException("La fecha del trabajo no puede ser futura.", nameof(Fecha));

        var titulo = Limitar(datos.Titulo, LongitudTitulo, "El título", nameof(Titulo));
        var tituloEn = Limitar(datos.TituloEn, LongitudTitulo, "El título en inglés", nameof(TituloEn));
        var descripcion = Limitar(datos.Descripcion, LongitudDescripcion, "La descripción", nameof(Descripcion));
        var descripcionEn = Limitar(datos.DescripcionEn, LongitudDescripcion, "La descripción en inglés", nameof(DescripcionEn));
        var notaInterna = Limitar(datos.NotaInterna, LongitudNotaInterna, "La nota interna", nameof(NotaInterna));
        var notaConsentimiento = Limitar(datos.NotaConsentimiento, LongitudNotaConsentimiento, "La nota del consentimiento", nameof(NotaConsentimiento));

        // Basta con el identificador: EF pone al día la navegación al cambiar de cliente o de servicio
        ClienteId = datos.ClienteId;
        ServicioId = datos.ServicioId;
        Fecha = datos.Fecha;
        Titulo = titulo;
        TituloEn = tituloEn;
        Descripcion = descripcion;
        DescripcionEn = descripcionEn;
        NotaInterna = notaInterna;
        NotaConsentimiento = notaConsentimiento;
        if (datos.Consentimiento && !Consentimiento)
            ConsentimientoEn = ahora;
        else if (!datos.Consentimiento)
            ConsentimientoEn = null;
        Consentimiento = datos.Consentimiento;
        ActualizadoEn = ahora;
    }

    private static string? Limitar(string? valor, int longitud, string nombre, string campo)
    {
        var limpio = string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
        return limpio?.Length > longitud
            ? throw new ReglaDeNegocioException($"{nombre} no puede superar los {longitud} caracteres.", campo)
            : limpio;
    }
}
