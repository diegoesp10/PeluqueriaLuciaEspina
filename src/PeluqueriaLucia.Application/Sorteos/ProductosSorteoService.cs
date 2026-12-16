using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Agenda;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Sorteos;

namespace PeluqueriaLucia.Application.Sorteos;

public interface IProductoSorteoRepositorio
{
    Task<ProductoSorteo?> ObtenerAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<ResumenProductoSorteo>> ResumenAsync(CancellationToken ct = default);

    Task<IReadOnlyList<ProductoSorteo>> ActivosAsync(CancellationToken ct = default);

    Task<ProductoSorteo?> ActivoPorNombreAsync(string nombre, int? excepto, CancellationToken ct = default);

    Task<IReadOnlyList<Sorteo>> SorteosAsync(int id, CancellationToken ct = default);

    void Agregar(ProductoSorteo producto);
}

public sealed record ResumenProductoSorteo(ProductoSorteo Producto, int EnMarcha, int Sorteados, int Entregados);

/// <summary>Lo que el salón sortea y no es de la peluquería (una cena, unas entradas…).</summary>
public sealed class ProductosSorteoService(IProductoSorteoRepositorio productos, ISorteoRepositorio sorteos, IUnidadDeTrabajo unidadDeTrabajo, TimeProvider reloj)
{
    /// <summary>Hora del salón, aunque el servidor esté en otra zona.</summary>
    private DateTime Ahora => TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), AgendaService.Zona).DateTime;

    public Task<IReadOnlyList<ResumenProductoSorteo>> ListarAsync(CancellationToken ct = default) => productos.ResumenAsync(ct);

    public Task<IReadOnlyList<ProductoSorteo>> ActivosAsync(CancellationToken ct = default) => productos.ActivosAsync(ct);

    public Task<ProductoSorteo?> ObtenerAsync(int id, CancellationToken ct = default) => productos.ObtenerAsync(id, ct);

    public Task<IReadOnlyList<Sorteo>> HistorialAsync(int id, CancellationToken ct = default) => productos.SorteosAsync(id, ct);

    public Task<Resultado<int>> CrearAsync(FichaProductoSorteo ficha, CancellationToken ct = default) =>
        Resultado.ProtegerAsync<int>(async () =>
        {
            var producto = ProductoSorteo.Crear(ficha, Ahora);
            if (await productos.ActivoPorNombreAsync(producto.Nombre, null, ct) is not null)
                return new Error($"Ya hay un producto de sorteo llamado «{producto.Nombre}».", nameof(ProductoSorteo.Nombre));
            productos.Agregar(producto);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(producto.Id);
        });

    /// <summary>Lleva los cambios a los sorteos abiertos (los realizados conservan lo que se sorteó) y devuelve a cuántos.</summary>
    public async Task<Resultado<int>> EditarAsync(int id, FichaProductoSorteo ficha, CancellationToken ct = default)
    {
        var producto = await productos.ObtenerAsync(id, ct);
        if (producto is null)
            return Error.NoEncontrado("El producto de sorteo");
        return await Resultado.ProtegerAsync<int>(async () =>
        {
            producto.Editar(ficha, Ahora);
            if (producto.Activo && await productos.ActivoPorNombreAsync(producto.Nombre, id, ct) is not null)
                return new Error($"Ya hay otro producto de sorteo llamado «{producto.Nombre}».", nameof(ProductoSorteo.Nombre));
            var puestosAlDia = 0;
            foreach (var sorteo in await sorteos.AbiertosConProductoSorteoAsync(id, ct))
            {
                if (sorteo.ActualizarPremio(DatosPremio.De(producto), Ahora))
                    puestosAlDia++;
            }

            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(puestosAlDia);
        });
    }

    /// <summary>Borrado lógico: los sorteos que ya lo tienen lo conservan. Devuelve en cuántos abiertos sigue, para avisar.</summary>
    public async Task<Resultado<int>> EliminarAsync(int id, CancellationToken ct = default)
    {
        var producto = await productos.ObtenerAsync(id, ct);
        if (producto is null)
            return Error.NoEncontrado("El producto de sorteo");
        return await Resultado.ProtegerAsync<int>(async () =>
        {
            producto.Eliminar(Ahora);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok((await sorteos.AbiertosConProductoSorteoAsync(id, ct)).Count);
        });
    }

    public async Task<Resultado> RecuperarAsync(int id, CancellationToken ct = default)
    {
        var producto = await productos.ObtenerAsync(id, ct);
        if (producto is null)
            return Error.NoEncontrado("El producto de sorteo");
        if (!producto.Activo && await productos.ActivoPorNombreAsync(producto.Nombre, id, ct) is not null)
            return new Error($"Ya hay otro producto de sorteo llamado «{producto.Nombre}». Cámbiale el nombre a uno de los dos antes de recuperarlo.");
        return await Resultado.ProtegerAsync(async () =>
        {
            producto.Recuperar(Ahora);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
        });
    }
}
