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

    Task<Pagina<Cliente>> BuscarAsync(string? texto, Sexo? sexo, int pagina, int tamano, CancellationToken ct = default, bool conBono = false);

    Task<bool> ExisteEmailAsync(string email, int? excluirId, CancellationToken ct = default);

    Task<bool> ExisteTelefonoAsync(string telefono, int? excluirId, CancellationToken ct = default);

    Task<bool> TieneVisitasAsync(int id, CancellationToken ct = default);

    Task<List<Cliente>> BuscarPorContactoAsync(string telefono, string correo, CancellationToken ct = default);

    /// <summary>Fichas con ese teléfono, escrito con o sin espacios, guiones, paréntesis o prefijo de España.</summary>
    Task<List<Cliente>> PorTelefonoAsync(string telefono, CancellationToken ct = default);

    Task<bool> TieneCitasAsync(int id, CancellationToken ct = default);

    /// <summary>Su histórico de trabajos no se borra con la ficha.</summary>
    Task<bool> TieneTrabajosEnGaleriaAsync(int id, CancellationToken ct = default);

    void Agregar(Cliente cliente);

    void Eliminar(Cliente cliente);
}

public interface IServicioRepositorio
{
    Task<Servicio?> ObtenerAsync(int id, CancellationToken ct = default);

    /// <summary>Sin los bonos (ver <see cref="ListarBonosAsync"/>).</summary>
    Task<IReadOnlyList<Servicio>> ListarAsync(Sexo? sexo, bool incluirArchivados, CancellationToken ct = default);

    Task<IReadOnlyList<Servicio>> BuscarAsync(string? texto, Sexo? sexo, bool incluirArchivados, CancellationToken ct = default);

    Task<IReadOnlyList<Servicio>> ListarBonosAsync(bool incluirArchivados, CancellationToken ct = default);

    Task<Servicio?> ObtenerBonoAsync(int id, CancellationToken ct = default);

    Task<IReadOnlyList<Servicio>> ObtenerVariosAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>Aparece en visitas o en bonos (del catálogo o dados): entonces se archiva, nunca se borra.</summary>
    Task<bool> EstaEnUsoAsync(int id, CancellationToken ct = default);

    /// <summary>Solo las citas vivas que terminan después de <paramref name="desde"/>; se guardan con el resto de cambios.</summary>
    Task CambiarDualidadCitasAsync(int servicioId, bool dualidad, DateTime desde, CancellationToken ct = default);

    void Agregar(Servicio servicio);

    void Eliminar(Servicio servicio);
}

public interface IVisitaRepositorio
{
    Task<Visita?> ObtenerAsync(int id, CancellationToken ct = default);

    Task<Pagina<Visita>> ListarAsync(FiltroVisitas filtro, int pagina, int tamano, CancellationToken ct = default);

    /// <summary>Visitas y gastos en una sola lista paginada; con filtro de cliente, solo sus visitas.</summary>
    Task<Pagina<Apunte>> ListarApuntesAsync(FiltroVisitas filtro, int pagina, int tamano, CancellationToken ct = default);

    Task<IReadOnlyList<Visita>> ListarTodasAsync(FiltroVisitas filtro, CancellationToken ct = default);

    Task<ResumenVisitas> ResumirAsync(FiltroVisitas filtro, CancellationToken ct = default);

    Task<ReservaCita?> CitaAsync(Guid id, CancellationToken ct = default);

    Task<Visita?> DeCitaAsync(Guid reservaId, CancellationToken ct = default);

    /// <summary>De sus visitas sin cita del día de <paramref name="hora"/>, la más cercana a esa hora.</summary>
    Task<Visita?> SinCitaDelDiaAsync(int clienteId, DateTime hora, CancellationToken ct = default);

    /// <summary>Confirmadas o completadas sin visita: ni la suya ni otra del mismo cliente ese día.</summary>
    Task<IReadOnlyList<ReservaCita>> CitasPorCobrarAsync(DateOnly dia, CancellationToken ct = default);

    void Agregar(Visita visita);

    void Eliminar(Visita visita);
}

public interface IUnidadDeTrabajo
{
    Task GuardarCambiosAsync(CancellationToken ct = default);
}
