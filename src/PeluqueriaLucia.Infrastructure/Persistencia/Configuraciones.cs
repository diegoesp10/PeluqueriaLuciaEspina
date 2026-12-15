using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Infrastructure.Persistencia;

internal sealed class ClienteConfiguracion : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> builder)
    {
        // Preferencia de aviso: sin preferencia (NULL), correo (0) o WhatsApp (1), como CanalConfirmacion
        builder.ToTable("Clientes", t => t.HasCheckConstraint("CK_Clientes_CanalPreferido", "[CanalPreferido] IS NULL OR [CanalPreferido] IN (0,1)"));
        builder.Property(c => c.Nombre).IsRequired().HasMaxLength(Cliente.LongitudNombre);
        builder.Property(c => c.Apellido).IsRequired().HasMaxLength(Cliente.LongitudNombre);
        builder.Ignore(c => c.NombreCompleto);
        builder.Ignore(c => c.Iniciales);
        builder.Ignore(c => c.NumeroFaltas);
        builder.Property(c => c.Apodo).HasMaxLength(80);
        builder.HasIndex(c => c.PendienteCompletar);
        builder.HasIndex(c => new { c.Nombre, c.Apellido });
    }
}

internal sealed class ServicioConfiguracion : IEntityTypeConfiguration<Servicio>
{
    public void Configure(EntityTypeBuilder<Servicio> builder)
    {
        builder.Property(s => s.Nombre).IsRequired().HasMaxLength(Servicio.LongitudNombre);
        builder.Property(s => s.Precio).HasColumnType("decimal(18,2)");
          builder.Property(s => s.DescripcionPublica).HasMaxLength(Servicio.LongitudDescripcion);
          builder.Property(s => s.NombreEn).HasMaxLength(Servicio.LongitudNombre);
          builder.Property(s => s.DescripcionPublicaEn).HasMaxLength(Servicio.LongitudDescripcion);
          builder.HasOne<PeluqueriaLucia.Domain.Publico.CategoriaTratamiento>().WithMany().HasForeignKey(s => s.CategoriaPublicaId).OnDelete(DeleteBehavior.Restrict);

        // La migración que añade la columna rellena las filas existentes con 1 (activo)
        builder.Property(s => s.Activo).HasColumnName("Activo");

        // Bonos: un bono nunca se publica en la web, y el número de sus servicios solo lo tienen los bonos
        builder.ToTable("ServiciosGenericos", t =>
        {
            t.HasCheckConstraint("CK_ServiciosGenericos_BonoSinPublicar", "[EsBono] = 0 OR [Publicado] = 0");
            t.HasCheckConstraint("CK_ServiciosGenericos_ServiciosBono",
                $"([EsBono] = 0 AND [ServiciosBono] IS NULL) OR ([EsBono] = 1 AND [ServiciosBono] BETWEEN 1 AND {Servicio.MaximoServiciosBono})");
        });
        builder.Property(s => s.EsBono).HasDefaultValue(false);
        builder.HasMany(s => s.Componentes).WithOne().HasForeignKey(c => c.BonoId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(s => s.Componentes).HasField("_componentes").UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(s => s.ServiciosElegidos);
        builder.Ignore(s => s.ServiciosPorElegir);
        builder.Ignore(s => s.BonoCompleto);
        builder.Ignore(s => s.PrecioSugerido);
    }
}

internal sealed class VisitaConfiguracion : IEntityTypeConfiguration<Visita>
{
    public void Configure(EntityTypeBuilder<Visita> builder)
    {
        builder.ToTable("ServiciosClientes");
        builder.Property(v => v.FormaPago).HasColumnName("OpcionPago");
        builder.Property(v => v.TotalEfectivo).HasColumnType("decimal(18,2)");
        builder.Property(v => v.TotalTarjeta).HasColumnType("decimal(18,2)");
        builder.Property(v => v.EfectivoEntregado).HasColumnType("decimal(18,2)");
        builder.Property(v => v.PorcentajeIva).HasColumnType("decimal(5,2)");
        builder.Ignore(v => v.Cambio);
        builder.Ignore(v => v.Total);
        builder.Ignore(v => v.TotalServicios);
        builder.Ignore(v => v.TotalProductos);
        builder.Ignore(v => v.UnidadesProductos);
        builder.Ignore(v => v.EstaCobrada);

        // Un cliente con visitas no se puede borrar: la aplicación lo impide y la base de datos también
        builder.HasOne(v => v.Cliente)
            .WithMany()
            .HasForeignKey(v => v.ClienteId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(v => v.Lineas)
            .WithOne()
            .HasForeignKey(l => l.VisitaId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(v => v.Lineas).HasField("_lineas").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(v => v.Productos)
            .WithOne()
            .HasForeignKey(l => l.VisitaId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(v => v.Productos).HasField("_productos").UsePropertyAccessMode(PropertyAccessMode.Field);

        // Una cita se cobra con una sola visita. Si la cita se borra de la agenda, la visita se conserva sin ella
        builder.HasOne<ReservaCita>()
            .WithMany()
            .HasForeignKey(v => v.ReservaId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasIndex(v => v.ReservaId).IsUnique().HasFilter("[ReservaId] IS NOT NULL");

        builder.HasIndex(v => v.Fecha);
    }
}

internal sealed class LineaVisitaConfiguracion : IEntityTypeConfiguration<LineaVisita>
{
    public void Configure(EntityTypeBuilder<LineaVisita> builder)
    {
        builder.Property(l => l.VisitaId).HasColumnName("ServicioClienteId");
        builder.Property(l => l.ServicioId).HasColumnName("ServicioGenericoId");
        builder.Property(l => l.Nombre).HasColumnName("NombreAplicado").IsRequired().HasMaxLength(Servicio.LongitudNombre);
        builder.Property(l => l.Precio).HasColumnName("PrecioAplicado").HasColumnType("decimal(18,2)");

        // Un servicio del catálogo que aparece en visitas se archiva, nunca se borra en cascada
        builder.HasOne<Servicio>()
            .WithMany()
            .HasForeignKey(l => l.ServicioId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.Ignore(l => l.ConBono);

        // Pagado con un bono: a 0,00 €. Un bono gastado no se borra mientras tenga servicios pagados con él
        builder.ToTable("ServiciosGenericosRealizados", t => t.HasCheckConstraint(
            "CK_ServiciosGenericosRealizados_ConBonoGratis", "[BonoClienteId] IS NULL OR [PrecioAplicado] = 0"));
        builder.HasOne<PeluqueriaLucia.Domain.Bonos.BonoCliente>()
            .WithMany()
            .HasForeignKey(l => l.BonoClienteId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
