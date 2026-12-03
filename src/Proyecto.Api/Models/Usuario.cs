using Microsoft.AspNetCore.Identity;

namespace Proyecto.Api.Models;

/// <summary>
/// Cuenta de la app. Hereda de IdentityUser, que ya trae Email, hash de contraseña, bloqueo, etc.
/// Acá solo sumamos los datos propios del cliente.
/// </summary>
public class Usuario : IdentityUser
{
    public string Nombre { get; set; } = "";
    public string Apellido { get; set; } = "";

    /// <summary>
    /// 11 dígitos, sin guiones. Único (índice en AppDbContext). Obligatorio para el cliente (lo exige el registro);
    /// null para el admin, que no es cliente. El índice único ignora los null: puede haber varios admins.
    /// </summary>
    public string? Cuit { get; set; }

    public string Telefono { get; set; } = "";
}
