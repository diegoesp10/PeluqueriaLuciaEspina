using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using PeluqueriaLucia.Application.Comun;

namespace PeluqueriaLucia.Web.Infraestructura;

/// <summary>Sobreviven a la redirección (POST → GET). Advertencia: se hizo, pero hay algo que revisar; error: no se hizo.</summary>
public static class Avisos
{
    public const string ClaveExito = "Aviso.Exito";
    public const string ClaveAdvertencia = "Aviso.Advertencia";
    public const string ClaveError = "Aviso.Error";

    public static void AvisarExito(this Controller controller, string mensaje) => controller.TempData[ClaveExito] = mensaje;

    public static void AvisarAdvertencia(this Controller controller, string mensaje) => controller.TempData[ClaveAdvertencia] = mensaje;

    public static void AvisarError(this Controller controller, string mensaje) => controller.TempData[ClaveError] = mensaje;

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

    public static void AgregarError(this ModelStateDictionary modelState, Error error, string prefijo = "") =>
        modelState.AddModelError(error.Campo is null ? string.Empty : prefijo + error.Campo, error.Mensaje);
}

public enum TipoAviso { Exito, Advertencia, Error }

public sealed record Notificacion(TipoAviso Tipo, string Mensaje)
{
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

    public string Rol => Tipo == TipoAviso.Exito ? "status" : "alert";

    public bool Persistente => Tipo != TipoAviso.Exito;
}
