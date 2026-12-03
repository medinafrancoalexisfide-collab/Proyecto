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
        var turno = await turnos.Pedir(ClienteId, pedido);
        return StatusCode(StatusCodes.Status201Created, turno);
    }

    /// <summary>Mis turnos, del más nuevo al más viejo.</summary>
    [HttpGet("mios")]
    public async Task<ActionResult<IReadOnlyList<MiTurnoRespuesta>>> MisTurnos() => Ok(await turnos.MisTurnos(ClienteId));

    /// <summary>Cancela mi turno activo. El código se acepta como se muestra (K7QM-3XPA), sin guion o en minúsculas.</summary>
    [HttpPost("{codigo}/cancelar")]
    public async Task<ActionResult<MiTurnoRespuesta>> Cancelar(string codigo) => Ok(await turnos.Cancelar(ClienteId, codigo));

    /// <summary>El id del cliente sale del token (claim "sub"), nunca de lo que manda el navegador.</summary>
    private string ClienteId => User.FindFirst("sub")!.Value;
}
