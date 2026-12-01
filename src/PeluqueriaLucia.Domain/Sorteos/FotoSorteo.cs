namespace PeluqueriaLucia.Domain.Sorteos;

public sealed class FotoSorteo
{
    private FotoSorteo() { }

    internal FotoSorteo(Guid id, int orden) => (Id, Orden) = (id, orden);

    public Guid Id { get; private set; }
    public int SorteoId { get; private set; }
    public int Orden { get; private set; }
}
