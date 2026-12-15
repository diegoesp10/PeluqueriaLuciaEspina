using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Application.Abstracciones;

public interface IClienteRepositorio
{
    Task<Cliente?> ObtenerAsync(int id, CancellationToken ct = default);

    /// <summary>
    /// Busca por nombre, apellido, teléfono o email; ordena por nombre. Con <paramref name="conBono"/>, solo los que tienen
    /// algún bono con servicios por gastar.
    /// </summary>
    Task<Pagina<Cliente>> BuscarAsync(string? texto, Sexo? sexo, int pagina, int tamano, CancellationToken ct = default, bool conBono = false);

    Task<bool> ExisteEmailAsync(string email, int? excluirId, CancellationToken ct = default);

    Task<bool> ExisteTelefonoAsync(string telefono, int? excluirId, CancellationToken ct = default);

    Task<bool> TieneVisitasAsync(int id, CancellationToken ct = default);

    Task<List<Cliente>> BuscarPorContactoAsync(string telefono, string correo, CancellationToken ct = default);

    /// <summary>Fichas con ese teléfono, escrito con o sin espacios, guiones, paréntesis o prefijo de España.</summary>
    Task<List<Cliente>> PorTelefonoAsync(string telefono, CancellationToken ct = default);

    Task<bool> TieneCitasAsync(int id, CancellationToken ct = default);

    /// <summary>Tiene fotos en la galería: su histórico de trabajos no se borra con la ficha.</summary>
    Task<bool> TieneTrabajosEnGaleriaAsync(int id, CancellationToken ct = default);

    void Agregar(Cliente cliente);

    void Eliminar(Cliente cliente);
}

public interface IServicioRepositorio
{
    Task<Servicio?> ObtenerAsync(int id, CancellationToken ct = default);

    /// <summary>Los servicios del catálogo, sin los bonos (ver <see cref="ListarBonosAsync"/>).</summary>
    Task<IReadOnlyList<Servicio>> ListarAsync(Sexo? sexo, bool incluirArchivados, CancellationToken ct = default);

    /// <summary>Como <see cref="ListarAsync"/>, filtrando en SQL por palabras (LIKE) en el nombre y la descripción pública.</summary>
    Task<IReadOnlyList<Servicio>> BuscarAsync(string? texto, Sexo? sexo, bool incluirArchivados, CancellationToken ct = default);

    /// <summary>Los bonos del catálogo, con sus servicios.</summary>
    Task<IReadOnlyList<Servicio>> ListarBonosAsync(bool incluirArchivados, CancellationToken ct = default);

    /// <summary>Un bono del catálogo con sus servicios; null si no existe o no es un bono.</summary>
    Task<Servicio?> ObtenerBonoAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<Servicio>> ObtenerVariosAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>Aparece en visitas o en bonos (del catálogo o dados): entonces se archiva, nunca se borra.</summary>
    Task<bool> EstaEnUsoAsync(int id, CancellationToken ct = default);

    /// <summary>Las citas vivas del servicio que terminan después de <paramref name="desde"/> pasan a tener (o no) dualidad.
    /// Se guardan con el resto de cambios.</summary>
    Task CambiarDualidadCitasAsync(int servicioId, bool dualidad, DateTime desde, CancellationToken ct = default);

    void Agregar(Servicio servicio);

    void Eliminar(Servicio servicio);
}

public interface IVisitaRepositorio
{
    /// <summary>Visita con su cliente y sus servicios.</summary>
    Task<Visita?> ObtenerAsync(int id, CancellationToken ct = default);

    Task<Pagina<Visita>> ListarAsync(FiltroVisitas filtro, int pagina, int tamano, CancellationToken ct = default);

    /// <summary>
    /// Visitas y gastos del periodo juntos, lo más reciente primero, paginados como una sola lista. Con filtro de cliente,
    /// solo sus visitas.
    /// </summary>
    Task<Pagina<Apunte>> ListarApuntesAsync(FiltroVisitas filtro, int pagina, int tamano, CancellationToken ct = default);

    /// <summary>Todas las visitas del filtro, para exportar. Sin paginar.</summary>
    Task<IReadOnlyList<Visita>> ListarTodasAsync(FiltroVisitas filtro, CancellationToken ct = default);

    /// <summary>Totales calculados en la base de datos, sin cargar las visitas.</summary>
    Task<ResumenVisitas> ResumirAsync(FiltroVisitas filtro, CancellationToken ct = default);

    /// <summary>Una cita de la agenda, para cobrarla con su visita.</summary>
    Task<ReservaCita?> CitaAsync(Guid id, CancellationToken ct = default);

    /// <summary>La visita con la que se cobra una cita, con su cliente, sus servicios y sus productos.</summary>
    Task<Visita?> DeCitaAsync(Guid reservaId, CancellationToken ct = default);

    /// <summary>De las visitas de un cliente registradas sin cita el día de <paramref name="hora"/>, la más cercana a esa hora.</summary>
    Task<Visita?> SinCitaDelDiaAsync(int clienteId, DateTime hora, CancellationToken ct = default);

    /// <summary>
    /// Citas confirmadas o completadas de un día que aún no tienen visita: ni la suya ni otra del mismo cliente ese día
    /// registrada aparte.
    /// </summary>
    Task<IReadOnlyList<ReservaCita>> CitasPorCobrarAsync(DateOnly dia, CancellationToken ct = default);

    void Agregar(Visita visita);

    void Eliminar(Visita visita);
}

/// <summary>Confirma de una vez todos los cambios hechos con los repositorios en la misma petición.</summary>
public interface IUnidadDeTrabajo
{
    Task GuardarCambiosAsync(CancellationToken ct = default);
}
