using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Proyecto.Api.Models;
using Proyecto.Api.Services;

namespace Proyecto.Api.Controllers;

/// <summary>
/// Consulta pública (sin sesión) de fecha y estado de un turno. Solo traduce HTTP ↔ TurnoService.
/// Tiene límite de pedidos por IP (política "consulta" en Program.cs) para que no se puedan barrer CUITs.
/// </summary>
[ApiController]
[Route("api/consulta")]
[AllowAnonymous]
[EnableRateLimiting(LimiteConsulta.Politica)]
public class ConsultaController(TurnoService turnos) : ControllerBase
{
    /// <summary>POST (y no GET) para que el CUIT no quede en la URL, el historial ni los logs del servidor.</summary>
    [HttpPost]
    public async Task<ActionResult<ConsultaRespuesta>> Consultar(ConsultaRequest pedido) => Ok(await turnos.Consultar(pedido));
}
