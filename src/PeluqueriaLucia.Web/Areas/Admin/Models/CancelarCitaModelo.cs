using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Visitas;
using PeluqueriaLucia.Web.Infraestructura;

namespace PeluqueriaLucia.Web.Areas.Admin.Models;

/// <summary>
/// Botón que cancela una cita sin cobrar, o la borra, desde cualquier pantalla del panel (_CancelarCita.cshtml).
/// <paramref name="Visita"/>: la suya, si está abierta para cobrarla.
/// </summary>
public sealed record CancelarCitaModelo(ReservaCita Cita, Visita? Visita = null, string? Volver = null, bool Borrar = false, bool SoloIcono = false,
    bool Compacto = true)
{
    private bool Bloqueo => Cita.Origen == OrigenCita.Bloqueo;

    private bool Solicitud => Cita is { Origen: OrigenCita.Web, Estado: EstadoCita.Pendiente };

    private bool PorLlegar => Cita.Inicio > Formato.AhoraEnElSalon;

    private bool Abierta => Cita.Estado is EstadoCita.Pendiente or EstadoCita.PendienteAceptacion or EstadoCita.Confirmada;

    public string Ruta => Borrar ? "/admin/agenda/eliminar" : "/admin/agenda/cancelar";

    public (string Boton, string Pregunta, string Accion) Textos => this switch
    {
        { Bloqueo: true } => ("Quitar bloqueo", "¿Quitar el bloqueo?", "Quitar"),
        { Borrar: true } => ("Eliminar", "¿Eliminar la cita?", "Eliminar"),
        { Solicitud: true } => ("Rechazar", "¿Rechazar la solicitud?", "Rechazar"),
        _ => ("Cancelar cita", "¿Cancelar la cita?", "Cancelar la cita"),
    };

    public string Aviso
    {
        get
        {
            var cuando = Formato.Cita(Cita.Inicio);
            if (Bloqueo)
                return $"El tiempo bloqueado {cuando} vuelve a quedar libre.";

            var nombre = $"{Cita.Nombre} {Cita.Apellido}".Trim();
            var cita = $"{(nombre.Length > 0 ? nombre : "Cita")}, {cuando}.";
            return $"{cita}{AvisoVisita} {Consecuencia}";
        }
    }

    /// <summary>Con lo que lleva: puede tener más que la cita (un bono o un producto que se añadió).</summary>
    private string AvisoVisita
    {
        get
        {
            if (Visita is not { EstaCobrada: false })
                return "";
            var lleva = string.Join(", ", Visita.Lineas.Select(l => l.Nombre).Concat(Visita.Productos.Select(p => p.Nombre)));
            return $" También se quita su visita sin cobrar{(lleva.Length > 0 ? $": {lleva}" : "")} ({Formato.Euros(Visita.Total)}).";
        }
    }

    private string Consecuencia => this switch
    {
        { Borrar: true, PorLlegar: true, Abierta: true } => "Se borra sin avisar al cliente: si cuenta con venir, cancélala mejor. No se puede deshacer.",
        { Borrar: true } => "Se borra de la agenda con sus avisos. No se puede deshacer.",
        { PorLlegar: false } => "Como ya ha pasado, al cliente no se le avisa.",
        { Cita.Origen: OrigenCita.Web } => "Su hora queda libre y el aviso para el cliente se prepara en Comunicaciones.",
        _ => "Su hora queda libre. Si se le avisó al darla, se prepara también el aviso de que se cancela.",
    };
}
