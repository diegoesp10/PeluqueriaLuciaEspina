using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Clientes;
using PeluqueriaLucia.Application.Galeria;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Galeria;
using PeluqueriaLucia.Infrastructure.Almacenamiento;
using PeluqueriaLucia.Infrastructure.Persistencia;
using SkiaSharp;

namespace PeluqueriaLucia.Tests.Integracion;

/// <summary>
/// Galería de resultados contra SQL Server real y una carpeta de fotos de usar y tirar: fotos enderezadas y sin metadatos en
/// tres tamaños, subidas todo o nada, qué llega a la web (nada del cliente) y el borrado de ficheros.
/// </summary>
public sealed class GaleriaServiceTests : IAsyncLifetime
{
    private const string Nombre = "MartaSecreta";
    private const string Telefono = "+34611999888";
    private const string NotaInterna = "NotaPrivadaXYZ";
    private const string NotaConsentimiento = "FirmaPrivadaXYZ";

    private readonly string _carpeta = Path.GetFullPath(Path.Combine(".artifacts", "galeria-prueba-" + Guid.NewGuid().ToString("N")));
    private BaseDeDatosPrueba _bd = null!;

    public async Task InitializeAsync() => _bd = await BaseDeDatosPrueba.CrearAsync();

    public async Task DisposeAsync()
    {
        await _bd.DisposeAsync();
        if (Directory.Exists(_carpeta))
            Directory.Delete(_carpeta, recursive: true);
    }

    [Fact]
    public async Task Las_fotos_se_guardan_enderezadas_sin_metadatos_y_en_tres_tamaños()
    {
        var cliente = await ClienteAsync(Nombre, Telefono);
        var creado = await Galeria().CrearAsync(Datos(cliente), publicar: false,
            [Subida(JpegConExif(1200, 800), MomentoFoto.Antes, "movil.jpg"), Subida(Png(3000, 2000), MomentoFoto.Despues, "resultado.png")]);
        Assert.True(creado.Exito, creado.Error?.Mensaje);

        var trabajo = (await Galeria().ObtenerAsync(creado.Valor!.Id))!;
        var (antes, despues) = (trabajo.FotosEnOrden[0], trabajo.FotosEnOrden[1]);
        Assert.Equal((MomentoFoto.Antes, 800, 1200), (antes.Momento, antes.Ancho, antes.Alto));
        Assert.Equal((MomentoFoto.Despues, 2000, 1333), (despues.Momento, despues.Ancho, despues.Alto));
        Assert.Equal(6, Directory.GetFiles(_carpeta).Length);

        foreach (var (tamano, lado) in new[] { (TamanoFoto.Grande, 1200), (TamanoFoto.Media, 1000), (TamanoFoto.Mini, 480) })
        {
            var ruta = (await Galeria().RutaFotoAsync(antes.Id, tamano))!;
            Assert.StartsWith(_carpeta, ruta);
            Assert.EndsWith(".jpg", ruta);
            var bytes = await File.ReadAllBytesAsync(ruta);
            Assert.Equal(0xFF, bytes[0]);
            Assert.Equal(0xD8, bytes[1]);
            // Ni rastro del EXIF: la marca de la cámara ni el bloque «Exif»
            Assert.Equal(-1, bytes.AsSpan().IndexOf("CamaraSecreta"u8));
            Assert.Equal(-1, bytes.AsSpan().IndexOf("Exif\0"u8));
            using var codec = SKCodec.Create(new MemoryStream(bytes));
            Assert.Equal(SKEncodedOrigin.TopLeft, codec.EncodedOrigin);
            Assert.InRange(Math.Max(codec.Info.Width, codec.Info.Height), lado - 1, lado);
            Assert.True(codec.Info.Height > codec.Info.Width, "La foto del móvil debe quedar en vertical");
        }

        // La franja roja estaba a la izquierda de la foto girada: derecha, queda arriba
        using var grande = SKBitmap.Decode((await Galeria().RutaFotoAsync(antes.Id, TamanoFoto.Grande))!);
        Assert.True(grande.GetPixel(400, 40).Red > 200);
        Assert.True(grande.GetPixel(400, 1150).Red < 120);
        Assert.Null(await Galeria().RutaFotoAsync(Guid.NewGuid(), TamanoFoto.Grande));
        Assert.Null(await Galeria().RutaFotoAsync(antes.Id, (TamanoFoto)7));
    }

    [Fact]
    public async Task Si_alguna_foto_no_vale_no_se_guarda_ni_el_trabajo_ni_ningun_fichero()
    {
        var cliente = await ClienteAsync(Nombre, Telefono);

        var falsa = await Galeria().CrearAsync(Datos(cliente), true,
            [Subida(Png(400, 500), MomentoFoto.Antes), Subida("<svg onload='alert(1)'/>"u8.ToArray(), MomentoFoto.Despues, "falsa.svg")]);
        Assert.False(falsa.Exito);
        Assert.StartsWith("«falsa.svg»: Sube una foto JPG, PNG o WebP válida", falsa.Error!.Mensaje);
        Assert.Empty(Directory.Exists(_carpeta) ? Directory.GetFiles(_carpeta) : []);
        Assert.Equal(0, await _bd.EscalarAsync<int>("SELECT COUNT(*) FROM TrabajosGaleria"));

        Assert.Equal("Sube al menos una foto del trabajo.", (await Galeria().CrearAsync(Datos(cliente), false, [])).Error!.Mensaje);
        var muchas = Enumerable.Range(0, TrabajoGaleria.MaximoFotos + 1).Select(_ => Subida(Png(40, 40), MomentoFoto.Resultado)).ToList();
        Assert.Contains("hasta 12 fotos", (await Galeria().CrearAsync(Datos(cliente), false, muchas)).Error!.Mensaje);
        var pesada = new FotoSubida(new ArchivoImagen(new MemoryStream(Png(40, 40)), "enorme.jpg", IFotosGaleria.TamanoMaximo + 1), MomentoFoto.Despues);
        Assert.Equal("«enorme.jpg» pesa más de 10 MB.", (await Galeria().CrearAsync(Datos(cliente), false, [pesada])).Error!.Mensaje);
        Assert.Equal("Ese cliente ya no existe. Elige otro.", (await Galeria().CrearAsync(Datos(999_999), false, [Subida(Png(40, 40), MomentoFoto.Despues)])).Error!.Mensaje);
        var futura = await Galeria().CrearAsync(Datos(cliente) with { Fecha = DateOnly.FromDateTime(DateTime.Today.AddDays(2)) }, false, [Subida(Png(40, 40), MomentoFoto.Despues)]);
        Assert.False(futura.Exito);

        Assert.Empty(Directory.Exists(_carpeta) ? Directory.GetFiles(_carpeta) : []);
        Assert.Equal(0, await _bd.EscalarAsync<int>("SELECT COUNT(*) FROM TrabajosGaleria"));
    }

    [Fact]
    public async Task La_web_solo_recibe_lo_publicado_con_consentimiento_y_ningun_dato_del_cliente()
    {
        // Lo que puede llegar a la web: ni identificadores del trabajo o del cliente, ni notas, ni el consentimiento
        string[] permitidas = ["Fecha", "Titulo", "TituloEn", "Servicio", "ServicioEn", "Descripcion", "DescripcionEn", "Fotos", "Portada", "Antes", "Despues", "EsPasarela"];
        Assert.All(typeof(TrabajoPublico).GetProperties(), p => Assert.Contains(p.Name, permitidas));
        Assert.Equal(["Alto", "Ancho", "Id", "Momento"], typeof(FotoPublica).GetProperties().Select(p => p.Name).Order());

        var cliente = await ClienteAsync(Nombre, Telefono);
        var servicio = await ServicioAsync("Balayage", "Balayage highlights");
        var pasarela = await CrearAsync(Datos(cliente, "Cobrizo luminoso", servicio), true, MomentoFoto.Antes, MomentoFoto.Despues);
        Assert.Null(pasarela.AvisoPublicacion);
        var sinPermiso = await CrearAsync(Datos(cliente, "SinPermiso", consentimiento: false), true, MomentoFoto.Despues);
        Assert.Equal("Trabajo guardado, pero no se ha publicado. Falta el consentimiento de la persona de las fotos.", sinPermiso.AvisoPublicacion);
        var conOculta = await CrearAsync(Datos(cliente, "Corte bob"), true, MomentoFoto.Antes, MomentoFoto.Resultado);
        var sinPublicar = await CrearAsync(Datos(cliente, "AunNo"), false, MomentoFoto.Despues);

        var oculta = await FotoAsync(conOculta.Id, 0);
        Assert.True((await Galeria().OcultarFotoAsync(conOculta.Id, oculta, true)).Exito);

        var publicos = await Galeria().PublicosAsync(soloPasarela: false, 1);
        Assert.Equal(["Cobrizo luminoso", "Corte bob"], publicos.Elementos.Select(t => t.Titulo).Order());
        var json = JsonSerializer.Serialize(publicos);
        foreach (var privado in new[] { Nombre, "611999888", NotaInterna, NotaConsentimiento, "SinPermiso", "AunNo", oculta.ToString() })
            Assert.DoesNotContain(privado, json);
        var cobrizo = publicos.Elementos.Single(t => t.Titulo == "Cobrizo luminoso");
        Assert.Equal(("Balayage", "Balayage highlights"), (cobrizo.Servicio, cobrizo.ServicioEn));
        Assert.True(cobrizo.EsPasarela);
        Assert.Equal((MomentoFoto.Antes, MomentoFoto.Despues), (cobrizo.Antes!.Momento, cobrizo.Despues!.Momento));
        Assert.Equal([MomentoFoto.Resultado], publicos.Elementos.Single(t => t.Titulo == "Corte bob").Fotos.Select(f => f.Momento));

        var soloPasarela = await Galeria().PublicosAsync(soloPasarela: true, 1);
        Assert.Equal(["Cobrizo luminoso"], soloPasarela.Elementos.Select(t => t.Titulo));

        // Las fotos que la web no enseña no existen para ella, aunque estén en el disco
        var dePasarela = await FotoAsync(pasarela.Id, 0);
        Assert.NotNull(await Galeria().RutaFotoPublicaAsync(dePasarela, TamanoFoto.Media));
        Assert.Null(await Galeria().RutaFotoPublicaAsync(oculta, TamanoFoto.Media));
        Assert.NotNull(await Galeria().RutaFotoAsync(oculta, TamanoFoto.Media));
        Assert.Null(await Galeria().RutaFotoPublicaAsync(await FotoAsync(sinPermiso.Id, 0), TamanoFoto.Media));
        Assert.Null(await Galeria().RutaFotoPublicaAsync(await FotoAsync(sinPublicar.Id, 0), TamanoFoto.Media));
        Assert.Null(await Galeria().RutaFotoPublicaAsync(dePasarela, (TamanoFoto)7));

        Assert.True((await Galeria().RetirarAsync(pasarela.Id)).Exito);
        Assert.Null(await Galeria().RutaFotoPublicaAsync(dePasarela, TamanoFoto.Media));
        Assert.Equal(1, (await Galeria().PublicosAsync(false, 1)).TotalElementos);

        // Sin consentimiento no se publica, ni siquiera saltándose el dominio desde SQL
        await Assert.ThrowsAnyAsync<Microsoft.Data.SqlClient.SqlException>(() =>
            _bd.EjecutarAsync($"UPDATE TrabajosGaleria SET Publicado = 1 WHERE Id = {sinPermiso.Id}"));
    }

    [Fact]
    public async Task El_panel_busca_por_cliente_filtra_por_estado_y_resume()
    {
        var marta = await ClienteAsync(Nombre, Telefono);
        var lucia = await ClienteAsync("Lucía", "+34611000777");
        await CrearAsync(Datos(marta, "Rubio ceniza"), true, MomentoFoto.Despues);
        await CrearAsync(Datos(marta, "Pendiente", consentimiento: false), false, MomentoFoto.Antes, MomentoFoto.Despues);
        await CrearAsync(Datos(lucia, "Recogido"), false, MomentoFoto.Resultado);

        Assert.Equal(["Pendiente", "Rubio ceniza"], (await Galeria().BuscarAsync(new FiltroGaleria("martasec"), 1)).Elementos.Select(t => t.Titulo).Order());
        Assert.Equal(["Recogido"], (await Galeria().BuscarAsync(new FiltroGaleria("611000777"), 1)).Elementos.Select(t => t.Titulo));
        Assert.Equal(["Rubio ceniza"], (await Galeria().BuscarAsync(new FiltroGaleria(null, EstadoGaleria.EnLaWeb), 1)).Elementos.Select(t => t.Titulo));
        Assert.Equal(["Pendiente"], (await Galeria().BuscarAsync(new FiltroGaleria(null, EstadoGaleria.SinConsentimiento), 1)).Elementos.Select(t => t.Titulo));
        Assert.Equal(2, (await Galeria().BuscarAsync(new FiltroGaleria(null, EstadoGaleria.SinPublicar), 1)).TotalElementos);
        var buscados = await Galeria().BuscarAsync(new FiltroGaleria("Recogido"), 1);
        Assert.Equal("Lucía", buscados.Elementos.Single().Cliente!.Nombre);

        Assert.Equal(new ResumenGaleria(3, 4, 1, 1), await Galeria().ResumirAsync());
        Assert.Equal(2, (await Galeria().DeClienteAsync(marta)).Count);
    }

    [Fact]
    public async Task Borrar_fotos_o_trabajos_borra_sus_ficheros_y_la_ficha_del_cliente_espera_a_que_no_haya_fotos()
    {
        var cliente = await ClienteAsync(Nombre, Telefono);
        var creado = await CrearAsync(Datos(cliente, "Ondas"), true, MomentoFoto.Antes, MomentoFoto.Despues);
        var (antes, despues) = (await FotoAsync(creado.Id, 0), await FotoAsync(creado.Id, 1));
        Assert.Equal(6, Directory.GetFiles(_carpeta).Length);

        Assert.True((await Galeria().QuitarFotoAsync(creado.Id, antes)).Exito);
        Assert.Equal(3, Directory.GetFiles(_carpeta).Length);
        Assert.All(Directory.GetFiles(_carpeta), ruta => Assert.StartsWith(despues.ToString("N"), Path.GetFileName(ruta)));
        Assert.False((await Galeria().QuitarFotoAsync(creado.Id, antes)).Exito);

        var borrarFicha = await Clientes().EliminarAsync(cliente);
        Assert.False(borrarFicha.Exito);
        Assert.Contains("tiene fotos en la galería", borrarFicha.Error!.Mensaje);

        Assert.True((await Galeria().EliminarAsync(creado.Id)).Exito);
        Assert.Empty(Directory.GetFiles(_carpeta));
        Assert.Equal(0, await _bd.EscalarAsync<int>("SELECT COUNT(*) FROM FotosGaleria"));
        Assert.True((await Clientes().EliminarAsync(cliente)).Exito);
    }

    [Fact]
    public async Task La_migracion_solo_añade_las_tablas_de_la_galeria_y_se_puede_deshacer()
    {
        await using var bd = await BaseDeDatosPrueba.CrearAsync();
        string anterior;
        await using (var db = bd.Contexto())
        {
            var migraciones = db.Database.GetMigrations().ToList();
            anterior = migraciones[migraciones.FindIndex(m => m.EndsWith("_GaleriaDeResultados", StringComparison.Ordinal)) - 1];
        }

        await using (var db = bd.Contexto())
        {
            db.Add(Cliente.Crear("Ana", "García", null, "+34600111222", Sexo.Mujer, DateTime.Now));
            await db.SaveChangesAsync();
            await db.GetService<IMigrator>().MigrateAsync(anterior);
        }
        Assert.Equal(0, await bd.EscalarAsync<int>("SELECT COUNT(*) FROM sys.tables WHERE name IN ('TrabajosGaleria', 'FotosGaleria')"));
        Assert.Equal(1, await bd.EscalarAsync<int>("SELECT COUNT(*) FROM Clientes"));

        await using (var db = bd.Contexto())
            await db.GetService<IMigrator>().MigrateAsync();
        Assert.Equal(2, await bd.EscalarAsync<int>("SELECT COUNT(*) FROM sys.tables WHERE name IN ('TrabajosGaleria', 'FotosGaleria')"));
        Assert.Equal(1, await bd.EscalarAsync<int>("SELECT COUNT(*) FROM Clientes"));
    }

    private async Task<TrabajoCreado> CrearAsync(DatosTrabajo datos, bool publicar, params MomentoFoto[] momentos)
    {
        var creado = await Galeria().CrearAsync(datos, publicar, [.. momentos.Select(m => Subida(Png(300, 400), m))]);
        Assert.True(creado.Exito, creado.Error?.Mensaje);
        return creado.Valor!;
    }

    private async Task<Guid> FotoAsync(int trabajoId, int posicion) => (await Galeria().ObtenerAsync(trabajoId))!.FotosEnOrden[posicion].Id;

    private static DatosTrabajo Datos(int clienteId, string? titulo = "Mechas balayage", int? servicioId = null, bool consentimiento = true) =>
        new(clienteId, DateOnly.FromDateTime(DateTime.Today.AddDays(-3)), servicioId, titulo, null, "Color con henna y mucho brillo.", null,
            NotaInterna, consentimiento, consentimiento ? NotaConsentimiento : null);

    private static FotoSubida Subida(byte[] datos, MomentoFoto momento, string nombre = "foto.png") =>
        new(new ArchivoImagen(new MemoryStream(datos), nombre, datos.Length), momento);

    private static byte[] Png(int ancho, int alto)
    {
        using var mapa = new SKBitmap(ancho, alto);
        mapa.Erase(SKColors.MediumPurple);
        using var imagen = SKImage.FromBitmap(mapa);
        using var png = imagen.Encode(SKEncodedImageFormat.Png, 100);
        return png.ToArray();
    }

    /// <summary>
    /// Una foto de móvil: JPEG apaisado con una franja roja a la izquierda y un bloque EXIF con la marca de la cámara y la
    /// orientación 6 (hay que girarla 90° a la derecha para verla bien).
    /// </summary>
    private static byte[] JpegConExif(int ancho, int alto)
    {
        using var mapa = new SKBitmap(ancho, alto);
        using (var lienzo = new SKCanvas(mapa))
        using (var rojo = new SKPaint { Color = SKColors.Red })
        {
            lienzo.Clear(SKColors.SteelBlue);
            lienzo.DrawRect(0, 0, ancho / 4f, alto, rojo);
        }
        using var imagen = SKImage.FromBitmap(mapa);
        using var jpeg = imagen.Encode(SKEncodedImageFormat.Jpeg, 92);
        var bytes = jpeg.ToArray();

        var marca = "CamaraSecreta\0"u8.ToArray();
        byte[] tiff =
        [
            0x4D, 0x4D, 0x00, 0x2A, 0, 0, 0, 8,                                   // «MM», 42 y la primera tabla en el byte 8
            0, 2,                                                                 // dos entradas
            0x01, 0x0F, 0, 2, 0, 0, 0, (byte)marca.Length, 0, 0, 0, 38,           // Make (texto), en el byte 38
            0x01, 0x12, 0, 3, 0, 0, 0, 1, 0, 6, 0, 0,                             // Orientation = 6
            0, 0, 0, 0,                                                           // sin más tablas
            .. marca,
        ];
        byte[] app1 = [.. Encoding.ASCII.GetBytes("Exif\0\0"), .. tiff];
        var longitud = app1.Length + 2;
        return [bytes[0], bytes[1], 0xFF, 0xE1, (byte)(longitud >> 8), (byte)longitud, .. app1, .. bytes[2..]];
    }

    private GaleriaService Galeria()
    {
        var db = _bd.Contexto();
        var fotos = new FotosGaleria(Options.Create(new OpcionesFotosGaleria { Carpeta = _carpeta }), NullLogger<FotosGaleria>.Instance);
        return new GaleriaService(new GaleriaRepositorio(db), new ClienteRepositorio(db), new ServicioRepositorio(db), fotos, db, TimeProvider.System);
    }

    private ClientesService Clientes()
    {
        var db = _bd.Contexto();
        return new ClientesService(new ClienteRepositorio(db), db, TimeProvider.System);
    }

    private async Task<int> ClienteAsync(string nombre, string telefono)
    {
        await using var db = _bd.Contexto();
        var cliente = Cliente.Crear(nombre, "Pérez", null, telefono, Sexo.Mujer, DateTime.Now);
        db.Add(cliente);
        await db.SaveChangesAsync();
        return cliente.Id;
    }

    private async Task<int> ServicioAsync(string nombre, string nombreEn)
    {
        await using var db = _bd.Contexto();
        var servicio = Servicio.Crear(nombre, 40m, Sexo.Mujer, DateTime.Now, nombreEn);
        db.Add(servicio);
        await db.SaveChangesAsync();
        return servicio.Id;
    }
}
