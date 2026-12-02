using System.ComponentModel.DataAnnotations;

namespace Proyecto.Api.Models;

// DTOs: lo que entra y sale de la API. Nunca se devuelve la entidad Usuario (tiene el hash de la contraseña).
// Las validaciones de formato van acá con atributos; las reglas del negocio (CUIT válido, repetidos) en AuthService.
// En un record posicional los atributos van en el parámetro (ASP.NET Core los toma de ahí).

public record RegistroRequest(
    [Required(ErrorMessage = "El nombre es obligatorio.")]
    [StringLength(100, ErrorMessage = "El nombre puede tener hasta 100 caracteres.")]
    string Nombre,

    [Required(ErrorMessage = "El apellido es obligatorio.")]
    [StringLength(100, ErrorMessage = "El apellido puede tener hasta 100 caracteres.")]
    string Apellido,

    [Required(ErrorMessage = "El CUIT es obligatorio.")]
    string Cuit,

    [Required(ErrorMessage = "El teléfono es obligatorio.")]
    [StringLength(30, ErrorMessage = "El teléfono puede tener hasta 30 caracteres.")]
    string Telefono,

    [Required(ErrorMessage = "El email es obligatorio.")]
    [EmailAddress(ErrorMessage = "El email no es válido.")]
    [StringLength(256, ErrorMessage = "El email es demasiado largo.")]
    string Email,

    [Required(ErrorMessage = "La contraseña es obligatoria.")]
    [StringLength(100, MinimumLength = 8, ErrorMessage = "La contraseña tiene que tener al menos 8 caracteres.")]
    string Password);

public record LoginRequest(
    [Required(ErrorMessage = "El email es obligatorio.")] string Email,
    [Required(ErrorMessage = "La contraseña es obligatoria.")] string Password);

/// <summary>Respuesta de login y registro: el token y lo mínimo para mostrar en pantalla.</summary>
public record SesionRespuesta(string Token, DateTimeOffset Expira, string Nombre, string Rol);

/// <summary>Respuesta de GET /api/auth/yo.</summary>
public record UsuarioActualRespuesta(string Nombre, string Apellido, string Email, string Rol);
