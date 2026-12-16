namespace PeluqueriaLucia.Web.Infraestructura.Impresion;

/// <summary>El navegador del panel envía el ticket por WebUSB, que necesita el driver de la impresora sustituido por WinUSB (Zadig).</summary>
public sealed class ImpresoraTickets
{
    public const string Seccion = "ImpresoraTickets";

    /// <summary>Hexadecimal («0x0FE6»). Vacío: sin impresora térmica.</summary>
    public string Vid { get; set; } = string.Empty;

    /// <summary>Hexadecimal («0x811E»).</summary>
    public string Pid { get; set; } = string.Empty;

    /// <summary>32 en papel de 58 mm, 48 en 80 mm.</summary>
    public int AnchoCaracteres { get; set; } = 32;

    /// <summary>En puntos, para el logo: 384 en papel de 58 mm, 576 en 80 mm.</summary>
    public int AnchoLogoPuntos { get; set; } = 384;

    /// <summary>En blanco y negro, relativo a wwwroot. Vacío: sin logo.</summary>
    public string Logo { get; set; } = "Img/Icono_bn.png";

    public bool Configurada => IdentificadorUsb(Vid) is not null && IdentificadorUsb(Pid) is not null;

    public int VidNumero => IdentificadorUsb(Vid) ?? 0;

    public int PidNumero => IdentificadorUsb(Pid) ?? 0;

    public static int? IdentificadorUsb(string? valor)
    {
        var texto = (valor ?? string.Empty).Trim();
        if (texto.Length == 0)
            return null;
        if (texto.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            texto = texto[2..];
        return int.TryParse(texto, System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out var numero)
            && numero is > 0 and <= 0xFFFF ? numero : null;
    }
}
