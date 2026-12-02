using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Proyecto.Api.Models;
using Proyecto.Api.Services;

namespace Proyecto.Api.Controllers;

/// <summary>Turnos del cliente. Solo traduce HTTP ↔ TurnoService. Solo para el rol Cliente.</summary>
[ApiController]
[Route("api/turnos")]
[Authorize(Roles = Roles.Cliente)]
public class TurnosController(TurnoService turnos) : ControllerBase
{
    [HttpGet("disponibilidad")]
    public async Task<ActionResult<DisponibilidadRespuesta>> Disponibilidad() => Ok(await turnos.Disponibilidad());

    [HttpPost]
    public async Task<ActionResult<TurnoPedidoRespuesta>> Pedir(PedirTurnoRequest pedido)
    {
        var turno = await turnos.Pedir(User.FindFirst("sub")!.Value, pedido);
        return StatusCode(StatusCodes.Status201Created, turno);
    }
}
