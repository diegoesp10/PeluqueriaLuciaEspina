using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Catalogo;
using PeluqueriaLucia.Application.Clientes;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Galeria;
using PeluqueriaLucia.Domain.Galeria;
using PeluqueriaLucia.Web.Areas.Admin.Models;
using PeluqueriaLucia.Web.Infraestructura;

namespace PeluqueriaLucia.Web.Areas.Admin.Controllers;

/// <summary>
/// Galería de resultados: trabajos de cada cliente con sus fotos de antes, después y del resultado. El salón decide qué se
/// publica (siempre con consentimiento); la web pública (GaleriaWebController) nunca enseña de quién son.
/// </summary>
public sealed class GaleriaController(GaleriaService galeria, ClientesService clientes, CatalogoService catalogo) : AdminController
{
    private const string AvisoConcurrencia = "El trabajo acaba de cambiar en otra pestaña y no se ha guardado nada. Revisa cómo ha quedado.";

    [HttpGet]
    public async Task<IActionResult> Index(string? q, EstadoGaleria estado = EstadoGaleria.Todos, int pagina = 1, CancellationToken ct = default)
    {
        if (!Enum.IsDefined(estado))
            estado = EstadoGaleria.Todos;
        var filtro = new FiltroGaleria(q, estado);
        return View(new GaleriaIndiceModelo(await galeria.BuscarAsync(filtro, pagina, ct), await galeria.ResumirAsync(ct), filtro));
    }

    /// <summary>Con <paramref name="clienteId"/>, desde la ficha del cliente: ya viene elegido y se vuelve a ella.</summary>
    [HttpGet]
    public async Task<IActionResult> Nuevo(int? clienteId, CancellationToken ct)
    {
        var formulario = new TrabajoFormulario { ClienteId = clienteId, Fecha = galeria.Hoy };
        return View("Edicion", await ModeloEdicionAsync(null, formulario, clienteId is not null, ct));
    }

    [HttpPost]
    [RequestSizeLimit(FormatoGaleria.TamanoEnvio), RequestFormLimits(MultipartBodyLengthLimit = FormatoGaleria.TamanoEnvio)]
    public async Task<IActionResult> Nuevo(TrabajoFormulario formulario, IFormFile[] fotosAntes, IFormFile[] fotosDespues, IFormFile[] fotosResultado,
        bool desdeCliente = false, CancellationToken ct = default)
    {
        if (ModelState.IsValid)
        {
            var subidas = Subidas((MomentoFoto.Antes, fotosAntes), (MomentoFoto.Despues, fotosDespues), (MomentoFoto.Resultado, fotosResultado));
            try
            {
                var resultado = await galeria.CrearAsync(formulario.Datos(), formulario.Publicar, subidas, ct);
                if (resultado.Exito)
                {
                    var creado = resultado.Valor!;
                    if (creado.AvisoPublicacion is { } aviso)
                        this.AvisarAdvertencia(aviso);
                    else
                        this.AvisarExito(formulario.Publicar ? "Trabajo guardado y publicado en la web." : "Trabajo guardado en la ficha del cliente.");
                    return RedirectToAction(nameof(Detalle), new { id = creado.Id });
                }

                ModelState.AgregarError(resultado.Error!);
            }
            finally
            {
                await CerrarAsync(subidas);
            }
        }

        // Las fotos elegidas no vuelven al formulario (el navegador no lo permite): la vista pide elegirlas otra vez
        return View("Edicion", await ModeloEdicionAsync(null, formulario, desdeCliente, ct) with { FotosPerdidas = true });
    }

    [HttpGet]
    public async Task<IActionResult> Detalle(int id, CancellationToken ct)
    {
        var trabajo = await galeria.ObtenerAsync(id, ct);
        return trabajo is null ? NotFound() : View(trabajo);
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id, CancellationToken ct)
    {
        var trabajo = await galeria.ObtenerAsync(id, ct);
        return trabajo is null ? NotFound() : View("Edicion", await ModeloEdicionAsync(id, TrabajoFormulario.Desde(trabajo), false, ct));
    }

    [HttpPost]
    public async Task<IActionResult> Editar(int id, TrabajoFormulario formulario, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var resultado = await ProtegerAsync(() => galeria.EditarAsync(id, formulario.Datos(), ct));
            if (resultado.Exito)
            {
                this.AvisarExito("Cambios guardados.");
                return RedirectToAction(nameof(Detalle), new { id });
            }

            ModelState.AgregarError(resultado.Error!);
        }

        return await galeria.ObtenerAsync(id, ct) is null ? NotFound() : View("Edicion", await ModeloEdicionAsync(id, formulario, false, ct));
    }

    [HttpPost]
    [RequestSizeLimit(FormatoGaleria.TamanoEnvio), RequestFormLimits(MultipartBodyLengthLimit = FormatoGaleria.TamanoEnvio)]
    public async Task<IActionResult> AgregarFotos(int id, MomentoFoto momento, IFormFile[] fotos, CancellationToken ct)
    {
        if (!ModelState.IsValid || !Enum.IsDefined(momento))
            return Volver(id, new Error("Revisa las fotos que quieres subir."), "", "fotos");

        var subidas = Subidas((momento, fotos));
        try
        {
            var resultado = subidas.Count == 0
                ? new Error("Elige al menos una foto.")
                : await ProtegerAsync(() => galeria.AgregarFotosAsync(id, subidas, ct));
            return Volver(id, resultado, subidas.Count == 1 ? "Foto añadida." : "Fotos añadidas.", "fotos");
        }
        finally
        {
            await CerrarAsync(subidas);
        }
    }

    [HttpPost]
    public async Task<IActionResult> QuitarFoto(int id, Guid fotoId, CancellationToken ct) =>
        Volver(id, await ProtegerAsync(() => galeria.QuitarFotoAsync(id, fotoId, ct)), "Foto borrada.", "fotos");

    /// <summary>Sube (−1) o baja (+1) la foto un puesto.</summary>
    [HttpPost]
    public async Task<IActionResult> MoverFoto(int id, Guid fotoId, int desplazamiento, CancellationToken ct) =>
        Volver(id, await ProtegerAsync(() => galeria.MoverFotoAsync(id, fotoId, desplazamiento, ct)), "Orden guardado.", $"foto-{fotoId:N}");

    [HttpPost]
    public async Task<IActionResult> CambiarMomento(int id, Guid fotoId, MomentoFoto momento, CancellationToken ct) =>
        Volver(id, await ProtegerAsync(() => galeria.CambiarMomentoAsync(id, fotoId, momento, ct)),
            $"Ahora es una foto de «{FormatoGaleria.Texto(momento).ToLowerInvariant()}».", $"foto-{fotoId:N}");

    [HttpPost]
    public async Task<IActionResult> OcultarFoto(int id, Guid fotoId, bool oculta, CancellationToken ct) =>
        Volver(id, await ProtegerAsync(() => galeria.OcultarFotoAsync(id, fotoId, oculta, ct)),
            oculta ? "La foto ya no se enseña en la web." : "La foto vuelve a poder verse en la web.", $"foto-{fotoId:N}");

    [HttpPost]
    public async Task<IActionResult> Publicar(int id, CancellationToken ct) =>
        Volver(id, await ProtegerAsync(() => galeria.PublicarAsync(id, ct)), "Publicado: ya se ve en la galería de la web.", null);

    [HttpPost]
    public async Task<IActionResult> Retirar(int id, CancellationToken ct) =>
        Volver(id, await ProtegerAsync(() => galeria.RetirarAsync(id, ct)), "Quitado de la web. Las fotos siguen en la ficha del cliente.", null);

    [HttpPost]
    public async Task<IActionResult> Eliminar(int id, CancellationToken ct)
    {
        var trabajo = await galeria.ObtenerAsync(id, ct);
        if (trabajo is null)
            return NotFound();

        var resultado = await ProtegerAsync(() => galeria.EliminarAsync(id, ct));
        if (!resultado.Exito)
            return Volver(id, resultado, "", null);
        this.AvisarExito("Trabajo y fotos borrados.");
        return RedirectToAction("Detalle", "Clientes", new { id = trabajo.ClienteId });
    }

    /// <summary>
    /// Fotos del panel: cualquier trabajo, publicado o no. Solo para la sesión del administrador y, como todo el panel, sin
    /// guardarse en ninguna caché (no-store, de SeguridadMiddleware).
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Foto(Guid id, TamanoFoto tamano = TamanoFoto.Mini, CancellationToken ct = default) =>
        await galeria.RutaFotoAsync(id, tamano, ct) is { } ruta ? PhysicalFile(ruta, "image/jpeg") : NotFound();

    private async Task<TrabajoEdicionModelo> ModeloEdicionAsync(int? id, TrabajoFormulario formulario, bool desdeCliente, CancellationToken ct)
    {
        var servicios = (await catalogo.ListarAsync(null, incluirArchivados: false, ct)).ToList();
        // Un trabajo con un servicio ya archivado lo conserva en la lista
        if (formulario.ServicioId is { } servicioId && servicios.All(s => s.Id != servicioId) && await catalogo.ObtenerAsync(servicioId, ct) is { } actual)
            servicios.Insert(0, actual);
        var cliente = formulario.ClienteId is { } clienteId && await clientes.ObtenerAsync(clienteId, ct) is { } c ? ClienteElegido.Desde(c) : null;
        return new TrabajoEdicionModelo(id, formulario, servicios.OrderBy(s => s.Nombre, StringComparer.CurrentCulture).ToList(), cliente, desdeCliente && cliente is not null);
    }

    private static List<FotoSubida> Subidas(params (MomentoFoto Momento, IFormFile[]? Archivos)[] grupos) =>
        [.. grupos.SelectMany(g => (g.Archivos ?? []).Where(a => a.Length > 0)
            .Select(a => new FotoSubida(new ArchivoImagen(a.OpenReadStream(), a.FileName, a.Length), g.Momento)))];

    private static async Task CerrarAsync(IEnumerable<FotoSubida> subidas)
    {
        foreach (var subida in subidas)
            await subida.Archivo.Contenido.DisposeAsync();
    }

    private RedirectResult Volver(int id, Resultado resultado, string exito, string? apartado)
    {
        if (resultado.Exito)
            this.AvisarExito(exito);
        else
            this.AvisarError(resultado.Error!.Mensaje);
        return Redirect(Url.Action(nameof(Detalle), new { id }) + (apartado is null ? "" : "#" + apartado));
    }

    /// <summary>Si otra pestaña ha borrado o cambiado el trabajo a la vez, no se guarda nada y se explica.</summary>
    private static async Task<Resultado> ProtegerAsync(Func<Task<Resultado>> accion)
    {
        try
        {
            return await accion();
        }
        catch (DbUpdateException)
        {
            return new Error(AvisoConcurrencia);
        }
    }
}
