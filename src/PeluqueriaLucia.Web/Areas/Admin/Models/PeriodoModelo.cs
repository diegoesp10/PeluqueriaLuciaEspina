using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Web.Infraestructura;

namespace PeluqueriaLucia.Web.Areas.Admin.Models;

public enum Periodo
{
    Dia,
    Mes,
    Todo,
    Anio,
}

/// <summary>El periodo que se está viendo; lo comparten las pestañas «Visitas» y «Tickets».</summary>
public abstract record PeriodoModelo(Periodo Periodo, DateOnly Fecha, DateOnly Hoy)
{
    public static FiltroVisitas Filtro(Periodo periodo, DateOnly fecha) => periodo switch
    {
        Periodo.Dia => FiltroVisitas.Dia(fecha),
        Periodo.Mes => FiltroVisitas.Mes(fecha.Year, fecha.Month),
        Periodo.Anio => FiltroVisitas.Anio(fecha.Year),
        _ => FiltroVisitas.Todo,
    };

    public string Titulo => Periodo switch
    {
        Periodo.Dia => Formato.Dia(Fecha, Hoy),
        Periodo.Mes => Formato.Mes(Fecha),
        Periodo.Anio => $"Año {Fecha.Year}",
        _ => TituloTodo,
    };

    public string? Subtitulo => Periodo == Periodo.Dia && Titulo != Formato.FechaLarga(Fecha) ? Formato.FechaLarga(Fecha) : null;

    public DateOnly? Anterior => Periodo switch
    {
        Periodo.Dia when Fecha > DateOnly.MinValue => Fecha.AddDays(-1),
        Periodo.Mes when Fecha.Year > 1 || Fecha.Month > 1 => new DateOnly(Fecha.Year, Fecha.Month, 1).AddMonths(-1),
        Periodo.Anio when Fecha.Year > 1 => new DateOnly(Fecha.Year - 1, 1, 1),
        _ => null,
    };

    public DateOnly? Siguiente => Periodo switch
    {
        Periodo.Dia when Fecha < DateOnly.MaxValue => Fecha.AddDays(1),
        Periodo.Mes when Fecha.Year < 9999 || Fecha.Month < 12 => new DateOnly(Fecha.Year, Fecha.Month, 1).AddMonths(1),
        Periodo.Anio when Fecha.Year < 9999 => new DateOnly(Fecha.Year + 1, 1, 1),
        _ => null,
    };

    public bool MuestraHoy => Periodo switch
    {
        Periodo.Dia => Fecha == Hoy,
        Periodo.Mes => Fecha.Year == Hoy.Year && Fecha.Month == Hoy.Month,
        Periodo.Anio => Fecha.Year == Hoy.Year,
        _ => true,
    };

    public bool AgruparPorDia => Periodo != Periodo.Dia;

    public abstract string TextoVacio { get; }

    protected abstract string TituloTodo { get; }
}
