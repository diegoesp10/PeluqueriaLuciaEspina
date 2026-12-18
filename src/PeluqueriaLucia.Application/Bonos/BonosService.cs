using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Agenda;
using PeluqueriaLucia.Application.Catalogo;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Bonos;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Comun;

namespace PeluqueriaLucia.Application.Bonos;

public sealed record ComponenteBono(int ServicioId, int Cantidad);

/// <summary>Servicios: cuántos tiene el bono; null, los elegidos en Componentes.</summary>
public sealed record DatosBono(string Nombre, Sexo Sexo, int? Servicios, IReadOnlyList<ComponenteBono> Componentes);

/// <summary>Bono = servicio con <see cref="Servicio.EsBono"/>: se cobra una vez con una visita y se gasta pagando servicios con él.</summary>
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

    /// <summary>Los bonos ya dados conservan los servicios con los que se dieron.</summary>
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

    /// <summary>Si ya se ha dado a alguien, se archiva en vez de borrarse.</summary>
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

    public Task<IReadOnlyList<ResumenBono>> DeClienteAsync(int clienteId, CancellationToken ct = default) => bonos.ResumirAsync(clienteId, ct);

    /// <summary>
    /// Para la web pública: lo que le queda a la única ficha con ese móvil y ese correo, sumando sus bonos activos.
    /// En cualquier otro caso sale vacío, sin decir por qué.
    /// </summary>
    public async Task<IReadOnlyList<ServicioPorGastar>> PorGastarDeContactoAsync(string? telefono, string? correo, CancellationToken ct = default)
    {
        if (AgendaService.NormalizarTelefono(telefono) is not { } movil || AgendaService.NormalizarCorreo(correo) is not { } email)
            return [];
        var fichas = (await clientes.BuscarPorContactoAsync(movil, email, ct))
            .Where(c => AgendaService.NormalizarTelefono(c.Telefono) == movil && string.Equals(c.Email?.Trim(), email, StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (fichas.Count != 1)
            return [];

        var quedan = (await bonos.ResumirAsync(fichas[0].Id, ct)).SelectMany(b => b.PorGastar).ToLookup(s => s.ServicioId);
        if (quedan.Count == 0)
            return [];
        var catalogo = (await servicios.ObtenerVariosAsync(quedan.Select(g => g.Key).ToList(), ct)).ToDictionary(s => s.Id);
        return quedan
            .Select(g => new ServicioPorGastar(g.Key, g.First().Nombre, g.Sum(s => s.Quedan), catalogo.GetValueOrDefault(g.Key)?.NombreEn))
            .ToList();
    }

    public Task<IReadOnlyDictionary<int, int>> QuedanPorClienteAsync(IReadOnlyCollection<int> clienteIds, CancellationToken ct = default) =>
        clienteIds.Count == 0 ? Task.FromResult<IReadOnlyDictionary<int, int>>(new Dictionary<int, int>()) : bonos.QuedanPorClienteAsync(clienteIds, ct);

    /// <summary>Sin <paramref name="precio"/>, al de sus servicios por separado. Devuelve la visita nueva con la que se cobra.</summary>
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
