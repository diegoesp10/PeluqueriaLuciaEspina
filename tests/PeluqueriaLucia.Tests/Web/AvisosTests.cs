using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using PeluqueriaLucia.Web.Infraestructura;

namespace PeluqueriaLucia.Tests.Web;

/// <summary>Notificaciones del panel: éxito (verde), advertencia (amarilla) y error (rojo), del más grave al más leve.</summary>
public sealed class AvisosTests
{
    [Fact]
    public void Se_leen_del_mas_grave_al_mas_leve_y_cada_tipo_se_presenta_a_su_manera()
    {
        var tempData = new TempDataDictionary(new DefaultHttpContext(), new SinAlmacen())
        {
            [Avisos.ClaveExito] = "Hecho.",
            [Avisos.ClaveAdvertencia] = "Hecho, pero revisa esto.",
            [Avisos.ClaveError] = "No se ha hecho.",
        };

        var avisos = Avisos.Leer(tempData);

        Assert.Equal([TipoAviso.Error, TipoAviso.Advertencia, TipoAviso.Exito], avisos.Select(a => a.Tipo));
        Assert.Equal(["No se ha hecho.", "Hecho, pero revisa esto.", "Hecho."], avisos.Select(a => a.Mensaje));
        Assert.Equal(["toast-error", "toast-advertencia", "toast-exito"], avisos.Select(a => a.Clase));
        Assert.Equal(["error", "advertencia", "check-circulo"], avisos.Select(a => a.Icono));
        Assert.Equal(["alert", "alert", "status"], avisos.Select(a => a.Rol));
        Assert.Equal([true, true, false], avisos.Select(a => a.Persistente));
    }

    [Fact]
    public void Sin_avisos_o_con_mensajes_vacios_no_hay_notificaciones()
    {
        var tempData = new TempDataDictionary(new DefaultHttpContext(), new SinAlmacen()) { [Avisos.ClaveAdvertencia] = "" };

        Assert.Empty(Avisos.Leer(tempData));
    }

    private sealed class SinAlmacen : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();

        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }
}
