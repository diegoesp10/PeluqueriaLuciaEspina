using System.ComponentModel.DataAnnotations;
using System.Globalization;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Sorteos;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Productos;
using PeluqueriaLucia.Domain.Sorteos;
using PeluqueriaLucia.Web.Infraestructura;

namespace PeluqueriaLucia.Web.Areas.Admin.Models;

public enum VistaSorteos
{
    Activos,
    Historial,
}

public sealed record SorteosIndiceModelo(VistaSorteos Vista, IReadOnlyList<Sorteo> Sorteos, DateOnly Hoy);

public sealed class SorteoFormulario
{
    [Required(ErrorMessage = "Escribe el título del sorteo.")]
    [StringLength(Sorteo.LongitudTitulo, ErrorMessage = "Máximo {1} caracteres.")]
    public string? Titulo { get; set; }

    [Required(ErrorMessage = "Escribe también el título en inglés: se ve en la web.")]
    [StringLength(Sorteo.LongitudTitulo, ErrorMessage = "Máximo {1} caracteres.")]
    public string? TituloEn { get; set; }

    [StringLength(Sorteo.LongitudDescripcion, ErrorMessage = "Máximo {1} caracteres.")]
    public string? Descripcion { get; set; }

    [StringLength(Sorteo.LongitudDescripcion, ErrorMessage = "Máximo {1} caracteres.")]
    public string? DescripcionEn { get; set; }

    // Sin [StringLength]: el dominio cuenta cada salto de línea como un carácter, igual que el contador del navegador
    public string? ComoParticipar { get; set; }

    public string? ComoParticiparEn { get; set; }

    [Required(ErrorMessage = "Indica cuándo se sortea.")]
    public DateTime? FechaSorteo { get; set; }
    public bool? DosCifras { get; set; }

    public DatosSorteo Datos() => new(Titulo, TituloEn, Descripcion, DescripcionEn, FechaSorteo ?? default, DosCifras, ComoParticipar, ComoParticiparEn);

    public static SorteoFormulario Desde(Sorteo s) => new()
    {
        Titulo = s.Titulo, TituloEn = s.TituloEn, Descripcion = s.Descripcion, DescripcionEn = s.DescripcionEn,
        ComoParticipar = s.ComoParticipar, ComoParticiparEn = s.ComoParticiparEn, FechaSorteo = s.FechaSorteo, DosCifras = s.DosCifras,
    };
}

/// <summary>Cómo viaja un premio en los formularios: «Servicio-12», «Producto-5» o «ProductoSorteo-3».</summary>
public static class ClavePremio
{
    public static string De(TipoPremio tipo, int id) => $"{tipo}-{id.ToString(CultureInfo.InvariantCulture)}";

    public static PremioElegido? Leer(string? clave)
    {
        var partes = clave?.Split('-', 2);
        return partes is [var tipo, var id] && Enum.TryParse<TipoPremio>(tipo, out var t) && Enum.IsDefined(t) && !int.TryParse(tipo, out _)
            && int.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var numero) ? new PremioElegido(t, numero) : null;
    }
}

public sealed record SorteoEdicionModelo(int? Id, SorteoFormulario Formulario);

public sealed record OpcionesPremio(IReadOnlyList<ProductoSorteo> ProductosSorteo, IReadOnlyList<Servicio> Servicios, IReadOnlyList<Producto> Productos);

public sealed class AnuncioFormulario
{
    [StringLength(AnuncioSorteo.LongitudTexto, ErrorMessage = "Máximo {1} caracteres.")]
    public string? TextoAnuncio { get; set; }

    [StringLength(AnuncioSorteo.LongitudTexto, ErrorMessage = "Máximo {1} caracteres.")]
    public string? TextoAnuncioEn { get; set; }

    public DateOnly? DesdeAnuncio { get; set; }

    public DateOnly? HastaAnuncio { get; set; }

    public int? AnuncioId { get; set; }
}

public sealed record SorteoDetalleModelo(Sorteo Sorteo, DateOnly Hoy, AvisoGanador? Aviso, bool CorreoConfigurado, AnuncioFormulario Anuncio,
    OpcionesPremio? Opciones, string? TextoAviso = null, bool Revelar = false, string? TextoNumeros = null)
{
    public EdicionNumeroSorteo? EdicionNumero { get; init; }
    public IReadOnlyList<Guid> Fotos { get; init; } = [];

    public IReadOnlyList<ParticipanteSorteo> Participantes => [.. Sorteo.Participantes.OrderBy(p => p.Numero)];

    public ParticipanteSorteo? DelGanador => Sorteo.Ganador is { } ganador ? Sorteo.Participantes.FirstOrDefault(ganador.Es) : null;

    public string? SiguienteNumero => Sorteo.SiguienteNumeroDisponible() is { } numero ? Sorteo.NumeroEnPantalla(numero) : null;
}

public sealed record EdicionNumeroSorteo(ParticipanteSorteo Participante, int? Nuevo, string? Nombre, Error? Error = null);

public enum EstadoCelda { Libre, Ocupado, Ganador, GanoAntes }

public sealed record SorteoTableroModelo(Sorteo Sorteo, DateOnly Hoy)
{
    public string? Mensaje { get; init; }

    /// <summary>Tope de casillas: un talonario de papeletas rara vez pasa de unos cientos.</summary>
    public const int CeldasMaximas = 2000;

    private readonly Dictionary<int, ParticipanteSorteo> _porNumero = Sorteo.Participantes.GroupBy(p => p.Numero).ToDictionary(g => g.Key, g => g.First());

    public int Total { get; } = Sorteo.TotalPapeletas;

    public int Celdas => Math.Min(Total, CeldasMaximas);

    public int Ocupados => _porNumero.Count;

    public int Libres => Math.Max(0, Total - Ocupados);

    public int PorcentajeOcupado => Total == 0 ? 0 : (int)Math.Round(Ocupados * 100m / Total);

    public IReadOnlyList<ExtraccionSorteo> Sorteados { get; } = Sorteo.Extracciones;

    public ParticipanteSorteo? Participante(int numero) => _porNumero.GetValueOrDefault(numero);

    public EstadoCelda Estado(int numero) => Participante(numero) is not { } p ? EstadoCelda.Libre
        : Sorteados.LastOrDefault()?.Es(p) == true ? EstadoCelda.Ganador
        : Sorteo.HaGanado(p) ? EstadoCelda.GanoAntes
        : EstadoCelda.Ocupado;

    public string NombreDe(ExtraccionSorteo e) =>
        Sorteo.Participantes.FirstOrDefault(e.Es)?.NombreVisible ?? (e.Ganador is { Length: > 0 } nombre ? nombre : "Sin nombre");

    public static string Clase(EstadoCelda estado) => estado switch
    {
        EstadoCelda.Ocupado => "is-ocupado",
        EstadoCelda.Ganador => "is-ganador",
        EstadoCelda.GanoAntes => "is-gano-antes",
        _ => "is-libre",
    };

    public static string Texto(EstadoCelda estado) => estado switch
    {
        EstadoCelda.Ocupado => "ocupado",
        EstadoCelda.Ganador => "ganador",
        EstadoCelda.GanoAntes => "salió antes",
        _ => "libre",
    };
}

public static class FormatoSorteos
{
    public static string? NombreCorto(ParticipanteSorteo p)
    {
        if (p.NombreVisible is not { Length: > 0 } nombre)
            return null;
        var partes = nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var pila = partes[0].Length > 10 ? partes[0][..9] + "." : partes[0];
        var inicial = partes.Skip(1).Select(parte => parte.FirstOrDefault(char.IsLetter)).FirstOrDefault(letra => letra != default);
        return inicial == default ? pila : $"{pila} {char.ToUpper(inicial, Formato.Espanol)}.";
    }

    public static string Estado(Sorteo s) => s.Estado switch
    {
        EstadoSorteo.Realizado => "Realizado",
        EstadoSorteo.Cancelado => "Cancelado",
        _ => "Abierto",
    };

    public static string Tinte(Sorteo s) => s.Estado switch
    {
        EstadoSorteo.Realizado => "tint-green",
        EstadoSorteo.Cancelado => "tint-gray",
        _ => "tint-pink",
    };

    public static string IconoPremio(TipoPremio tipo) => tipo switch
    {
        TipoPremio.Servicio => "tijeras",
        TipoPremio.Producto => "producto",
        _ => "regalo",
    };

    public static string TintePremio(TipoPremio tipo) => tipo switch
    {
        TipoPremio.Servicio => "tint-orange",
        TipoPremio.Producto => "tint-purple",
        _ => "tint-pink",
    };

    public static string TipoPremioTexto(TipoPremio tipo) => tipo switch
    {
        TipoPremio.Servicio => "Servicio del catálogo",
        TipoPremio.Producto => "Producto de la tienda",
        _ => "Producto de sorteo",
    };

    public static string Premios(Sorteo s) => s.Premios.Count == 0 ? "Sin premios todavía" : s.PremiosEnTexto();

    public static string Cuando(Sorteo s, DateOnly hoy)
    {
        var dia = DateOnly.FromDateTime(s.FechaSorteo);
        var hora = Formato.Hora(s.FechaSorteo);
        return (dia.DayNumber - hoy.DayNumber) switch
        {
            0 => $"Hoy a las {hora}",
            1 => $"Mañana a las {hora}",
            > 1 and var n => $"En {n} días · {s.FechaSorteo:dd/MM} a las {hora}",
            _ when s.Abierto => $"Tocaba el {s.FechaSorteo:dd/MM/yyyy}: aún sin sortear",
            _ => $"{s.FechaSorteo:dd/MM/yyyy} a las {hora}",
        };
    }

    public static bool TocaSortear(Sorteo s, DateOnly hoy) => s.Abierto && DateOnly.FromDateTime(s.FechaSorteo) <= hoy;

    public static string Aviso(ExtraccionSorteo e) => e.AvisoCanal switch
    {
        CanalConfirmacion.Correo => $"Avisado por correo el {e.AvisadoEn:dd/MM/yyyy HH:mm}",
        CanalConfirmacion.WhatsApp => $"Avisado por WhatsApp el {e.AvisadoEn:dd/MM/yyyy HH:mm}",
        _ when e.ClienteId is null && e.Numero is not null => "Sin ficha: avísale por tu cuenta",
        _ => "Sin avisar todavía",
    };

    public static string NumerosAgregados(NumerosAgregados agregados)
    {
        var texto = agregados.Agregados switch
        {
            0 => "No se ha añadido ningún número",
            1 => "Se ha añadido 1 número",
            var n => $"Se han añadido {n} números",
        };
        if (agregados.Repetidos.Count == 0)
            return texto + ".";
        var repetidos = agregados.Repetidos.Count <= 10
            ? string.Join(", ", agregados.Repetidos.Select(n => Sorteo.FormatearNumero(n, agregados.DosCifras)))
            : string.Join(", ", agregados.Repetidos.Take(10).Select(n => Sorteo.FormatearNumero(n, agregados.DosCifras))) + $" y {agregados.Repetidos.Count - 10} más";
        return $"{texto}. {(agregados.Repetidos.Count == 1 ? "Ya estaba el" : "Ya estaban los")} {repetidos}: se han dejado como estaban.";
    }

    public static string Entrega(ExtraccionSorteo e) =>
        e.EntregadoEn is { } entregado ? $"Premio entregado el {entregado:dd/MM/yyyy}" : "Premio sin entregar";

    public static (string Texto, string Tinte) EstadoAnuncio(AnuncioSorteo a, DateOnly hoy) =>
        a.VisibleEl(hoy) ? ("En la web ahora", "tint-green")
        : a.Desde > hoy ? ($"Desde el {a.Desde:dd/MM}", "tint-blue")
        : ("Terminado", "tint-gray");

    public static string Web(Sorteo s, DateOnly hoy) =>
        s.Anuncios.FirstOrDefault(a => a.VisibleEl(hoy)) is { } visible ? $"En la web hasta el {visible.Hasta:dd/MM}"
        : s.Anuncios.Where(a => a.Desde > hoy).OrderBy(a => a.Desde).FirstOrDefault() is { } proximo ? $"En la web desde el {proximo.Desde:dd/MM}"
        : "Sin anuncio en la web";

    public static string Uso(int enMarcha, int sorteados, int entregados)
    {
        var partes = new List<string>();
        if (enMarcha > 0)
            partes.Add(enMarcha == 1 ? "En 1 sorteo en marcha" : $"En {enMarcha} sorteos en marcha");
        if (sorteados > 0)
            partes.Add((sorteados == 1 ? "Sorteado 1 vez" : $"Sorteado {sorteados} veces") + (entregados == 0 ? ", sin entregar" : entregados == sorteados ? ", entregado" : $", {entregados} entregados"));
        return partes.Count == 0 ? "Aún no ha estado en ningún sorteo" : string.Join(" · ", partes);
    }
}

public sealed class ProductoSorteoFormulario
{
    [Required(ErrorMessage = "Escribe el nombre.")]
    [StringLength(ProductoSorteo.LongitudNombre, ErrorMessage = "Máximo {1} caracteres.")]
    public string? Nombre { get; set; }

    [Required(ErrorMessage = "Escribe también el nombre en inglés: se ve en la web.")]
    [StringLength(ProductoSorteo.LongitudNombre, ErrorMessage = "Máximo {1} caracteres.")]
    public string? NombreEn { get; set; }

    [StringLength(ProductoSorteo.LongitudDescripcion, ErrorMessage = "Máximo {1} caracteres.")]
    public string? Descripcion { get; set; }

    [StringLength(ProductoSorteo.LongitudDescripcion, ErrorMessage = "Máximo {1} caracteres.")]
    public string? DescripcionEn { get; set; }

    public FichaProductoSorteo Ficha() => new(Nombre, NombreEn, Descripcion, DescripcionEn);

    public static ProductoSorteoFormulario Desde(ProductoSorteo p) => new()
    {
        Nombre = p.Nombre, NombreEn = p.NombreEn, Descripcion = p.Descripcion, DescripcionEn = p.DescripcionEn,
    };
}

public sealed record ProductosSorteoModelo(IReadOnlyList<ResumenProductoSorteo> Productos)
{
    public IReadOnlyList<ResumenProductoSorteo> Activos => [.. Productos.Where(p => p.Producto.Activo)];

    public IReadOnlyList<ResumenProductoSorteo> Eliminados => [.. Productos.Where(p => !p.Producto.Activo)];
}

public sealed record ProductoSorteoEdicionModelo(int? Id, ProductoSorteoFormulario Formulario, Sorteo? Destino = null);

public sealed record ProductoSorteoFichaModelo(ProductoSorteo Producto, IReadOnlyList<Sorteo> Sorteos)
{
    public PremioSorteo? Premio(Sorteo s) => s.Premios.FirstOrDefault(p => p.ProductoSorteoId == Producto.Id);

    public int EnMarcha => Sorteos.Count(s => s.Abierto);

    public int Sorteados => Sorteos.Count(s => s.Estado == EstadoSorteo.Realizado);

    public int Entregados => Sorteos.Count(s => s.Estado == EstadoSorteo.Realizado && s.Ganador?.EntregadoEn is not null);
}
