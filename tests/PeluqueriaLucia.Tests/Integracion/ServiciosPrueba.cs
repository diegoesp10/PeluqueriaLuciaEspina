using PeluqueriaLucia.Application.Visitas;
using PeluqueriaLucia.Infrastructure.Persistencia;

namespace PeluqueriaLucia.Tests.Integracion;

internal static class ServiciosPrueba
{
    public static RetiradaVisitas Retirada(this PeluqueriaDbContext db) => new(new VisitaRepositorio(db), new BonoClienteRepositorio(db));
}
