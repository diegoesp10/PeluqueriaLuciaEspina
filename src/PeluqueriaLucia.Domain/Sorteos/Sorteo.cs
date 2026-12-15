using System.Globalization;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Productos;

namespace PeluqueriaLucia.Domain.Sorteos;

/// <summary>Los valores numéricos están guardados en la base de datos: no cambiarlos.</summary>
public enum EstadoSorteo
{
    /// <summary>Se pueden cambiar los datos, los premios y los participantes, y sortear.</summary>
    Abierto = 0,

    /// <summary>Tiene ganador. Se puede repetir o elegir otro ganador, pero ya no cambian los premios ni los participantes.</summary>
    Realizado = 1,

    /// <summary>No se hará; queda en el historial.</summary>
    Cancelado = 2,
}

/// <summary>Qué es cada premio. Los valores numéricos están guardados en la base de datos: no cambiarlos.</summary>
public enum TipoPremio
{
    /// <summary>Un servicio del catálogo de la peluquería.</summary>
    Servicio = 0,

    /// <summary>Un producto de la tienda de la peluquería.</summary>
    Producto = 1,

    /// <summary>Un producto de sorteo: algo que no es de la peluquería, dado de alta para sortearlo.</summary>
    ProductoSorteo = 2,
}

/// <summary>Cómo salió el ganador. Los valores numéricos están guardados en la base de datos: no cambiarlos.</summary>
public enum FormaGanador
{
    /// <summary>Sorteado al azar entre los participantes.</summary>
    AlAzar = 0,

    /// <summary>Lo eligió el salón.</summary>
    ElegidoPorElSalon = 1,
}

/// <summary>Lo que se elige como premio, con sus textos del momento.</summary>
public sealed record DatosPremio(TipoPremio Tipo, int Id, string Nombre, string? NombreEn, string? Descripcion = null, string? DescripcionEn = null)
{
    public static DatosPremio De(Servicio servicio) => new(TipoPremio.Servicio, servicio.Id, servicio.Nombre, servicio.NombreEn);

    public static DatosPremio De(Producto producto) => new(TipoPremio.Producto, producto.Id, producto.Nombre, null);

    public static DatosPremio De(ProductoSorteo producto) =>
        new(TipoPremio.ProductoSorteo, producto.Id, producto.Nombre, producto.NombreEn, producto.Descripcion, producto.DescripcionEn);
}

/// <summary>
/// Lo que escribe el salón de un sorteo: título, descripción y cómo participar, en español y en inglés, y cuándo se sortea.
/// </summary>
/// <param name="DosCifras">Numeración de las papeletas; null la deja como está.</param>
/// <param name="ComoParticipar">Los pasos para participar que enseña la web; null si no se explican.</param>
public sealed record DatosSorteo(string? Titulo, string? TituloEn, string? Descripcion, string? DescripcionEn, DateTime FechaSorteo, bool? DosCifras = null,
    string? ComoParticipar = null, string? ComoParticiparEn = null);

/// <summary>Un número que se mete a mano en el sorteo (por ejemplo, de unas papeletas), con el nombre de quien lo tiene si se sabe.</summary>
public sealed record NumeroSorteo(int Numero, string? Nombre = null);

/// <summary>Lo que ha pasado al meter números a mano: cuántos han entrado y cuáles ya estaban en el sorteo.</summary>
public sealed record NumerosAgregados(int Agregados, IReadOnlyList<int> Repetidos, bool DosCifras = false);

/// <summary>
/// Un sorteo entre los clientes que elige el salón. El premio puede ser un lote: servicios del catálogo, productos de la
/// tienda y productos de sorteo, cada uno con su cantidad. Cada participante lleva un número: los clientes reciben el
/// siguiente libre (o el que se elija) y también se pueden meter números a mano, sin ficha (por ejemplo, las papeletas de un
/// sorteo que ya estaba en marcha en otro sitio). El ganador sale al azar (o lo elige el salón) y cada extracción queda en
/// el historial: cuándo, quién, con qué número, cómo, entre cuántos y cuándo recibió el premio. Los anuncios lo dan a
/// conocer en la web entre las fechas que se elijan.
/// </summary>
public sealed class Sorteo
{
    public const int LongitudTitulo = 120;
    public const int LongitudDescripcion = 1000;
    public const int LongitudComoParticipar = 2000;
    public const int LongitudMotivo = 300;
    public const int MaximoParticipantes = 5000;
    public const int MaximoPremios = 20;
    public const int MaximoFotos = 5;

    /// <summary>El número más alto que puede llevar un participante.</summary>
    public const int NumeroMaximo = 99999;
    public const int UltimoDeDosCifras = 99;

    private readonly List<ParticipanteSorteo> _participantes = [];
    private readonly List<ExtraccionSorteo> _extracciones = [];
    private readonly List<AnuncioSorteo> _anuncios = [];
    private readonly List<PremioSorteo> _premios = [];
    private readonly List<FotoSorteo> _fotos = [];

    private Sorteo()
    {
    }

    public int Id { get; private set; }

    public string Titulo { get; private set; } = string.Empty;

    public string? TituloEn { get; private set; }

    public string? Descripcion { get; private set; }

    public string? DescripcionEn { get; private set; }

    /// <summary>Cómo se participa (dónde se compran las papeletas, cuánto cuestan…), tal como lo escribe el salón; null si no se explica.</summary>
    public string? ComoParticipar { get; private set; }

    public string? ComoParticiparEn { get; private set; }

    /// <summary>Cuándo se sortea (hora local del salón).</summary>
    public DateTime FechaSorteo { get; private set; }

    public EstadoSorteo Estado { get; private set; }

    public string? MotivoCancelacion { get; private set; }

    /// <summary>
    /// Hasta qué número llega el talonario (del 1 a este), para el tablero: los números que no tiene nadie salen libres. Null
    /// si no se ha dicho: el tablero llega hasta el número más alto que hay.
    /// </summary>
    public int? NumerosHasta { get; private set; }
    public bool DosCifras { get; private set; }

    public int NumeroMinimo => DosCifras ? 0 : 1;
    public int LimiteNumero => DosCifras ? UltimoDeDosCifras : NumeroMaximo;

    public static string FormatearNumero(int numero, bool dosCifras) => numero.ToString(dosCifras ? "D2" : "D", CultureInfo.InvariantCulture);
    public string NumeroEnPantalla(int numero) => FormatearNumero(numero, DosCifras);

    public DateTime CreadoEn { get; private set; }

    public DateTime ActualizadoEn { get; private set; }

    /// <summary>Control de concurrencia: dos «Sortear» a la vez no pueden dar dos ganadores.</summary>
    public byte[] Version { get; private set; } = [];

    /// <summary>Los premios en el orden en que se añadieron.</summary>
    public IReadOnlyList<PremioSorteo> Premios => [.. _premios.OrderBy(p => p.Id == 0).ThenBy(p => p.Id)];

    public IReadOnlyList<ParticipanteSorteo> Participantes => _participantes;

    public IReadOnlyList<FotoSorteo> Fotos => _fotos;

    public void ComprobarCabidaFotos(int cantidad)
    {
        if (cantidad < 1)
            throw new ReglaDeNegocioException("Selecciona al menos una foto.", "Fotos");
        if (_fotos.Count + cantidad > MaximoFotos)
            throw new ReglaDeNegocioException($"Puedes guardar hasta {MaximoFotos} fotos por sorteo.", "Fotos");
    }

    public void AgregarFotos(IReadOnlyCollection<Guid> ids, DateTime ahora)
    {
        ComprobarCabidaFotos(ids.Count);
        var orden = _fotos.Count == 0 ? 0 : _fotos.Max(f => f.Orden) + 1;
        foreach (var id in ids)
            _fotos.Add(new FotoSorteo(id, orden++));
        ActualizadoEn = ahora;
    }

    public void QuitarFoto(Guid id, DateTime ahora)
    {
        var foto = _fotos.FirstOrDefault(f => f.Id == id) ?? throw new ReglaDeNegocioException("La foto ya no está en este sorteo.", "Fotos");
        _fotos.Remove(foto);
        ActualizadoEn = ahora;
    }

    /// <summary>Todas las extracciones, de la primera a la última.</summary>
    public IReadOnlyList<ExtraccionSorteo> Extracciones => [.. _extracciones.OrderBy(e => e.Fecha).ThenBy(e => e.Id)];

    public IReadOnlyList<AnuncioSorteo> Anuncios => [.. _anuncios.OrderBy(a => a.Desde).ThenBy(a => a.Id)];

    /// <summary>La extracción que vale: la última. Null si aún no se ha sorteado.</summary>
    public ExtraccionSorteo? Ganador => Extracciones.LastOrDefault();

    public bool Abierto => Estado == EstadoSorteo.Abierto;

    public string TituloEnIdioma(bool ingles) => ingles && TituloEn is { Length: > 0 } ? TituloEn : Titulo;

    public string? DescripcionEnIdioma(bool ingles) => ingles && DescripcionEn is { Length: > 0 } ? DescripcionEn : Descripcion;

    public string? ComoParticiparEnIdioma(bool ingles) => ingles && ComoParticiparEn is { Length: > 0 } ? ComoParticiparEn : ComoParticipar;

    /// <summary>«Tinte ecológico, 2 × Champú y Cena para dos»; vacío si aún no tiene premios.</summary>
    public string PremiosEnTexto(bool ingles = false) => PremioSorteo.Unir(Premios.Select(p => p.TextoEnIdioma(ingles)), ingles);

    public static Sorteo Crear(DatosSorteo datos, DateTime ahora)
    {
        var sorteo = new Sorteo { Estado = EstadoSorteo.Abierto, CreadoEn = ahora };
        sorteo.Aplicar(datos, ahora);
        return sorteo;
    }

    /// <summary>Cambia los datos mientras no se haya sorteado.</summary>
    public void Editar(DatosSorteo datos, DateTime ahora)
    {
        ComprobarAbierto("cambiar sus datos");
        Aplicar(datos, ahora);
    }

    /// <summary>
    /// Añade un premio al lote: un servicio, un producto de la tienda o un producto de sorteo. Si ya estaba, suma la
    /// cantidad. Guarda el nombre y la descripción del momento.
    /// </summary>
    public PremioSorteo AgregarPremio(DatosPremio premio, int cantidad, DateTime ahora)
    {
        ArgumentNullException.ThrowIfNull(premio);
        ComprobarAbierto("cambiar los premios");
        if (cantidad is < 1 or > PremioSorteo.CantidadMaxima)
            throw new ReglaDeNegocioException($"La cantidad tiene que estar entre 1 y {PremioSorteo.CantidadMaxima}.", "Cantidad");

        var existente = _premios.FirstOrDefault(p => p.Es(premio.Tipo, premio.Id));
        if (existente is not null)
            existente.Sumar(cantidad);
        else if (_premios.Count >= MaximoPremios)
            throw new ReglaDeNegocioException($"Un sorteo admite hasta {MaximoPremios} premios distintos.", "Premio");
        else
            _premios.Add(existente = new PremioSorteo(this, premio, cantidad));
        ActualizadoEn = ahora;
        return existente;
    }

    public void QuitarPremio(int premioId, DateTime ahora)
    {
        ComprobarAbierto("cambiar los premios");
        var premio = _premios.FirstOrDefault(p => p.Id == premioId)
            ?? throw new ReglaDeNegocioException("Ese premio ya no está en el sorteo.", "Premio");
        _premios.Remove(premio);
        ActualizadoEn = ahora;
    }

    /// <summary>
    /// Pone al día el nombre y la descripción de un premio que ha cambiado (por ejemplo, se ha corregido un producto de
    /// sorteo). Solo mientras el sorteo está abierto: los realizados y cancelados conservan lo que se sorteó.
    /// </summary>
    public bool ActualizarPremio(DatosPremio datos, DateTime ahora)
    {
        ArgumentNullException.ThrowIfNull(datos);
        if (!Abierto)
            return false;
        var cambiado = false;
        foreach (var premio in _premios.Where(p => p.Es(datos.Tipo, datos.Id)))
            cambiado |= premio.Actualizar(datos);
        if (cambiado)
            ActualizadoEn = ahora;
        return cambiado;
    }

    /// <summary>
    /// Añade clientes, cada uno con el siguiente número libre; los que ya estaban se pasan por alto. Devuelve cuántos se han
    /// añadido.
    /// </summary>
    public int AgregarParticipantes(IEnumerable<Cliente> clientes, DateTime ahora)
    {
        ComprobarAbierto("cambiar los participantes");
        var nuevos = clientes.DistinctBy(c => c.Id).Where(c => _participantes.All(p => p.ClienteId != c.Id)).ToList();
        ComprobarCabida(nuevos.Count);
        foreach (var cliente in nuevos)
            _participantes.Add(new ParticipanteSorteo(cliente, SiguienteNumero(), ahora));
        if (nuevos.Count > 0)
            ActualizadoEn = ahora;
        return nuevos.Count;
    }

    /// <summary>
    /// Añade un cliente con el número elegido o, sin número, con el siguiente libre. Devuelve false si ya participaba (y no
    /// se pidió número); con número, que ya participe es un error, para que se cambie su número si es lo que se quería.
    /// </summary>
    public bool AgregarCliente(Cliente cliente, int? numero, DateTime ahora)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        ComprobarAbierto("cambiar los participantes");
        if (_participantes.FirstOrDefault(p => p.ClienteId == cliente.Id) is { } yaEsta)
        {
            if (numero is null || numero == yaEsta.Numero)
                return false;
            throw new ReglaDeNegocioException($"{cliente.NombreCompleto} ya participa con el número {NumeroEnPantalla(yaEsta.Numero)}. Si quieres otro, cámbiale el número en la lista.", "Numero");
        }

        ComprobarCabida(1);
        var elegido = numero ?? SiguienteNumero();
        ComprobarNumeroLibre(elegido, null);
        _participantes.Add(new ParticipanteSorteo(cliente, elegido, ahora));
        ActualizadoEn = ahora;
        return true;
    }

    /// <summary>
    /// Mete números a mano, sin ficha de cliente (papeletas, un sorteo que ya estaba en marcha en otro sitio…). Los que ya
    /// están en el sorteo se pasan por alto y se devuelven para avisar.
    /// </summary>
    public NumerosAgregados AgregarNumeros(IEnumerable<NumeroSorteo> numeros, DateTime ahora)
    {
        ArgumentNullException.ThrowIfNull(numeros);
        ComprobarAbierto("cambiar los participantes");
        var pedidos = numeros.DistinctBy(n => n.Numero).ToList();
        if (pedidos.Count == 0)
            throw new ReglaDeNegocioException("Escribe al menos un número.", "Numeros");
        foreach (var pedido in pedidos)
        {
            ComprobarNumero(pedido.Numero, "Numeros");
            ParticipanteSorteo.NombreValido(pedido.Nombre, "Numeros");
        }

        var ocupados = _participantes.Select(p => p.Numero).ToHashSet();
        var repetidos = pedidos.Where(n => ocupados.Contains(n.Numero)).Select(n => n.Numero).Order().ToList();
        var nuevos = pedidos.Where(n => !ocupados.Contains(n.Numero)).ToList();
        ComprobarCabida(nuevos.Count);
        _participantes.AddRange(nuevos.Select(n => new ParticipanteSorteo(n.Numero, n.Nombre, ahora)));
        if (nuevos.Count > 0)
            ActualizadoEn = ahora;
        return new NumerosAgregados(nuevos.Count, repetidos, DosCifras);
    }

    /// <summary>
    /// Cambia el número de un participante y, si es un número sin ficha, el nombre de quien lo tiene (el de un cliente es el
    /// de su ficha).
    /// </summary>
    public void CambiarNumero(int numero, int nuevo, string? nombre, DateTime ahora)
    {
        ComprobarAbierto("cambiar los participantes");
        var participante = Participante(numero);
        ComprobarNumero(nuevo, "Numero");
        ComprobarNumeroLibre(nuevo, participante);
        participante.Cambiar(nuevo, nombre);
        ActualizadoEn = ahora;
    }

    public void QuitarParticipante(int numero, DateTime ahora)
    {
        ComprobarAbierto("cambiar los participantes");
        _participantes.Remove(Participante(numero));
        ActualizadoEn = ahora;
    }

    /// <summary>Dice hasta qué número llega el talonario (null: hasta el más alto que haya).</summary>
    public void CambiarTalonario(int? hasta, DateTime ahora)
    {
        ComprobarAbierto("cambiar el talonario");
        if (DosCifras)
            throw new ReglaDeNegocioException("El talonario de dos cifras tiene siempre las 100 papeletas del 00 al 99.", "hasta");
        if (hasta is { } numero)
        {
            ComprobarNumero(numero, "hasta");
            var ultimoOcupado = UltimoNumeroOcupado;
            if (numero < ultimoOcupado)
                throw new ReglaDeNegocioException($"La papeleta {ultimoOcupado} está ocupada. El talonario debe llegar como mínimo al {ultimoOcupado}.", "hasta");
        }
        NumerosHasta = hasta;
        ActualizadoEn = ahora;
    }

    /// <summary>El número más alto del tablero: el del talonario o, si hay números más altos o no se ha dicho, el mayor.</summary>
    public int UltimoNumero => DosCifras ? UltimoDeDosCifras : Math.Max(NumerosHasta ?? 0, UltimoNumeroOcupado);
    public int TotalPapeletas => UltimoNumero - NumeroMinimo + 1;

    private int UltimoNumeroOcupado => _participantes.Count == 0 ? 0 : _participantes.Max(p => p.Numero);

    /// <summary>Ha ganado en alguna extracción (también en las de antes de repetir).</summary>
    public bool HaGanado(ParticipanteSorteo participante) => _extracciones.Any(e => e.Es(participante));

    /// <summary>
    /// Sortea el premio: <paramref name="azar"/> da un número entre 0 y el número de participantes (sin incluirlo), que
    /// elige al ganador en el orden de sus números. Hacen falta al menos un premio y dos participantes.
    /// </summary>
    public ExtraccionSorteo Sortear(Func<int, int> azar, DateTime ahora, int? administradorId)
    {
        ComprobarAbierto("sortearlo");
        ComprobarPremios();
        if (_participantes.Count < 2)
            throw new ReglaDeNegocioException("Añade al menos dos participantes para sortear.", "Participantes");
        return Extraer(Candidatos(), azar, null, ahora, administradorId);
    }

    /// <summary>
    /// Vuelve a sortear un sorteo realizado (por ejemplo, si el ganador no responde) entre los participantes que aún no han
    /// ganado. La extracción anterior se conserva en el historial con el motivo de la repetición.
    /// </summary>
    public ExtraccionSorteo Repetir(Func<int, int> azar, string? motivo, DateTime ahora, int? administradorId)
    {
        if (Estado != EstadoSorteo.Realizado)
            throw new ReglaDeNegocioException("Solo se repite un sorteo que ya se ha realizado.");
        ComprobarSinEntregar();
        var limpio = Motivo(motivo, obligatorio: true);
        var candidatos = Candidatos();
        if (candidatos.Count == 0)
            throw new ReglaDeNegocioException("Ya han ganado todos los participantes: no queda nadie entre quien sortear.", "Participantes");
        return Extraer(candidatos, azar, limpio, ahora, administradorId);
    }

    /// <summary>
    /// El salón decide quién gana (entre los participantes, por su número): por ejemplo, el número que ha salido en un
    /// sorteo hecho en otro sitio. Si ya había ganador, hace falta el motivo y la extracción anterior se conserva en el
    /// historial.
    /// </summary>
    public ExtraccionSorteo ElegirGanador(int numero, string? motivo, DateTime ahora, int? administradorId)
    {
        if (Estado == EstadoSorteo.Cancelado)
            throw new ReglaDeNegocioException("El sorteo está cancelado.");
        ComprobarSinEntregar();
        if (Abierto)
            ComprobarPremios();
        var participante = _participantes.FirstOrDefault(p => p.Numero == numero)
            ?? throw new ReglaDeNegocioException($"El número {NumeroEnPantalla(numero)} no está en el sorteo: elige uno de los participantes.", "Numero");
        if (Ganador?.Es(participante) == true)
            throw new ReglaDeNegocioException($"El número {NumeroEnPantalla(numero)} ya es el ganador.", "Numero");
        var limpio = Motivo(motivo, obligatorio: Estado == EstadoSorteo.Realizado);

        var extraccion = new ExtraccionSorteo(this, participante, FormaGanador.ElegidoPorElSalon, ahora, _participantes.Count, limpio, administradorId);
        _extracciones.Add(extraccion);
        Estado = EstadoSorteo.Realizado;
        ActualizadoEn = ahora;
        return extraccion;
    }

    /// <summary>Anota que se ha avisado al ganador actual y por dónde.</summary>
    public void MarcarAvisado(CanalConfirmacion canal, DateTime ahora)
    {
        var ganador = Ganador ?? throw new ReglaDeNegocioException("Aún no hay ganador al que avisar.");
        if (!Enum.IsDefined(canal))
            throw new ReglaDeNegocioException("Elige correo o WhatsApp.");
        ganador.Avisar(canal, ahora);
        ActualizadoEn = ahora;
    }

    /// <summary>Anota que el ganador ya tiene su premio. Desde entonces el ganador no cambia.</summary>
    public void MarcarEntregado(DateTime ahora)
    {
        var ganador = Ganador ?? throw new ReglaDeNegocioException("Aún no hay ganador al que entregar el premio.");
        if (ganador.EntregadoEn is { } entregado)
            throw new ReglaDeNegocioException($"El premio ya se entregó el {entregado:dd/MM/yyyy}.");
        ganador.Entregar(ahora);
        ActualizadoEn = ahora;
    }

    public void Cancelar(string? motivo, DateTime ahora)
    {
        ComprobarAbierto("cancelarlo");
        MotivoCancelacion = Motivo(motivo, obligatorio: false);
        Estado = EstadoSorteo.Cancelado;
        ActualizadoEn = ahora;
    }

    /// <summary>Un sorteo con ganador forma parte del historial y no se borra (si no se va a hacer, se cancela).</summary>
    public void ComprobarQueSePuedeEliminar()
    {
        if (_extracciones.Count > 0)
            throw new ReglaDeNegocioException("Este sorteo ya tiene ganador y se conserva en el historial.");
    }

    /// <summary>Un aviso en la web entre dos fechas (incluidas), en español y en inglés.</summary>
    public AnuncioSorteo Anunciar(string? texto, string? textoEn, DateOnly desde, DateOnly hasta, DateTime ahora)
    {
        if (Estado == EstadoSorteo.Cancelado)
            throw new ReglaDeNegocioException("El sorteo está cancelado: no se puede anunciar.");
        var anuncio = new AnuncioSorteo(this, texto, textoEn, desde, hasta, ahora);
        _anuncios.Add(anuncio);
        ActualizadoEn = ahora;
        return anuncio;
    }

    public void QuitarAnuncio(int anuncioId, DateTime ahora)
    {
        _anuncios.Remove(Anuncio(anuncioId));
        ActualizadoEn = ahora;
    }

    /// <summary>Cambia el texto o las fechas de un anuncio.</summary>
    public void CambiarAnuncio(int anuncioId, string? texto, string? textoEn, DateOnly desde, DateOnly hasta, DateTime ahora)
    {
        if (Estado == EstadoSorteo.Cancelado)
            throw new ReglaDeNegocioException("El sorteo está cancelado: no se puede anunciar.");
        Anuncio(anuncioId).Cambiar(texto, textoEn, desde, hasta, ahora);
        ActualizadoEn = ahora;
    }

    /// <summary>
    /// Deja de enseñar un anuncio en la web desde hoy. Si ya se veía desde antes, queda en el historial hasta ayer
    /// («Terminado»); si aún no había empezado (o empezó hoy), se quita.
    /// </summary>
    public void TerminarAnuncio(int anuncioId, DateTime ahora)
    {
        var anuncio = Anuncio(anuncioId);
        var hoy = DateOnly.FromDateTime(ahora);
        if (anuncio.Hasta < hoy)
            throw new ReglaDeNegocioException("Ese anuncio ya no se ve en la web.");
        if (anuncio.Desde < hoy)
            anuncio.TerminarAntesDe(hoy);
        else
            _anuncios.Remove(anuncio);
        ActualizadoEn = ahora;
    }

    private AnuncioSorteo Anuncio(int anuncioId) =>
        _anuncios.FirstOrDefault(a => a.Id == anuncioId) ?? throw new ReglaDeNegocioException("Ese anuncio ya no está.");

    /// <summary>Los participantes que aún no han ganado, por su número.</summary>
    private List<ParticipanteSorteo> Candidatos() => [.. _participantes.Where(p => !HaGanado(p)).OrderBy(p => p.Numero).ThenBy(p => p.Id)];

    private ParticipanteSorteo Participante(int numero) =>
        _participantes.FirstOrDefault(p => p.Numero == numero)
        ?? throw new ReglaDeNegocioException($"El número {NumeroEnPantalla(numero)} ya no está en el sorteo.", "Participantes");

    /// <summary>El siguiente al más alto o, si se ha llegado al máximo, el primero libre.</summary>
    public int? SiguienteNumeroDisponible()
    {
        if (_participantes.Count == 0)
            return NumeroMinimo;
        var mayor = UltimoNumeroOcupado;
        if (mayor < LimiteNumero)
            return mayor + 1;
        var ocupados = _participantes.Select(p => p.Numero).ToHashSet();
        return Enumerable.Range(NumeroMinimo, LimiteNumero - NumeroMinimo + 1).Where(n => !ocupados.Contains(n)).Select(n => (int?)n).FirstOrDefault();
    }

    private int SiguienteNumero() => SiguienteNumeroDisponible() ?? throw new ReglaDeNegocioException("Ya están asignadas todas las papeletas.", "Numero");

    private void ComprobarCabida(int nuevos)
    {
        var maximo = DosCifras ? UltimoDeDosCifras + 1 : MaximoParticipantes;
        if (_participantes.Count + nuevos > maximo)
            throw new ReglaDeNegocioException($"Un sorteo admite hasta {maximo} participantes.", "Participantes");
    }

    private void ComprobarNumero(int numero, string campo)
    {
        if (numero < NumeroMinimo || numero > LimiteNumero)
            throw new ReglaDeNegocioException($"Los números van del {NumeroEnPantalla(NumeroMinimo)} al {LimiteNumero}.", campo);
    }

    private void ComprobarNumeroLibre(int numero, ParticipanteSorteo? excepto)
    {
        ComprobarNumero(numero, "Numero");
        if (_participantes.FirstOrDefault(p => p.Numero == numero && p != excepto) is { } otro)
            throw new ReglaDeNegocioException($"El número {NumeroEnPantalla(numero)} ya lo tiene {otro.NombreVisible ?? "otro participante"}.", "Numero");
    }

    private ExtraccionSorteo Extraer(List<ParticipanteSorteo> candidatos, Func<int, int> azar, string? motivo, DateTime ahora, int? administradorId)
    {
        var indice = azar(candidatos.Count);
        if (indice < 0 || indice >= candidatos.Count)
            throw new InvalidOperationException($"El azar ha dado {indice}, fuera de 0 a {candidatos.Count - 1}.");
        var extraccion = new ExtraccionSorteo(this, candidatos[indice], FormaGanador.AlAzar, ahora, candidatos.Count, motivo, administradorId);
        _extracciones.Add(extraccion);
        Estado = EstadoSorteo.Realizado;
        ActualizadoEn = ahora;
        return extraccion;
    }

    private void ComprobarAbierto(string accion)
    {
        if (Estado == EstadoSorteo.Realizado)
            throw new ReglaDeNegocioException($"El sorteo ya se ha realizado: no se puede {accion}.");
        if (Estado == EstadoSorteo.Cancelado)
            throw new ReglaDeNegocioException($"El sorteo está cancelado: no se puede {accion}.");
    }

    private void ComprobarPremios()
    {
        if (_premios.Count == 0)
            throw new ReglaDeNegocioException("Añade al menos un premio antes de sortear.", "Premio");
    }

    /// <summary>Entregado el premio, el ganador ya no cambia.</summary>
    private void ComprobarSinEntregar()
    {
        if (Ganador is { EntregadoEn: { } entregado } ganador)
            throw new ReglaDeNegocioException($"El premio ya se entregó a {ganador.Ganador} el {entregado:dd/MM/yyyy}: el ganador ya no cambia.");
    }

    private static string? Motivo(string? motivo, bool obligatorio)
    {
        var limpio = Texto.Opcional(motivo);
        if (obligatorio && limpio is null)
            throw new ReglaDeNegocioException("Indica el motivo (por ejemplo, «no ha respondido» o «no puede venir»).", "Motivo");
        if (limpio?.Length > LongitudMotivo)
            throw new ReglaDeNegocioException($"El motivo admite hasta {LongitudMotivo} caracteres.", "Motivo");
        return limpio;
    }

    private void Aplicar(DatosSorteo datos, DateTime ahora)
    {
        ArgumentNullException.ThrowIfNull(datos);
        var titulo = Texto.Obligatorio(datos.Titulo, LongitudTitulo, "El título", "Titulo");
        // Se publica en la web: como todo lo nuevo, en los dos idiomas
        var tituloEn = Texto.Obligatorio(datos.TituloEn, LongitudTitulo, "El título en inglés", "TituloEn");
        var descripcion = Texto.Opcional(datos.Descripcion);
        var descripcionEn = Texto.Opcional(datos.DescripcionEn);
        if (descripcion?.Length > LongitudDescripcion || descripcionEn?.Length > LongitudDescripcion)
            throw new ReglaDeNegocioException($"La descripción admite hasta {LongitudDescripcion} caracteres.", "Descripcion");
        if (descripcion is not null && descripcionEn is null)
            throw new ReglaDeNegocioException("Escribe también la descripción en inglés.", "DescripcionEn");
        var comoParticipar = TextoConParrafos(datos.ComoParticipar);
        var comoParticiparEn = TextoConParrafos(datos.ComoParticiparEn);
        if (comoParticipar?.Length > LongitudComoParticipar)
            throw new ReglaDeNegocioException($"«Cómo participar» admite hasta {LongitudComoParticipar} caracteres.", "ComoParticipar");
        if (comoParticiparEn?.Length > LongitudComoParticipar)
            throw new ReglaDeNegocioException($"«Cómo participar» en inglés admite hasta {LongitudComoParticipar} caracteres.", "ComoParticiparEn");
        if (comoParticipar is not null && comoParticiparEn is null)
            throw new ReglaDeNegocioException("Escribe también cómo participar en inglés.", "ComoParticiparEn");
        if (datos.FechaSorteo.Year < 2000)
            throw new ReglaDeNegocioException("Indica cuándo se sortea.", "FechaSorteo");

        if (datos.DosCifras is { } dosCifras && dosCifras != DosCifras)
        {
            if (dosCifras && UltimoNumeroOcupado > 100)
                throw new ReglaDeNegocioException($"La papeleta {UltimoNumeroOcupado} está asignada. Cámbiala antes de activar la numeración del 00 al 99.", "DosCifras");

            var numeroAnterior = dosCifras ? 100 : 0;
            var papeleta = _participantes.FirstOrDefault(p => p.Numero == numeroAnterior);
            papeleta?.Cambiar(dosCifras ? 0 : 100, papeleta.Nombre);
            DosCifras = dosCifras;
            NumerosHasta = dosCifras ? UltimoDeDosCifras : 100;
        }
        Titulo = titulo;
        TituloEn = tituloEn;
        Descripcion = descripcion;
        DescripcionEn = descripcionEn;
        ComoParticipar = comoParticipar;
        ComoParticiparEn = comoParticiparEn;
        FechaSorteo = datos.FechaSorteo.AddSeconds(-datos.FechaSorteo.Second).AddMilliseconds(-datos.FechaSorteo.Millisecond);
        ActualizadoEn = ahora;
    }

    /// <summary>
    /// Texto de varios párrafos: los saltos de línea del formulario («\r\n») cuentan como uno, igual que en el contador del
    /// navegador, y se guardan así.
    /// </summary>
    private static string? TextoConParrafos(string? valor) => Texto.Opcional(valor)?.ReplaceLineEndings("\n");
}

/// <summary>
/// Un premio del sorteo: un servicio del catálogo, un producto de la tienda o un producto de sorteo, con su cantidad y sus
/// textos del momento. Si luego se borra o cambia el servicio o el producto, el premio conserva lo que se sorteó.
/// </summary>
public sealed class PremioSorteo
{
    public const int LongitudNombre = 120;
    public const int LongitudDescripcion = 1000;
    public const int CantidadMaxima = 99;

    private PremioSorteo()
    {
    }

    internal PremioSorteo(Sorteo sorteo, DatosPremio datos, int cantidad)
    {
        if (!Enum.IsDefined(datos.Tipo))
            throw new ReglaDeNegocioException("Elige el premio: un servicio, un producto de la tienda o un producto de sorteo.", "Premio");
        Sorteo = sorteo;
        Tipo = datos.Tipo;
        ServicioId = datos.Tipo == TipoPremio.Servicio ? datos.Id : null;
        ProductoId = datos.Tipo == TipoPremio.Producto ? datos.Id : null;
        ProductoSorteoId = datos.Tipo == TipoPremio.ProductoSorteo ? datos.Id : null;
        Cantidad = cantidad;
        Actualizar(datos);
    }

    public int Id { get; private set; }

    public int SorteoId { get; private set; }

    public Sorteo? Sorteo { get; private set; }

    public TipoPremio Tipo { get; private set; }

    /// <summary>El servicio del catálogo, si sigue existiendo.</summary>
    public int? ServicioId { get; private set; }

    /// <summary>El producto de la tienda, si sigue existiendo.</summary>
    public int? ProductoId { get; private set; }

    /// <summary>El producto de sorteo, si sigue existiendo.</summary>
    public int? ProductoSorteoId { get; private set; }

    /// <summary>Nombre del momento: no cambia aunque cambie o se borre el servicio o el producto (salvo en sorteos abiertos).</summary>
    public string Nombre { get; private set; } = string.Empty;

    public string? NombreEn { get; private set; }

    public string? Descripcion { get; private set; }

    public string? DescripcionEn { get; private set; }

    public int Cantidad { get; private set; }

    /// <summary>El número del servicio o producto del premio; null si ya no existe.</summary>
    public int? ArticuloId => Tipo switch
    {
        TipoPremio.Servicio => ServicioId,
        TipoPremio.Producto => ProductoId,
        _ => ProductoSorteoId,
    };

    public string NombreEnIdioma(bool ingles) => ingles && NombreEn is { Length: > 0 } ? NombreEn : Nombre;

    public string? DescripcionEnIdioma(bool ingles) => ingles && DescripcionEn is { Length: > 0 } ? DescripcionEn : Descripcion;

    /// <summary>«2 × Champú» o «Champú».</summary>
    public string TextoEnIdioma(bool ingles) => Cantidad > 1 ? $"{Cantidad} × {NombreEnIdioma(ingles)}" : NombreEnIdioma(ingles);

    /// <summary>
    /// Une los premios como se diría: «Corte, Champú y Cena para dos» o, en inglés, «Cut, Shampoo and Dinner for two».
    /// En español, «e» delante de palabra que empieza por el sonido «i» («Corte e Hidratación»).
    /// </summary>
    public static string Unir(IEnumerable<string> partes, bool ingles)
    {
        var lista = partes.Where(p => !string.IsNullOrWhiteSpace(p)).ToList();
        if (lista.Count < 2)
            return lista.FirstOrDefault() ?? string.Empty;
        var ultimo = lista[^1];
        var y = ingles ? "and" : EmpiezaPorI(ultimo) ? "e" : "y";
        return $"{string.Join(", ", lista.Take(lista.Count - 1))} {y} {ultimo}";
    }

    internal bool Es(TipoPremio tipo, int id) => Tipo == tipo && ArticuloId == id;

    internal void Sumar(int cantidad)
    {
        if (Cantidad + cantidad > CantidadMaxima)
            throw new ReglaDeNegocioException($"«{Nombre}» ya está en el sorteo ({Cantidad}); en total no pueden ser más de {CantidadMaxima}.", "Cantidad");
        Cantidad += cantidad;
    }

    /// <summary>Copia el nombre y la descripción del momento. Devuelve si ha cambiado algo.</summary>
    internal bool Actualizar(DatosPremio datos)
    {
        var nombre = Comun.Texto.Obligatorio(datos.Nombre, LongitudNombre, "El nombre del premio", "Premio");
        var nombreEn = Recortar(Comun.Texto.Opcional(datos.NombreEn), LongitudNombre);
        var descripcion = Recortar(Comun.Texto.Opcional(datos.Descripcion), LongitudDescripcion);
        var descripcionEn = Recortar(Comun.Texto.Opcional(datos.DescripcionEn), LongitudDescripcion);
        var cambiado = nombre != Nombre || nombreEn != NombreEn || descripcion != Descripcion || descripcionEn != DescripcionEn;
        Nombre = nombre;
        NombreEn = nombreEn;
        Descripcion = descripcion;
        DescripcionEn = descripcionEn;
        return cambiado;
    }

    private static string? Recortar(string? texto, int maximo) => texto?.Length > maximo ? texto[..maximo] : texto;

    /// <summary>
    /// «i…», «í…», «hi…» o «hí…», salvo «hia…», «hie…» o «hio…» (hiato, hielo), que suenan «y». Con cantidad («2 × Iluminador»)
    /// lo que sigue es el número, así que va «y».
    /// </summary>
    private static bool EmpiezaPorI(string texto)
    {
        var palabra = texto.TrimStart().ToLowerInvariant();
        if (palabra.StartsWith('i') || palabra.StartsWith('í'))
            return true;
        return (palabra.StartsWith("hi", StringComparison.Ordinal) || palabra.StartsWith("hí", StringComparison.Ordinal))
            && !(palabra.Length > 2 && "aeoáéó".Contains(palabra[2], StringComparison.Ordinal));
    }
}

/// <summary>
/// Quien entra en un sorteo, con su número (único en el sorteo): un cliente con su ficha o un número metido a mano, con el
/// nombre de quien lo tiene si se sabe.
/// </summary>
public sealed class ParticipanteSorteo
{
    public const int LongitudNombre = 120;

    private ParticipanteSorteo()
    {
    }

    internal ParticipanteSorteo(Cliente cliente, int numero, DateTime ahora)
    {
        Cliente = cliente;
        ClienteId = cliente.Id;
        Numero = numero;
        AnadidoEn = ahora;
    }

    internal ParticipanteSorteo(int numero, string? nombre, DateTime ahora)
    {
        Numero = numero;
        Nombre = NombreValido(nombre, "Numeros");
        AnadidoEn = ahora;
    }

    public int Id { get; private set; }

    public int SorteoId { get; private set; }

    /// <summary>La ficha del cliente; null en los números metidos a mano.</summary>
    public int? ClienteId { get; private set; }

    public Cliente? Cliente { get; private set; }

    /// <summary>Su número en el sorteo.</summary>
    public int Numero { get; private set; }

    /// <summary>En un número metido a mano, quién lo tiene (opcional). Los clientes llevan el nombre de su ficha.</summary>
    public string? Nombre { get; private set; }

    public DateTime AnadidoEn { get; private set; }

    /// <summary>El nombre de la ficha o el escrito a mano; null en un número sin nombre.</summary>
    public string? NombreVisible => Cliente?.NombreCompleto is { Length: > 0 } nombre ? nombre : Nombre;

    /// <summary>«Nº 7 · Ana López» o, sin nombre, «Nº 7».</summary>
    public string Etiqueta => EtiquetaPara(false);

    public string EtiquetaPara(bool dosCifras)
    {
        var numero = Sorteo.FormatearNumero(Numero, dosCifras);
        return NombreVisible is { } nombre ? $"Nº {numero} · {nombre}" : $"Nº {numero}";
    }

    internal void Cambiar(int numero, string? nombre)
    {
        // Primero se comprueba todo: si el nombre no vale, no cambia nada
        var limpio = ClienteId is null ? NombreValido(nombre, "Nombre") : Nombre;
        Numero = numero;
        Nombre = limpio;
    }

    internal static string? NombreValido(string? nombre, string campo)
    {
        var limpio = Texto.Opcional(nombre);
        if (limpio?.Length > LongitudNombre)
            throw new ReglaDeNegocioException($"El nombre de quien tiene el número admite hasta {LongitudNombre} caracteres.", campo);
        return limpio;
    }
}

/// <summary>
/// Una extracción del sorteo: quién ganó y con qué número, cuándo, cómo (al azar entre cuántos, o elegido por el salón),
/// por qué se repitió si hubo una anterior, si se le avisó y por dónde, y cuándo recibió el premio. Guarda el nombre del
/// ganador del momento.
/// </summary>
public sealed class ExtraccionSorteo
{
    private ExtraccionSorteo()
    {
    }

    internal ExtraccionSorteo(Sorteo sorteo, ParticipanteSorteo ganador, FormaGanador forma, DateTime fecha, int participantes, string? motivo, int? administradorId)
    {
        Sorteo = sorteo;
        ClienteId = ganador.ClienteId;
        Numero = ganador.Numero;
        Ganador = ganador.NombreVisible ?? (ganador.ClienteId is { } clienteId ? $"Cliente {clienteId}" : NombreSinNombre(ganador.Numero));
        Forma = forma;
        Fecha = fecha;
        Participantes = participantes;
        Motivo = motivo;
        AdministradorId = administradorId;
    }

    public int Id { get; private set; }

    public int SorteoId { get; private set; }

    public Sorteo? Sorteo { get; private set; }

    /// <summary>La ficha del ganador; null si se ha borrado (queda su nombre).</summary>
    public int? ClienteId { get; private set; }

    public Cliente? Cliente { get; private set; }

    public string Ganador { get; private set; } = string.Empty;

    /// <summary>El número con el que ganó; null en extracciones de antes de que hubiera números cuyo participante ya no está.</summary>
    public int? Numero { get; private set; }

    /// <summary>«Nº 7 · Ana López», «Nº 7» (un número sin nombre) o, sin número, el nombre.</summary>
    public string Etiqueta => EtiquetaPara(Sorteo?.DosCifras ?? false);

    public string EtiquetaPara(bool dosCifras)
    {
        if (Numero is not { } numero)
            return Ganador;
        var numeroVisible = global::PeluqueriaLucia.Domain.Sorteos.Sorteo.FormatearNumero(numero, dosCifras);
        var etiqueta = $"Nº {numeroVisible}";
        return Ganador == NombreSinNombre(numero) ? etiqueta : $"{etiqueta} · {Ganador}";
    }

    public FormaGanador Forma { get; private set; }

    public DateTime Fecha { get; private set; }

    /// <summary>Entre cuántos se sorteó (los que aún no habían ganado).</summary>
    public int Participantes { get; private set; }

    /// <summary>Por qué se repitió el sorteo o se eligió otro ganador.</summary>
    public string? Motivo { get; private set; }

    public int? AdministradorId { get; private set; }

    public CanalConfirmacion? AvisoCanal { get; private set; }

    public DateTime? AvisadoEn { get; private set; }

    /// <summary>Cuándo recibió el premio. Null mientras no se le ha dado.</summary>
    public DateTime? EntregadoEn { get; private set; }

    /// <summary>
    /// Es la extracción de ese participante: por su número o, en las extracciones de antes de que hubiera números, por su
    /// ficha.
    /// </summary>
    public bool Es(ParticipanteSorteo participante) =>
        Numero is { } numero ? numero == participante.Numero : ClienteId is { } clienteId && clienteId == participante.ClienteId;

    internal void Avisar(CanalConfirmacion canal, DateTime ahora)
    {
        AvisoCanal = canal;
        AvisadoEn = ahora;
    }

    /// <summary>Cómo se guarda el ganador cuando es un número sin nombre: «Nº 7».</summary>
    private static string NombreSinNombre(int numero) => $"Nº {numero}";

    internal void Entregar(DateTime ahora) => EntregadoEn = ahora;
}

/// <summary>Aviso del sorteo en la web pública entre dos fechas (incluidas), en español y en inglés.</summary>
public sealed class AnuncioSorteo
{
    public const int LongitudTexto = 500;

    /// <summary>Lo más que puede durar un anuncio.</summary>
    public const int DiasMaximos = 366;

    private AnuncioSorteo()
    {
    }

    internal AnuncioSorteo(Sorteo sorteo, string? texto, string? textoEn, DateOnly desde, DateOnly hasta, DateTime ahora)
    {
        Sorteo = sorteo;
        CreadoEn = ahora;
        Cambiar(texto, textoEn, desde, hasta, ahora);
    }

    internal void Cambiar(string? texto, string? textoEn, DateOnly desde, DateOnly hasta, DateTime ahora)
    {
        var nuevo = Comun.Texto.Obligatorio(texto, LongitudTexto, "El texto del anuncio", "TextoAnuncio");
        var nuevoEn = Comun.Texto.Obligatorio(textoEn, LongitudTexto, "El texto en inglés", "TextoAnuncioEn");
        if (hasta < desde)
            throw new ReglaDeNegocioException("La fecha de fin tiene que ser posterior a la de inicio.", "HastaAnuncio");
        if (hasta < DateOnly.FromDateTime(ahora))
            throw new ReglaDeNegocioException("El anuncio terminaría antes de hoy: elige otra fecha de fin.", "HastaAnuncio");
        if (hasta.DayNumber - desde.DayNumber >= DiasMaximos)
            throw new ReglaDeNegocioException("Un anuncio puede estar en la web hasta un año.", "HastaAnuncio");
        Texto = nuevo;
        TextoEn = nuevoEn;
        Desde = desde;
        Hasta = hasta;
    }

    /// <summary>Lo deja en el historial hasta el día anterior a <paramref name="dia"/>.</summary>
    internal void TerminarAntesDe(DateOnly dia) => Hasta = dia.AddDays(-1);

    public int Id { get; private set; }

    public int SorteoId { get; private set; }

    public Sorteo? Sorteo { get; private set; }

    public string Texto { get; private set; } = string.Empty;

    public string? TextoEn { get; private set; }

    public DateOnly Desde { get; private set; }

    public DateOnly Hasta { get; private set; }

    public DateTime CreadoEn { get; private set; }

    public bool VisibleEl(DateOnly dia) => Desde <= dia && dia <= Hasta;

    public string TextoEnIdioma(bool ingles) => ingles && TextoEn is { Length: > 0 } ? TextoEn : Texto;
}
