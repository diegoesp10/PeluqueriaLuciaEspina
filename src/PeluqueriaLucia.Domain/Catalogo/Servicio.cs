using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Publico;

namespace PeluqueriaLucia.Domain.Catalogo;

/// <summary>Un servicio del catálogo (corte, tinte…) con su precio vigente.</summary>
public sealed class Servicio
{
    public const int LongitudNombre = 100;
    public const int LongitudDescripcion = 1000;
    public const decimal PrecioMinimo = 0m;
    public const decimal PrecioMaximo = 9999.99m;

    /// <summary>Tope de servicios de un bono, para frenar un cero de más.</summary>
    public const int MaximoServiciosBono = 100;

    private readonly List<ServicioDeBono> _componentes = [];

    private Servicio()
    {
    }

    public int Id { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public decimal Precio { get; private set; }

    public Sexo Sexo { get; private set; }

    public string? ImagenRuta { get; private set; }

    /// <summary>Los servicios archivados no se ofrecen en visitas nuevas, pero siguen en el historial.</summary>
    public bool Activo { get; private set; } = true;

    public DateTime FechaCreacion { get; private set; }
    public int? CategoriaPublicaId { get; private set; }
    public string? DescripcionPublica { get; private set; }

    /// <summary>Nombre en inglés para la web. null en los servicios anteriores al inglés: entonces se muestra el español.</summary>
    public string? NombreEn { get; private set; }

    public string? DescripcionPublicaEn { get; private set; }

    public TipoPrecioPublico TipoPrecioPublico { get; private set; }
    public int DuracionMinutos { get; private set; } = 30;
    public int OrdenPublico { get; private set; }
    public bool Publicado { get; private set; }
    public bool Destacado { get; private set; }

    /// <summary>
    /// Dualidad de servicio: mientras se hace (un tinte que actúa, una mascarilla en reposo…) se pueden dar otras citas a la
    /// misma hora. Solo la marca el salón desde el panel; la web pública no la muestra.
    /// </summary>
    public bool Dualidad { get; private set; }

    /// <summary>
    /// Un bono: un paquete de servicios del catálogo (5 cortes, 3 tintes y 3 cortes…) que se da a un cliente, se cobra una
    /// vez y se va gastando en sus visitas. No se publica en la web ni se da en la agenda: se da desde la ficha del cliente.
    /// </summary>
    public bool EsBono { get; private set; }

    /// <summary>Cuántos servicios tiene el bono (null si no es un bono). Algunos pueden estar aún por elegir.</summary>
    public int? ServiciosBono { get; private set; }

    /// <summary>Los servicios del bono y cuántos de cada uno.</summary>
    public IReadOnlyList<ServicioDeBono> Componentes => _componentes;

    /// <summary>Servicios del bono ya elegidos (la suma de las cantidades).</summary>
    public int ServiciosElegidos => _componentes.Sum(c => c.Cantidad);

    /// <summary>Servicios del bono que faltan por elegir; mientras falte alguno, no se puede dar.</summary>
    public int ServiciosPorElegir => Math.Max(0, (ServiciosBono ?? 0) - ServiciosElegidos);

    /// <summary>Un bono con todos sus servicios elegidos, que ya se puede dar a un cliente.</summary>
    public bool BonoCompleto => EsBono && ServiciosElegidos > 0 && ServiciosPorElegir == 0;

    /// <summary>
    /// Lo que costarían por separado los servicios del bono, a los precios de hoy del catálogo: el precio que se sugiere al
    /// darlo, que se puede cambiar. Necesita los servicios de <see cref="Componentes"/> cargados.
    /// </summary>
    public decimal PrecioSugerido => Math.Min(PrecioMaximo, _componentes.Sum(c => (c.Servicio?.Precio ?? 0) * c.Cantidad));

    public void CambiarDualidad(bool dualidad) => Dualidad = dualidad && !EsBono;

    /// <summary>Posición dentro de su categoría en la web (1 = primero).</summary>
    public void ColocarEnWeb(int posicion) => OrdenPublico = Math.Clamp(posicion, 0, 10000);

    public void ConfigurarPublicacion(int? categoria, string? descripcion, TipoPrecioPublico tipo, int minutos, int orden, bool publicado, bool destacado)
    {
        if (publicado && EsBono)
            throw new ReglaDeNegocioException("Los bonos no se publican en la web: se dan desde la ficha del cliente.");
        if ((publicado && (categoria is null or <= 0 || (tipo != TipoPrecioPublico.Consultar && Precio <= 0))) ||
            descripcion?.Length > 1000 || !Enum.IsDefined(tipo) || minutos is < 5 or > 600 || orden is < 0 or > 10000)
            throw new ReglaDeNegocioException("Revisa la categoría, el precio y los datos de publicación.");
        CategoriaPublicaId = categoria; DescripcionPublica = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim();
        TipoPrecioPublico = tipo; DuracionMinutos = minutos; OrdenPublico = orden; Publicado = publicado; Destacado = destacado;
    }

    public static Servicio Crear(string nombre, decimal precio, Sexo sexo, DateTime ahora, string? nombreEn = null)
    {
        var servicio = new Servicio { FechaCreacion = ahora, Activo = true };
        servicio.Actualizar(nombre, precio, sexo);
        servicio.Traducir(nombreEn, null);
        return servicio;
    }

    /// <summary>
    /// Un bono nuevo. <paramref name="servicios"/> es cuántos servicios tendrá: si no se indica, los que se elijan; si se
    /// indica, los que falten se pueden elegir después.
    /// </summary>
    public static Servicio CrearBono(string nombre, Sexo sexo, int? servicios, IReadOnlyCollection<(Servicio Servicio, int Cantidad)> componentes, DateTime ahora)
    {
        var bono = new Servicio { FechaCreacion = ahora, Activo = true, EsBono = true };
        bono.ActualizarBono(nombre, sexo, servicios, componentes);
        return bono;
    }

    /// <summary>
    /// Cambia el nombre, el público y los servicios del bono (un mismo servicio repetido suma sus cantidades). Los bonos ya
    /// dados conservan los servicios con los que se dieron. Su precio de catálogo pasa a ser el sugerido.
    /// </summary>
    public void ActualizarBono(string nombre, Sexo sexo, int? servicios, IReadOnlyCollection<(Servicio Servicio, int Cantidad)> componentes)
    {
        if (!EsBono)
            throw new ReglaDeNegocioException("Este servicio no es un bono.");
        ArgumentNullException.ThrowIfNull(componentes);
        foreach (var (servicio, cantidad) in componentes)
        {
            if (servicio.EsBono)
                throw new ReglaDeNegocioException("Un bono no puede llevar dentro otro bono.", nameof(Componentes));
            if (servicio.Id == Id && Id != 0)
                throw new ReglaDeNegocioException("Un bono no puede llevarse a sí mismo.", nameof(Componentes));
            if (cantidad is < 1 or > MaximoServiciosBono)
                throw new ReglaDeNegocioException($"Indica de 1 a {MaximoServiciosBono} veces «{servicio.Nombre}».", nameof(Componentes));
        }

        var agrupados = componentes.GroupBy(c => c.Servicio.Id).Select(g => (Servicio: g.First().Servicio, Cantidad: g.Sum(c => c.Cantidad))).ToList();
        var elegidos = agrupados.Sum(c => c.Cantidad);
        var total = servicios ?? elegidos;
        if (total < 1)
            throw new ReglaDeNegocioException("Indica cuántos servicios tiene el bono o añade alguno.", nameof(ServiciosBono));
        if (total > MaximoServiciosBono)
            throw new ReglaDeNegocioException($"Un bono puede tener hasta {MaximoServiciosBono} servicios.", nameof(ServiciosBono));
        if (elegidos > total)
            throw new ReglaDeNegocioException($"Has elegido {elegidos} servicios y el bono es de {total}: sube el número o quita alguno.", nameof(ServiciosBono));
        if (agrupados.Select(c => c.Servicio).FirstOrDefault(s => !s.Activo && _componentes.All(a => a.ServicioId != s.Id)) is { } archivado)
            throw new ReglaDeNegocioException($"«{archivado.Nombre}» está archivado y ya no se ofrece.", nameof(Componentes));

        // Se conservan las filas de los servicios que siguen; las demás se quitan y las nuevas se añaden
        _componentes.RemoveAll(c => agrupados.All(a => a.Servicio.Id != c.ServicioId));
        foreach (var (servicio, cantidad) in agrupados)
        {
            if (_componentes.FirstOrDefault(c => c.ServicioId == servicio.Id) is { } actual)
                actual.Cambiar(servicio, cantidad);
            else
                _componentes.Add(ServicioDeBono.De(servicio, cantidad));
        }

        ServiciosBono = total;
        Actualizar(nombre, PrecioSugerido, sexo);
    }

    /// <summary>Textos en inglés de la web. Vacíos, se mostrará el español.</summary>
    public void Traducir(string? nombreEn, string? descripcionEn)
    {
        nombreEn = Texto.Opcional(nombreEn);
        descripcionEn = Texto.Opcional(descripcionEn);
        if (nombreEn?.Length > LongitudNombre)
            throw new ReglaDeNegocioException($"El nombre en inglés no puede superar {LongitudNombre} caracteres.", nameof(NombreEn));
        if (descripcionEn?.Length > LongitudDescripcion)
            throw new ReglaDeNegocioException($"La descripción en inglés no puede superar {LongitudDescripcion} caracteres.", nameof(DescripcionPublicaEn));
        NombreEn = nombreEn;
        DescripcionPublicaEn = descripcionEn;
    }

    /// <summary>Nombre que ve el visitante: en inglés si hay traducción; si no, el español.</summary>
    public string NombreEnIdioma(bool ingles) => ingles && NombreEn is { Length: > 0 } ? NombreEn : Nombre;

    public string? DescripcionEnIdioma(bool ingles) => ingles && DescripcionPublicaEn is { Length: > 0 } ? DescripcionPublicaEn : DescripcionPublica;

    /// <summary>
    /// Cambia nombre, precio o público. Las visitas ya registradas conservan el nombre y el precio que tenían.
    /// </summary>
    public void Actualizar(string nombre, decimal precio, Sexo sexo)
    {
        Nombre = Texto.Obligatorio(nombre, LongitudNombre, "El nombre", nameof(Nombre));
        if (precio < PrecioMinimo || precio > PrecioMaximo)
            throw new ReglaDeNegocioException($"El precio debe estar entre {PrecioMinimo:0.00} y {PrecioMaximo:0.00} €.", nameof(Precio));
        Precio = decimal.Round(precio, 2, MidpointRounding.AwayFromZero);
        Sexo = Enum.IsDefined(sexo) ? sexo : throw new ReglaDeNegocioException("El público no es válido.", nameof(Sexo));
    }

    public void CambiarImagen(string? ruta) => ImagenRuta = ruta;

    public void Archivar() => Activo = false;

    public void Reactivar() => Activo = true;
}
