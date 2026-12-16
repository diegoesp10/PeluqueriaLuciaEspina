namespace PeluqueriaLucia.Domain.Comun;

/// <summary>El mensaje está pensado para enseñarse tal cual en pantalla.</summary>
public sealed class ReglaDeNegocioException(string mensaje, string? campo = null) : Exception(mensaje)
{
    /// <summary>Campo del formulario al que se refiere el error, si es de uno concreto.</summary>
    public string? Campo { get; } = campo;
}
