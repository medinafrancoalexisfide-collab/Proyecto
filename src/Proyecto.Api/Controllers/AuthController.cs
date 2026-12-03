using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Proyecto.Api.Models;
using Proyecto.Api.Services;

namespace Proyecto.Api.Controllers;

/// <summary>
/// Registro, login y "quién soy". Solo traduce HTTP ↔ AuthService: las reglas están en el servicio.
/// Los datos mal formados (campos vacíos, contraseña corta) los rechaza [ApiController] con 400 antes de llegar acá.
/// </summary>
[ApiController]
[Route("api/auth")]
public class AuthController(AuthService auth) : ControllerBase
{
    // Registro y login con límite por IP (comparten contador): frena a quien prueba CUITs, emails o contraseñas en masa.
    [EnableRateLimiting(LimitesPorIp.Cuenta)]
    [HttpPost("registro")]
    public async Task<ActionResult<SesionRespuesta>> Registrar(RegistroRequest pedido) =>
        Created("/api/auth/yo", await auth.Registrar(pedido));

    [EnableRateLimiting(LimitesPorIp.Cuenta)]
    [HttpPost("login")]
    public async Task<ActionResult<SesionRespuesta>> Ingresar(LoginRequest pedido) =>
        Ok(await auth.Ingresar(pedido));

    [Authorize]
    [HttpGet("yo")]
    public async Task<ActionResult<UsuarioActualRespuesta>> Yo() =>
        Ok(await auth.ObtenerActual(User.FindFirst("sub")!.Value));
}
