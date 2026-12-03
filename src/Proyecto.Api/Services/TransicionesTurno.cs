using Proyecto.Api.Models;

namespace Proyecto.Api.Services;

/// <summary>
/// Qué cambios de estado se permiten (docs/dominio.md, «Estados del turno»). Clase pura: no toca la base ni HTTP,
/// así se prueba sola. <see cref="TurnoService.CambiarEstado"/> la usa y es la única puerta para cambiar un estado.
/// </summary>
public static class TransicionesTurno
{
    /// <summary>El camino normal, en orden. Cancelado queda aparte: se llega desde cualquier activo.</summary>
    private static readonly EstadoTurno[] Camino =
        [EstadoTurno.EnEspera, EstadoTurno.EnPresupuesto, EstadoTurno.Confirmado, EstadoTurno.Instalado];

    /// <summary>Activos: todavía pueden cambiar. Instalado y Cancelado son finales.</summary>
    public static bool EsActivo(EstadoTurno estado) =>
        estado is EstadoTurno.EnEspera or EstadoTurno.EnPresupuesto or EstadoTurno.Confirmado;

    /// <summary>Solo hacia adelante (se pueden saltar pasos) o a Cancelado, y solo desde un estado activo.</summary>
    public static bool EsValida(EstadoTurno desde, EstadoTurno hacia)
    {
        if (!EsActivo(desde) || desde == hacia) return false;
        if (hacia == EstadoTurno.Cancelado) return true;
        return Array.IndexOf(Camino, hacia) > Array.IndexOf(Camino, desde);
    }

    /// <summary>Instalado solo desde el día del turno (decisión B1): no se marca hecho algo que todavía no pasó.</summary>
    public static bool PuedeMarcarseInstalado(DateOnly fecha, DateOnly hoy) => fecha <= hoy;

    /// <summary>Los estados a los que puede pasar hoy, en orden. Es lo que el admin ve en el desplegable.</summary>
    public static IReadOnlyList<EstadoTurno> Siguientes(EstadoTurno desde, DateOnly fecha, DateOnly hoy) =>
        [.. Camino.Append(EstadoTurno.Cancelado)
            .Where(hacia => EsValida(desde, hacia))
            .Where(hacia => hacia != EstadoTurno.Instalado || PuedeMarcarseInstalado(fecha, hoy))];
}
