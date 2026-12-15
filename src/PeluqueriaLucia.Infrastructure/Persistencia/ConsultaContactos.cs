using PeluqueriaLucia.Domain.Clientes;
namespace PeluqueriaLucia.Infrastructure.Persistencia;
internal static class ConsultaContactos
{
    /// <summary>Fichas que comparten el móvil (+34…) o el correo. Sin correo (la web no lo exige), solo por el móvil.</summary>
    public static IQueryable<Cliente> Candidatos(IQueryable<Cliente> clientes, string telefono, string correo)
    {
        var local = telefono[3..]; var email = correo.Trim().ToLowerInvariant(); var conCorreo = email.Length > 0;
        return clientes.Where(x => (conCorreo && x.Email != null && x.Email.Trim().ToLower() == email) ||
            (x.Telefono != null && (x.Telefono.Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "") == telefono ||
            x.Telefono.Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "") == local ||
            x.Telefono.Replace(" ", "").Replace("-", "").Replace("(", "").Replace(")", "") == "0034" + local)));
    }
}
