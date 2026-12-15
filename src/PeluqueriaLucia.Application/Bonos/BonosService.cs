using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Catalogo;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Bonos;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Comun;

namespace PeluqueriaLucia.Application.Bonos;

/// <summary>Un servicio del bono y cuántas veces lo incluye.</summary>
public sealed record ComponenteBono(int ServicioId, int Cantidad);

/// <param name="Servicios">Cuántos servicios tiene; null, los que se elijan en <paramref name="Componentes"/>.</param>
public sealed record DatosBono(string Nombre, Sexo Sexo, int? Servicios, IReadOnlyList<ComponenteBono> Componentes);

/// <summary>Un bono dado y lo gastado de él: cuántos servicios le quedan en total y de cada servicio.</summary>
public sealed record ResumenBono(BonoCliente Bono, IReadOnlyList<UsoBono> Usos)
{
    public int Usados => Usos.Count;

    public int Quedan => Math.Max(0, Bono.Total - Usados);

    public bool Agotado => Quedan == 0;

    /// <summary>Su visita de venta ya está cobrada.</summary>
    public bool Cobrado => Bono.Visita?.EstaCobrada == true;

    public int UsadosDe(int servicioId) => Usos.Count(u => u.ServicioId == servicioId);

    public int QuedanDe(int servicioId) => Math.Max(0, Bono.Incluidos(servicioId) - UsadosDe(servicioId));
}

/// <summary>
/// Bonos: paquetes de servicios del catálogo (los bonos son servicios con <see cref="Servicio.EsBono"/>) que se dan a un
/// cliente, se cobran una vez con una visita y se gastan pagando con ellos servicios de sus visitas.
/// </summary>
public sealed class BonosService(
    IServicioRepositorio servicios,
    IBonoClienteRepositorio bonos,
    IClienteRepositorio clientes,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
{
    public Task<IReadOnlyList<Servicio>> ListarAsync(bool incluirArchivados, CancellationToken ct = default) =>
        servicios.ListarBonosAsync(incluirArchivados, ct);

    public Task<Servicio?> ObtenerAsync(int id, CancellationToken ct = default) => servicios.ObtenerBonoAsync(id, ct);

    public Task<Resultado<int>> CrearAsync(DatosBono datos, CancellationToken ct = default) =>
        Resultado.ProtegerAsync<int>(async () =>
        {
            var componentes = await ComponentesAsync(datos, ct);
            var bono = Servicio.CrearBono(datos.Nombre, datos.Sexo, datos.Servicios, componentes, reloj.GetLocalNow().DateTime);
            servicios.Agregar(bono);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(bono.Id);
        });

    /// <summary>Cambia un bono del catálogo. Los bonos ya dados conservan los servicios con los que se dieron.</summary>
    public Task<Resultado<int>> ActualizarAsync(int id, DatosBono datos, CancellationToken ct = default) =>
        Resultado.ProtegerAsync<int>(async () =>
        {
            var bono = await servicios.ObtenerBonoAsync(id, ct);
            if (bono is null)
                return Error.NoEncontrado("El bono");
            bono.ActualizarBono(datos.Nombre, datos.Sexo, datos.Servicios, await ComponentesAsync(datos, ct));
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(bono.Id);
        });

    /// <summary>Borra un bono del catálogo o, si ya se ha dado a alguien, lo archiva.</summary>
    public async Task<Resultado<Eliminacion>> EliminarAsync(int id, CancellationToken ct = default)
    {
        var bono = await servicios.ObtenerBonoAsync(id, ct);
        if (bono is null)
            return Error.NoEncontrado("El bono");

        if (await servicios.EstaEnUsoAsync(id, ct))
            bono.Archivar();
        else
            servicios.Eliminar(bono);
        await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return Resultado.Ok(bono.Activo ? Eliminacion.Eliminado : Eliminacion.Archivado);
    }

    public async Task<Resultado> ReactivarAsync(int id, CancellationToken ct = default)
    {
        var bono = await servicios.ObtenerBonoAsync(id, ct);
        if (bono is null)
            return Error.NoEncontrado("El bono");
        bono.Reactivar();
        await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return Resultado.Ok();
    }

    /// <summary>Los bonos de un cliente: primero los que aún tienen servicios por gastar y, dentro, los más antiguos.</summary>
    public async Task<IReadOnlyList<ResumenBono>> DeClienteAsync(int clienteId, CancellationToken ct = default)
    {
        var suyos = await bonos.DeClienteAsync(clienteId, ct);
        if (suyos.Count == 0)
            return [];
        var usos = await bonos.UsosAsync(suyos.Select(b => b.Id).ToList(), ct);
        return suyos
            .Select(b => new ResumenBono(b, usos.Where(u => u.BonoClienteId == b.Id).ToList()))
            .OrderBy(r => r.Agotado).ThenBy(r => r.Bono.FechaAlta).ThenBy(r => r.Bono.Id)
            .ToList();
    }

    /// <summary>Servicios que les quedan por gastar en sus bonos a esos clientes (solo los que tienen alguno).</summary>
    public Task<IReadOnlyDictionary<int, int>> QuedanPorClienteAsync(IReadOnlyCollection<int> clienteIds, CancellationToken ct = default) =>
        clienteIds.Count == 0 ? Task.FromResult<IReadOnlyDictionary<int, int>>(new Dictionary<int, int>()) : bonos.QuedanPorClienteAsync(clienteIds, ct);

    /// <summary>
    /// Da un bono del catálogo a un cliente, al <paramref name="precio"/> escrito o, si no, al sugerido (lo que costarían sus
    /// servicios por separado). Se cobra con una visita nueva, que se devuelve para cobrarla.
    /// </summary>
    public Task<Resultado<int>> DarAsync(int clienteId, int bonoId, decimal? precio, CancellationToken ct = default) =>
        Resultado.ProtegerAsync<int>(async () =>
        {
            var cliente = await clientes.ObtenerAsync(clienteId, ct);
            if (cliente is null)
                return Error.NoEncontrado("El cliente");
            var bono = await servicios.ObtenerBonoAsync(bonoId, ct);
            if (bono is null)
                return new Error("Elige un bono de la lista.", "BonoId");

            var dado = BonoCliente.Dar(cliente, bono, precio ?? bono.PrecioSugerido, reloj.GetLocalNow().DateTime);
            bonos.Agregar(dado);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(dado.VisitaId);
        });

    private async Task<IReadOnlyList<(Servicio Servicio, int Cantidad)>> ComponentesAsync(DatosBono datos, CancellationToken ct)
    {
        var elegidos = datos.Componentes.Where(c => c.ServicioId > 0).ToList();
        var ids = elegidos.Select(c => c.ServicioId).Distinct().ToList();
        var encontrados = ids.Count == 0 ? [] : await servicios.ObtenerVariosAsync(ids, ct);
        if (encontrados.Count != ids.Count)
            throw new ReglaDeNegocioException("Alguno de los servicios elegidos ya no existe. Vuelve a cargar la página.", "Componentes");
        return elegidos.Select(c => (encontrados.First(s => s.Id == c.ServicioId), c.Cantidad)).ToList();
    }
}
