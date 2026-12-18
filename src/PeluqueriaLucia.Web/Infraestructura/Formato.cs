using System.Globalization;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Web.Infraestructura;

public static class Formato
{
    public static readonly CultureInfo Espanol = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>Con espacio no separable: el € nunca queda solo en otra línea.</summary>
    public static string Euros(decimal importe) => importe.ToString("#,##0.00 €", Espanol);

    public static string Importe(decimal? importe) => importe?.ToString("0.00", Espanol) ?? string.Empty;

    public static string ImporteJs(decimal importe) => importe.ToString("0.00", CultureInfo.InvariantCulture);

    public static string Hora(DateTime fecha) => fecha.ToString("HH:mm", Espanol);

    public static string FechaCorta(DateTime fecha) => fecha.ToString("dd/MM/yyyy", Espanol);

    public static string Cita(DateTime inicio) => inicio.ToString("'el' dddd d 'de' MMMM 'a las' HH:mm", Espanol);

    private static readonly TimeZoneInfo ZonaSalon = TimeZoneInfo.FindSystemTimeZoneById("Europe/Madrid");

    public static DateTime AhoraEnElSalon => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ZonaSalon);

    public static string MomentoSalon(DateTime utc) =>
        TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), ZonaSalon).ToString("dd/MM/yyyy 'a las' HH:mm", Espanol);

    public static string FechaLarga(DateOnly fecha) => Capitalizar(fecha.ToString("dddd, d 'de' MMMM 'de' yyyy", Espanol));

    public static string Mes(DateOnly fecha) => Capitalizar(fecha.ToString("MMMM 'de' yyyy", Espanol));

    public static string Dia(DateOnly dia, DateOnly hoy) =>
        dia == hoy ? "Hoy" : dia == hoy.AddDays(-1) ? "Ayer" : FechaLarga(dia);

    public static string Texto(Sexo sexo) => sexo switch
    {
        Sexo.Hombre => "Hombre",
        Sexo.Mujer => "Mujer",
        _ => "Otro",
    };

    public static string Texto(FormaPago forma) => forma switch
    {
        FormaPago.Efectivo => "Efectivo",
        FormaPago.Tarjeta => "Tarjeta",
        _ => "Mixto",
    };

    public static string Texto(UsoProducto uso) => uso switch
    {
        UsoProducto.ServicioTerminado => "Incluido en el servicio · terminado, sale del stock",
        UsoProducto.ServicioEnUso => "Incluido en el servicio · sigue en uso, no sale del stock",
        _ => "Venta",
    };

    public static string Icono(FormaPago forma) => forma switch
    {
        FormaPago.Efectivo => "efectivo",
        FormaPago.Tarjeta => "tarjeta",
        _ => "mixto",
    };

    public static string Tinte(Sexo sexo) => sexo switch
    {
        Sexo.Hombre => "tint-blue",
        Sexo.Mujer => "tint-pink",
        _ => "tint-purple",
    };

    private static string Capitalizar(string texto) =>
        texto.Length == 0 ? texto : char.ToUpper(texto[0], Espanol) + texto[1..];
}
