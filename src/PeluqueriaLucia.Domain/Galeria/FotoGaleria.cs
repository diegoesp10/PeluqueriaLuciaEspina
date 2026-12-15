namespace PeluqueriaLucia.Domain.Galeria;

/// <summary>Qué enseña una foto del trabajo. La pasarela de la web compara el primer «antes» con el primer «después».</summary>
public enum MomentoFoto
{
    /// <summary>Cómo llegó al salón. Nunca es la portada: solo se enseña junto a una foto de después.</summary>
    Antes = 0,

    /// <summary>El resultado, para compararlo con el antes.</summary>
    Despues = 1,

    /// <summary>Otra foto del resultado: otro ángulo, un detalle del color…</summary>
    Resultado = 2,
}

/// <summary>
/// Una foto de un <see cref="TrabajoGaleria"/>. El identificador es también el nombre del fichero (aleatorio, no dice nada
/// del cliente). Las medidas son las de la versión grande, para reservar su hueco en la página antes de que cargue.
/// </summary>
public sealed class FotoGaleria
{
    private FotoGaleria()
    {
    }

    internal FotoGaleria(FotoNueva foto, int orden, DateTime ahora)
    {
        Id = foto.Id;
        Momento = foto.Momento;
        Ancho = foto.Ancho;
        Alto = foto.Alto;
        Orden = orden;
        SubidaEn = ahora;
    }

    public Guid Id { get; private set; }

    public int TrabajoId { get; private set; }

    public MomentoFoto Momento { get; private set; }

    /// <summary>Posición dentro del trabajo (0 = primera).</summary>
    public int Orden { get; private set; }

    public int Ancho { get; private set; }

    public int Alto { get; private set; }

    /// <summary>
    /// Una foto concreta se puede dejar fuera de la web (un antes en el que se ve la cara…) sin retirar el trabajo entero.
    /// En el panel se sigue viendo.
    /// </summary>
    public bool OcultaEnWeb { get; private set; }

    public DateTime SubidaEn { get; private set; }

    /// <summary>Enseña el resultado (después u otra foto del resultado), no cómo llegó.</summary>
    public bool EsDelResultado => Momento != MomentoFoto.Antes;

    internal void Colocar(int orden) => Orden = orden;

    internal void Cambiar(MomentoFoto momento) => Momento = momento;

    internal void Ocultar(bool oculta) => OcultaEnWeb = oculta;
}

/// <summary>Una foto ya guardada en el almacén, lista para añadirse al trabajo.</summary>
public sealed record FotoNueva(Guid Id, MomentoFoto Momento, int Ancho, int Alto);
