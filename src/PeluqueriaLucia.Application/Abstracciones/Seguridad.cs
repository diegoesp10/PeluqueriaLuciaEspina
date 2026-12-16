using PeluqueriaLucia.Domain.Seguridad;

namespace PeluqueriaLucia.Application.Abstracciones;

public interface IAdministradorRepositorio
{
    Task<Administrador?> ObtenerAsync(int id, CancellationToken ct = default);

    /// <summary>El usuario debe llegar ya normalizado.</summary>
    Task<Administrador?> ObtenerPorUsuarioAsync(string usuario, CancellationToken ct = default);

    Task<bool> HayAlgunoAsync(CancellationToken ct = default);

    void Agregar(Administrador administrador);
}

public interface ISesionRepositorio
{
    Task<SesionAdministrador?> ObtenerAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<SesionAdministrador>> ListarAbiertasAsync(int administradorId, DateTime ahora, CancellationToken ct = default);

    void Agregar(SesionAdministrador sesion);
}

public interface IIntentoAccesoRepositorio
{
    Task<IReadOnlyList<IntentoAcceso>> UltimosAsync(int cantidad, CancellationToken ct = default);

    void Agregar(IntentoAcceso intento);
}

/// <summary><c>HashSenuelo</c> se verifica si el usuario no existe, para que la respuesta tarde lo mismo y no delate quién existe.</summary>
public interface IHasherContrasenas
{
    string HashSenuelo { get; }
    string Calcular(string contrasena);

    ResultadoVerificacion Verificar(string hash, string contrasena);
}

public enum ResultadoVerificacion
{
    Incorrecta,
    Correcta,

    /// <summary>Correcta, pero el hash usa parámetros antiguos y conviene recalcularlo.</summary>
    CorrectaRecalcular,
}

public interface IProtectorSecretos
{
    string Proteger(string valor, string finalidad);
    string? Leer(string valor, string finalidad);
    string GenerarSecretoMfa();
    long? VerificarTotp(string secreto, string codigo, DateTime ahora);
}

public interface IMfaRepositorio
{
    Task<DesafioMfa?> ObtenerAsync(Guid id, CancellationToken ct);
    void Agregar(DesafioMfa desafio);
    Task<IReadOnlyList<RecuperacionMfa>> CodigosAsync(int administradorId, CancellationToken ct);
    void Agregar(RecuperacionMfa codigo);
}
