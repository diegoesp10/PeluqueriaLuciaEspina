namespace PeluqueriaLucia.Domain.Galeria;

/// <summary>La pasarela de la web compara el primer «antes» con el primer «después».</summary>
public enum MomentoFoto
{
    Antes = 0,

    Despues = 1,

    Resultado = 2,
}

/// <summary>El Id es el nombre del fichero (aleatorio, no dice nada del cliente); las medidas son las de la versión grande, para reservar su hueco antes de que cargue.</summary>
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

    public int Orden { get; private set; }

    public int Ancho { get; private set; }

    public int Alto { get; private set; }

    public bool OcultaEnWeb { get; private set; }

    public DateTime SubidaEn { get; private set; }

    public bool EsDelResultado => Momento != MomentoFoto.Antes;

    internal void Colocar(int orden) => Orden = orden;

    internal void Cambiar(MomentoFoto momento) => Momento = momento;

    internal void Ocultar(bool oculta) => OcultaEnWeb = oculta;
}

public sealed record FotoNueva(Guid Id, MomentoFoto Momento, int Ancho, int Alto);
