using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Application.Galeria;
using PeluqueriaLucia.Domain.Galeria;

namespace PeluqueriaLucia.Infrastructure.Persistencia;

internal sealed class TrabajoGaleriaConfiguracion : IEntityTypeConfiguration<TrabajoGaleria>
{
    public void Configure(EntityTypeBuilder<TrabajoGaleria> builder)
    {
        // Ni por error se publica sin consentimiento: la propia base de datos lo rechaza
        builder.ToTable("TrabajosGaleria", t => t.HasCheckConstraint(
            "CK_TrabajosGaleria_PublicadoConConsentimiento", "[Publicado] = 0 OR [Consentimiento] = 1"));
        builder.Property(t => t.Titulo).HasMaxLength(TrabajoGaleria.LongitudTitulo);
        builder.Property(t => t.TituloEn).HasMaxLength(TrabajoGaleria.LongitudTitulo);
        builder.Property(t => t.Descripcion).HasMaxLength(TrabajoGaleria.LongitudDescripcion);
        builder.Property(t => t.DescripcionEn).HasMaxLength(TrabajoGaleria.LongitudDescripcion);
        builder.Property(t => t.NotaInterna).HasMaxLength(TrabajoGaleria.LongitudNotaInterna);
        builder.Property(t => t.NotaConsentimiento).HasMaxLength(TrabajoGaleria.LongitudNotaConsentimiento);
        builder.Ignore(t => t.FotosEnOrden);
        builder.Ignore(t => t.Portada);
        builder.Ignore(t => t.EsPasarela);
        builder.Ignore(t => t.TieneResultadoVisible);
        builder.Ignore(t => t.EnLaWeb);
        builder.Ignore(t => t.MotivoParaNoPublicar);

        // El histórico pertenece al cliente: su ficha no se borra mientras tenga trabajos (ClientesService lo explica antes)
        builder.HasOne(t => t.Cliente).WithMany().HasForeignKey(t => t.ClienteId).OnDelete(DeleteBehavior.Restrict);
        // Si el servicio se borra del catálogo, el trabajo y sus fotos se quedan, sin servicio
        builder.HasOne(t => t.Servicio).WithMany().HasForeignKey(t => t.ServicioId).OnDelete(DeleteBehavior.SetNull);
        builder.HasMany(t => t.Fotos).WithOne().HasForeignKey(f => f.TrabajoId).OnDelete(DeleteBehavior.Cascade);
        builder.Navigation(t => t.Fotos).HasField("_fotos").UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(t => new { t.ClienteId, t.Fecha });
        builder.HasIndex(t => new { t.Publicado, t.Fecha });
    }
}

internal sealed class FotoGaleriaConfiguracion : IEntityTypeConfiguration<FotoGaleria>
{
    public void Configure(EntityTypeBuilder<FotoGaleria> builder)
    {
        builder.ToTable("FotosGaleria", t =>
        {
            t.HasCheckConstraint("CK_FotosGaleria_Momento", "[Momento] IN (0, 1, 2)");
            t.HasCheckConstraint("CK_FotosGaleria_Medidas", "[Ancho] > 0 AND [Alto] > 0");
        });
        // El identificador es también el nombre del fichero: lo pone la aplicación, no la base de datos
        builder.Property(f => f.Id).ValueGeneratedNever();
        builder.Ignore(f => f.EsDelResultado);
        builder.HasIndex(f => new { f.TrabajoId, f.Orden });
    }
}

internal sealed class GaleriaRepositorio(PeluqueriaDbContext db) : IGaleriaRepositorio
{
    /// <summary>
    /// Lo que la web puede enseñar. Repite las reglas del dominio a propósito: aunque un dato quedara mal (un servicio borrado
    /// del catálogo, una foto ocultada por SQL…), la consulta pública nunca enseña lo que no debe.
    /// </summary>
    private static readonly Expression<Func<TrabajoGaleria, bool>> EnLaWeb = t =>
        t.Publicado && t.Consentimiento && (t.Titulo != null || t.ServicioId != null) &&
        t.Fotos.Any(f => !f.OcultaEnWeb && f.Momento != MomentoFoto.Antes);

    private IQueryable<TrabajoGaleria> Trabajos => db.Set<TrabajoGaleria>();

    public Task<TrabajoGaleria?> ObtenerAsync(int id, CancellationToken ct) =>
        Trabajos.Include(t => t.Fotos).Include(t => t.Cliente).Include(t => t.Servicio).SingleOrDefaultAsync(t => t.Id == id, ct);

    public async Task<Pagina<TrabajoGaleria>> BuscarAsync(FiltroGaleria filtro, int pagina, int tamano, CancellationToken ct)
    {
        var consulta = Trabajos.AsNoTracking();
        // Cada palabra tiene que aparecer en algún campo: «ana mechas» encuentra las mechas de Ana
        foreach (var palabra in BusquedaTexto.Palabras(filtro.TextoLimpio))
        {
            var patron = BusquedaTexto.Patron(palabra);
            consulta = consulta.Where(t =>
                EF.Functions.Like(t.Cliente!.Nombre, patron, "\\")
                || EF.Functions.Like(t.Cliente!.Apellido, patron, "\\")
                || (t.Cliente!.Apodo != null && EF.Functions.Like(t.Cliente.Apodo, patron, "\\"))
                || (t.Cliente!.Telefono != null && EF.Functions.Like(t.Cliente.Telefono, patron, "\\"))
                || (t.Titulo != null && EF.Functions.Like(t.Titulo, patron, "\\"))
                || (t.Servicio != null && EF.Functions.Like(t.Servicio.Nombre, patron, "\\")));
        }

        consulta = filtro.Estado switch
        {
            EstadoGaleria.EnLaWeb => consulta.Where(t => t.Publicado),
            EstadoGaleria.SinPublicar => consulta.Where(t => !t.Publicado),
            EstadoGaleria.SinConsentimiento => consulta.Where(t => !t.Consentimiento),
            _ => consulta,
        };

        var total = await consulta.CountAsync(ct);
        var elementos = await consulta
            .Include(t => t.Fotos).Include(t => t.Cliente).Include(t => t.Servicio)
            .OrderByDescending(t => t.Fecha).ThenByDescending(t => t.Id)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .ToListAsync(ct);
        return new Pagina<TrabajoGaleria>(elementos, pagina, tamano, total);
    }

    public async Task<ResumenGaleria> ResumirAsync(CancellationToken ct)
    {
        var trabajos = await Trabajos
            .GroupBy(_ => 1)
            .Select(g => new { Total = g.Count(), EnLaWeb = g.Count(t => t.Publicado), SinConsentimiento = g.Count(t => !t.Consentimiento) })
            .SingleOrDefaultAsync(ct);
        var fotos = await db.Set<FotoGaleria>().CountAsync(ct);
        return new ResumenGaleria(trabajos?.Total ?? 0, fotos, trabajos?.EnLaWeb ?? 0, trabajos?.SinConsentimiento ?? 0);
    }

    public async Task<IReadOnlyList<TrabajoGaleria>> DeClienteAsync(int clienteId, CancellationToken ct) => await Trabajos
        .AsNoTracking()
        .Include(t => t.Fotos).Include(t => t.Servicio)
        .Where(t => t.ClienteId == clienteId)
        .OrderByDescending(t => t.Fecha).ThenByDescending(t => t.Id)
        .ToListAsync(ct);

    public async Task<Pagina<TrabajoPublico>> PublicosAsync(bool soloPasarela, int pagina, int tamano, CancellationToken ct)
    {
        var consulta = Trabajos.Where(EnLaWeb);
        if (soloPasarela)
            consulta = consulta.Where(t => t.Fotos.Any(f => !f.OcultaEnWeb && f.Momento == MomentoFoto.Antes));

        var total = await consulta.CountAsync(ct);
        var elementos = await consulta
            .OrderByDescending(t => t.Fecha).ThenByDescending(t => t.Id)
            .Skip((pagina - 1) * tamano)
            .Take(tamano)
            .Select(t => new TrabajoPublico(
                t.Fecha,
                t.Titulo,
                t.TituloEn,
                t.Servicio != null ? t.Servicio.Nombre : null,
                t.Servicio != null ? t.Servicio.NombreEn : null,
                t.Descripcion,
                t.DescripcionEn,
                t.Fotos.Where(f => !f.OcultaEnWeb).OrderBy(f => f.Orden).ThenBy(f => f.SubidaEn)
                    .Select(f => new FotoPublica(f.Id, f.Momento, f.Ancho, f.Alto)).ToList()))
            .ToListAsync(ct);
        return new Pagina<TrabajoPublico>(elementos, pagina, tamano, total);
    }

    public Task<bool> ExisteFotoAsync(Guid id, CancellationToken ct) => db.Set<FotoGaleria>().AnyAsync(f => f.Id == id, ct);

    public Task<bool> FotoPublicaAsync(Guid id, CancellationToken ct) =>
        Trabajos.Where(EnLaWeb).AnyAsync(t => t.Fotos.Any(f => f.Id == id && !f.OcultaEnWeb), ct);

    public void Agregar(TrabajoGaleria trabajo) => db.Add(trabajo);

    public void Eliminar(TrabajoGaleria trabajo) => db.Remove(trabajo);
}
