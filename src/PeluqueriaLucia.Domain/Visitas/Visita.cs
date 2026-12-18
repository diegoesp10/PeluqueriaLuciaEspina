using PeluqueriaLucia.Domain.Bonos;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Productos;

namespace PeluqueriaLucia.Domain.Visitas;

public sealed class Visita
{
    /// <summary>Tope del efectivo entregado, para frenar un cero de más.</summary>
    public const decimal EntregadoMaximo = 10_000m;

    private readonly List<LineaVisita> _lineas = [];
    private readonly List<LineaProductoVisita> _productos = [];

    private Visita()
    {
    }

    public int Id { get; private set; }

    public DateTime Fecha { get; private set; }

    public int? ClienteId { get; private set; }

    public Cliente? Cliente { get; private set; }

    public Guid? ReservaId { get; private set; }

    /// <summary>Forma de pago prevista al registrar la visita; al cobrar queda la definitiva.</summary>
    public FormaPago FormaPago { get; private set; }

    public EstadoVisita Estado { get; private set; }

    public decimal? TotalEfectivo { get; private set; }

    public decimal? TotalTarjeta { get; private set; }

    /// <summary>Solo en pagos en efectivo o mixtos, para el ticket; null si no se escribió o la visita se cobró antes de guardarlo.</summary>
    public decimal? EfectivoEntregado { get; private set; }

    public decimal? Cambio => EfectivoEntregado is { } entregado ? entregado - (TotalEfectivo ?? 0) : null;

    /// <summary>Tipo de IVA conservado de los tickets antiguos; null utiliza la configuración del negocio.</summary>
    public decimal? PorcentajeIva { get; private set; }

    public IReadOnlyList<LineaVisita> Lineas => _lineas;

    public IReadOnlyList<LineaProductoVisita> Productos => _productos;

    public decimal TotalServicios => _lineas.Sum(l => l.Precio);

    public decimal TotalProductos => _productos.Sum(p => p.Importe);

    public decimal Total => TotalServicios + TotalProductos;

    public int UnidadesProductos => _productos.Sum(p => p.Cantidad);

    public bool EstaCobrada => Estado == EstadoVisita.Cobrada;

    /// <summary><paramref name="precios"/> y <paramref name="conBono"/>, por servicio; lo pagado con bono no necesita precio.</summary>
    public static Visita Registrar(
        Cliente cliente, DateTime fecha, FormaPago formaPago, IReadOnlyCollection<Servicio> servicios,
        IReadOnlyDictionary<int, decimal>? precios = null, IReadOnlyCollection<ProductoPedido>? productos = null,
        IReadOnlyDictionary<int, PagoConBono>? conBono = null)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        productos ??= [];
        if (servicios.Count == 0 && productos.Count == 0)
            throw new ReglaDeNegocioException("Elige al menos un servicio o un producto.", "Servicios");
        if (servicios.FirstOrDefault(s => !s.Activo) is { } archivado)
            throw new ReglaDeNegocioException($"«{archivado.Nombre}» está archivado y ya no se ofrece.", "Servicios");
        if (servicios.FirstOrDefault(s => s.EsBono) is { } bono)
            throw new ReglaDeNegocioException(SoloDesdeLaFicha(bono), "Servicios");
        ComprobarFormaPago(formaPago);

        var visita = new Visita
        {
            Cliente = cliente,
            ClienteId = cliente.Id,
            Fecha = fecha,
            FormaPago = formaPago,
            Estado = EstadoVisita.Pendiente,
        };
        foreach (var servicio in servicios)
        {
            if (conBono?.GetValueOrDefault(servicio.Id) is { } pago)
                visita.AgregarConBono(servicio, pago);
            else
                visita._lineas.Add(LineaVisita.Desde(servicio, precios is not null && precios.TryGetValue(servicio.Id, out var precio) ? precio : null));
        }
        foreach (var pedido in productos)
            visita.AgregarProducto(pedido.Producto, pedido.Cantidad, pedido.PrecioUnitario, pedido.Uso);
        return visita;
    }

    public static Visita DesdeCita(Cliente cliente, Guid reservaId, DateTime fecha, Servicio? servicio)
    {
        ArgumentNullException.ThrowIfNull(cliente);
        var visita = new Visita
        {
            Cliente = cliente,
            ClienteId = cliente.Id,
            ReservaId = reservaId,
            Fecha = fecha,
            FormaPago = FormaPago.Efectivo,
            Estado = EstadoVisita.Pendiente,
        };
        if (servicio is { Activo: true, Precio: > 0, EsBono: false })
            visita._lineas.Add(LineaVisita.Desde(servicio));
        return visita;
    }

    internal static Visita AbrirVenta(Cliente cliente, DateTime fecha) => new()
    {
        Cliente = cliente,
        ClienteId = cliente.Id,
        Fecha = fecha,
        FormaPago = FormaPago.Efectivo,
        Estado = EstadoVisita.Pendiente,
    };

    public void VincularCita(Guid reservaId)
    {
        if (ReservaId is { } actual && actual != reservaId)
            throw new ReglaDeNegocioException("Esta visita ya es de otra cita.");
        ReservaId = reservaId;
    }

    public LineaVisita AgregarServicio(Servicio servicio, decimal? precio = null)
    {
        ComprobarQueSeAnade(servicio);
        var linea = LineaVisita.Desde(servicio, precio);
        _lineas.Add(linea);
        return linea;
    }

    /// <summary>Añade el servicio ya pagado con el bono, a 0,00 €.</summary>
    public LineaVisita AgregarConBono(Servicio servicio, PagoConBono pago)
    {
        ComprobarQueSeAnade(servicio);
        ComprobarBono(servicio.Id, servicio.Nombre, pago);
        var linea = LineaVisita.Pagada(servicio, pago.Bono);
        _lineas.Add(linea);
        return linea;
    }

    /// <summary>Solo para <see cref="BonoCliente.Dar"/>, que crea a la vez el bono del cliente.</summary>
    internal LineaVisita VenderBono(Servicio bono, decimal precio)
    {
        ComprobarPendiente("añadir un bono", "Bono");
        var linea = LineaVisita.Desde(bono, precio);
        _lineas.Add(linea);
        return linea;
    }

    public void PagarConBono(int lineaId, PagoConBono pago)
    {
        ComprobarPendiente("pagar con un bono", "Servicios");
        var linea = _lineas.FirstOrDefault(l => l.Id == lineaId)
            ?? throw new ReglaDeNegocioException("Ese servicio ya no está en la visita.", "Servicios");
        if (linea.ConBono)
            throw new ReglaDeNegocioException($"«{linea.Nombre}» ya se paga con un bono.", "Servicios");
        ComprobarBono(linea.ServicioId, linea.Nombre, pago);
        linea.PagarConBono(pago.Bono.Id);
    }

    public void QuitarBono(int lineaId, decimal precio)
    {
        ComprobarPendiente("cambiar cómo se paga", "Servicios");
        var linea = _lineas.FirstOrDefault(l => l.Id == lineaId && l.ConBono)
            ?? throw new ReglaDeNegocioException("Ese servicio ya no se paga con bono.", "Servicios");
        linea.QuitarBono(precio);
    }

    public void QuitarServicio(int lineaId)
    {
        ComprobarPendiente("quitar servicios", "Servicios");
        var linea = _lineas.FirstOrDefault(l => l.Id == lineaId)
            ?? throw new ReglaDeNegocioException("Ese servicio ya no está en la visita.", "Servicios");
        if (_lineas.Count == 1 && _productos.Count == 0)
            throw new ReglaDeNegocioException("La visita se quedaría vacía. Si ya no hace falta, elimínala.", "Servicios");
        _lineas.Remove(linea);
    }

    /// <summary>Precios por número de línea; las que ya no están se pasan por alto y lo usado en el servicio sigue a 0,00 €.</summary>
    public void CambiarPrecios(IReadOnlyDictionary<int, decimal>? servicios, IReadOnlyDictionary<int, decimal>? productos)
    {
        var deServicios = (servicios ?? new Dictionary<int, decimal>())
            .Select(p => (Linea: _lineas.FirstOrDefault(l => l.Id == p.Key), Precio: p.Value))
            .Where(p => p.Linea is { ConBono: false })
            .ToList();
        var deProductos = (productos ?? new Dictionary<int, decimal>())
            .Select(p => (Linea: _productos.FirstOrDefault(l => l.Id == p.Key), Precio: p.Value))
            .Where(p => p.Linea is { Incluido: false })
            .ToList();
        if (deServicios.Count == 0 && deProductos.Count == 0)
            return;
        ComprobarPendiente("cambiar los precios", "Precios");

        // Primero se comprueban todos; solo si valen, se cambian
        foreach (var (linea, precio) in deServicios)
            LineaVisita.PrecioValido(precio, linea!.Nombre);
        foreach (var (linea, precio) in deProductos)
            LineaProductoVisita.PrecioValido(precio, linea!.Nombre);
        deServicios.ForEach(p => p.Linea!.CambiarPrecio(p.Precio));
        deProductos.ForEach(p => p.Linea!.CambiarPrecio(p.Precio));
    }

    public LineaProductoVisita AgregarProducto(Producto producto, int cantidad, decimal? precioUnitario = null, UsoProducto uso = UsoProducto.Venta)
    {
        ArgumentNullException.ThrowIfNull(producto);
        ComprobarPendiente("añadir productos");
        if (!producto.Activo)
            throw new ReglaDeNegocioException($"«{producto.Nombre}» está archivado y ya no se vende.", "Productos");

        var nueva = LineaProductoVisita.Desde(producto, cantidad, precioUnitario, uso);

        var existente = _productos.FirstOrDefault(p => p.ProductoId == producto.Id && p.Uso == nueva.Uso && p.PrecioUnitario == nueva.PrecioUnitario);
        if (existente is null)
        {
            _productos.Add(nueva);
            return nueva;
        }

        existente.Sumar(cantidad);
        return existente;
    }

    public void QuitarProducto(int lineaId)
    {
        ComprobarPendiente("quitar productos");
        var linea = _productos.FirstOrDefault(p => p.Id == lineaId)
            ?? throw new ReglaDeNegocioException("Ese producto ya no está en la visita.", "Productos");
        if (_lineas.Count == 0 && _productos.Count == 1)
            throw new ReglaDeNegocioException("La visita se quedaría vacía. Si ya no hace falta, elimínala.", "Productos");
        _productos.Remove(linea);
    }

    /// <summary><paramref name="existencias"/>: los productos de la visita, para descontar su stock (puede quedar en negativo).</summary>
    public IReadOnlyList<MovimientoStock> Cobrar(
        FormaPago formaPago, decimal? efectivo, decimal? tarjeta,
        IReadOnlyCollection<Producto>? existencias = null, DateTime? ahora = null, int? administradorId = null,
        decimal? entregado = null)
    {
        if (EstaCobrada)
            throw new ReglaDeNegocioException("Esta visita ya estaba cobrada.");
        if (_lineas.Count == 0 && _productos.Count == 0)
            throw new ReglaDeNegocioException("La visita no tiene servicios ni productos que cobrar.");
        ComprobarFormaPago(formaPago);

        var total = Total;
        decimal enEfectivo, conTarjeta;
        switch (formaPago)
        {
            case FormaPago.Mixto:
                enEfectivo = Redondear(efectivo ?? 0);
                conTarjeta = Redondear(tarjeta ?? 0);
                if (enEfectivo < 0 || conTarjeta < 0)
                    throw new ReglaDeNegocioException("Los importes no pueden ser negativos.");
                if (enEfectivo == 0 || conTarjeta == 0)
                    throw new ReglaDeNegocioException("En un pago mixto hay que poner una parte en efectivo y otra con tarjeta.");
                if (enEfectivo + conTarjeta != total)
                    throw new ReglaDeNegocioException(
                        $"Efectivo y tarjeta suman {enEfectivo + conTarjeta:0.00} € y el total es {total:0.00} €.");
                break;
            case FormaPago.Tarjeta:
                enEfectivo = 0;
                conTarjeta = total;
                break;
            default:
                enEfectivo = total;
                conTarjeta = 0;
                break;
        }

        // Lo que da el cliente en efectivo: tiene que llegar a lo que paga en efectivo
        decimal? dado = null;
        if (entregado is { } escrito && enEfectivo > 0)
        {
            var valor = Redondear(escrito);
            if (valor < enEfectivo)
                throw new ReglaDeNegocioException(
                    $"Lo que te da ({valor:0.00} €) no llega a lo que paga en efectivo ({enEfectivo:0.00} €). Corrígelo o déjalo vacío.", "Entregado");
            if (valor > EntregadoMaximo)
                throw new ReglaDeNegocioException("Lo que te da no puede pasar de 10.000 €: revisa que no sobre un cero.", "Entregado");
            dado = valor;
        }

        // Todo se comprueba antes de descontar nada: si algo no vale, la visita y el stock quedan como estaban
        var salidas = _productos
            .Where(p => p.DescuentaStock)
            .GroupBy(p => (p.ProductoId, Venta: !p.Incluido))
            .Select(g => (Producto: existencias?.FirstOrDefault(e => e.Id == g.Key.ProductoId)
                ?? throw new InvalidOperationException($"Falta el producto {g.Key.ProductoId} para descontar su stock al cobrar la visita."),
                g.Key.Venta, Unidades: g.Sum(p => p.Cantidad)))
            .ToList();
        var momento = ahora ?? Fecha;
        var movimientos = salidas
            .Select(s => s.Venta
                ? s.Producto.Vender(s.Unidades, Id, momento, administradorId)
                : s.Producto.UsarEnVisita(s.Unidades, Id, momento, administradorId))
            .ToList();

        TotalEfectivo = enEfectivo;
        TotalTarjeta = conTarjeta;
        EfectivoEntregado = dado;
        FormaPago = formaPago;
        Estado = EstadoVisita.Cobrada;
        return movimientos;
    }

    /// <summary>Una visita cobrada forma parte de la caja.</summary>
    public void ComprobarQueSePuedeEliminar()
    {
        if (EstaCobrada)
            throw new ReglaDeNegocioException("No se puede eliminar una visita que ya está cobrada.");
    }

    private void ComprobarQueSeAnade(Servicio servicio)
    {
        ArgumentNullException.ThrowIfNull(servicio);
        ComprobarPendiente("añadir servicios", "Servicios");
        if (!servicio.Activo)
            throw new ReglaDeNegocioException($"«{servicio.Nombre}» está archivado y ya no se ofrece.", "Servicios");
        if (servicio.EsBono)
            throw new ReglaDeNegocioException(SoloDesdeLaFicha(servicio), "Servicios");
    }

    private void ComprobarBono(int servicioId, string nombre, PagoConBono pago)
    {
        ArgumentNullException.ThrowIfNull(pago);
        if (pago.Bono.ClienteId != ClienteId)
            throw new ReglaDeNegocioException("Ese bono es de otro cliente.", "Servicios");
        pago.Bono.ComprobarDisponible(servicioId, nombre, pago.Usados);
    }

    private void ComprobarPendiente(string accion, string campo = "Productos")
    {
        if (EstaCobrada)
            throw new ReglaDeNegocioException($"La visita ya está cobrada: no se pueden {accion}.", campo);
    }

    private static void ComprobarFormaPago(FormaPago formaPago)
    {
        if (!Enum.IsDefined(formaPago))
            throw new ReglaDeNegocioException("La forma de pago no es válida.", nameof(FormaPago));
    }

    private static decimal Redondear(decimal importe) => decimal.Round(importe, 2, MidpointRounding.AwayFromZero);

    private static string SoloDesdeLaFicha(Servicio bono) =>
        $"«{bono.Nombre}» es un bono: se da desde la ficha del cliente, con «Dar un bono».";
}
