using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Agenda;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Galeria;

namespace PeluqueriaLucia.Application.Galeria;

/// <summary>
/// Galería de resultados: el salón sube las fotos de cada trabajo (antes, después y otras del resultado) en la ficha de su
/// cliente y decide cuáles se ven en la web. La web solo recibe <see cref="TrabajoPublico"/>, sin datos del cliente.
/// </summary>
public sealed class GaleriaService(
    IGaleriaRepositorio galeria,
    IClienteRepositorio clientes,
    IServicioRepositorio servicios,
    IFotosGaleria fotos,
    IUnidadDeTrabajo unidadDeTrabajo,
    TimeProvider reloj)
{
    public const int TamanoPagina = 24;
    public const int TamanoPaginaPublica = 12;

    /// <summary>Hora del salón, aunque el servidor esté en otra zona (Azure trabaja en UTC).</summary>
    private DateTime Ahora => TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), AgendaService.Zona).DateTime;

    public DateOnly Hoy => DateOnly.FromDateTime(Ahora);

    public Task<Pagina<TrabajoGaleria>> BuscarAsync(FiltroGaleria filtro, int pagina, CancellationToken ct = default) =>
        galeria.BuscarAsync(filtro, Pagina<TrabajoGaleria>.Normalizar(pagina), TamanoPagina, ct);

    public Task<ResumenGaleria> ResumirAsync(CancellationToken ct = default) => galeria.ResumirAsync(ct);

    public Task<TrabajoGaleria?> ObtenerAsync(int id, CancellationToken ct = default) => galeria.ObtenerAsync(id, ct);

    public Task<IReadOnlyList<TrabajoGaleria>> DeClienteAsync(int clienteId, CancellationToken ct = default) =>
        galeria.DeClienteAsync(clienteId, ct);

    public Task<Pagina<TrabajoPublico>> PublicosAsync(bool soloPasarela, int pagina, CancellationToken ct = default) =>
        galeria.PublicosAsync(soloPasarela, Pagina<TrabajoPublico>.Normalizar(pagina), TamanoPaginaPublica, ct);

    /// <summary>Cualquier foto de la galería, para el panel.</summary>
    public async Task<string?> RutaFotoAsync(Guid id, TamanoFoto tamano, CancellationToken ct = default) =>
        Enum.IsDefined(tamano) && await galeria.ExisteFotoAsync(id, ct) ? fotos.RutaFisica(id, tamano) : null;

    /// <summary>Solo las fotos que la web puede enseñar; las demás no existen para ella.</summary>
    public async Task<string?> RutaFotoPublicaAsync(Guid id, TamanoFoto tamano, CancellationToken ct = default) =>
        Enum.IsDefined(tamano) && await galeria.FotoPublicaAsync(id, ct) ? fotos.RutaFisica(id, tamano) : null;

    /// <summary>
    /// Crea el trabajo con sus fotos (al menos una). Si se pide publicarlo y aún no cumple las condiciones, se guarda sin
    /// publicar y se devuelve el motivo: así no se pierden las fotos subidas.
    /// </summary>
    public async Task<Resultado<TrabajoCreado>> CrearAsync(DatosTrabajo datos, bool publicar, IReadOnlyList<FotoSubida> subidas, CancellationToken ct = default)
    {
        if (subidas.Count == 0)
            return new Error("Sube al menos una foto del trabajo.", "Fotos");
        if (ValidarArchivos(subidas) is { } invalidas)
            return invalidas;

        return await Resultado.ProtegerAsync<TrabajoCreado>(async () =>
        {
            TrabajoGaleria.Comprobar(datos, Ahora);
            if (await ComprobarReferenciasAsync(datos, ct) is { } error)
                return error;
            var trabajo = TrabajoGaleria.Crear(datos, Ahora);
            trabajo.ComprobarCabida(subidas.Count);

            string? aviso = null;
            await GuardarConFotosAsync(subidas, ct, guardadas =>
            {
                trabajo.AgregarFotos(guardadas, Ahora);
                if (publicar && trabajo.MotivoParaNoPublicar is { } motivo)
                    aviso = $"Trabajo guardado, pero no se ha publicado. {motivo}";
                else if (publicar)
                    trabajo.Publicar(Ahora);
                galeria.Agregar(trabajo);
            });
            return Resultado.Ok(new TrabajoCreado(trabajo.Id, aviso));
        });
    }

    public async Task<Resultado> EditarAsync(int id, DatosTrabajo datos, CancellationToken ct = default)
    {
        var trabajo = await galeria.ObtenerAsync(id, ct);
        if (trabajo is null)
            return Error.NoEncontrado("El trabajo");

        return await Resultado.ProtegerAsync(async () =>
        {
            TrabajoGaleria.Comprobar(datos, Ahora);
            if (await ComprobarReferenciasAsync(datos, ct) is { } error)
                throw new ReglaDeNegocioException(error.Mensaje, error.Campo);
            trabajo.Editar(datos, Ahora);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
        });
    }

    public async Task<Resultado> AgregarFotosAsync(int id, IReadOnlyList<FotoSubida> subidas, CancellationToken ct = default)
    {
        var trabajo = await galeria.ObtenerAsync(id, ct);
        if (trabajo is null)
            return Error.NoEncontrado("El trabajo");
        if (ValidarArchivos(subidas) is { } invalidas)
            return invalidas;

        return await Resultado.ProtegerAsync(async () =>
        {
            trabajo.ComprobarCabida(subidas.Count);
            await GuardarConFotosAsync(subidas, ct, guardadas => trabajo.AgregarFotos(guardadas, Ahora));
        });
    }

    public Task<Resultado> QuitarFotoAsync(int id, Guid fotoId, CancellationToken ct = default) =>
        ModificarAsync(id, t => t.QuitarFoto(fotoId, Ahora), ct, despues: () => fotos.Eliminar(fotoId));

    public Task<Resultado> MoverFotoAsync(int id, Guid fotoId, int desplazamiento, CancellationToken ct = default) =>
        ModificarAsync(id, t => t.MoverFoto(fotoId, desplazamiento, Ahora), ct);

    public Task<Resultado> CambiarMomentoAsync(int id, Guid fotoId, MomentoFoto momento, CancellationToken ct = default) =>
        ModificarAsync(id, t => t.CambiarMomento(fotoId, momento, Ahora), ct);

    public Task<Resultado> OcultarFotoAsync(int id, Guid fotoId, bool oculta, CancellationToken ct = default) =>
        ModificarAsync(id, t => t.OcultarFoto(fotoId, oculta, Ahora), ct);

    public Task<Resultado> PublicarAsync(int id, CancellationToken ct = default) => ModificarAsync(id, t => t.Publicar(Ahora), ct);

    public Task<Resultado> RetirarAsync(int id, CancellationToken ct = default) => ModificarAsync(id, t => t.Retirar(Ahora), ct);

    /// <summary>Borra el trabajo y, ya guardado el borrado, sus ficheros.</summary>
    public async Task<Resultado> EliminarAsync(int id, CancellationToken ct = default)
    {
        var trabajo = await galeria.ObtenerAsync(id, ct);
        if (trabajo is null)
            return Error.NoEncontrado("El trabajo");

        var ficheros = trabajo.Fotos.Select(f => f.Id).ToList();
        galeria.Eliminar(trabajo);
        await unidadDeTrabajo.GuardarCambiosAsync(ct);
        ficheros.ForEach(fotos.Eliminar);
        return Resultado.Ok();
    }

    private async Task<Resultado> ModificarAsync(int id, Action<TrabajoGaleria> cambio, CancellationToken ct, Action? despues = null)
    {
        var trabajo = await galeria.ObtenerAsync(id, ct);
        if (trabajo is null)
            return Error.NoEncontrado("El trabajo");

        return await Resultado.ProtegerAsync(async () =>
        {
            cambio(trabajo);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            despues?.Invoke();
        });
    }

    private async Task<Error?> ComprobarReferenciasAsync(DatosTrabajo datos, CancellationToken ct)
    {
        if (await clientes.ObtenerAsync(datos.ClienteId, ct) is null)
            return new Error("Ese cliente ya no existe. Elige otro.", nameof(DatosTrabajo.ClienteId));
        if (datos.ServicioId is { } servicio && await servicios.ObtenerAsync(servicio, ct) is null)
            return new Error("Ese servicio ya no existe. Elige otro.", nameof(DatosTrabajo.ServicioId));
        return null;
    }

    private static Error? ValidarArchivos(IReadOnlyList<FotoSubida> subidas)
    {
        if (subidas.Count > TrabajoGaleria.MaximoFotos)
            return new Error($"Puedes subir hasta {TrabajoGaleria.MaximoFotos} fotos por trabajo.", "Fotos");
        if (subidas.FirstOrDefault(s => !Enum.IsDefined(s.Momento)) is not null)
            return new Error("Elige si cada foto es de antes, de después o del resultado.", "Fotos");
        if (subidas.FirstOrDefault(s => s.Archivo.Tamano > IFotosGaleria.TamanoMaximo) is { } grande)
            return new Error($"«{grande.Archivo.NombreOriginal}» pesa más de {IFotosGaleria.TamanoMaximo / (1024 * 1024)} MB.", "Fotos");
        return null;
    }

    /// <summary>
    /// Procesa y guarda cada foto, aplica el cambio y lo guarda en la base de datos. Si una foto no vale o algo falla, borra
    /// las ya guardadas: o entran todas o ninguna, y no quedan ficheros sueltos.
    /// </summary>
    private async Task GuardarConFotosAsync(IReadOnlyList<FotoSubida> subidas, CancellationToken ct, Action<IReadOnlyList<FotoNueva>> aplicar)
    {
        var guardadas = new List<FotoNueva>(subidas.Count);
        var confirmado = false;
        try
        {
            foreach (var subida in subidas)
            {
                var guardada = await fotos.GuardarAsync(subida.Archivo.Contenido, ct);
                if (guardada.Error is { } error)
                    throw new ReglaDeNegocioException(
                        subidas.Count == 1 ? error.Mensaje : $"«{subida.Archivo.NombreOriginal}»: {error.Mensaje}", "Fotos");
                guardadas.Add(new FotoNueva(guardada.Valor!.Id, subida.Momento, guardada.Valor.Ancho, guardada.Valor.Alto));
            }

            aplicar(guardadas);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            confirmado = true;
        }
        finally
        {
            if (!confirmado)
                guardadas.ForEach(f => fotos.Eliminar(f.Id));
        }
    }
}
