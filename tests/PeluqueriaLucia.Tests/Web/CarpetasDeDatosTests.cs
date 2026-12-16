using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using PeluqueriaLucia.Infrastructure.Almacenamiento;
using PeluqueriaLucia.Web.Configuracion;

namespace PeluqueriaLucia.Tests.Web;

public sealed class CarpetasDeDatosTests
{
    private static readonly string RaizWeb = Path.GetFullPath(Path.Combine(".artifacts", "web-de-prueba"));

    [Fact]
    public void En_azure_sin_ajuste_cada_almacen_va_a_su_carpeta_de_home_data()
    {
        Assert.Equal("/home/data/productos", CarpetasDeDatos.Resolver("", RaizWeb, "productos", "AlmacenProductos", enAppServiceLinux: true));
        Assert.Equal("/home/data/galeria", CarpetasDeDatos.Resolver("  ", RaizWeb, "galeria", "AlmacenGaleria", enAppServiceLinux: true));
    }

    [Fact]
    public void En_el_equipo_sin_ajuste_se_usa_la_carpeta_local_junto_a_la_web()
    {
        Assert.Equal(Path.Combine(RaizWeb, "AlmacenResenas"),
            CarpetasDeDatos.Resolver(null, RaizWeb, "resenas", "AlmacenResenas", enAppServiceLinux: false));
        var imagenes = Path.Combine(RaizWeb, "wwwroot", "imagenes");
        Assert.Equal(imagenes, CarpetasDeDatos.Resolver("", RaizWeb, "imagenes", imagenes, enAppServiceLinux: false));
    }

    [Fact]
    public void El_ajuste_manda_en_cualquier_entorno_y_las_rutas_relativas_parten_de_la_web()
    {
        var absoluta = Path.GetFullPath(Path.Combine(".artifacts", "otra-carpeta"));
        Assert.Equal(absoluta, CarpetasDeDatos.Resolver(absoluta, RaizWeb, "sorteos", "AlmacenSorteos", enAppServiceLinux: true));
        Assert.Equal(Path.Combine(RaizWeb, "Datos", "sorteos"),
            CarpetasDeDatos.Resolver(Path.Combine("Datos", "sorteos"), RaizWeb, "sorteos", "AlmacenSorteos", enAppServiceLinux: false));
    }

    [Fact]
    public void Los_cinco_almacenes_se_registran_con_la_misma_regla_y_su_ajuste_se_respeta()
    {
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["FotosProductos:Carpeta"] = "Datos/productos" })
            .Build();
        var servicios = new ServiceCollection();
        servicios.AddOptions<OpcionesImagenes>().Bind(configuracion.GetSection(OpcionesImagenes.Seccion));
        servicios.AddOptions<OpcionesFotosResenas>().Bind(configuracion.GetSection(OpcionesFotosResenas.Seccion));
        servicios.AddOptions<OpcionesFotosProductos>().Bind(configuracion.GetSection(OpcionesFotosProductos.Seccion));
        servicios.AddOptions<OpcionesFotosSorteos>().Bind(configuracion.GetSection(OpcionesFotosSorteos.Seccion));
        servicios.AddOptions<OpcionesFotosGaleria>().Bind(configuracion.GetSection(OpcionesFotosGaleria.Seccion));

        using var proveedor = servicios.AddCarpetasDeDatos(new EntornoWeb(RaizWeb)).BuildServiceProvider();

        // Las pruebas no corren en App Service: sin ajuste, cada almacén usa su carpeta local de siempre
        var carpetas = proveedor.GetServices<CarpetaDeDatos>().ToDictionary(c => c.Seccion, c => c.Ruta);
        Assert.Equal(new Dictionary<string, string>
        {
            ["Imagenes"] = Path.Combine(RaizWeb, "wwwroot", "imagenes"),
            ["FotosResenas"] = Path.Combine(RaizWeb, "AlmacenResenas"),
            ["FotosProductos"] = Path.Combine(RaizWeb, "Datos", "productos"),
            ["FotosSorteos"] = Path.Combine(RaizWeb, "AlmacenSorteos"),
            ["FotosGaleria"] = Path.Combine(RaizWeb, "AlmacenGaleria"),
        }, carpetas);
        Assert.Equal(carpetas["FotosGaleria"], proveedor.GetRequiredService<IOptions<OpcionesFotosGaleria>>().Value.Carpeta);
    }

    [Fact]
    public void Se_sabe_si_una_carpeta_queda_dentro_del_sitio_publicado()
    {
        Assert.True(CarpetasDeDatos.EstaDentroDe(Path.Combine(RaizWeb, "AlmacenProductos"), RaizWeb));
        Assert.True(CarpetasDeDatos.EstaDentroDe(RaizWeb + Path.DirectorySeparatorChar, RaizWeb));
        Assert.False(CarpetasDeDatos.EstaDentroDe(RaizWeb + "-copia", RaizWeb));
        Assert.False(CarpetasDeDatos.EstaDentroDe(Path.GetFullPath(Path.Combine(".artifacts", "datos")), RaizWeb));
    }

    private sealed class EntornoWeb(string raiz) : IWebHostEnvironment
    {
        public string ApplicationName { get; set; } = "PeluqueriaLucia.Web";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = raiz;
        public string EnvironmentName { get; set; } = "Production";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = Path.Combine(raiz, "wwwroot");
    }
}
