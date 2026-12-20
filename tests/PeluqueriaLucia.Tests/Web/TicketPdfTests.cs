using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Visitas;
using PeluqueriaLucia.Web.Areas.Admin.Models;
using PeluqueriaLucia.Web.Infraestructura;
using PeluqueriaLucia.Web.Infraestructura.Impresion;
using SkiaSharp;

namespace PeluqueriaLucia.Tests.Web;

public sealed class TicketPdfTests
{
    private static readonly DateTime Fecha = new(2026, 10, 13, 17, 30, 0);

    private static readonly DatosNegocio Negocio = new()
    {
        Nombre = "Lucía Peluquería Ecológica", Direccion = "C/ Pío XII, 10", Localidad = "Oviedo", Telefono = "600 000 000",
        Nif = "TEST-0001", Empleado = "Empleado de prueba", TipoImpuesto = 21, PieTicket = "Gracias por su visita",
    };

    private static TicketModelo Ticket(FormaPago forma = FormaPago.Tarjeta, decimal? efectivo = null, decimal? tarjeta = null, decimal? entregado = null,
        string? codigo = null, params string[] servicios)
    {
        if (servicios.Length == 0)
            servicios = ["Corte señora", "Tinte ecológico"];
        var visita = Visita.Registrar(Cliente.Crear("Ana", "Núñez", null, null, Sexo.Mujer, Fecha), Fecha, forma,
            [.. servicios.Select(s => Servicio.Crear(s, 30.25m, Sexo.Mujer, Fecha))]);
        visita.Cobrar(forma, efectivo, tarjeta, entregado: entregado);
        return new TicketModelo(visita, Negocio, codigo);
    }

    private static Stream Logo()
    {
        using var mapa = new SKBitmap(60, 50);
        mapa.Erase(SKColors.Black);
        return new MemoryStream(mapa.Encode(SKEncodedImageFormat.Png, 100).ToArray());
    }

    [Fact]
    public void Uno_suelto_lleva_lo_mismo_que_el_de_papel_en_una_pagina_de_80_mm()
    {
        using var logo = Logo();
        var pdf = new LectorPdf(TicketPdf.Uno(Ticket(), logo));

        Assert.Equal((1, 1, 227), (pdf.Paginas, pdf.Imagenes, pdf.Hoja.Ancho));
        Assert.Equal(
        [
            "Lucía Peluquería Ecológica", "Oviedo", "Tlf 600 000 000", "C/ Pío XII, 10",
            "Fact. simplificada: 0", "13/10/26 17:30", "Empleado: Empleado de prueba", "Cliente: Ana Núñez", "NIF: TEST-0001",
            "Uds", "Total", "Descripción", "1", "30,25", "Corte señora", "1", "30,25", "Tinte ecológico",
            "TOTAL", "60,50 €", "Tipo imp.", "Base", "Cuota", "21 %", "50,00", "10,50",
            "Contado (Tarjeta)", "Impuestos incluidos", "Gracias por su visita",
        ], pdf.Textos);
    }

    [Fact]
    public void Dice_como_se_pago_con_lo_entregado_y_el_cambio()
    {
        static IEnumerable<string> Pago(TicketModelo ticket) => new LectorPdf(TicketPdf.Uno(ticket)).Textos
            .SkipWhile(t => !t.StartsWith("Contado", StringComparison.Ordinal)).TakeWhile(t => t != "Impuestos incluidos");

        Assert.Equal(["Contado (Efectivo)", "Efectivo", "60,50", "Entregado", "70,00", "Cambio", "9,50"], Pago(Ticket(FormaPago.Efectivo, entregado: 70)));
        Assert.Equal(["Contado (Mixto)", "Tarjeta", "40,50", "Efectivo", "20,00"], Pago(Ticket(FormaPago.Mixto, 20, 40.50m)));
    }

    [Fact]
    public void Nunca_lleva_el_codigo_de_opinion()
    {
        var pdf = new LectorPdf(TicketPdf.Uno(Ticket(codigo: new string('A', 32))));

        Assert.DoesNotContain(pdf.Textos, t => t.Contains("AAAA", StringComparison.Ordinal) || t.Contains("opinión", StringComparison.Ordinal));
    }

    [Fact]
    public void Un_nombre_largo_sigue_en_el_renglon_de_abajo_sin_partir_palabras()
    {
        var pdf = new LectorPdf(TicketPdf.Uno(Ticket(servicios: ["Tinte ecológico con baño de color y matiz de larga duración"])));

        var desde = pdf.Textos.ToList().IndexOf("Descripción");
        Assert.Equal(["1", "30,25", "Tinte ecológico con baño", "de color y matiz de larga", "duración"], pdf.Textos.Skip(desde + 1).Take(5));
    }

    [Fact]
    public void Varios_van_en_orden_en_hojas_A4_con_el_logo_una_sola_vez()
    {
        using var logo = Logo();
        string[] nombres = [.. Enumerable.Range(1, 20).Select(i => $"Servicio {i}")];
        var pdf = new LectorPdf(TicketPdf.Varios([.. nombres.Select(n => Ticket(servicios: [n]))], "Tickets · octubre de 2026", logo));

        Assert.Equal((595, 842), pdf.Hoja);
        Assert.Equal(1, pdf.Imagenes);
        Assert.Equal(3, pdf.Paginas);
        Assert.Equal(nombres, pdf.Textos.Where(t => t.StartsWith("Servicio ", StringComparison.Ordinal)));
        Assert.Equal(3, pdf.Textos.Count(t => t == "Tickets · octubre de 2026"));
        Assert.Contains("20 tickets · 605,00 € · Página 1 de 3", pdf.Textos);
        Assert.Contains("20 tickets · 605,00 € · Página 3 de 3", pdf.Textos);
    }

    [Fact]
    public void Un_ticket_mas_largo_que_la_hoja_se_reduce_y_no_se_parte()
    {
        var largo = Ticket(servicios: [.. Enumerable.Range(1, 90).Select(i => $"Servicio {i}")]);
        var pdf = new LectorPdf(TicketPdf.Varios([largo, Ticket()], "Tickets · 13/10/2026"));

        Assert.Equal(1, pdf.Paginas);
        Assert.Equal(90, pdf.Textos.Count(t => t.StartsWith("Servicio ", StringComparison.Ordinal)));
    }

    [Fact]
    public void Sin_tickets_no_hay_pdf() => Assert.Throws<ArgumentException>(() => TicketPdf.Varios([], "Tickets"));
}
