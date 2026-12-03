using Microsoft.AspNetCore.Identity;
using Proyecto.Api.Models;

namespace Proyecto.Api.Services;

/// <summary>
/// Crea el primer administrador al arrancar, con el email y la contraseña de configuración (AdminInicial:Email y
/// AdminInicial:Password; en MonsterASP, variables de entorno AdminInicial__Email y AdminInicial__Password).
/// Solo actúa si todavía no hay ningún admin: no crea otro ni cambia contraseñas.
/// La contraseña nunca se escribe en el log.
/// </summary>
public class SemillaAdmin(UserManager<Usuario> usuarios, ILogger<SemillaAdmin> log)
{
    public async Task Sembrar(string? email, string? password)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            log.LogWarning("No hay AdminInicial:Email y AdminInicial:Password configurados: no se crea el admin inicial.");
            return;
        }
        email = email.Trim();

        if (await usuarios.FindByEmailAsync(email) is { } existente)
        {
            if (await usuarios.IsInRoleAsync(existente, Roles.Administrador)) return; // ya creado en un arranque anterior

            // Un admin se crea a propósito: nunca se convierte en admin la cuenta de un cliente.
            log.LogError("El email de AdminInicial ya es de una cuenta que no es administrador: no se la convierte.");
            return;
        }

        if ((await usuarios.GetUsersInRoleAsync(Roles.Administrador)).Count > 0)
        {
            log.LogInformation("Ya hay un administrador: la semilla no crea otro.");
            return;
        }

        var admin = new Usuario { UserName = email, Email = email, Nombre = "Administrador", Cuit = null };
        var creado = await usuarios.CreateAsync(admin, password);
        if (!creado.Succeeded)
        {
            // Solo los códigos de error de Identity (ej. PasswordTooShort), nunca la contraseña.
            log.LogError("No se pudo crear el admin inicial: {Errores}", string.Join(", ", creado.Errors.Select(e => e.Code)));
            return;
        }

        var conRol = await usuarios.AddToRoleAsync(admin, Roles.Administrador);
        if (!conRol.Succeeded)
        {
            await usuarios.DeleteAsync(admin); // una cuenta sin rol no sirve: no la dejamos a medias
            log.LogError("No se pudo asignar el rol Administrador al admin inicial.");
            return;
        }

        log.LogInformation("Admin inicial creado.");
    }
}
