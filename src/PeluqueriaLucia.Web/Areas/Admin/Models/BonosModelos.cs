using System.ComponentModel.DataAnnotations;
using PeluqueriaLucia.Application.Bonos;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Comun;

namespace PeluqueriaLucia.Web.Areas.Admin.Models;

public sealed class BonoFormulario
{
    [Required(ErrorMessage = "Escribe el nombre del bono.")]
    [StringLength(Servicio.LongitudNombre, ErrorMessage = "El nombre admite hasta {1} caracteres.")]
    public string? Nombre { get; set; }

    [Required(ErrorMessage = "Elige para quién es.")]
    public Sexo? Sexo { get; set; }

    [Range(1, Servicio.MaximoServiciosBono, ErrorMessage = "Un bono tiene de {1} a {2} servicios.")]
    public int? Servicios { get; set; }

    public List<ComponenteFormulario> Componentes { get; set; } = [];

    public DatosBono ADatos() => new(Nombre!, Sexo!.Value, Servicios,
        Componentes.Where(c => c.ServicioId is > 0).Select(c => new ComponenteBono(c.ServicioId!.Value, c.Cantidad ?? 1)).ToList());

    public static BonoFormulario Desde(Servicio bono) => new()
    {
        Nombre = bono.Nombre,
        Sexo = bono.Sexo,
        Servicios = bono.ServiciosBono,
        Componentes = bono.Componentes.Select(c => new ComponenteFormulario { ServicioId = c.ServicioId, Cantidad = c.Cantidad }).ToList(),
    };
}

public sealed class ComponenteFormulario
{
    public int? ServicioId { get; set; }

    [Range(1, Servicio.MaximoServiciosBono, ErrorMessage = "Indica de {1} a {2} veces cada servicio.")]
    public int? Cantidad { get; set; } = 1;
}

public sealed record BonoEdicionModelo(int? Id, BonoFormulario Formulario, IReadOnlyList<Servicio> Servicios, bool Activo = true);

public static class FormatoBonos
{
    public static string Servicios(int n) => n == 1 ? "1 servicio" : $"{n} servicios";

    public static string Contenido(IEnumerable<(string Nombre, int Cantidad)> servicios) =>
        string.Join(", ", servicios.Select(s => s.Cantidad == 1 ? s.Nombre : $"{s.Cantidad} {s.Nombre}"));

    public static string Contenido(Servicio bono) =>
        Contenido(bono.Componentes.Select(c => (c.Servicio?.Nombre ?? "Servicio", c.Cantidad)));

    public static string Quedan(int n) => n == 1 ? "queda 1" : $"quedan {n}";

    public static string Faltan(int n) => n == 1 ? "falta 1 servicio" : $"faltan {n} servicios";
}
