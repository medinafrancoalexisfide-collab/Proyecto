using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Proyecto.Api.Models;
using Proyecto.Api.Services;

namespace Proyecto.Api.Controllers;

/// <summary>Turnos vistos por el admin. Solo traduce HTTP ↔ TurnoService. Solo para el rol Administrador.</summary>
[ApiController]
[Route("api/admin/turnos")]
[Authorize(Roles = Roles.Administrador)]
public class AdminTurnosController(TurnoService turnos) : ControllerBase
{
    /// <summary>?estado=EnEspera | EnPresupuesto | Confirmado | Instalado | Cancelado | Activos | Todos (o nada).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TurnoAdminRespuesta>>> Listar([FromQuery] string? estado) =>
        Ok(await turnos.Listar(estado));

    [HttpPut("{id:int}/estado")]
    public async Task<ActionResult<TurnoAdminRespuesta>> CambiarEstado(int id, CambiarEstadoRequest pedido) =>
        Ok(await turnos.CambiarEstado(id, pedido));
}
