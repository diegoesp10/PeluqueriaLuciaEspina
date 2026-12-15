using System.ComponentModel.DataAnnotations;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Galeria;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Galeria;

namespace PeluqueriaLucia.Web.Areas.Admin.Models;

public sealed record GaleriaIndiceModelo(Pagina<TrabajoGaleria> Pagina, ResumenGaleria Resumen, FiltroGaleria Filtro)
{
    public bool Filtrando => Filtro.TextoLimpio is not null || Filtro.Estado != EstadoGaleria.Todos;
}

/// <summary>Datos de un trabajo en el formulario del panel (nuevo y editar).</summary>
public sealed class TrabajoFormulario
{
    [Required(ErrorMessage = "Elige el cliente de las fotos.")]
    public int? ClienteId { get; set; }

    [Required(ErrorMessage = "Indica el día del trabajo.")]
    public DateOnly? Fecha { get; set; }

    public int? ServicioId { get; set; }

    [StringLength(TrabajoGaleria.LongitudTitulo, ErrorMessage = "El título admite hasta {1} caracteres.")]
    public string? Titulo { get; set; }

    [StringLength(TrabajoGaleria.LongitudTitulo, ErrorMessage = "El título en inglés admite hasta {1} caracteres.")]
    public string? TituloEn { get; set; }

    [StringLength(TrabajoGaleria.LongitudDescripcion, ErrorMessage = "La descripción admite hasta {1} caracteres.")]
    public string? Descripcion { get; set; }

    [StringLength(TrabajoGaleria.LongitudDescripcion, ErrorMessage = "La descripción en inglés admite hasta {1} caracteres.")]
    public string? DescripcionEn { get; set; }

    [StringLength(TrabajoGaleria.LongitudNotaInterna, ErrorMessage = "La nota interna admite hasta {1} caracteres.")]
    public string? NotaInterna { get; set; }

    public bool Consentimiento { get; set; }

    [StringLength(TrabajoGaleria.LongitudNotaConsentimiento, ErrorMessage = "La nota del consentimiento admite hasta {1} caracteres.")]
    public string? NotaConsentimiento { get; set; }

    /// <summary>Solo al crear: publicarlo en cuanto se guarde, si cumple las condiciones.</summary>
    public bool Publicar { get; set; }

    public DatosTrabajo Datos() => new(ClienteId ?? 0, Fecha ?? default, ServicioId, Titulo, TituloEn, Descripcion, DescripcionEn, NotaInterna,
        Consentimiento, NotaConsentimiento);

    public static TrabajoFormulario Desde(TrabajoGaleria t) => new()
    {
        ClienteId = t.ClienteId,
        Fecha = t.Fecha,
        ServicioId = t.ServicioId,
        Titulo = t.Titulo,
        TituloEn = t.TituloEn,
        Descripcion = t.Descripcion,
        DescripcionEn = t.DescripcionEn,
        NotaInterna = t.NotaInterna,
        Consentimiento = t.Consentimiento,
        NotaConsentimiento = t.NotaConsentimiento,
    };
}

/// <summary>El cliente ya elegido en el formulario (al volver con errores o al llegar desde su ficha).</summary>
public sealed record ClienteElegido(int Id, string Nombre, string? Detalle, string Iniciales, Sexo Sexo)
{
    public static ClienteElegido Desde(Cliente c) => new(c.Id, c.NombreCompleto, c.Telefono ?? c.Email, c.Iniciales, c.Sexo);
}

/// <param name="Id">null al crear.</param>
/// <param name="DesdeCliente">Se llegó desde la ficha del cliente: el enlace de vuelta lleva a ella.</param>
/// <param name="FotosPerdidas">El formulario vuelve con errores: hay que elegir otra vez las fotos.</param>
public sealed record TrabajoEdicionModelo(int? Id, TrabajoFormulario Formulario, IReadOnlyList<Servicio> Servicios, ClienteElegido? Cliente,
    bool DesdeCliente = false, bool FotosPerdidas = false)
{
    public bool Nuevo => Id is null;
}

/// <summary>Textos, colores y rutas de la galería, iguales en todas las pantallas del panel.</summary>
public static class FormatoGaleria
{
    public const long TamanoEnvio = 95L * 1024 * 1024;

    public static readonly MomentoFoto[] Momentos = [MomentoFoto.Antes, MomentoFoto.Despues, MomentoFoto.Resultado];

    public static string Foto(Guid id, TamanoFoto tamano = TamanoFoto.Mini) => $"/admin/galeria/foto/{id:N}?tamano={tamano}";

    public static string Texto(MomentoFoto momento) => momento switch
    {
        MomentoFoto.Antes => "Antes",
        MomentoFoto.Despues => "Después",
        _ => "Resultado",
    };

    public static string Tinte(MomentoFoto momento) => momento switch
    {
        MomentoFoto.Antes => "tint-gray",
        MomentoFoto.Despues => "tint-purple",
        _ => "tint-blue",
    };

    /// <summary>Estado del trabajo en la web, en pocas palabras.</summary>
    public static (string Texto, string Tinte, string Icono) Estado(TrabajoGaleria t) =>
        t.EnLaWeb ? ("En la web", "tint-green", "web")
        : !t.Consentimiento ? ("Sin consentimiento", "tint-orange", "alerta")
        : t.Publicado ? ("No se ve en la web", "tint-orange", "alerta")
        : ("Sin publicar", "tint-gray", "ojo-tachado");

    public static string Titulo(TrabajoGaleria t) => t.Titulo ?? t.Servicio?.Nombre ?? "Trabajo sin título";

    public static string Fotos(int cantidad) => cantidad == 1 ? "1 foto" : $"{cantidad} fotos";
}
