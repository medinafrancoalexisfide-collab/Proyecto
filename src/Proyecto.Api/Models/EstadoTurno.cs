namespace Proyecto.Api.Models;

/// <summary>
/// Estados del turno (ver docs/dominio.md). Se guarda en la base como texto ("EnEspera", ...).
/// Activos: EnEspera, EnPresupuesto, Confirmado. Finales: Instalado, Cancelado.
/// </summary>
public enum EstadoTurno
{
    EnEspera,
    EnPresupuesto,
    Confirmado,
    Instalado,
    Cancelado,
}
