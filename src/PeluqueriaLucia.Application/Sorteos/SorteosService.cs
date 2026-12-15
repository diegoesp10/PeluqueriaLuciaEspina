using System.Globalization;
using System.Text.RegularExpressions;
using Comunicaciones.Correo;
using Comunicaciones.WhatsApp;
using PeluqueriaLucia.Application.Abstracciones;
using PeluqueriaLucia.Application.Agenda;
using PeluqueriaLucia.Application.Comun;
using PeluqueriaLucia.Domain.Agenda;
using PeluqueriaLucia.Domain.Clientes;
using PeluqueriaLucia.Domain.Comun;
using PeluqueriaLucia.Domain.Sorteos;

namespace PeluqueriaLucia.Application.Sorteos;

/// <summary>Sorteos guardados. El sorteo se carga con sus premios, sus participantes (y sus fichas), sus extracciones y sus anuncios.</summary>
public interface ISorteoRepositorio
{
    Task<Sorteo?> ObtenerAsync(int id, CancellationToken ct = default);
    Task<Sorteo?> ObtenerParaTableroAsync(int id, CancellationToken ct = default);
    Task<Sorteo?> ObtenerConParticipantesAsync(int id, CancellationToken ct = default);
    /// <summary>Carga el sorteo y la papeleta ocupada más alta para cambiar el límite del talonario.</summary>
    Task<Sorteo?> ObtenerParaTalonarioAsync(int id, CancellationToken ct = default);

    /// <summary>Los abiertos (por fecha del sorteo) o el historial: realizados y cancelados, lo último primero.</summary>
    Task<IReadOnlyList<Sorteo>> ListarAsync(bool historial, CancellationToken ct = default);

    /// <summary>Los sorteos abiertos que tienen ese producto de sorteo como premio (para ponerlos al día si cambia).</summary>
    Task<IReadOnlyList<Sorteo>> AbiertosConProductoSorteoAsync(int productoSorteoId, CancellationToken ct = default);

    /// <summary>Anuncios que la web enseña ese día, de sorteos no cancelados, por fecha del sorteo.</summary>
    Task<IReadOnlyList<AnuncioPublico>> AnunciosVisiblesAsync(DateOnly dia, CancellationToken ct = default);

    Task<TableroSorteoPublico?> TableroAnunciadoAsync(int anuncioId, DateOnly dia, int pagina, CancellationToken ct = default);
    Task<Sorteo?> ObtenerConFotosAsync(int id, CancellationToken ct);
    Task<IReadOnlyList<Guid>> FotosAsync(int id, CancellationToken ct);
    Task<bool> TieneFotoAsync(int id, Guid fotoId, CancellationToken ct);
    Task<bool> FotoAnunciadaAsync(int anuncioId, Guid fotoId, DateOnly dia, CancellationToken ct);

    Task<IReadOnlyList<Cliente>> ClientesAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>Clientes con alguna visita entre esas fechas (incluidas).</summary>
    Task<IReadOnlyList<Cliente>> ClientesConVisitasAsync(DateOnly desde, DateOnly hasta, CancellationToken ct = default);

    void Agregar(Sorteo sorteo);

    void Eliminar(Sorteo sorteo);
}

/// <summary>Números al azar para sortear. La implementación usa un generador criptográfico: nadie puede predecir al ganador.</summary>
public interface IAzar
{
    /// <summary>Un número entre 0 y <paramref name="maximo"/> (sin incluirlo), todos con la misma probabilidad.</summary>
    int Siguiente(int maximo);
}

/// <summary>Un premio tal como lo enseña la web.</summary>
public sealed record PremioPublico(TipoPremio Tipo, string Nombre, string? NombreEn, string? Descripcion, string? DescripcionEn, int Cantidad)
{
    public string NombreEnIdioma(bool ingles) => ingles && NombreEn is { Length: > 0 } ? NombreEn : Nombre;

    public string? DescripcionEnIdioma(bool ingles) => ingles && DescripcionEn is { Length: > 0 } ? DescripcionEn : Descripcion;

    /// <summary>«2 × Champú» o «Champú».</summary>
    public string TextoEnIdioma(bool ingles) => Cantidad > 1 ? $"{Cantidad} × {NombreEnIdioma(ingles)}" : NombreEnIdioma(ingles);
}

/// <summary>Un anuncio de sorteo tal como lo enseña la web (sin datos de los participantes ni del ganador).</summary>
public sealed record AnuncioPublico(int AnuncioId, int SorteoId, string Titulo, string? TituloEn, string? Descripcion, string? DescripcionEn,
    string? ComoParticipar, string? ComoParticiparEn, IReadOnlyList<PremioPublico> Premios, DateTime FechaSorteo, bool Realizado, string Texto,
    string? TextoEn, DateOnly Hasta, Guid? FotoPortada = null)
{
    public string TituloEnIdioma(bool ingles) => ingles && TituloEn is { Length: > 0 } ? TituloEn : Titulo;

    public string? DescripcionEnIdioma(bool ingles) => ingles && DescripcionEn is { Length: > 0 } ? DescripcionEn : Descripcion;

    /// <summary>Los pasos para participar; null si el salón no los ha escrito.</summary>
    public string? ComoParticiparEnIdioma(bool ingles) => ingles && ComoParticiparEn is { Length: > 0 } ? ComoParticiparEn : ComoParticipar;

    /// <summary>La web ofrece «Cómo participar»: el salón lo ha explicado y aún no se ha sorteado.</summary>
    public bool ExplicaComoParticipar => !Realizado && ComoParticipar is { Length: > 0 };

    /// <summary>«Corte, 2 × Champú y Cena para dos»; vacío si el sorteo aún no tiene premios.</summary>
    public string PremiosEnIdioma(bool ingles) => PremioSorteo.Unir(Premios.Select(p => p.TextoEnIdioma(ingles)), ingles);

    /// <summary>El primer premio del lote («2 × Champú»), para los resúmenes; null si aún no tiene premios.</summary>
    public string? PremioPrincipalEnIdioma(bool ingles) => Premios.Count > 0 ? Premios[0].TextoEnIdioma(ingles) : null;

    /// <summary>Cuántos premios hay además del principal.</summary>
    public int OtrosPremios => Math.Max(0, Premios.Count - 1);

    public string TextoEnIdioma(bool ingles) => ingles && TextoEn is { Length: > 0 } ? TextoEn : Texto;
}

/// <summary>Disponibilidad pública de un sorteo anunciado, sin nombres, contactos ni datos de la extracción.</summary>
public sealed record TableroSorteoPublico(int AnuncioId, int SorteoId, string Titulo, string? TituloEn, string Texto, string? TextoEn,
    string? Descripcion, string? DescripcionEn, string? ComoParticipar, string? ComoParticiparEn, DateTime FechaSorteo, bool Realizado, bool DosCifras, int? NumerosHasta, int UltimaOcupada,
    int Ocupadas, int PersonasConFicha, int PapeletasSinFicha, int Pagina, IReadOnlyList<int> NumerosOcupados, IReadOnlyList<Guid> Fotos)
{
    public const int PapeletasPorPagina = 100;
    public const int PaginasMaximas = (Sorteo.NumeroMaximo + PapeletasPorPagina - 1) / PapeletasPorPagina;

    public int Ultimo => DosCifras ? Sorteo.UltimoDeDosCifras : Math.Max(NumerosHasta ?? 0, UltimaOcupada);
    public int Total => Ultimo + (DosCifras ? 1 : 0);
    public int Libres => Total - Ocupadas;
    public int Paginas => Math.Max(1, (Total + PapeletasPorPagina - 1) / PapeletasPorPagina);
    public int Desde => (Pagina - 1) * PapeletasPorPagina + (DosCifras ? 0 : 1);
    public int Hasta => Math.Min(Ultimo, Desde + PapeletasPorPagina - 1);
    public string NumeroEnPantalla(int numero) => Sorteo.FormatearNumero(numero, DosCifras);
}

/// <summary>El premio elegido en el formulario: un servicio, un producto de la tienda o un producto de sorteo, por su número.</summary>
public sealed record PremioElegido(TipoPremio Tipo, int Id);

/// <summary>Cómo avisar al ganador: los canales que tiene su ficha y el texto que se propone.</summary>
/// <param name="SinFicha">Ganó un número metido a mano, sin ficha de cliente: se le avisa por otro lado.</param>
public sealed record AvisoGanador(string Texto, string? Correo, string? WhatsApp, bool SinFicha = false);

public sealed class SorteosService(
    ISorteoRepositorio sorteos,
    IServicioRepositorio servicios,
    IProductoRepositorio productos,
    IProductoSorteoRepositorio productosSorteo,
    IUnidadDeTrabajo unidadDeTrabajo,
    IAzar azar,
    IEnviadorCorreo correo,
    IWhatsAppManual whatsApp,
    IFotosSorteos fotos,
    TimeProvider reloj,
    IDatosSalon? salon = null)
{
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-ES");

    /// <summary>Hora del salón, aunque el servidor esté en otra zona.</summary>
    private DateTime Ahora => TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), AgendaService.Zona).DateTime;

    public DateOnly Hoy => DateOnly.FromDateTime(Ahora);

    public bool CorreoConfigurado => correo.Configurado;

    public Task<IReadOnlyList<Sorteo>> ListarAsync(bool historial, CancellationToken ct = default) => sorteos.ListarAsync(historial, ct);

    public Task<Sorteo?> ObtenerAsync(int id, CancellationToken ct = default) => sorteos.ObtenerAsync(id, ct);

    public Task<Sorteo?> ObtenerParaTableroAsync(int id, CancellationToken ct = default) => sorteos.ObtenerParaTableroAsync(id, ct);

    /// <summary>Lo que la web enseña hoy.</summary>
    public Task<IReadOnlyList<AnuncioPublico>> AnunciosVisiblesAsync(CancellationToken ct = default) => sorteos.AnunciosVisiblesAsync(Hoy, ct);

    public Task<TableroSorteoPublico?> TableroAnunciadoAsync(int anuncioId, int pagina, CancellationToken ct = default) =>
        anuncioId < 1 || pagina is < 1 or > TableroSorteoPublico.PaginasMaximas
            ? Task.FromResult<TableroSorteoPublico?>(null)
            : sorteos.TableroAnunciadoAsync(anuncioId, Hoy, pagina, ct);

    public Task<IReadOnlyList<Guid>> FotosAsync(int id, CancellationToken ct) => sorteos.FotosAsync(id, ct);

    public async Task<string?> RutaFotoAsync(int sorteoId, Guid fotoId, CancellationToken ct) =>
        await sorteos.TieneFotoAsync(sorteoId, fotoId, ct) ? fotos.RutaFisica(fotoId) : null;

    public async Task<string?> RutaFotoAnunciadaAsync(int anuncioId, Guid fotoId, CancellationToken ct) =>
        await sorteos.FotoAnunciadaAsync(anuncioId, fotoId, Hoy, ct) ? fotos.RutaFisica(fotoId) : null;

    public async Task<Resultado> AgregarFotosAsync(int id, IReadOnlyList<ArchivoImagen> archivos, CancellationToken ct)
    {
        var sorteo = await sorteos.ObtenerConFotosAsync(id, ct);
        if (sorteo is null)
            return Error.NoEncontrado("El sorteo");
        if (archivos.Any(a => a.Tamano > IFotosSorteos.TamanoMaximo))
            return new Error("Cada foto puede pesar hasta 5 MB.", "Fotos");

        return await Resultado.ProtegerAsync(async () =>
        {
            sorteo.ComprobarCabidaFotos(archivos.Count);
            var guardadas = new List<Guid>();
            var confirmado = false;
            try
            {
                foreach (var archivo in archivos)
                {
                    var subida = await fotos.GuardarAsync(archivo.Contenido, ct);
                    if (subida.Error is { } error)
                        throw new ReglaDeNegocioException(error.Mensaje, error.Campo);
                    guardadas.Add(subida.Valor);
                }
                sorteo.AgregarFotos(guardadas, Ahora);
                await unidadDeTrabajo.GuardarCambiosAsync(ct);
                confirmado = true;
            }
            finally
            {
                if (!confirmado)
                    guardadas.ForEach(fotos.Eliminar);
            }
        });
    }

    public async Task<Resultado> QuitarFotoAsync(int id, Guid fotoId, CancellationToken ct)
    {
        var sorteo = await sorteos.ObtenerConFotosAsync(id, ct);
        if (sorteo is null)
            return Error.NoEncontrado("El sorteo");
        return await Resultado.ProtegerAsync(async () =>
        {
            sorteo.QuitarFoto(fotoId, Ahora);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            fotos.Eliminar(fotoId);
        });
    }

    /// <summary>Crea el sorteo con sus datos; los premios y los participantes se añaden después.</summary>
    public Task<Resultado<int>> CrearAsync(DatosSorteo datos, CancellationToken ct = default) =>
        Resultado.ProtegerAsync<int>(async () =>
        {
            var sorteo = Sorteo.Crear(datos, Ahora);
            sorteos.Agregar(sorteo);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(sorteo.Id);
        });

    public Task<Resultado> EditarAsync(int id, DatosSorteo datos, CancellationToken ct = default) =>
        CambiarAsync(id, s => s.Editar(datos, Ahora), ct);

    /// <summary>Añade un premio al lote (si ya estaba, suma la cantidad).</summary>
    public Task<Resultado> AgregarPremioAsync(int id, PremioElegido? premio, int cantidad, CancellationToken ct = default) =>
        CambiarAsync(id, async s => s.AgregarPremio(await PremioAsync(premio, ct), cantidad, Ahora), ct);

    public Task<Resultado> QuitarPremioAsync(int id, int premioId, CancellationToken ct = default) =>
        CambiarAsync(id, s => s.QuitarPremio(premioId, Ahora), ct);

    /// <summary>
    /// Añade un cliente elegido con el buscador, con el número que se indique o con el siguiente libre. Devuelve false si ya
    /// participaba.
    /// </summary>
    public async Task<Resultado<bool>> AgregarClienteAsync(int id, int? clienteId, int? numero, CancellationToken ct = default)
    {
        var cliente = clienteId is { } elegido ? (await sorteos.ClientesAsync([elegido], ct)).FirstOrDefault() : null;
        if (cliente is null)
            return new Error("Elige un cliente de la lista.", "ClienteId");
        var sorteo = await sorteos.ObtenerAsync(id, ct);
        if (sorteo is null)
            return Error.NoEncontrado("El sorteo");
        return await Resultado.ProtegerAsync<bool>(async () =>
        {
            var nuevo = sorteo.AgregarCliente(cliente, numero, Ahora);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(nuevo);
        });
    }

    /// <summary>
    /// Mete números escritos a mano («1-50», «51 María»…), sin ficha de cliente. Devuelve cuántos han entrado y cuáles ya
    /// estaban.
    /// </summary>
    public Task<Resultado<NumerosAgregados>> AgregarNumerosAsync(int id, string? texto, CancellationToken ct = default) =>
        AgregarNumerosAsync(id, s => LectorNumerosSorteo.Leer(texto, s.DosCifras), ct);

    public Task<Resultado<NumerosAgregados>> ApuntarNumeroAsync(int id, int numero, string? nombre, CancellationToken ct = default) =>
        AgregarNumerosAsync(id, _ => [new NumeroSorteo(numero, nombre)], ct);

    private async Task<Resultado<NumerosAgregados>> AgregarNumerosAsync(int id, Func<Sorteo, IReadOnlyList<NumeroSorteo>> numeros, CancellationToken ct)
    {
        var sorteo = await sorteos.ObtenerConParticipantesAsync(id, ct);
        if (sorteo is null)
            return Error.NoEncontrado("El sorteo");
        return await Resultado.ProtegerAsync<NumerosAgregados>(async () =>
        {
            var agregados = sorteo.AgregarNumeros(numeros(sorteo), Ahora);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(agregados);
        });
    }

    /// <summary>Cambia el número de un participante y, si es un número sin ficha, el nombre de quien lo tiene.</summary>
    public Task<Resultado> CambiarNumeroAsync(int id, int numero, int? nuevo, string? nombre, CancellationToken ct = default) =>
        nuevo is null
            ? Task.FromResult<Resultado>(new Error("Escribe el número nuevo.", "Numero"))
            : CambiarAsync(id, s => s.CambiarNumero(numero, nuevo.Value, nombre, Ahora), ct);

    /// <summary>Añade clientes elegidos uno a uno. Devuelve cuántos son nuevos en el sorteo.</summary>
    public async Task<Resultado<int>> AgregarParticipantesAsync(int id, IReadOnlyCollection<int> clienteIds, CancellationToken ct = default)
    {
        var clientes = clienteIds.Count == 0 ? [] : await sorteos.ClientesAsync(clienteIds.Distinct().ToList(), ct);
        if (clientes.Count == 0)
            return new Error("Elige un cliente de la lista.", "ClienteId");
        return await AgregarAsync(id, clientes, ct);
    }

    /// <summary>Añade a todos los clientes que vinieron entre esas fechas. Devuelve cuántos son nuevos en el sorteo.</summary>
    public async Task<Resultado<int>> AgregarClientesConVisitasAsync(int id, DateOnly desde, DateOnly hasta, CancellationToken ct = default)
    {
        if (hasta < desde)
            return new Error("La fecha de fin tiene que ser posterior a la de inicio.", "HastaVisitas");
        var clientes = await sorteos.ClientesConVisitasAsync(desde, hasta, ct);
        if (clientes.Count == 0)
            return new Error($"No hubo visitas con cliente entre el {desde:dd/MM/yyyy} y el {hasta:dd/MM/yyyy}.", "DesdeVisitas");
        return await AgregarAsync(id, clientes, ct);
    }

    public Task<Resultado> QuitarParticipanteAsync(int id, int numero, CancellationToken ct = default) =>
        CambiarAsync(id, s => s.QuitarParticipante(numero, Ahora), ct);

    /// <summary>
    /// Sortea al azar entre los participantes. Si otra pestaña sortea a la vez, el guardado falla por concurrencia y no se
    /// guarda nada (quien llama lo avisa).
    /// </summary>
    public Task<Resultado> SortearAsync(int id, int? administradorId, CancellationToken ct = default) =>
        CambiarAsync(id, s => s.Sortear(azar.Siguiente, Ahora, administradorId), ct);

    public Task<Resultado> RepetirAsync(int id, string? motivo, int? administradorId, CancellationToken ct = default) =>
        CambiarAsync(id, s => s.Repetir(azar.Siguiente, motivo, Ahora, administradorId), ct);

    /// <summary>El salón elige al ganador por su número (por ejemplo, el que ha salido en un sorteo hecho en otro sitio).</summary>
    public Task<Resultado> ElegirGanadorAsync(int id, int numero, string? motivo, int? administradorId, CancellationToken ct = default) =>
        CambiarAsync(id, s => s.ElegirGanador(numero, motivo, Ahora, administradorId), ct);

    /// <summary>Anota que el ganador ya tiene su premio: desde entonces no se puede cambiar el ganador.</summary>
    public Task<Resultado> MarcarEntregadoAsync(int id, CancellationToken ct = default) =>
        CambiarAsync(id, s => s.MarcarEntregado(Ahora), ct);

    public Task<Resultado> CancelarAsync(int id, string? motivo, CancellationToken ct = default) =>
        CambiarAsync(id, s => s.Cancelar(motivo, Ahora), ct);

    public async Task<Resultado> EliminarAsync(int id, CancellationToken ct = default)
    {
        var sorteo = await sorteos.ObtenerAsync(id, ct);
        if (sorteo is null)
            return Error.NoEncontrado("El sorteo");
        return await Resultado.ProtegerAsync(async () =>
        {
            sorteo.ComprobarQueSePuedeEliminar();
            var fotosBorradas = await sorteos.FotosAsync(id, ct);
            sorteos.Eliminar(sorteo);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            foreach (var foto in fotosBorradas)
                fotos.Eliminar(foto);
        });
    }

    public Task<Resultado> AnunciarAsync(int id, string? texto, string? textoEn, DateOnly? desde, DateOnly? hasta, CancellationToken ct = default) =>
        desde is null || hasta is null
            ? Task.FromResult<Resultado>(new Error("Indica entre qué fechas se ve el anuncio en la web.", desde is null ? "DesdeAnuncio" : "HastaAnuncio"))
            : CambiarAsync(id, s => s.Anunciar(texto, textoEn, desde.Value, hasta.Value, Ahora), ct);

    public Task<Resultado> QuitarAnuncioAsync(int id, int anuncioId, CancellationToken ct = default) =>
        CambiarAsync(id, s => s.QuitarAnuncio(anuncioId, Ahora), ct);

    public Task<Resultado> CambiarAnuncioAsync(int id, int anuncioId, string? texto, string? textoEn, DateOnly? desde, DateOnly? hasta,
        CancellationToken ct = default) =>
        desde is null || hasta is null
            ? Task.FromResult<Resultado>(new Error("Indica entre qué fechas se ve el anuncio en la web.", desde is null ? "DesdeAnuncio" : "HastaAnuncio"))
            : CambiarAsync(id, s => s.CambiarAnuncio(anuncioId, texto, textoEn, desde.Value, hasta.Value, Ahora), ct);

    /// <summary>Deja de enseñar el anuncio en la web desde hoy (queda en el historial si ya se veía).</summary>
    public Task<Resultado> TerminarAnuncioAsync(int id, int anuncioId, CancellationToken ct = default) =>
        CambiarAsync(id, s => s.TerminarAnuncio(anuncioId, Ahora), ct);

    /// <summary>Hasta qué número llega el talonario, para el tablero (null: hasta el más alto que haya).</summary>
    public async Task<Resultado> CambiarTalonarioAsync(int id, int? hasta, CancellationToken ct = default)
    {
        var sorteo = await sorteos.ObtenerParaTalonarioAsync(id, ct);
        if (sorteo is null)
            return Error.NoEncontrado("El sorteo");
        return await Resultado.ProtegerAsync(async () =>
        {
            sorteo.CambiarTalonario(hasta, Ahora);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
        });
    }

    /// <summary>El texto que se propone para avisar al ganador y por dónde se le puede avisar. Null si aún no hay ganador.</summary>
    public async Task<AvisoGanador?> AvisoAsync(Sorteo sorteo, CancellationToken ct = default)
    {
        if (sorteo.Ganador is not { } ganador)
            return null;
        var participante = sorteo.Participantes.FirstOrDefault(ganador.Es);
        var ficha = participante?.Cliente;
        var sinFicha = ganador.ClienteId is null && participante is not null;
        var datos = salon is null ? null : await salon.ObtenerAsync(ct);
        var nombreSalon = datos?.Nombre is { Length: > 0 } n ? n : "la peluquería";
        var llamar = datos is { Telefonos.Count: > 0 } ? $" Llámanos al {datos.TelefonosEnTexto} para acordar cuándo te viene bien." : " Pásate por el salón cuando te venga bien.";
        var nombre = ficha?.Nombre ?? (sinFicha ? participante!.Nombre : ganador.Ganador);
        var saludo = nombre is { Length: > 0 }
            ? $"¡Enhorabuena, {nombre}! Has ganado"
            : $"¡Enhorabuena! El número {(ganador.Numero is { } numero ? sorteo.NumeroEnPantalla(numero) : "")} ha ganado";
        var texto = $"{saludo} {Premios(sorteo)} en el sorteo «{sorteo.Titulo}» de {nombreSalon}.{llamar} ¡Te esperamos!";
        return new AvisoGanador(texto, AgendaService.NormalizarCorreo(ficha?.Email), TelefonoWhatsApp(ficha?.Telefono), sinFicha);
    }

    /// <summary>Envía el aviso al ganador por correo, con la imagen del salón, y lo anota.</summary>
    public async Task<Resultado> AvisarPorCorreoAsync(int id, string? texto, CancellationToken ct = default)
    {
        if (!correo.Configurado)
            return new Error("El correo no está configurado todavía. Revisa la configuración SMTP del servidor.");
        var sorteo = await sorteos.ObtenerAsync(id, ct);
        if (sorteo is null)
            return Error.NoEncontrado("El sorteo");
        if (await AvisoAsync(sorteo, ct) is not { } aviso)
            return new Error("Aún no hay ganador al que avisar.");
        if (aviso.SinFicha)
            return new Error("Ha ganado un número sin ficha de cliente: copia el mensaje y avísale por tu cuenta.");
        if (aviso.Correo is not { } destinatario)
            return new Error("La ficha del ganador no tiene un correo válido. Avísale por WhatsApp o corrige su ficha.");
        if (TextoValido(texto) is not { } mensaje)
            return new Error("Escribe el mensaje para el ganador (entre 10 y 2000 caracteres).", "TextoAviso");

        var datos = salon is null ? null : await salon.ObtenerAsync(ct);
        var envio = await correo.EnviarAsync(PlantillaCorreoCita.ComponerPremio(destinatario, mensaje, Premios(sorteo), datos), ct);
        if (envio == ResultadoEnvio.Rechazado)
            return new Error("El servidor de correo ha rechazado el envío. Revisa la dirección o la configuración SMTP y vuelve a intentarlo.");
        // Incierto: puede que haya salido; se anota igual para no mandarlo dos veces sin querer
        sorteo.MarcarAvisado(CanalConfirmacion.Correo, Ahora);
        await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return envio == ResultadoEnvio.Aceptado ? Resultado.Ok()
            : new Error("No se sabe si el correo llegó a salir. Se ha anotado como avisado: compruébalo antes de volver a enviarlo.");
    }

    /// <summary>
    /// Prepara el mensaje de WhatsApp para el ganador (el enlace abre WhatsApp con el texto; lo envía quien lo abre) y anota
    /// que se le ha avisado por ahí.
    /// </summary>
    public async Task<Resultado<Uri>> AvisarPorWhatsAppAsync(int id, string? texto, CancellationToken ct = default)
    {
        var sorteo = await sorteos.ObtenerAsync(id, ct);
        if (sorteo is null)
            return Error.NoEncontrado("El sorteo");
        if (await AvisoAsync(sorteo, ct) is not { } aviso)
            return new Error("Aún no hay ganador al que avisar.");
        if (aviso.SinFicha)
            return new Error("Ha ganado un número sin ficha de cliente: copia el mensaje y avísale por tu cuenta.");
        if (aviso.WhatsApp is not { } telefono)
            return new Error("La ficha del ganador no tiene un móvil válido para WhatsApp. Avísale por correo o corrige su ficha.");
        if (TextoValido(texto) is not { } mensaje)
            return new Error("Escribe el mensaje para el ganador (entre 10 y 2000 caracteres).", "TextoAviso");

        var enlace = whatsApp.Preparar(telefono, mensaje);
        sorteo.MarcarAvisado(CanalConfirmacion.WhatsApp, Ahora);
        await unidadDeTrabajo.GuardarCambiosAsync(ct);
        return Resultado.Ok(enlace);
    }

    /// <summary>Texto para el historial: «Al azar entre 12» o «Elegido por el salón».</summary>
    public static string Como(ExtraccionSorteo e) => e.Forma == FormaGanador.AlAzar
        ? $"Al azar entre {e.Participantes} {(e.Participantes == 1 ? "participante" : "participantes")}"
        : "Elegido por el salón";

    /// <summary>«15 de noviembre de 2026 a las 18:00».</summary>
    public static string Cuando(DateTime fecha) => fecha.ToString("d 'de' MMMM 'de' yyyy 'a las' HH:mm", Es);

    /// <summary>Los premios para el aviso al ganador: «Corte y 2 × Champú» o, si no hay (sorteos antiguos), «el premio».</summary>
    private static string Premios(Sorteo sorteo) => sorteo.PremiosEnTexto() is { Length: > 0 } premios ? premios : "el premio";

    private async Task<Resultado<int>> AgregarAsync(int id, IReadOnlyList<Cliente> clientes, CancellationToken ct)
    {
        var sorteo = await sorteos.ObtenerAsync(id, ct);
        if (sorteo is null)
            return Error.NoEncontrado("El sorteo");
        return await Resultado.ProtegerAsync<int>(async () =>
        {
            var nuevos = sorteo.AgregarParticipantes(clientes, Ahora);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
            return Resultado.Ok(nuevos);
        });
    }

    /// <summary>Carga el sorteo, aplica el cambio y lo guarda; las reglas incumplidas vuelven como error.</summary>
    private async Task<Resultado> CambiarAsync(int id, Func<Sorteo, Task> cambio, CancellationToken ct)
    {
        var sorteo = await sorteos.ObtenerAsync(id, ct);
        if (sorteo is null)
            return Error.NoEncontrado("El sorteo");
        return await Resultado.ProtegerAsync(async () =>
        {
            await cambio(sorteo);
            await unidadDeTrabajo.GuardarCambiosAsync(ct);
        });
    }

    private Task<Resultado> CambiarAsync(int id, Action<Sorteo> cambio, CancellationToken ct) =>
        CambiarAsync(id, s =>
        {
            cambio(s);
            return Task.CompletedTask;
        }, ct);

    private async Task<DatosPremio> PremioAsync(PremioElegido? premio, CancellationToken ct)
    {
        switch (premio?.Tipo)
        {
            case TipoPremio.Servicio when await servicios.ObtenerAsync(premio.Id, ct) is { } servicio:
                if (!servicio.Activo)
                    throw new ReglaDeNegocioException($"«{servicio.Nombre}» está archivado: elige otro premio.", "Premio");
                return DatosPremio.De(servicio);
            case TipoPremio.Producto when await productos.ObtenerAsync(premio.Id, ct) is { } producto:
                if (!producto.Activo)
                    throw new ReglaDeNegocioException($"«{producto.Nombre}» está archivado: elige otro premio.", "Premio");
                return DatosPremio.De(producto);
            case TipoPremio.ProductoSorteo when await productosSorteo.ObtenerAsync(premio.Id, ct) is { } productoSorteo:
                if (!productoSorteo.Activo)
                    throw new ReglaDeNegocioException($"«{productoSorteo.Nombre}» está eliminado: recupéralo en Productos de sorteo o elige otro premio.", "Premio");
                return DatosPremio.De(productoSorteo);
            default:
                throw new ReglaDeNegocioException("Elige el premio: un servicio del catálogo, un producto de la tienda o un producto de sorteo.", "Premio");
        }
    }

    private static string? TextoValido(string? texto) =>
        texto?.Trim() is { Length: >= 10 and <= ComunicacionesCitas.LongitudTexto } limpio ? limpio : null;

    /// <summary>Móvil en formato internacional (+34…), el que necesita WhatsApp; null si no lo es.</summary>
    private static string? TelefonoWhatsApp(string? telefono)
    {
        if (string.IsNullOrWhiteSpace(telefono))
            return null;
        var limpio = Regex.Replace(telefono, "[ ()-]", "");
        return AgendaService.NormalizarTelefono(limpio) ?? (Regex.IsMatch(limpio, @"^\+[1-9][0-9]{6,14}$") ? limpio : null);
    }
}
