using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Proyecto.Api.Models;

namespace Proyecto.Api.Services;

/// <summary>
/// Reglas de registro e inicio de sesión.
/// UserManager (de Identity) hace de repositorio de usuarios: guarda, busca y verifica contraseñas en la base.
/// </summary>
public class AuthService(UserManager<Usuario> usuarios, SignInManager<Usuario> ingreso, TokenService tokens)
{
    private const string CredencialesIncorrectas = "Email o contraseña incorrectos.";

    public async Task<SesionRespuesta> Registrar(RegistroRequest pedido)
    {
        if (!CuitValidador.EsValido(pedido.Cuit))
            throw new ReglaNegocioException(StatusCodes.Status400BadRequest, "El CUIT no es válido.");

        var cuit = CuitValidador.Normalizar(pedido.Cuit);
        var email = pedido.Email.Trim();

        // Chequeos con mensaje claro. Si dos registros llegan juntos, igual los frenan los índices únicos de la base.
        if (await usuarios.FindByEmailAsync(email) is not null)
            throw EmailRepetido();
        if (await usuarios.Users.AnyAsync(u => u.Cuit == cuit))
            throw CuitRepetido();

        var usuario = new Usuario
        {
            UserName = email,
            Email = email,
            Nombre = pedido.Nombre.Trim(),
            Apellido = pedido.Apellido.Trim(),
            Cuit = cuit,
            Telefono = pedido.Telefono.Trim(),
        };

        IdentityResult creado;
        try
        {
            creado = await usuarios.CreateAsync(usuario, pedido.Password);
        }
        catch (DbUpdateException e) when (e.InnerException?.Message.Contains("IX_AspNetUsers_Cuit") == true)
        {
            throw CuitRepetido(); // otro registro con el mismo CUIT ganó la carrera
        }

        if (!creado.Succeeded)
        {
            if (creado.Errors.Any(e => e.Code is "DuplicateEmail" or "DuplicateUserName"))
                throw EmailRepetido();
            throw new ReglaNegocioException(StatusCodes.Status400BadRequest, "No se pudo crear la cuenta. Revisá los datos.");
        }

        var conRol = await usuarios.AddToRoleAsync(usuario, Roles.Cliente);
        if (!conRol.Succeeded)
        {
            // Una cuenta sin rol no sirve: la borramos para no dejarla a medias.
            await usuarios.DeleteAsync(usuario);
            throw new InvalidOperationException("No se pudo asignar el rol Cliente.");
        }

        return tokens.Crear(usuario, Roles.Cliente);
    }

    public async Task<SesionRespuesta> Ingresar(LoginRequest pedido)
    {
        var usuario = await usuarios.FindByEmailAsync(pedido.Email.Trim());
        // Mismo mensaje si el email no existe o si la contraseña está mal: no le decimos a nadie qué emails tienen cuenta.
        if (usuario is null)
            throw new ReglaNegocioException(StatusCodes.Status401Unauthorized, CredencialesIncorrectas);

        // Verifica la contraseña y cuenta los intentos fallidos (al 5.º bloquea la cuenta 15 minutos).
        var resultado = await ingreso.CheckPasswordSignInAsync(usuario, pedido.Password, lockoutOnFailure: true);

        if (resultado.IsLockedOut)
            throw new ReglaNegocioException(StatusCodes.Status423Locked,
                "Cuenta bloqueada temporalmente por varios intentos fallidos. Probá de nuevo en 15 minutos.");
        if (!resultado.Succeeded)
            throw new ReglaNegocioException(StatusCodes.Status401Unauthorized, CredencialesIncorrectas);

        return tokens.Crear(usuario, await RolDe(usuario));
    }

    public async Task<UsuarioActualRespuesta> ObtenerActual(string usuarioId)
    {
        var usuario = await usuarios.FindByIdAsync(usuarioId)
            ?? throw new ReglaNegocioException(StatusCodes.Status401Unauthorized, "La sesión no es válida.");

        return new UsuarioActualRespuesta(usuario.Nombre, usuario.Apellido, usuario.Email!, await RolDe(usuario));
    }

    private async Task<string> RolDe(Usuario usuario) =>
        (await usuarios.GetRolesAsync(usuario)).FirstOrDefault() ?? Roles.Cliente;

    private static ReglaNegocioException EmailRepetido() =>
        new(StatusCodes.Status409Conflict, "Ya existe una cuenta con ese email.");

    private static ReglaNegocioException CuitRepetido() =>
        new(StatusCodes.Status409Conflict, "Ya existe una cuenta con ese CUIT.");
}
