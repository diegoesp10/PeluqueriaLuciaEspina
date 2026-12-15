using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Productos;
using PeluqueriaLucia.Domain.Sorteos;

namespace PeluqueriaLucia.Tests.Dominio;

/// <summary>
/// Sorteos: datos en los dos idiomas, premios (servicios, productos de la tienda y productos de sorteo), participantes,
/// extracción al azar o elegida por el salón, repeticiones con motivo, avisos y entrega del premio, y anuncios en la web.
/// Y el historial de costes de compra de los productos.
/// </summary>
public sealed class SorteoTests
{
    private static readonly DateTime Ahora = new(2026, 11, 2, 10, 0, 0);
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora);

    private static DatosSorteo Datos(string? tituloEn = "Christmas giveaway", string? descripcion = null, string? descripcionEn = null) =>
        new("Sorteo de Navidad", tituloEn, descripcion, descripcionEn, new DateTime(2026, 12, 20, 18, 0, 30));

    private static DatosPremio Tinte() => new(TipoPremio.Servicio, 7, "Tinte ecológico", "Organic dye");

    private static DatosPremio Champu() => new(TipoPremio.Producto, 3, "Champú de argán", null);

    private static DatosPremio Cena(string nombre = "Cena para dos") =>
        new(TipoPremio.ProductoSorteo, 5, nombre, "Dinner for two", "En Casa Ramón, hasta marzo", "At Casa Ramón, until March");

    /// <summary>Cliente con identificador, como si viniera de la base de datos.</summary>
    private static Cliente Cliente(int id, string nombre)
    {
        var cliente = Domain.Clientes.Cliente.Crear(nombre, "Pérez", null, null, Sexo.Mujer, Ahora);
        typeof(Cliente).GetProperty(nameof(Domain.Clientes.Cliente.Id))!.SetValue(cliente, id);
        return cliente;
    }

    private static Sorteo ConParticipantes(params string[] nombres)
    {
        var sorteo = Sorteo.Crear(Datos(), Ahora);
        sorteo.AgregarPremio(Tinte(), 1, Ahora);
        sorteo.AgregarParticipantes(nombres.Select((n, i) => Cliente(i + 1, n)), Ahora);
        return sorteo;
    }

    [Fact]
    public void Se_crea_abierto_sin_premios_y_con_los_textos_en_los_dos_idiomas()
    {
        var sorteo = Sorteo.Crear(Datos(descripcion: "Entre las clientas de diciembre", descripcionEn: "Among December clients"), Ahora);

        Assert.Equal((EstadoSorteo.Abierto, "Sorteo de Navidad", "Christmas giveaway", "Among December clients"),
            (sorteo.Estado, sorteo.Titulo, sorteo.TituloEn, sorteo.DescripcionEnIdioma(true)));
        Assert.Equal(new DateTime(2026, 12, 20, 18, 0, 0), sorteo.FechaSorteo);
        Assert.Empty(sorteo.Premios);
        Assert.Equal("", sorteo.PremiosEnTexto());
        Assert.Null(sorteo.Ganador);
    }

    [Fact]
    public void La_numeracion_de_dos_cifras_admite_el_cero_y_conserva_las_papeletas_asignadas()
    {
        var sorteo = ConParticipantes("Ana");
        sorteo.CambiarNumero(1, 100, null, Ahora);
        var papeleta = Assert.Single(sorteo.Participantes);

        sorteo.Editar(Datos() with { DosCifras = true }, Ahora);

        Assert.Equal((0, 99, 100), (sorteo.NumeroMinimo, sorteo.UltimoNumero, sorteo.TotalPapeletas));
        Assert.Same(papeleta, Assert.Single(sorteo.Participantes));
        Assert.Equal("Nº 00 · Ana Pérez", papeleta.EtiquetaPara(sorteo.DosCifras));
        Assert.Equal(1, sorteo.SiguienteNumeroDisponible());
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.AgregarNumeros([new(100)], Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.CambiarTalonario(95, Ahora));
        Assert.Equal(new[] { 0, 1, 2, 3 }, LectorNumerosSorteo.Leer("00-03", dosCifras: true).Select(n => n.Numero));
        Assert.Throws<ReglaDeNegocioException>(() => LectorNumerosSorteo.Leer("00"));

        sorteo.Editar(Datos() with { DosCifras = false }, Ahora);
        Assert.Equal(100, papeleta.Numero);
        sorteo.CambiarNumero(100, 101, null, Ahora);
        Assert.Equal("DosCifras", Assert.Throws<ReglaDeNegocioException>(() =>
            sorteo.Editar(Datos() with { DosCifras = true }, Ahora)).Campo);
        Assert.Equal(101, papeleta.Numero);
    }

    [Fact]
    public void Lo_que_se_publica_va_en_ingles_tambien()
    {
        var sinTitulo = Assert.Throws<ReglaDeNegocioException>(() => Sorteo.Crear(Datos(tituloEn: " "), Ahora));
        var sinDescripcion = Assert.Throws<ReglaDeNegocioException>(() => Sorteo.Crear(Datos(descripcion: "Para clientas"), Ahora));
        var raro = Assert.Throws<ReglaDeNegocioException>(() => Sorteo.Crear(Datos(), Ahora).AgregarPremio(new DatosPremio((TipoPremio)9, 1, "x", null), 1, Ahora));

        Assert.Equal(("TituloEn", "DescripcionEn", "Premio"), (sinTitulo.Campo, sinDescripcion.Campo, raro.Campo));
    }

    [Fact]
    public void Como_participar_es_opcional_respeta_los_parrafos_y_se_publica_en_los_dos_idiomas()
    {
        var sorteo = Sorteo.Crear(Datos() with
        {
            ComoParticipar = "  Elige tu número en el salón.\r\nCada número cuesta 3 €.  ",
            ComoParticiparEn = "Pick your number at the salon.\r\nEach number costs €3.",
        }, Ahora);

        Assert.Equal("Elige tu número en el salón.\nCada número cuesta 3 €.", sorteo.ComoParticipar);
        Assert.Equal("Pick your number at the salon.\nEach number costs €3.", sorteo.ComoParticiparEnIdioma(true));
        Assert.Equal(sorteo.ComoParticipar, sorteo.ComoParticiparEnIdioma(false));

        // Vaciarlo lo quita de la web; sin él, el resto del sorteo no cambia
        sorteo.Editar(Datos() with { ComoParticipar = " ", ComoParticiparEn = null }, Ahora);
        Assert.Equal((null, null, "Sorteo de Navidad"), (sorteo.ComoParticipar, sorteo.ComoParticiparEn, sorteo.Titulo));
        Assert.Null(sorteo.ComoParticiparEnIdioma(true));
    }

    [Fact]
    public void Como_participar_exige_el_ingles_y_no_pasa_de_su_longitud()
    {
        var sinIngles = Assert.Throws<ReglaDeNegocioException>(() => Sorteo.Crear(Datos() with { ComoParticipar = "En el salón" }, Ahora));
        var largo = new string('a', Sorteo.LongitudComoParticipar + 1);
        var demasiado = Assert.Throws<ReglaDeNegocioException>(() => Sorteo.Crear(Datos() with { ComoParticipar = largo, ComoParticiparEn = "At the salon" }, Ahora));
        var demasiadoEn = Assert.Throws<ReglaDeNegocioException>(() => Sorteo.Crear(Datos() with { ComoParticipar = "En el salón", ComoParticiparEn = largo }, Ahora));

        Assert.Equal(("ComoParticiparEn", "ComoParticipar", "ComoParticiparEn"), (sinIngles.Campo, demasiado.Campo, demasiadoEn.Campo));

        // Cada salto de línea del formulario («\r\n») cuenta como un carácter, igual que en el contador del navegador
        var lineas = string.Join("\r\n", Enumerable.Repeat(new string('a', 99), Sorteo.LongitudComoParticipar / 100));
        var justo = Sorteo.Crear(Datos() with { ComoParticipar = lineas, ComoParticiparEn = lineas }, Ahora);
        Assert.Equal(Sorteo.LongitudComoParticipar - 1, justo.ComoParticipar!.Length);
    }

    [Fact]
    public void Un_sorteo_puede_tener_varios_premios_de_la_peluqueria_y_productos_de_sorteo()
    {
        var sorteo = Sorteo.Crear(Datos(), Ahora);

        sorteo.AgregarPremio(Tinte(), 1, Ahora);
        var champu = sorteo.AgregarPremio(Champu(), 1, Ahora);
        var cena = sorteo.AgregarPremio(Cena(), 1, Ahora);
        // El mismo otra vez suma la cantidad
        var otraVez = sorteo.AgregarPremio(Champu(), 1, Ahora);

        Assert.Same(champu, otraVez);
        Assert.Equal([(TipoPremio.Servicio, 7, 1), (TipoPremio.Producto, 3, 2), (TipoPremio.ProductoSorteo, 5, 1)],
            sorteo.Premios.Select(p => (p.Tipo, p.ArticuloId!.Value, p.Cantidad)));
        Assert.Equal(((int?)null, (int?)null, (int?)5), (cena.ServicioId, cena.ProductoId, cena.ProductoSorteoId));
        Assert.Equal(("En Casa Ramón, hasta marzo", "At Casa Ramón, until March"), (cena.Descripcion, cena.DescripcionEnIdioma(true)));
        Assert.Equal("Tinte ecológico, 2 × Champú de argán y Cena para dos", sorteo.PremiosEnTexto());
        // El producto de la tienda no tiene nombre en inglés: sale el español
        Assert.Equal("Organic dye, 2 × Champú de argán and Dinner for two", sorteo.PremiosEnTexto(ingles: true));
    }

    [Fact]
    public void La_cantidad_va_de_1_a_99_y_un_sorteo_admite_hasta_veinte_premios()
    {
        var sorteo = Sorteo.Crear(Datos(), Ahora);

        var cero = Assert.Throws<ReglaDeNegocioException>(() => sorteo.AgregarPremio(Tinte(), 0, Ahora));
        sorteo.AgregarPremio(Tinte(), 98, Ahora);
        var demasiados = Assert.Throws<ReglaDeNegocioException>(() => sorteo.AgregarPremio(Tinte(), 2, Ahora));
        for (var i = 1; i < Sorteo.MaximoPremios; i++)
            sorteo.AgregarPremio(new DatosPremio(TipoPremio.ProductoSorteo, 100 + i, $"Regalo {i}", $"Gift {i}"), 1, Ahora);
        var veintiuno = Assert.Throws<ReglaDeNegocioException>(() => sorteo.AgregarPremio(Cena(), 1, Ahora));

        Assert.Equal(("Cantidad", "Cantidad", "Premio"), (cero.Campo, demasiados.Campo, veintiuno.Campo));
        Assert.Equal(98, sorteo.Premios[0].Cantidad);
        Assert.Equal(Sorteo.MaximoPremios, sorteo.Premios.Count);
    }

    [Fact]
    public void Los_premios_se_cambian_mientras_esta_abierto_y_sin_premio_no_se_sortea()
    {
        var sorteo = Sorteo.Crear(Datos(), Ahora);
        sorteo.AgregarParticipantes([Cliente(1, "Ana"), Cliente(2, "Bea")], Ahora);

        var sinPremio = Assert.Throws<ReglaDeNegocioException>(() => sorteo.Sortear(_ => 0, Ahora, null));
        var sinPremioAMano = Assert.Throws<ReglaDeNegocioException>(() => sorteo.ElegirGanador(1, null, Ahora, null));
        sorteo.AgregarPremio(Tinte(), 1, Ahora);
        sorteo.Sortear(_ => 0, Ahora, null);

        Assert.Equal(("Premio", "Premio"), (sinPremio.Campo, sinPremioAMano.Campo));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.AgregarPremio(Cena(), 1, Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.QuitarPremio(sorteo.Premios[0].Id, Ahora));
        Assert.Single(sorteo.Premios);
    }

    [Fact]
    public void Corregir_un_producto_de_sorteo_pone_al_dia_los_sorteos_abiertos_y_no_los_realizados()
    {
        var abierto = Sorteo.Crear(Datos(), Ahora);
        abierto.AgregarPremio(Cena(), 1, Ahora);
        var realizado = ConParticipantes("Ana", "Bea");
        realizado.AgregarPremio(Cena(), 1, Ahora);
        realizado.Sortear(_ => 0, Ahora, null);

        var corregida = Cena("Cena para dos personas");
        var cambiaAbierto = abierto.ActualizarPremio(corregida, Ahora);
        var cambiaRealizado = realizado.ActualizarPremio(corregida, Ahora);
        var sinCambios = abierto.ActualizarPremio(corregida, Ahora);

        Assert.Equal((true, false, false), (cambiaAbierto, cambiaRealizado, sinCambios));
        Assert.Equal("Cena para dos personas", abierto.Premios.Single().Nombre);
        Assert.Equal("Cena para dos", realizado.Premios.Single(p => p.Tipo == TipoPremio.ProductoSorteo).Nombre);
    }

    [Theory]
    [InlineData(new[] { "Corte" }, false, "Corte")]
    [InlineData(new[] { "Corte", "Hidratación" }, false, "Corte e Hidratación")]
    [InlineData(new[] { "Corte", "Iluminador" }, false, "Corte e Iluminador")]
    [InlineData(new[] { "Corte", "Hielo seco" }, false, "Corte y Hielo seco")]
    [InlineData(new[] { "Corte", "2 × Iluminador" }, false, "Corte y 2 × Iluminador")]
    [InlineData(new[] { "Corte", "Mascarilla", "Cena" }, false, "Corte, Mascarilla y Cena")]
    [InlineData(new[] { "Cut", "Mask", "Dinner" }, true, "Cut, Mask and Dinner")]
    public void Los_premios_se_unen_como_se_diria(string[] partes, bool ingles, string esperado) =>
        Assert.Equal(esperado, PremioSorteo.Unir(partes, ingles));

    [Fact]
    public void Los_participantes_repetidos_no_se_duplican_y_se_pueden_quitar_mientras_esta_abierto()
    {
        var sorteo = ConParticipantes("Ana", "Bea");

        var nuevos = sorteo.AgregarParticipantes([Cliente(2, "Bea"), Cliente(3, "Carla"), Cliente(3, "Carla")], Ahora);
        sorteo.QuitarParticipante(1, Ahora);

        Assert.Equal(1, nuevos);
        Assert.Equal([2, 3], sorteo.Participantes.Select(p => p.ClienteId));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.QuitarParticipante(1, Ahora));
    }

    [Fact]
    public void Sortear_elige_al_que_dice_el_azar_entre_todos_y_lo_deja_en_el_historial()
    {
        var sorteo = ConParticipantes("Ana", "Bea", "Carla");
        var pedido = 0;

        var extraccion = sorteo.Sortear(n => { pedido = n; return 1; }, Ahora, administradorId: 4);

        Assert.Equal(3, pedido);
        Assert.Equal(EstadoSorteo.Realizado, sorteo.Estado);
        Assert.Same(extraccion, sorteo.Ganador);
        Assert.Equal((2, "Bea Pérez", FormaGanador.AlAzar, 3, Ahora, (int?)4, (string?)null), (extraccion.ClienteId!.Value, extraccion.Ganador, extraccion.Forma, extraccion.Participantes, extraccion.Fecha, extraccion.AdministradorId, extraccion.Motivo));
        Assert.Null(extraccion.EntregadoEn);
        // Ya sorteado, los participantes y los datos no cambian
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.AgregarParticipantes([Cliente(9, "Zoe")], Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.Editar(Datos(), Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.Sortear(_ => 0, Ahora, null));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.ComprobarQueSePuedeEliminar());
    }

    [Fact]
    public void Para_sortear_hacen_falta_dos_participantes_y_un_azar_dentro_del_rango()
    {
        var uno = ConParticipantes("Ana");
        var dos = ConParticipantes("Ana", "Bea");

        Assert.Equal("Participantes", Assert.Throws<ReglaDeNegocioException>(() => uno.Sortear(_ => 0, Ahora, null)).Campo);
        Assert.Throws<InvalidOperationException>(() => dos.Sortear(n => n, Ahora, null));
        Assert.Equal(EstadoSorteo.Abierto, dos.Estado);
    }

    [Fact]
    public void Repetir_pide_motivo_y_sortea_solo_entre_quienes_no_han_ganado()
    {
        var sorteo = ConParticipantes("Ana", "Bea", "Carla");
        sorteo.Sortear(_ => 0, Ahora, null);

        var sinMotivo = Assert.Throws<ReglaDeNegocioException>(() => sorteo.Repetir(_ => 0, " ", Ahora, null));
        var pedido = 0;
        var segunda = sorteo.Repetir(n => { pedido = n; return 0; }, "No ha respondido", Ahora.AddDays(1), null);
        sorteo.Repetir(_ => 0, "Tampoco", Ahora.AddDays(2), null);
        var nadie = Assert.Throws<ReglaDeNegocioException>(() => sorteo.Repetir(_ => 0, "Otra vez", Ahora.AddDays(3), null));

        Assert.Equal("Motivo", sinMotivo.Campo);
        Assert.Equal((2, 2, "Bea Pérez", "No ha respondido"), (pedido, segunda.Participantes, segunda.Ganador, segunda.Motivo));
        Assert.Equal(["Ana Pérez", "Bea Pérez", "Carla Pérez"], sorteo.Extracciones.Select(e => e.Ganador));
        Assert.Equal("Carla Pérez", sorteo.Ganador!.Ganador);
        Assert.Contains("todos", nadie.Message);
    }

    [Fact]
    public void El_salon_puede_elegir_al_ganador_y_cambiarlo_con_motivo()
    {
        var sorteo = ConParticipantes("Ana", "Bea");

        var elegido = sorteo.ElegirGanador(2, null, Ahora, 1);
        var mismo = Assert.Throws<ReglaDeNegocioException>(() => sorteo.ElegirGanador(2, "otra vez", Ahora, 1));
        var sinMotivo = Assert.Throws<ReglaDeNegocioException>(() => sorteo.ElegirGanador(1, null, Ahora, 1));
        var deFuera = Assert.Throws<ReglaDeNegocioException>(() => sorteo.ElegirGanador(9, "no participa", Ahora, 1));
        sorteo.ElegirGanador(1, "Bea no puede venir", Ahora.AddHours(1), 1);

        Assert.Equal((FormaGanador.ElegidoPorElSalon, 2, EstadoSorteo.Realizado), (elegido.Forma, elegido.Participantes, sorteo.Estado));
        Assert.Equal(("Numero", "Motivo", "Numero"), (mismo.Campo, sinMotivo.Campo, deFuera.Campo));
        Assert.Equal((1, "Bea no puede venir"), (sorteo.Ganador!.ClienteId!.Value, sorteo.Ganador.Motivo));
    }

    [Fact]
    public void Cada_participante_lleva_un_numero_el_siguiente_libre_o_el_que_se_elija()
    {
        var sorteo = ConParticipantes("Ana", "Bea");

        var conNumero = sorteo.AgregarCliente(Cliente(3, "Carla"), 10, Ahora);
        sorteo.AgregarParticipantes([Cliente(4, "Dana")], Ahora);
        var yaEstaba = sorteo.AgregarCliente(Cliente(1, "Ana"), null, Ahora);
        var otroNumero = Assert.Throws<ReglaDeNegocioException>(() => sorteo.AgregarCliente(Cliente(1, "Ana"), 30, Ahora));
        var ocupado = Assert.Throws<ReglaDeNegocioException>(() => sorteo.AgregarCliente(Cliente(5, "Eva"), 10, Ahora));
        var fuera = Assert.Throws<ReglaDeNegocioException>(() => sorteo.AgregarCliente(Cliente(5, "Eva"), Sorteo.NumeroMaximo + 1, Ahora));

        Assert.True(conNumero);
        Assert.False(yaEstaba);
        Assert.Equal([1, 2, 10, 11], sorteo.Participantes.Select(p => p.Numero));
        Assert.Equal("Nº 10 · Carla Pérez", sorteo.Participantes.Single(p => p.ClienteId == 3).Etiqueta);
        Assert.Contains("ya participa con el número 1", otroNumero.Message);
        Assert.Equal(("El número 10 ya lo tiene Carla Pérez.", "Numero"), (ocupado.Message, ocupado.Campo));
        Assert.Equal("Numero", fuera.Campo);
    }

    [Fact]
    public void Se_pueden_meter_numeros_a_mano_sin_ficha_y_los_repetidos_se_saltan()
    {
        var sorteo = ConParticipantes("Ana", "Bea");

        var agregados = sorteo.AgregarNumeros(LectorNumerosSorteo.Leer("2-5\n7 María López\n9, 12 Juan"), Ahora);

        Assert.Equal(6, agregados.Agregados);
        Assert.Equal([2], agregados.Repetidos);
        Assert.Equal([1, 2, 3, 4, 5, 7, 9, 12], sorteo.Participantes.Select(p => p.Numero).Order());
        var maria = sorteo.Participantes.Single(p => p.Numero == 7);
        Assert.Equal((null, "María López", "Nº 7 · María López"), (maria.ClienteId, maria.Nombre, maria.Etiqueta));
        Assert.Equal(["Juan", "Juan"], sorteo.Participantes.Where(p => p.Numero is 9 or 12).Select(p => p.Nombre!));
        Assert.Equal("Nº 3", sorteo.Participantes.Single(p => p.Numero == 3).Etiqueta);
        // Un cliente nuevo se lleva el siguiente al más alto
        sorteo.AgregarParticipantes([Cliente(3, "Carla")], Ahora);
        Assert.Equal(13, sorteo.Participantes.Single(p => p.ClienteId == 3).Numero);
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.AgregarNumeros([], Ahora));
    }

    [Theory]
    [InlineData("1-3", new[] { 1, 2, 3 }, null)]
    [InlineData("5 - 3", new[] { 3, 4, 5 }, null)]
    [InlineData("1–2 Ana", new[] { 1, 2 }, "Ana")]
    [InlineData("4,6 8   Bea Gil", new[] { 4, 6, 8 }, "Bea Gil")]
    [InlineData("  15 - Carla  ", new[] { 15 }, "Carla")]
    [InlineData("3; 4 Dani", new[] { 3, 4 }, null)]
    public void El_lector_de_numeros_entiende_rangos_listas_y_nombres(string texto, int[] numeros, string? primerNombre)
    {
        var leidos = LectorNumerosSorteo.Leer(texto);

        Assert.Equal(numeros, leidos.Select(n => n.Numero));
        Assert.Equal(primerNombre, leidos[0].Nombre);
    }

    [Theory]
    [InlineData("")]
    [InlineData("María 12")]
    [InlineData("0")]
    [InlineData("100000")]
    [InlineData("3B")]
    [InlineData("1-6000")]
    [InlineData("99999999999999999999")]
    public void El_lector_de_numeros_rechaza_lo_que_no_son_numeros_validos(string texto)
    {
        var error = Assert.Throws<ReglaDeNegocioException>(() => LectorNumerosSorteo.Leer(texto));

        Assert.Equal("Numeros", error.Campo);
    }

    [Fact]
    public void Se_puede_cambiar_el_numero_y_el_nombre_de_un_numero_sin_ficha()
    {
        var sorteo = ConParticipantes("Ana", "Bea");
        sorteo.AgregarNumeros([new NumeroSorteo(7, "María")], Ahora);

        sorteo.CambiarNumero(7, 70, "María López", Ahora);
        sorteo.CambiarNumero(1, 15, "No cuenta", Ahora);
        var ocupado = Assert.Throws<ReglaDeNegocioException>(() => sorteo.CambiarNumero(15, 2, null, Ahora));
        var noEsta = Assert.Throws<ReglaDeNegocioException>(() => sorteo.CambiarNumero(1, 3, null, Ahora));
        var largo = Assert.Throws<ReglaDeNegocioException>(() => sorteo.CambiarNumero(70, 71, new string('x', ParticipanteSorteo.LongitudNombre + 1), Ahora));

        Assert.Equal("Nº 70 · María López", sorteo.Participantes.Single(p => p.ClienteId is null).Etiqueta);
        // El nombre de un cliente es el de su ficha
        var ana = sorteo.Participantes.Single(p => p.ClienteId == 1);
        Assert.Equal((15, null, "Ana Pérez"), (ana.Numero, ana.Nombre, ana.NombreVisible));
        Assert.Contains("Bea Pérez", ocupado.Message);
        Assert.Contains("ya no está", noEsta.Message);
        Assert.Equal("Nombre", largo.Campo);
    }

    [Fact]
    public void Un_numero_sin_ficha_puede_ganar_y_no_vuelve_a_salir_al_repetir()
    {
        var sorteo = ConParticipantes("Ana");
        sorteo.AgregarNumeros([new NumeroSorteo(5, "María"), new NumeroSorteo(8)], Ahora);

        // Por número: Ana (1), María (5) y el 8
        var primera = sorteo.Sortear(_ => 1, Ahora, null);
        var segunda = sorteo.Repetir(n => n - 1, "No aparece", Ahora.AddDays(1), null);

        Assert.Equal((null, 5, "María", "Nº 5 · María"), (primera.ClienteId, primera.Numero, primera.Ganador, primera.Etiqueta));
        Assert.Equal((8, "Nº 8", "Nº 8", 2), (segunda.Numero!.Value, segunda.Ganador, segunda.Etiqueta, segunda.Participantes));
        Assert.True(sorteo.HaGanado(sorteo.Participantes.Single(p => p.Numero == 5)));
        Assert.False(sorteo.HaGanado(sorteo.Participantes.Single(p => p.Numero == 1)));
        // El salón también puede elegir por número
        var elegido = sorteo.ElegirGanador(1, "Mejor Ana", Ahora.AddDays(2), null);
        Assert.Equal(("Nº 1 · Ana Pérez", 1), (elegido.Etiqueta, elegido.ClienteId!.Value));
    }

    [Fact]
    public void El_aviso_al_ganador_queda_anotado_en_su_extraccion()
    {
        var sorteo = ConParticipantes("Ana", "Bea");
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.MarcarAvisado(CanalConfirmacion.Correo, Ahora));
        sorteo.Sortear(_ => 0, Ahora, null);

        sorteo.MarcarAvisado(CanalConfirmacion.WhatsApp, Ahora.AddMinutes(5));

        Assert.Equal((CanalConfirmacion.WhatsApp, Ahora.AddMinutes(5)), (sorteo.Ganador!.AvisoCanal!.Value, sorteo.Ganador.AvisadoEn!.Value));
    }

    [Fact]
    public void Entregado_el_premio_queda_en_el_historial_y_el_ganador_ya_no_cambia()
    {
        var sorteo = ConParticipantes("Ana", "Bea", "Carla");
        var sinGanador = Assert.Throws<ReglaDeNegocioException>(() => sorteo.MarcarEntregado(Ahora));
        sorteo.Sortear(_ => 0, Ahora, null);

        sorteo.MarcarEntregado(Ahora.AddDays(2));

        Assert.Contains("ganador", sinGanador.Message);
        Assert.Equal(Ahora.AddDays(2), sorteo.Ganador!.EntregadoEn);
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.MarcarEntregado(Ahora.AddDays(3)));
        Assert.Contains("ya se entregó", Assert.Throws<ReglaDeNegocioException>(() => sorteo.Repetir(_ => 0, "No vino", Ahora, null)).Message);
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.ElegirGanador(2, "Otra", Ahora, null));
        Assert.Single(sorteo.Extracciones);
    }

    [Fact]
    public void Cancelado_queda_en_el_historial_y_no_se_sortea_ni_se_anuncia()
    {
        var sorteo = ConParticipantes("Ana", "Bea");

        sorteo.Cancelar("Se aplaza", Ahora);

        Assert.Equal((EstadoSorteo.Cancelado, "Se aplaza"), (sorteo.Estado, sorteo.MotivoCancelacion));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.Sortear(_ => 0, Ahora, null));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.ElegirGanador(1, null, Ahora, null));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.Anunciar("Hola", "Hi", Hoy, Hoy.AddDays(3), Ahora));
        sorteo.ComprobarQueSePuedeEliminar();
    }

    [Fact]
    public void Un_anuncio_se_ve_entre_sus_fechas_y_en_el_idioma_de_la_web()
    {
        var sorteo = ConParticipantes("Ana", "Bea");

        var anuncio = sorteo.Anunciar(" Participa con tu visita ", "Join with your visit", Hoy, Hoy.AddDays(10), Ahora);
        var alReves = Assert.Throws<ReglaDeNegocioException>(() => sorteo.Anunciar("Hola", "Hi", Hoy.AddDays(3), Hoy, Ahora));
        var pasado = Assert.Throws<ReglaDeNegocioException>(() => sorteo.Anunciar("Hola", "Hi", Hoy.AddDays(-9), Hoy.AddDays(-1), Ahora));
        var sinIngles = Assert.Throws<ReglaDeNegocioException>(() => sorteo.Anunciar("Hola", null, Hoy, Hoy.AddDays(1), Ahora));
        var largo = Assert.Throws<ReglaDeNegocioException>(() => sorteo.Anunciar("Hola", "Hi", Hoy, Hoy.AddDays(400), Ahora));

        Assert.Equal("Participa con tu visita", anuncio.Texto);
        Assert.Equal("Join with your visit", anuncio.TextoEnIdioma(true));
        Assert.Equal([false, true, true, false], new[] { Hoy.AddDays(-1), Hoy, Hoy.AddDays(10), Hoy.AddDays(11) }.Select(anuncio.VisibleEl));
        Assert.Equal(("HastaAnuncio", "HastaAnuncio", "TextoAnuncioEn", "HastaAnuncio"), (alReves.Campo, pasado.Campo, sinIngles.Campo, largo.Campo));
        Assert.Single(sorteo.Anuncios);
    }

    [Fact]
    public void Terminar_un_anuncio_que_ya_se_veia_lo_deja_en_el_historial_hasta_ayer()
    {
        var sorteo = ConParticipantes("Ana", "Bea");
        var anuncio = sorteo.Anunciar("Participa con tu visita", "Join with your visit", Hoy.AddDays(-3), Hoy.AddDays(5), Ahora.AddDays(-3));

        sorteo.TerminarAnuncio(anuncio.Id, Ahora);

        Assert.Equal((Hoy.AddDays(-3), Hoy.AddDays(-1)), (anuncio.Desde, anuncio.Hasta));
        Assert.False(anuncio.VisibleEl(Hoy));
        Assert.Single(sorteo.Anuncios);
        var otraVez = Assert.Throws<ReglaDeNegocioException>(() => sorteo.TerminarAnuncio(anuncio.Id, Ahora));
        Assert.Equal("Ese anuncio ya no se ve en la web.", otraVez.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    public void Terminar_un_anuncio_que_empieza_hoy_o_mas_adelante_lo_quita(int dias)
    {
        var sorteo = ConParticipantes("Ana", "Bea");
        var anuncio = sorteo.Anunciar("Participa con tu visita", "Join with your visit", Hoy.AddDays(dias), Hoy.AddDays(dias + 7), Ahora);

        sorteo.TerminarAnuncio(anuncio.Id, Ahora);

        Assert.Empty(sorteo.Anuncios);
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.TerminarAnuncio(anuncio.Id, Ahora));
    }

    [Fact]
    public void Cambiar_un_anuncio_cambia_texto_y_fechas_y_si_algo_falla_lo_deja_como_estaba()
    {
        var sorteo = ConParticipantes("Ana", "Bea");
        var anuncio = sorteo.Anunciar("Hola", "Hi", Hoy, Hoy.AddDays(3), Ahora);

        sorteo.CambiarAnuncio(anuncio.Id, " Participa en diciembre ", "Join in December", Hoy.AddDays(1), Hoy.AddDays(20), Ahora);
        var alReves = Assert.Throws<ReglaDeNegocioException>(() => sorteo.CambiarAnuncio(anuncio.Id, "Otro", "Other", Hoy.AddDays(5), Hoy, Ahora));

        Assert.Equal(("Participa en diciembre", "Join in December", Hoy.AddDays(1), Hoy.AddDays(20)), (anuncio.Texto, anuncio.TextoEn, anuncio.Desde, anuncio.Hasta));
        Assert.Equal("HastaAnuncio", alReves.Campo);
        sorteo.Cancelar("Se aplaza", Ahora);
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.CambiarAnuncio(anuncio.Id, "Otro", "Other", Hoy, Hoy.AddDays(1), Ahora));
    }

    [Fact]
    public void El_talonario_marca_hasta_donde_llega_el_tablero_salvo_que_haya_numeros_mas_altos()
    {
        var sorteo = Sorteo.Crear(Datos(), Ahora);
        Assert.Equal(0, sorteo.UltimoNumero);

        sorteo.AgregarNumeros([new NumeroSorteo(5, "María")], Ahora);
        Assert.Equal(5, sorteo.UltimoNumero);
        sorteo.CambiarTalonario(100, Ahora);
        Assert.Equal(((int?)100, 100), (sorteo.NumerosHasta, sorteo.UltimoNumero));
        sorteo.AgregarNumeros([new NumeroSorteo(150)], Ahora);
        Assert.Equal(150, sorteo.UltimoNumero);
        sorteo.CambiarTalonario(null, Ahora);
        Assert.Equal(((int?)null, 150), (sorteo.NumerosHasta, sorteo.UltimoNumero));

        Assert.Throws<ReglaDeNegocioException>(() => sorteo.CambiarTalonario(0, Ahora));
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.CambiarTalonario(Sorteo.NumeroMaximo + 1, Ahora));
        sorteo.Cancelar("No sale adelante", Ahora);
        Assert.Throws<ReglaDeNegocioException>(() => sorteo.CambiarTalonario(50, Ahora));
    }

    [Fact]
    public void El_talonario_solo_se_puede_reducir_hasta_la_papeleta_ocupada_mas_alta()
    {
        var sorteo = Sorteo.Crear(Datos(), Ahora);
        sorteo.AgregarNumeros([new NumeroSorteo(99, "María")], Ahora);
        sorteo.CambiarTalonario(100, Ahora);
        var error = Assert.Throws<ReglaDeNegocioException>(() => sorteo.CambiarTalonario(95, Ahora));
        Assert.Equal("hasta", error.Campo);
        Assert.Contains("La papeleta 99 está ocupada", error.Message);
        Assert.Equal((100, 100), (sorteo.NumerosHasta, sorteo.UltimoNumero));

        sorteo.CambiarTalonario(101, Ahora);
        Assert.Equal(101, sorteo.UltimoNumero);
        sorteo.CambiarTalonario(100, Ahora);
        Assert.Equal(100, sorteo.UltimoNumero);
        Assert.Equal(99, Assert.Single(sorteo.Participantes).Numero);

        sorteo.CambiarTalonario(99, Ahora);
        Assert.Equal(99, sorteo.UltimoNumero);
    }

    [Fact]
    public void Un_producto_de_sorteo_lleva_nombre_y_descripcion_en_los_dos_idiomas_y_se_elimina_sin_borrarse()
    {
        var cena = ProductoSorteo.Crear(new FichaProductoSorteo(" Cena para dos ", "Dinner for two", "En Casa Ramón", "At Casa Ramón"), Ahora);
        var sinIngles = Assert.Throws<ReglaDeNegocioException>(() => ProductoSorteo.Crear(new FichaProductoSorteo("Entradas", " ", null, null), Ahora));
        var sinDescripcionEn = Assert.Throws<ReglaDeNegocioException>(() => ProductoSorteo.Crear(new FichaProductoSorteo("Entradas", "Tickets", "Para el teatro", null), Ahora));

        Assert.Equal(("Cena para dos", "Dinner for two", "At Casa Ramón", true), (cena.Nombre, cena.NombreEnIdioma(true), cena.DescripcionEnIdioma(true), cena.Activo));
        Assert.Equal(("NombreEn", "DescripcionEn"), (sinIngles.Campo, sinDescripcionEn.Campo));
        Assert.Equal((TipoPremio.ProductoSorteo, "Cena para dos", "En Casa Ramón"), (DatosPremio.De(cena).Tipo, DatosPremio.De(cena).Nombre, DatosPremio.De(cena).Descripcion));

        cena.Eliminar(Ahora);
        Assert.Equal((false, (DateTime?)Ahora), (cena.Activo, cena.EliminadoEn));
        Assert.Throws<ReglaDeNegocioException>(() => cena.Eliminar(Ahora));
        cena.Recuperar(Ahora.AddDays(1));
        Assert.Equal((true, (DateTime?)null), (cena.Activo, cena.EliminadoEn));
    }

    [Fact]
    public void Un_coste_reciente_pasa_a_ser_el_del_producto_y_uno_pasado_solo_completa_el_historial()
    {
        var producto = Producto.Crear(ProductoTests.Ficha(coste: 100m), ProductoTests.Categoria(), Ahora);

        var febrero = producto.RegistrarCoste(120m, new DateOnly(2026, 2, 1), " Proveedor nuevo ", new DateOnly(2026, 1, 1), Ahora, 3);
        var enero = producto.RegistrarCoste(95m, new DateOnly(2026, 1, 15), null, new DateOnly(2026, 2, 1), Ahora, 3);
        var futuro = Assert.Throws<ReglaDeNegocioException>(() => producto.RegistrarCoste(1m, Hoy.AddDays(1), null, null, Ahora, null));
        var negativo = Assert.Throws<ReglaDeNegocioException>(() => producto.RegistrarCoste(-1m, Hoy, null, null, Ahora, null));

        Assert.Equal(120m, producto.PrecioCoste);
        Assert.Equal((120m, new DateOnly(2026, 2, 1), "Proveedor nuevo", (int?)3), (febrero.Coste, febrero.Desde, febrero.Nota, febrero.AdministradorId));
        Assert.Equal(95m, enero.Coste);
        Assert.Equal(("Desde", "Coste"), (futuro.Campo, negativo.Campo));
    }

    [Fact]
    public void La_ficha_solo_anota_el_coste_cuando_cambia()
    {
        var producto = Producto.Crear(ProductoTests.Ficha(coste: 7.50m), ProductoTests.Categoria(), Ahora);

        var alta = producto.CosteDeLaFicha(null, "Al dar de alta", Ahora, null);
        var igual = producto.CosteDeLaFicha(7.50m, null, Ahora, null);
        producto.Editar(ProductoTests.Ficha(coste: null), ProductoTests.Categoria(), Ahora);
        var quitado = producto.CosteDeLaFicha(7.50m, null, Ahora, null);

        Assert.Equal((7.50m, Hoy, "Al dar de alta"), (alta!.Coste, alta.Desde, alta.Nota));
        Assert.Null(igual);
        Assert.Null(quitado);
    }
}
