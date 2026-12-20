using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Web.Areas.Admin.Models;

public sealed record TicketsIndiceModelo(Periodo Periodo, DateOnly Fecha, DateOnly Hoy, Pagina<Visita> Pagina, ResumenVisitas Resumen)
    : PeriodoModelo(Periodo, Fecha, Hoy)
{
    public string TituloLista => $"{Resumen.Visitas} {(Resumen.Visitas == 1 ? "ticket" : "tickets")}";

    public override string TextoVacio => Periodo switch
    {
        Periodo.Dia when Fecha == Hoy => "Todavía no hay tickets hoy",
        Periodo.Dia => "No hubo tickets este día",
        Periodo.Mes => "No hay tickets este mes",
        Periodo.Anio => "No hay tickets este año",
        _ => "Aún no hay tickets",
    };

    protected override string TituloTodo => "Todos los tickets";
}
