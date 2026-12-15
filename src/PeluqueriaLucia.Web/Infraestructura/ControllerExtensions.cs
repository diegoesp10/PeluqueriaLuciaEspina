using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using PeluqueriaLucia.Application.Comun;

namespace PeluqueriaLucia.Web.Infraestructura;

/// <summary>
/// Avisos que sobreviven a la redirección (patrón POST → redirección → GET) y se muestran como notificación:
/// <list type="bullet">
/// <item><b>Éxito</b> (verde): se ha hecho lo que se pedía.</item>
/// <item><b>Advertencia</b> (amarillo): se ha hecho, pero con algo que conviene saber o revisar (se archivó en lugar de borrarse,
/// se guardó sin publicar…).</item>
/// <item><b>Error</b> (rojo): no se ha hecho.</item>
/// </list>
/// </summary>
public static class Avisos
{
    public const string ClaveExito = "Aviso.Exito";
    public const string ClaveAdvertencia = "Aviso.Advertencia";
    public const string ClaveError = "Aviso.Error";

    public static void AvisarExito(this Controller controller, string mensaje) => controller.TempData[ClaveExito] = mensaje;

    public static void AvisarAdvertencia(this Controller controller, string mensaje) => controller.TempData[ClaveAdvertencia] = mensaje;

    public static void AvisarError(this Controller controller, string mensaje) => controller.TempData[ClaveError] = mensaje;

    /// <summary>Lee (y consume) los avisos pendientes, del más grave al más leve.</summary>
    public static IReadOnlyList<Notificacion> Leer(ITempDataDictionary tempData)
    {
        var avisos = new List<Notificacion>(capacity: 1);
        Anadir(ClaveError, TipoAviso.Error);
        Anadir(ClaveAdvertencia, TipoAviso.Advertencia);
        Anadir(ClaveExito, TipoAviso.Exito);
        return avisos;

        void Anadir(string clave, TipoAviso tipo)
        {
            if (tempData[clave] is string { Length: > 0 } mensaje)
                avisos.Add(new Notificacion(tipo, mensaje));
        }
    }

    /// <summary>Lleva el error de un caso de uso a su campo del formulario (o al resumen, si es general).</summary>
    public static void AgregarError(this ModelStateDictionary modelState, Error error, string prefijo = "") =>
        modelState.AddModelError(error.Campo is null ? string.Empty : prefijo + error.Campo, error.Mensaje);
}

public enum TipoAviso { Exito, Advertencia, Error }

/// <summary>Una notificación del panel y cómo se presenta.</summary>
public sealed record Notificacion(TipoAviso Tipo, string Mensaje)
{
    /// <summary>Modificador CSS: <c>toast-exito</c>, <c>toast-advertencia</c> o <c>toast-error</c>.</summary>
    public string Clase => Tipo switch
    {
        TipoAviso.Exito => "toast-exito",
        TipoAviso.Advertencia => "toast-advertencia",
        _ => "toast-error",
    };

    public string Icono => Tipo switch
    {
        TipoAviso.Exito => "check-circulo",
        TipoAviso.Advertencia => "advertencia",
        _ => "error",
    };

    /// <summary>El éxito se anuncia sin interrumpir; la advertencia y el error, de inmediato.</summary>
    public string Rol => Tipo == TipoAviso.Exito ? "status" : "alert";

    /// <summary>El éxito se va solo; lo que hay que leer o revisar se queda hasta cerrarlo.</summary>
    public bool Persistente => Tipo != TipoAviso.Exito;
}
