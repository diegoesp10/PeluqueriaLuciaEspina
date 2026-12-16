using PeluqueriaLucia.Domain.Publico;
using PeluqueriaLucia.Application.Comun;

namespace PeluqueriaLucia.Application.Abstracciones;

public interface IContenidoRepositorio
{
    Task<IReadOnlyList<CategoriaTratamiento>> CategoriasAsync(CancellationToken ct);
    Task<CategoriaTratamiento?> CategoriaAsync(int id, CancellationToken ct);
    void Agregar(CategoriaTratamiento categoria);
    void Eliminar(CategoriaTratamiento categoria);
    Task<PermisoResena?> PermisoVisitaAsync(int visitaId, CancellationToken ct);
    Task<PermisoResena?> PermisoCodigoAsync(string hash, CancellationToken ct);
    Task<PermisoResena> GuardarPermisoTicketAsync(PermisoResena permiso, CancellationToken ct);
    void Agregar(Resena resena);
    Task<Resena?> ResenaAsync(Guid id, CancellationToken ct);
    Task<Pagina<Resena>> ResenasAsync(EstadoResena? estado, int pagina, string? texto, CancellationToken ct);
    Task<IReadOnlyDictionary<EstadoResena, int>> ConteoResenasAsync(CancellationToken ct);
    Task<(int Total, double Media)> ValoracionAsync(CancellationToken ct);
    /// <summary>Vacío si aún no se han guardado: la web usa entonces el de contenido-publico.json.</summary>
    Task<IReadOnlyList<TelefonoContacto>> TelefonosAsync(CancellationToken ct);
    void Agregar(TelefonoContacto telefono);
    void Eliminar(TelefonoContacto telefono);
}

public interface IFotosResenas
{
    Task<Resultado<string>> GuardarAsync(Stream contenido, CancellationToken ct);
    string? RutaFisica(string nombre);
    void Eliminar(string nombre);
}
