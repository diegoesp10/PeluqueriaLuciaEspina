using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Bonos;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Bonos;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Productos;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Application.Visitas;

public sealed class VisitasService(
    IVisitaRepositorio visitas,
    IClienteRepositorio clientes,
    IServicioRepositorio servicios,
    IProductoRepositorio productos,
    IExportadorVisitas exportador,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj,
    Gastos.IGastoRepositorio? gastos = null,
    IBonoClienteRepositorio? bonos = null)
{
    private readonly RetiradaVisitas _retirada = new(visitas, bonos);

    public const int TamanoPagina = 30;

    public Task<Pagina<Visita>> ListarAsync(FiltroVisitas filtro, int pagina, CancellationToken ct = default) =>
        visitas.ListarAsync(filtro, Pagina<Visita>.Normalizar(pagina), TamanoPagina, ct);

    public Task<ResumenVisitas> ResumirAsync(FiltroVisitas filtro, CancellationToken ct = default) =>
        visitas.ResumirAsync(filtro, ct);

    public Task<Pagina<Apunte>> ListarApuntesAsync(FiltroVisitas filtro, int pagina, CancellationToken ct = default) =>
        visitas.ListarApuntesAsync(filtro, Pagina<Apunte>.Normalizar(pagina), TamanoPagina, ct);

    public Task<Visita?> ObtenerAsync(int id, CancellationToken ct = default) => visitas.ObtenerAsync(id, ct);

    public Task<IReadOnlyList<Visita>> DelDiaAsync(DateOnly dia, CancellationToken ct = default) =>
        visitas.ListarTodasAsync(FiltroVisitas.Dia(dia), ct);

    public Task<ReservaCita?> CitaAsync(Guid reservaId, CancellationToken ct = default) => visitas.CitaAsync(reservaId, ct);

    public Task<IReadOnlyList<ReservaCita>> CitasPorCobrarAsync(DateOnly dia, CancellationToken ct = default) =>
        visitas.CitasPorCobrarAsync(dia, ct);

    public Task<Resultado<int>> RegistrarAsync(NuevaVisita datos, CancellationToken ct = default) =>
        Resultado.ProtegerAsync<int>(async () =>
        {
            var cliente = await clientes.ObtenerAsync(datos.ClienteId, ct);
            if (cliente is null)
                return new Error("Elige un cliente.", "ClienteId");

            var ids = datos.ServicioIds.Distinct().ToList();
            var elegidos = await servicios.ObtenerVariosAsync(ids, ct);
            if (elegidos.Count != ids.Count)
                return new Error("Alguno de los servicios elegidos ya no existe. Vuelve a cargar la página.", "Servicios");

            var pedidos = datos.Productos ?? [];
            var idsProductos = pedidos.Select(p => p.ProductoId).Distinct().ToList();
            IReadOnlyList<Producto> existencias = idsProductos.Count == 0 ? [] : await productos.ObtenerVariosAsync(idsProductos, ct);
            if (existencias.Count != idsProductos.Count)
                return new Error("Alguno de los productos elegidos ya no existe. Vuelve a cargar la página.", "Productos");

            // Se respeta el orden en que se marcaron para que el ticket salga igual que en pantalla
            var ordenados = ids.Select(id => elegidos.First(s => s.Id == id)).ToList();
            var pedidosVisita = pedidos.Select(p => new ProductoPedido(existencias.First(e => e.Id == p.ProductoId), p.Cantidad, p.PrecioUnitario, p.Uso)).ToList();
            var conBono = await PagosConBonoAsync(cliente.Id, ordenados.Where(s => datos.ConBono?.Contains(s.Id) == true).ToList(), ct);
            var visita = Visita.Registrar(cliente, datos.Fecha, datos.FormaPago, ordenados, datos.Precios, pedidosVisita, conBono);
            visitas.Agregar(visita);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(visita.Id);
        });

    /// <summary>Usa la visita de la cita, o la del cliente ese día (que queda enlazada), o una nueva; la cita se completa al cobrarla.</summary>
    public Task<Resultado<int>> AbrirDesdeCitaAsync(Guid reservaId, CancellationToken ct = default) =>
        Resultado.ProtegerAsync<int>(async () =>
        {
            var cita = await visitas.CitaAsync(reservaId, ct);
            if (cita is null)
                return Error.NoEncontrado("La cita");
            if (cita.Origen == OrigenCita.Bloqueo || cita.Estado is not (EstadoCita.Confirmada or EstadoCita.Completada))
                return new Error("Solo se cobran las citas confirmadas.");
            if (cita.PendienteVinculacion)
                return new Error("Antes de cobrarla, vincula la cita a la ficha del cliente. Busca su aviso en «Contactos que necesitan revisión» o en «Avisos ignorados».");

            if (await visitas.DeCitaAsync(reservaId, ct) is { } suya)
                return Resultado.Ok(suya.Id);

            if (cita.ClienteId is { } clienteId && await visitas.SinCitaDelDiaAsync(clienteId, cita.Inicio, ct) is { } aparte)
            {
                aparte.VincularCita(reservaId);
                if (aparte.EstaCobrada)
                    Completar(cita, null);
                await unidadDeTrabajo.GuardarCambiosAsync(ct);
                return Resultado.Ok(aparte.Id);
            }

            var cliente = cita.ClienteId is { } id ? await clientes.ObtenerAsync(id, ct) : await FichaParaCitaAsync(cita, ct);
            if (cliente is null)
                return new Error("La ficha del cliente de esta cita ya no existe.");
            var servicio = cita.ServicioId is { } servicioId ? await servicios.ObtenerAsync(servicioId, ct) : null;
            var visita = Visita.DesdeCita(cliente, reservaId, cita.Inicio, servicio);
            visitas.Agregar(visita);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(visita.Id);
        });

    public Task<Resultado> GuardarPreciosAsync(int id, PreciosVisita precios, CancellationToken ct = default) =>
        EditarAsync(id, precios, _ => Task.CompletedTask, ct);

    public Task<Resultado> AgregarServicioAsync(int id, int servicioId, decimal? precio, PreciosVisita? precios = null, CancellationToken ct = default) =>
        EditarAsync(id, precios, async visita =>
        {
            var servicio = await servicios.ObtenerAsync(servicioId, ct)
                ?? throw new ReglaDeNegocioException("Elige un servicio de la lista.", "ServicioId");
            visita.AgregarServicio(servicio, precio);
        }, ct);

    /// <summary>Si es la venta de un bono, el cliente lo pierde, siempre que no se haya empezado a gastar.</summary>
    public Task<Resultado> QuitarServicioAsync(int id, int lineaId, PreciosVisita? precios = null, CancellationToken ct = default) =>
        EditarAsync(id, precios, async visita =>
        {
            var linea = visita.Lineas.FirstOrDefault(l => l.Id == lineaId);
            var vendidos = linea is null || bonos is null ? [] : (await bonos.VendidosEnVisitaAsync(id, ct)).Where(b => b.BonoId == linea.ServicioId).ToList();
            visita.QuitarServicio(lineaId);
            if (vendidos.Count == 0)
                return;

            var usos = await bonos!.UsosAsync(vendidos.Select(b => b.Id).ToList(), ct);
            var libre = vendidos.FirstOrDefault(b => usos.All(u => u.BonoClienteId != b.Id))
                ?? throw new ReglaDeNegocioException($"«{linea!.Nombre}» ya se ha empezado a gastar: deja de pagar con él sus servicios antes de quitarlo.", "Servicios");
            bonos.Eliminar(libre);
        }, ct);

    /// <summary>El servicio pasa a 0,00 € y cuenta como gastado; se puede deshacer hasta cobrar la visita.</summary>
    public Task<Resultado> PagarConBonoAsync(int id, int lineaId, int bonoClienteId, PreciosVisita? precios = null, CancellationToken ct = default) =>
        EditarAsync(id, precios, async visita =>
        {
            var bono = bonos is null ? null : await bonos.ObtenerAsync(bonoClienteId, ct);
            var linea = visita.Lineas.FirstOrDefault(l => l.Id == lineaId);
            if (bono is null || linea is null)
                throw new ReglaDeNegocioException("Ese bono o ese servicio ya no están. Vuelve a cargar la página.", "Servicios");
            var usados = (await bonos!.UsosAsync([bono.Id], ct)).Count(u => u.ServicioId == linea.ServicioId && u.LineaId != lineaId);
            visita.PagarConBono(lineaId, new(bono, usados));
        }, ct);

    /// <summary>Paga con un bono del cliente ese servicio de la visita; si no está sin pagar en ella, lo añade ya pagado.</summary>
    public Task<Resultado> DescontarBonoAsync(int id, int servicioId, PreciosVisita? precios = null, CancellationToken ct = default) =>
        EditarAsync(id, precios, async visita =>
        {
            var servicio = await servicios.ObtenerAsync(servicioId, ct);
            if (servicio is null || visita.ClienteId is not { } clienteId)
                throw new ReglaDeNegocioException("Ese servicio ya no está. Vuelve a cargar la página.", "Servicios");
            var pago = (await PagosConBonoAsync(clienteId, [servicio], ct))[servicioId];
            if (visita.Lineas.FirstOrDefault(l => l.ServicioId == servicioId && !l.ConBono) is { } linea)
                visita.PagarConBono(linea.Id, pago);
            else
                visita.AgregarConBono(servicio, pago);
        }, ct);

    /// <summary>El servicio vuelve a su precio del catálogo y el bono lo recupera.</summary>
    public Task<Resultado> QuitarBonoAsync(int id, int lineaId, PreciosVisita? precios = null, CancellationToken ct = default) =>
        EditarAsync(id, precios, async visita =>
        {
            var linea = visita.Lineas.FirstOrDefault(l => l.Id == lineaId)
                ?? throw new ReglaDeNegocioException("Ese servicio ya no está en la visita.", "Servicios");
            var servicio = await servicios.ObtenerAsync(linea.ServicioId, ct);
            if (servicio is not { Precio: > 0 })
                throw new ReglaDeNegocioException($"«{linea.Nombre}» no tiene precio en el catálogo: quítalo y añádelo con el que corresponda.", "Servicios");
            visita.QuitarBono(lineaId, servicio.Precio);
        }, ct);

    /// <summary>Usado en el servicio va incluido, a 0,00 €. Si ya estaba igual, suma unidades.</summary>
    public Task<Resultado> AgregarProductoAsync(int id, int productoId, int cantidad, decimal? precioUnitario, UsoProducto uso = UsoProducto.Venta,
        PreciosVisita? precios = null, CancellationToken ct = default) =>
        EditarAsync(id, precios, async visita =>
        {
            var producto = await productos.ObtenerAsync(productoId, ct)
                ?? throw new ReglaDeNegocioException("Elige un producto de la lista.", "ProductoId");
            visita.AgregarProducto(producto, cantidad, precioUnitario, uso);
        }, ct);

    public Task<Resultado> QuitarProductoAsync(int id, int lineaId, PreciosVisita? precios = null, CancellationToken ct = default) =>
        EditarAsync(id, precios, visita =>
        {
            visita.QuitarProducto(lineaId);
            return Task.CompletedTask;
        }, ct);

    /// <summary>
    /// Descuenta el stock vendido y usado (puede quedar en negativo) y completa su cita a la vez; si otro cobro los cambia,
    /// falla por concurrencia y no cobra nada. <paramref name="entregado"/>: efectivo que da el cliente, para el ticket.
    /// </summary>
    public async Task<Resultado> CobrarAsync(int id, FormaPago formaPago, decimal? efectivo, decimal? tarjeta, int? administradorId = null,
        PreciosVisita? precios = null, decimal? entregado = null, CancellationToken ct = default)
    {
        var visita = await visitas.ObtenerAsync(id, ct);
        if (visita is null)
            return Error.NoEncontrado("La visita");

        var ids = visita.Productos.Where(p => p.DescuentaStock).Select(p => p.ProductoId).Distinct().ToList();
        IReadOnlyList<Producto> existencias = ids.Count == 0 ? [] : await productos.ObtenerVariosAsync(ids, ct);
        var cita = visita.ReservaId is { } reservaId ? await visitas.CitaAsync(reservaId, ct) : null;

        return await Resultado.ProtegerAsync(async () =>
        {
            if (precios is not null)
                visita.CambiarPrecios(precios.Servicios, precios.Productos);
            var movimientos = visita.Cobrar(formaPago, efectivo, tarjeta, existencias, reloj.GetLocalNow().DateTime, administradorId, entregado);
            productos.AgregarMovimientos(movimientos);
            if (cita is not null)
                Completar(cita, administradorId);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
        });
    }

    /// <summary>Las visitas cobradas antes de existir los productos usados en la visita solo los tienen aquí.</summary>
    public Task<IReadOnlyList<MovimientoStock>> UsadosAsync(int id, CancellationToken ct = default) => productos.UsadosEnVisitaAsync(id, ct);

    public async Task<Resultado> EliminarAsync(int id, CancellationToken ct = default)
    {
        var visita = await visitas.ObtenerAsync(id, ct);
        if (visita is null)
            return Error.NoEncontrado("La visita");

        return await Resultado.ProtegerAsync(async () =>
        {
            await _retirada.QuitarAsync(visita, ct);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
        });
    }

    public async Task<Resultado<ArchivoGenerado>> ExportarAsync(FiltroVisitas filtro, CancellationToken ct = default)
    {
        var seleccion = await visitas.ListarTodasAsync(filtro, ct);
        IReadOnlyList<Domain.Gastos.Gasto> pagos = gastos is null || filtro.ClienteId is not null ? [] : await gastos.ListarAsync(filtro, ct);
        if (seleccion.Count == 0 && pagos.Count == 0)
            return new Error($"No hay visitas ni gastos que exportar ({filtro.Descripcion}).");

        return Resultado.Ok(exportador.Exportar(seleccion, pagos, filtro.Descripcion));
    }

    private async Task<IReadOnlyDictionary<int, PagoConBono>> PagosConBonoAsync(int clienteId, IReadOnlyCollection<Servicio> elegidos, CancellationToken ct)
    {
        var suyos = elegidos.Count == 0 || bonos is null ? [] : await bonos.ResumirAsync(clienteId, ct);
        return elegidos.ToDictionary(s => s.Id, s => suyos.ParaPagar(s.Id) is { } bono
            ? new PagoConBono(bono.Bono, bono.UsadosDe(s.Id))
            : throw new ReglaDeNegocioException($"A este cliente ya no le queda «{s.Nombre}» en ningún bono.", "Servicios"));
    }

    /// <summary>Aplica antes los precios de pantalla para no perderlos con el cambio; guarda todo o nada.</summary>
    private async Task<Resultado> EditarAsync(int id, PreciosVisita? precios, Func<Visita, Task> cambio, CancellationToken ct)
    {
        var visita = await visitas.ObtenerAsync(id, ct);
        if (visita is null)
            return Error.NoEncontrado("La visita");

        return await Resultado.ProtegerAsync(async () =>
        {
            if (precios is not null)
                visita.CambiarPrecios(precios.Servicios, precios.Productos);
            await cambio(visita);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
        });
    }

    /// <summary>Para una cita dada sin ficha: la única con su teléfono o, si no la hay, una nueva por completar.</summary>
    private async Task<Domain.Clientes.Cliente> FichaParaCitaAsync(ReservaCita cita, CancellationToken ct)
    {
        var mismoTelefono = string.IsNullOrWhiteSpace(cita.Telefono) ? [] : await clientes.PorTelefonoAsync(cita.Telefono, ct);
        var ficha = mismoTelefono.Count == 1 ? mismoTelefono[0] : null;
        if (ficha is null)
        {
            ficha = Domain.Clientes.Cliente.CrearDesdeReserva(string.IsNullOrWhiteSpace(cita.Nombre) ? "Cliente de la agenda" : cita.Nombre,
                cita.Correo, cita.Telefono, reloj.GetUtcNow().UtcDateTime, cita.Apellido, cita.Sexo);
            clientes.Agregar(ficha);
        }

        cita.Cliente = ficha;
        cita.ActualizadaUtc = reloj.GetUtcNow().UtcDateTime;
        return ficha;
    }

    private void Completar(ReservaCita cita, int? administradorId)
    {
        if (cita.Estado != EstadoCita.Confirmada)
            return;
        cita.Estado = EstadoCita.Completada;
        cita.AdministradorId = administradorId ?? cita.AdministradorId;
        cita.ActualizadaUtc = reloj.GetUtcNow().UtcDateTime;
    }
}
