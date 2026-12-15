using Microsoft.AspNetCore.Mvc;
using PeluqueriaLucia.Application.Bonos;
using PeluqueriaLucia.Application.Catalogo;
using PeluqueriaLucia.Web.Areas.Admin.Models;
using PeluqueriaLucia.Web.Infraestructura;

namespace PeluqueriaLucia.Web.Areas.Admin.Controllers;

/// <summary>Bonos del catálogo (paquetes de servicios) y su entrega a los clientes.</summary>
public sealed class BonosController(BonosService bonos, CatalogoService catalogo) : AdminController
{
    [HttpGet]
    public async Task<IActionResult> Nuevo(CancellationToken ct) =>
        View("Edicion", new BonoEdicionModelo(null, new BonoFormulario(), await ServiciosAsync(null, ct)));

    [HttpPost]
    public async Task<IActionResult> Nuevo(BonoFormulario formulario, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var resultado = await bonos.CrearAsync(formulario.ADatos(), ct);
            if (resultado.Exito)
            {
                Avisar(formulario, "creado");
                return RedirectToAction("Index", "Catalogo");
            }

            ModelState.AgregarError(resultado.Error!);
        }

        return View("Edicion", new BonoEdicionModelo(null, formulario, await ServiciosAsync(null, ct)));
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id, CancellationToken ct)
    {
        var bono = await bonos.ObtenerAsync(id, ct);
        return bono is null
            ? NotFound()
            : View("Edicion", new BonoEdicionModelo(id, BonoFormulario.Desde(bono), await ServiciosAsync(bono, ct), bono.Activo));
    }

    [HttpPost]
    public async Task<IActionResult> Editar(int id, BonoFormulario formulario, CancellationToken ct)
    {
        var bono = await bonos.ObtenerAsync(id, ct);
        if (bono is null)
            return NotFound();

        if (ModelState.IsValid)
        {
            var resultado = await bonos.ActualizarAsync(id, formulario.ADatos(), ct);
            if (resultado.Exito)
            {
                Avisar(formulario, "guardado");
                return RedirectToAction("Index", "Catalogo");
            }

            ModelState.AgregarError(resultado.Error!);
        }

        return View("Edicion", new BonoEdicionModelo(id, formulario, await ServiciosAsync(bono, ct), bono.Activo));
    }

    [HttpPost]
    public async Task<IActionResult> Eliminar(int id, CancellationToken ct)
    {
        var resultado = await bonos.EliminarAsync(id, ct);
        if (!resultado.Exito)
            this.AvisarError(resultado.Error!.Mensaje);
        else if (resultado.Valor == Eliminacion.Archivado)
            this.AvisarAdvertencia("El bono ya se ha dado a algún cliente, así que se ha archivado en lugar de borrarse: esos clientes lo conservan.");
        else
            this.AvisarExito("Bono eliminado.");

        return RedirectToAction("Index", "Catalogo");
    }

    [HttpPost]
    public async Task<IActionResult> Reactivar(int id, CancellationToken ct)
    {
        var resultado = await bonos.ReactivarAsync(id, ct);
        if (resultado.Exito)
            this.AvisarExito("El bono vuelve a estar disponible.");
        else
            this.AvisarError(resultado.Error!.Mensaje);

        return RedirectToAction("Index", "Catalogo");
    }

    /// <summary>Da un bono a un cliente y abre la visita con la que se cobra.</summary>
    [HttpPost]
    public async Task<IActionResult> Dar(int clienteId, int? bonoId, decimal? precio, CancellationToken ct)
    {
        Application.Comun.Resultado<int> resultado = bonoId is { } id
            ? await bonos.DarAsync(clienteId, id, precio, ct)
            : new Application.Comun.Error("Elige el bono que le das.", "BonoId");
        if (resultado.Exito)
        {
            this.AvisarExito("Bono dado. Cóbralo ahora: ya puede pagar con él sus servicios.");
            return RedirectToAction("Detalle", "Visitas", new { id = resultado.Valor });
        }

        this.AvisarError(resultado.Error!.Mensaje);
        return Redirect(Url.Action("Detalle", "Clientes", new { id = clienteId }) + "#bonos");
    }

    /// <summary>Los servicios que se pueden meter en el bono: los activos y, si ya los tenía, los que se han archivado.</summary>
    private async Task<IReadOnlyList<Domain.Catalogo.Servicio>> ServiciosAsync(Domain.Catalogo.Servicio? bono, CancellationToken ct)
    {
        var activos = await catalogo.ListarAsync(null, incluirArchivados: false, ct);
        var archivados = bono?.Componentes.Select(c => c.Servicio).OfType<Domain.Catalogo.Servicio>().Where(s => !s.Activo) ?? [];
        return activos.Concat(archivados).OrderBy(s => s.Nombre).ToList();
    }

    private void Avisar(BonoFormulario formulario, string accion)
    {
        var elegidos = formulario.Componentes.Where(c => c.ServicioId is > 0).Sum(c => c.Cantidad ?? 1);
        var faltan = (formulario.Servicios ?? elegidos) - elegidos;
        if (faltan > 0)
            this.AvisarAdvertencia($"«{formulario.Nombre}» {accion}, pero le {FormatoBonos.Faltan(faltan)} por elegir: hasta completarlo no se puede dar.");
        else
            this.AvisarExito($"«{formulario.Nombre}» {accion}.");
    }
}
