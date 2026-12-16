using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;

namespace PeluqueriaLucia.Domain.Galeria;

/// <summary>Sin <c>Consentimiento</c> de la persona de las fotos, nunca sale en la web; <c>NotaConsentimiento</c> dice cómo y cuándo lo dio.</summary>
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

/// <summary>Siempre de un cliente, para el histórico de su ficha; la web nunca dice de quién es.</summary>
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

    public int? ServicioId { get; private set; }

    public Servicio? Servicio { get; private set; }

    public DateOnly Fecha { get; private set; }

    /// <summary>Sin él, la web enseña el nombre del servicio.</summary>
    public string? Titulo { get; private set; }

    public string? TituloEn { get; private set; }

    public string? Descripcion { get; private set; }

    public string? DescripcionEn { get; private set; }

    /// <summary>Solo para el panel: nunca sale en la web.</summary>
    public string? NotaInterna { get; private set; }

    public bool Consentimiento { get; private set; }

    public DateTime? ConsentimientoEn { get; private set; }

    public string? NotaConsentimiento { get; private set; }

    /// <summary>Solo con consentimiento: también lo impide la base de datos.</summary>
    public bool Publicado { get; private set; }

    public DateTime? PublicadoEn { get; private set; }

    public DateTime CreadoEn { get; private set; }

    public DateTime ActualizadoEn { get; private set; }

    public IReadOnlyList<FotoGaleria> Fotos => _fotos;

    public IReadOnlyList<FotoGaleria> FotosEnOrden => [.. _fotos.OrderBy(f => f.Orden).ThenBy(f => f.SubidaEn)];

    public FotoGaleria? Portada => FotosEnOrden.FirstOrDefault(f => f.EsDelResultado) ?? FotosEnOrden.FirstOrDefault();

    /// <summary>Tiene un antes y un resultado que se pueden comparar en la web.</summary>
    public bool EsPasarela => _fotos.Any(f => f.Momento == MomentoFoto.Antes && !f.OcultaEnWeb) && TieneResultadoVisible;

    public bool TieneResultadoVisible => _fotos.Any(f => f.EsDelResultado && !f.OcultaEnWeb);

    public bool EnLaWeb => Publicado && MotivoParaNoPublicar is null;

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

    /// <summary>Valida sin crear nada, para no guardar fotos de un formulario que no vale.</summary>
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

    /// <summary>El fichero lo borra quien llama, una vez guardado.</summary>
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
