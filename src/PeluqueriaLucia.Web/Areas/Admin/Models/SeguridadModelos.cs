using System.ComponentModel.DataAnnotations;
using PeluqueriaLucia.Domain.Seguridad;
using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Web.Seguridad;

namespace PeluqueriaLucia.Web.Areas.Admin.Models;

public sealed class AccesoFormulario
{
    [Required(ErrorMessage = "Escribe tu usuario."), StringLength(50)]
    public string Usuario { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe tu contraseña."), StringLength(256)]
    [DataType(DataType.Password)]
    public string Contrasena { get; set; } = string.Empty;

    public string? Volver { get; set; }
}

public sealed class ContrasenaFormulario
{
    [Required(ErrorMessage = "Escribe el código de Authenticator."), RegularExpression(@"[0-9 ]{6,9}", ErrorMessage = "Escribe los seis dígitos de la app.")]
    public string Codigo { get; set; } = "";
    [Required(ErrorMessage = "Escribe tu contraseña actual."), StringLength(256, ErrorMessage = "La contraseña actual no puede superar 256 caracteres."), DataType(DataType.Password)]
    public string Actual { get; set; } = string.Empty;

    [Required(ErrorMessage = "Escribe una nueva contraseña."), StringLength(256, MinimumLength = 15, ErrorMessage = "La nueva contraseña debe tener entre 15 y 256 caracteres."), DataType(DataType.Password)]
    public string Nueva { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repite la nueva contraseña."), StringLength(256, ErrorMessage = "La confirmación no puede superar 256 caracteres."), Compare(nameof(Nueva), ErrorMessage = "Las contraseñas no coinciden."), DataType(DataType.Password)]
    public string Confirmacion { get; set; } = string.Empty;
}

public sealed class MfaFormulario
{
    [Required(ErrorMessage = "Escribe el código de la app."), StringLength(64)]
    public string Codigo { get; set; } = "";
}
public sealed record MfaModelo(string Usuario, string? Secreto, string? Qr);
public sealed class ReconfigurarMfaFormulario : MfaFormularioBase { }
public class MfaFormularioBase
{
    [Required, StringLength(256), DataType(DataType.Password)] public string Contrasena { get; set; } = "";
    [Required, StringLength(64)] public string Codigo { get; set; } = "";
}

public sealed record SeguridadModelo(Guid SesionActual, IReadOnlyList<SesionAdministrador> Sesiones,
    IReadOnlyList<IntentoAcceso> Intentos, IReadOnlyList<ActividadIp> Actividad, OpcionesSeguridad Opciones);

/// <param name="PorReponer">Productos agotados o bajo mínimo (los primeros), para avisar en el panel.</param>
/// <param name="GastosHoy">Lo pagado hoy.</param>
/// <param name="Mes">Lo facturado y cobrado en el mes en curso.</param>
/// <param name="GastosMes">Lo pagado en el mes en curso.</param>
/// <param name="GastosPorTipo">Lo pagado en el mes por tipo, de más a menos.</param>
public sealed record PanelModelo(DateOnly Hoy, ResumenVisitas Resumen, IReadOnlyList<ActividadIp> Actividad, IReadOnlyList<PeluqueriaLucia.Domain.Productos.Producto> PorReponer,
    PeluqueriaLucia.Application.Gastos.ResumenGastos GastosHoy, ResumenVisitas Mes, PeluqueriaLucia.Application.Gastos.ResumenGastos GastosMes,
    IReadOnlyList<PeluqueriaLucia.Application.Gastos.TotalPorTipo> GastosPorTipo, PeluqueriaLucia.Application.Agenda.AvisosConfirmaciones Avisos,
    AvisosConfirmacionesFormulario? FormularioAvisos = null)
{
    /// <summary>Los tipos que se ven en el panel; el resto se suma en una línea.</summary>
    public const int TiposVisibles = 5;
}

/// <summary>«Confirmación de citas» del panel: el check y el correo al que van los avisos.</summary>
public sealed class AvisosConfirmacionesFormulario
{
    public bool Activo { get; set; }
    public string? Correo { get; set; }
}
