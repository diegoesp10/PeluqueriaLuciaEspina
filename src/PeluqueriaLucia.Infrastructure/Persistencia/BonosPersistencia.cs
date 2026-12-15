using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeluqueriaLucia.Application.Bonos;
using PeluqueriaLucia.Domain.Bonos;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Infrastructure.Persistencia;

internal sealed class ServicioDeBonoConfiguracion : IEntityTypeConfiguration<ServicioDeBono>
{
    public void Configure(EntityTypeBuilder<ServicioDeBono> builder)
    {
        builder.ToTable("ServiciosDeBonos", t => t.HasCheckConstraint(
            "CK_ServiciosDeBonos_Cantidad", $"[Cantidad] BETWEEN 1 AND {Servicio.MaximoServiciosBono}"));
        // Un servicio que está en un bono se archiva, nunca se borra
        builder.HasOne(c => c.Servicio).WithMany().HasForeignKey(c => c.ServicioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => new { c.BonoId, c.ServicioId }).IsUnique();
    }
}

internal sealed class BonoClienteConfiguracion : IEntityTypeConfiguration<BonoCliente>
{
    public void Configure(EntityTypeBuilder<BonoCliente> builder)
    {
        builder.ToTable("BonosClientes", t => t.HasCheckConstraint("CK_BonosClientes_Precio", "[Precio] > 0"));
        builder.Property(b => b.Nombre).IsRequired().HasMaxLength(Servicio.LongitudNombre);
        builder.Property(b => b.Precio).HasColumnType("decimal(18,2)");
        builder.Ignore(b => b.Total);

        // Ni el cliente, ni el bono del catálogo, ni la visita con la que se cobra se borran mientras exista
        builder.HasOne<Cliente>().WithMany().HasForeignKey(b => b.ClienteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Servicio>().WithMany().HasForeignKey(b => b.BonoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(b => b.Visita).WithMany().HasForeignKey(b => b.VisitaId).OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(b => b.Servicios).WithOne().HasForeignKey(s => s.BonoClienteId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(b => b.Servicios).HasField("_servicios").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(b => b.ClienteId);
        builder.HasIndex(b => b.VisitaId);
    }
}

internal sealed class ServicioBonoClienteConfiguracion : IEntityTypeConfiguration<ServicioBonoCliente>
{
    public void Configure(EntityTypeBuilder<ServicioBonoCliente> builder)
    {
        builder.ToTable("ServiciosBonosClientes", t => t.HasCheckConstraint(
            "CK_ServiciosBonosClientes_Cantidad", $"[Cantidad] BETWEEN 1 AND {Servicio.MaximoServiciosBono}"));
        builder.Property(s => s.Nombre).IsRequired().HasMaxLength(Servicio.LongitudNombre);
        builder.HasOne<Servicio>().WithMany().HasForeignKey(s => s.ServicioId).OnDelete(DeleteBehavior.Restrict);
    }
}

internal sealed class BonoClienteRepositorio(PeluqueriaDbContext db) : IBonoClienteRepositorio
{
    public Task<BonoCliente?> ObtenerAsync(int id, CancellationToken ct) =>
        db.BonosClientes.Include(b => b.Servicios).Include(b => b.Visita).AsSplitQuery().FirstOrDefaultAsync(b => b.Id == id, ct);

    public async Task<IReadOnlyList<BonoCliente>> DeClienteAsync(int clienteId, CancellationToken ct) =>
        await db.BonosClientes.AsNoTracking().Include(b => b.Servicios).Include(b => b.Visita).AsSplitQuery()
            .Where(b => b.ClienteId == clienteId).OrderBy(b => b.FechaAlta).ToListAsync(ct);

    public async Task<IReadOnlyList<BonoCliente>> VendidosEnVisitaAsync(int visitaId, CancellationToken ct) =>
        await db.BonosClientes.Include(b => b.Servicios).Where(b => b.VisitaId == visitaId).OrderBy(b => b.Id).ToListAsync(ct);

    public async Task<IReadOnlyList<UsoBono>> UsosAsync(IReadOnlyCollection<int> bonoIds, CancellationToken ct) =>
        await (from l in db.LineasVisita.AsNoTracking()
               join v in db.Visitas on l.VisitaId equals v.Id
               where l.BonoClienteId != null && bonoIds.Contains(l.BonoClienteId.Value)
               orderby v.Fecha, l.Id
               select new UsoBono(l.BonoClienteId!.Value, l.Id, v.Id, v.Fecha, l.ServicioId, l.Nombre, v.Estado == EstadoVisita.Cobrada))
            .ToListAsync(ct);

    public async Task<IReadOnlyDictionary<int, int>> QuedanPorClienteAsync(IReadOnlyCollection<int> clienteIds, CancellationToken ct) =>
        (await db.BonosClientes.AsNoTracking()
            .Where(b => clienteIds.Contains(b.ClienteId))
            .Select(b => new { b.ClienteId, Quedan = b.Servicios.Sum(s => s.Cantidad) - db.LineasVisita.Count(l => l.BonoClienteId == b.Id) })
            .ToListAsync(ct))
        .Where(b => b.Quedan > 0)
        .GroupBy(b => b.ClienteId)
        .ToDictionary(g => g.Key, g => g.Sum(b => b.Quedan));

    public void Agregar(BonoCliente bono) => db.BonosClientes.Add(bono);

    public void Eliminar(BonoCliente bono) => db.BonosClientes.Remove(bono);
}
