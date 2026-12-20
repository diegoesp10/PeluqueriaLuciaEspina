using PeluqueriaLucia.Domain.Bonos;
using PeluqueriaLucia.Domain.Catalogo;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Visitas;

namespace PeluqueriaLucia.Tests.Dominio;

public sealed class BonosTests
{
    private static readonly DateTime Ahora = new(2026, 12, 15, 10, 0, 0);

    [Fact]
    public void El_bono_cuenta_sus_servicios_suma_los_repetidos_y_sugiere_lo_que_costarian_por_separado()
    {
        var corte = Servicio(1, "Corte", 18m);
        var tinte = Servicio(2, "Tinte", 35m);

        var bono = Domain.Catalogo.Servicio.CrearBono("Bono cuidado", Sexo.Mujer, null, [(corte, 2), (tinte, 1), (corte, 1)], Ahora);

        Assert.True(bono.EsBono);
        Assert.Equal(4, bono.ServiciosBono);
        Assert.Equal(4, bono.ServiciosElegidos);
        Assert.Equal(0, bono.ServiciosPorElegir);
        Assert.True(bono.BonoCompleto);
        Assert.Equal([(1, 3), (2, 1)], bono.Componentes.Select(c => (c.ServicioId, c.Cantidad)));
        Assert.Equal(3 * 18m + 35m, bono.PrecioSugerido);
        Assert.Equal(bono.PrecioSugerido, bono.Precio);
        Assert.False(bono.Publicado);
    }

    [Fact]
    public void Con_un_numero_mayor_quedan_huecos_por_elegir_y_no_se_puede_dar_hasta_llenarlos()
    {
        var corte = Servicio(1, "Corte", 18m);
        var bono = Domain.Catalogo.Servicio.CrearBono("Bono 10", Sexo.Mujer, 10, [(corte, 7)], Ahora);
        var cliente = Cliente(5);

        Assert.Equal(3, bono.ServiciosPorElegir);
        Assert.False(bono.BonoCompleto);
        var error = Assert.Throws<ReglaDeNegocioException>(() => BonoCliente.Dar(cliente, bono, 100m, Ahora));
        Assert.Contains("le faltan 3 servicios por elegir", error.Message);

        // Solo con el número, todo son huecos; elegidos de más, no se guarda
        Assert.Equal(10, Domain.Catalogo.Servicio.CrearBono("Bono vacío", Sexo.Mujer, 10, [], Ahora).ServiciosPorElegir);
        Assert.Contains("sube el número o quita alguno",
            Assert.Throws<ReglaDeNegocioException>(() => Domain.Catalogo.Servicio.CrearBono("Bono corto", Sexo.Mujer, 2, [(corte, 3)], Ahora)).Message);
        Assert.Throws<ReglaDeNegocioException>(() => Domain.Catalogo.Servicio.CrearBono("Sin nada", Sexo.Mujer, null, [], Ahora));
        Assert.Contains("otro bono", Assert.Throws<ReglaDeNegocioException>(() => Domain.Catalogo.Servicio.CrearBono("Doble", Sexo.Mujer, null, [(bono, 1)], Ahora)).Message);

        // Los huecos se llenan después, al editarlo
        bono.ActualizarBono("Bono 10", Sexo.Mujer, 10, [(corte, 7), (Servicio(2, "Peinado", 12m), 3)]);
        Assert.True(bono.BonoCompleto);
    }

    [Fact]
    public void Dar_un_bono_lo_cobra_en_una_visita_nueva_al_precio_acordado_y_guarda_sus_servicios_de_ese_dia()
    {
        var corte = Servicio(1, "Corte", 18m);
        var bono = Domain.Catalogo.Servicio.CrearBono("Bono 5 cortes", Sexo.Mujer, null, [(corte, 5)], Ahora);
        Asignar(bono, 50);

        var dado = BonoCliente.Dar(Cliente(5), bono, 80m, Ahora);

        Assert.Equal(5, dado.Total);
        Assert.Equal(80m, dado.Precio);
        Assert.Equal("Bono 5 cortes", dado.Nombre);
        var venta = Assert.Single(dado.Visita!.Lineas);
        Assert.Equal((50, 80m), (venta.ServicioId, venta.Precio));
        Assert.False(dado.Visita.EstaCobrada);
        Assert.Equal(5, dado.Incluidos(corte.Id));

        // Un bono no se añade como un servicio cualquiera: se da desde la ficha
        var visita = Visita.Registrar(Cliente(5), Ahora, FormaPago.Efectivo, [corte]);
        Assert.Contains("se da desde la ficha", Assert.Throws<ReglaDeNegocioException>(() => visita.AgregarServicio(bono)).Message);
    }

    [Fact]
    public void Pagar_con_bono_deja_el_servicio_a_cero_sin_pasar_de_lo_incluido_y_se_puede_deshacer()
    {
        var corte = Servicio(1, "Corte", 18m);
        var tinte = Servicio(2, "Tinte", 35m);
        var bono = Domain.Catalogo.Servicio.CrearBono("Bono 2 cortes", Sexo.Mujer, null, [(corte, 2)], Ahora);
        Asignar(bono, 50);
        var cliente = Cliente(5);
        var dado = BonoCliente.Dar(cliente, bono, 30m, Ahora);
        typeof(BonoCliente).GetProperty(nameof(BonoCliente.Id))!.SetValue(dado, 9);

        var visita = Visita.Registrar(cliente, Ahora, FormaPago.Efectivo, [corte, tinte]);
        Numerar(visita);
        var lineaCorte = visita.Lineas[0];

        visita.PagarConBono(lineaCorte.Id, new(dado, 1));
        Assert.True(lineaCorte.ConBono);
        Assert.Equal((9, 0m), (lineaCorte.BonoClienteId!.Value, lineaCorte.Precio));
        Assert.Equal(35m, visita.Total);
        // Un precio escrito para lo pagado con bono no cuenta
        visita.CambiarPrecios(new Dictionary<int, decimal> { [lineaCorte.Id] = 20m }, null);
        Assert.Equal(0m, lineaCorte.Precio);

        Assert.Contains("ya se paga con un bono", Assert.Throws<ReglaDeNegocioException>(() => visita.PagarConBono(lineaCorte.Id, new(dado, 1))).Message);
        Assert.Contains("no incluye «Tinte»", Assert.Throws<ReglaDeNegocioException>(() => visita.PagarConBono(visita.Lineas[1].Id, new(dado, 0))).Message);
        visita.QuitarBono(lineaCorte.Id, 18m);
        Assert.Equal((false, 18m), (lineaCorte.ConBono, lineaCorte.Precio));
        Assert.Contains("Ya se han gastado los 2 «Corte»", Assert.Throws<ReglaDeNegocioException>(() => visita.PagarConBono(lineaCorte.Id, new(dado, 2))).Message);

        var otra = Visita.Registrar(Cliente(6), Ahora, FormaPago.Efectivo, [corte]);
        Numerar(otra);
        Assert.Contains("de otro cliente", Assert.Throws<ReglaDeNegocioException>(() => otra.PagarConBono(otra.Lineas[0].Id, new(dado, 0))).Message);
    }

    [Fact]
    public void Un_servicio_se_anade_ya_pagado_con_el_bono_al_abrir_la_visita_o_despues()
    {
        var corte = Servicio(1, "Corte", 18m);
        var tinte = Servicio(2, "Tinte", 35m);
        var consulta = Servicio(3, "Color a medida", 0m);
        var bono = Domain.Catalogo.Servicio.CrearBono("Bono mixto", Sexo.Mujer, null, [(corte, 2), (consulta, 1)], Ahora);
        var cliente = Cliente(5);
        var dado = BonoCliente.Dar(cliente, bono, 30m, Ahora);
        typeof(BonoCliente).GetProperty(nameof(BonoCliente.Id))!.SetValue(dado, 9);

        // Sin precio en el catálogo también vale: con bono no se cobra
        var visita = Visita.Registrar(cliente, Ahora, FormaPago.Efectivo, [corte, tinte, consulta],
            conBono: new Dictionary<int, PagoConBono> { [1] = new(dado, 0), [3] = new(dado, 0) });
        Assert.Equal([(1, 9, 0m), (2, (int?)null, 35m), (3, 9, 0m)], visita.Lineas.Select(l => (l.ServicioId, l.BonoClienteId, l.Precio)));
        Assert.Equal(35m, visita.Total);

        visita.AgregarConBono(corte, new(dado, 1));
        Assert.Equal((4, 35m), (visita.Lineas.Count, visita.Total));
        Assert.Contains("Ya se han gastado", Assert.Throws<ReglaDeNegocioException>(() => visita.AgregarConBono(corte, new(dado, 2))).Message);
        Assert.Contains("no incluye «Tinte»", Assert.Throws<ReglaDeNegocioException>(() => visita.AgregarConBono(tinte, new(dado, 0))).Message);
        Assert.Contains("de otro cliente", Assert.Throws<ReglaDeNegocioException>(() =>
            Visita.Registrar(Cliente(6), Ahora, FormaPago.Efectivo, [corte], conBono: new Dictionary<int, PagoConBono> { [1] = new(dado, 0) })).Message);
        visita.Cobrar(FormaPago.Efectivo, null, null);
        Assert.Throws<ReglaDeNegocioException>(() => visita.AgregarConBono(corte, new(dado, 0)));
    }

    private static Servicio Servicio(int id, string nombre, decimal precio) =>
        Asignar(Domain.Catalogo.Servicio.Crear(nombre, precio, Sexo.Mujer, Ahora, nombre), id);

    private static Servicio Asignar(Servicio servicio, int id)
    {
        typeof(Servicio).GetProperty(nameof(Domain.Catalogo.Servicio.Id))!.SetValue(servicio, id);
        return servicio;
    }

    private static Cliente Cliente(int id)
    {
        var cliente = Domain.Clientes.Cliente.Crear("Ana", "Bono", null, null, Sexo.Mujer, Ahora);
        typeof(Cliente).GetProperty(nameof(Domain.Clientes.Cliente.Id))!.SetValue(cliente, id);
        return cliente;
    }

    private static void Numerar(Visita visita)
    {
        var id = 100;
        foreach (var linea in visita.Lineas)
            typeof(LineaVisita).GetProperty(nameof(LineaVisita.Id))!.SetValue(linea, id++);
    }
}
