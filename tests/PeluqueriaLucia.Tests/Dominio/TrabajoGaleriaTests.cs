using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Galeria;

namespace PeluqueriaLucia.Tests.Dominio;

/// <summary>
/// Trabajos de la galería: datos, consentimiento, cuándo se pueden publicar y cuándo salen de la web solos, y el orden y el
/// tipo de las fotos (antes, después o resultado).
/// </summary>
public sealed class TrabajoGaleriaTests
{
    private static readonly DateTime Ahora = new(2026, 12, 15, 11, 0, 0);
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora);

    private static DatosTrabajo Datos(bool consentimiento = true, string? titulo = "Mechas balayage", int? servicioId = null, DateOnly? fecha = null,
        string? descripcion = null) =>
        new(7, fecha ?? Hoy, servicioId, titulo, null, descripcion, null, "Le encantó", consentimiento, consentimiento ? "Firmó la autorización" : null);

    private static FotoNueva Foto(MomentoFoto momento) => new(Guid.NewGuid(), momento, 1600, 2000);

    private static TrabajoGaleria Trabajo(bool consentimiento = true, params MomentoFoto[] momentos)
    {
        var trabajo = TrabajoGaleria.Crear(Datos(consentimiento), Ahora);
        if (momentos.Length > 0)
            trabajo.AgregarFotos([.. momentos.Select(Foto)], Ahora);
        return trabajo;
    }

    [Fact]
    public void Exige_cliente_y_fecha_no_futura_y_limita_los_textos()
    {
        Assert.Throws<ReglaDeNegocioException>(() => TrabajoGaleria.Crear(Datos() with { ClienteId = 0 }, Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => TrabajoGaleria.Crear(Datos(fecha: Hoy.AddDays(1)), Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => TrabajoGaleria.Crear(Datos() with { ServicioId = 0 }, Ahora));
        var largo = Assert.Throws<ReglaDeNegocioException>(() =>
            TrabajoGaleria.Crear(Datos(descripcion: new string('a', TrabajoGaleria.LongitudDescripcion + 1)), Ahora));
        Assert.Contains("600", largo.Message);

        var trabajo = TrabajoGaleria.Crear(Datos(titulo: "  Corte bob  ", descripcion: "   ") with { TituloEn = " " }, Ahora);
        Assert.Equal("Corte bob", trabajo.Titulo);
        Assert.Null(trabajo.TituloEn);
        Assert.Null(trabajo.Descripcion);
        Assert.False(trabajo.Publicado);
    }

    [Fact]
    public void Solo_se_publica_con_consentimiento_una_foto_del_resultado_visible_y_titulo_o_servicio()
    {
        var sinConsentimiento = Trabajo(consentimiento: false, MomentoFoto.Despues);
        Assert.Contains("consentimiento", Assert.Throws<ReglaDeNegocioException>(() => sinConsentimiento.Publicar(Ahora)).Message);
        Assert.False(sinConsentimiento.Publicado);

        var soloAntes = Trabajo(true, MomentoFoto.Antes);
        Assert.Contains("foto del resultado", Assert.Throws<ReglaDeNegocioException>(() => soloAntes.Publicar(Ahora)).Message);

        var sinTitulo = TrabajoGaleria.Crear(Datos(titulo: null), Ahora);
        sinTitulo.AgregarFotos([Foto(MomentoFoto.Resultado)], Ahora);
        Assert.Contains("título", Assert.Throws<ReglaDeNegocioException>(() => sinTitulo.Publicar(Ahora)).Message);
        // El nombre del servicio vale como título
        sinTitulo.Editar(Datos(titulo: null, servicioId: 3), Ahora);
        sinTitulo.Publicar(Ahora);
        Assert.True(sinTitulo.EnLaWeb);
        Assert.Equal(Ahora, sinTitulo.PublicadoEn);

        sinTitulo.Retirar(Ahora);
        Assert.False(sinTitulo.Publicado);
        Assert.False(sinTitulo.EnLaWeb);
        Assert.Single(sinTitulo.Fotos);
    }

    [Fact]
    public void Sale_de_la_web_solo_si_pierde_el_consentimiento_o_la_foto_del_resultado()
    {
        var trabajo = Trabajo(true, MomentoFoto.Antes, MomentoFoto.Despues);
        trabajo.Publicar(Ahora);
        var despues = trabajo.FotosEnOrden[1].Id;

        trabajo.OcultarFoto(despues, true, Ahora);
        Assert.False(trabajo.Publicado);
        trabajo.OcultarFoto(despues, false, Ahora);
        Assert.False(trabajo.Publicado);   // no vuelve sola: hay que publicarla otra vez
        trabajo.Publicar(Ahora);

        trabajo.CambiarMomento(despues, MomentoFoto.Antes, Ahora);
        Assert.False(trabajo.Publicado);
        trabajo.CambiarMomento(despues, MomentoFoto.Resultado, Ahora);
        trabajo.Publicar(Ahora);

        trabajo.Editar(Datos(consentimiento: false), Ahora);
        Assert.False(trabajo.Publicado);
        Assert.Null(trabajo.ConsentimientoEn);
        trabajo.Editar(Datos(), Ahora);
        trabajo.Publicar(Ahora);

        trabajo.QuitarFoto(despues, Ahora);
        Assert.False(trabajo.Publicado);
        Assert.Equal("Falta una foto del resultado (después u otra del resultado) que no esté oculta.", trabajo.MotivoParaNoPublicar);
    }

    [Fact]
    public void El_consentimiento_guarda_desde_cuando_y_no_cambia_al_editar_otros_datos()
    {
        var trabajo = TrabajoGaleria.Crear(Datos(consentimiento: false), Ahora);
        Assert.Null(trabajo.ConsentimientoEn);

        trabajo.Editar(Datos(), Ahora.AddDays(1));
        Assert.Equal(Ahora.AddDays(1), trabajo.ConsentimientoEn);
        Assert.Equal("Firmó la autorización", trabajo.NotaConsentimiento);

        trabajo.Editar(Datos(titulo: "Otro título"), Ahora.AddDays(2));
        Assert.Equal(Ahora.AddDays(1), trabajo.ConsentimientoEn);
    }

    [Fact]
    public void Las_fotos_se_ordenan_mueven_y_renumeran()
    {
        var trabajo = Trabajo(true, MomentoFoto.Antes, MomentoFoto.Despues, MomentoFoto.Resultado);
        var (a, b, c) = (trabajo.FotosEnOrden[0].Id, trabajo.FotosEnOrden[1].Id, trabajo.FotosEnOrden[2].Id);
        Assert.Equal([0, 1, 2], trabajo.FotosEnOrden.Select(f => f.Orden));

        trabajo.MoverFoto(c, -1, Ahora);
        Assert.Equal([a, c, b], trabajo.FotosEnOrden.Select(f => f.Id));
        trabajo.MoverFoto(a, -1, Ahora);   // ya es la primera: no cambia nada
        Assert.Equal([a, c, b], trabajo.FotosEnOrden.Select(f => f.Id));
        Assert.Throws<ReglaDeNegocioException>(() => trabajo.MoverFoto(a, 2, Ahora));

        trabajo.QuitarFoto(c, Ahora);
        Assert.Equal([a, b], trabajo.FotosEnOrden.Select(f => f.Id));
        Assert.Equal([0, 1], trabajo.FotosEnOrden.Select(f => f.Orden));
        Assert.Throws<ReglaDeNegocioException>(() => trabajo.QuitarFoto(c, Ahora));
    }

    [Fact]
    public void Admite_hasta_doce_fotos_validas_y_sin_repetir()
    {
        var trabajo = Trabajo(true, [.. Enumerable.Repeat(MomentoFoto.Resultado, TrabajoGaleria.MaximoFotos - 1)]);
        Assert.Throws<ReglaDeNegocioException>(() => trabajo.AgregarFotos([Foto(MomentoFoto.Resultado), Foto(MomentoFoto.Resultado)], Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => trabajo.AgregarFotos([], Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => trabajo.AgregarFotos([new FotoNueva(trabajo.Fotos[0].Id, MomentoFoto.Antes, 10, 10)], Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => trabajo.AgregarFotos([new FotoNueva(Guid.NewGuid(), (MomentoFoto)9, 10, 10)], Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => trabajo.AgregarFotos([new FotoNueva(Guid.NewGuid(), MomentoFoto.Antes, 0, 10)], Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => trabajo.CambiarMomento(trabajo.Fotos[0].Id, (MomentoFoto)9, Ahora));

        trabajo.AgregarFotos([Foto(MomentoFoto.Antes)], Ahora);
        Assert.Equal(TrabajoGaleria.MaximoFotos, trabajo.Fotos.Count);
        Assert.Equal(TrabajoGaleria.MaximoFotos - 1, trabajo.FotosEnOrden[^1].Orden);
    }

    [Fact]
    public void La_pasarela_necesita_un_antes_y_un_resultado_visibles_y_la_portada_es_del_resultado()
    {
        var trabajo = Trabajo(true, MomentoFoto.Antes, MomentoFoto.Despues);
        Assert.True(trabajo.EsPasarela);
        Assert.Equal(MomentoFoto.Despues, trabajo.Portada!.Momento);

        trabajo.OcultarFoto(trabajo.FotosEnOrden[0].Id, true, Ahora);
        Assert.False(trabajo.EsPasarela);
        Assert.True(trabajo.TieneResultadoVisible);

        var soloResultado = Trabajo(true, MomentoFoto.Resultado);
        Assert.False(soloResultado.EsPasarela);
        Assert.Equal(MomentoFoto.Resultado, soloResultado.Portada!.Momento);
    }
}
