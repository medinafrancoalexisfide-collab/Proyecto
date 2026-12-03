using System.ComponentModel.DataAnnotations;

namespace Proyecto.Api.Models;

/// <summary>Datos del cliente que ve el admin (para poder llamarlo). Nunca se muestran en la consulta pública.</summary>
public record ClienteDeTurnoRespuesta(string Nombre, string Apellido, string? Cuit, string Telefono, string Email);

/// <summary>
/// Un turno visto por el admin. <see cref="EstadosPosibles"/> lo calcula la API (la regla vive en un solo lugar):
/// Angular solo muestra esas opciones en el desplegable.
/// </summary>
public record TurnoAdminRespuesta(
    int Id,
    string Codigo,
    DateOnly Fecha,
    EstadoTurno Estado,
    IReadOnlyList<EstadoTurno> EstadosPosibles,
    string Direccion,
    string Localidad,
    string? Observaciones,
    ClienteDeTurnoRespuesta Cliente,
    DateTimeOffset ActualizadoEn);

/// <summary>
/// Cambio de estado. <see cref="EstadoActual"/> es el estado que el admin estaba viendo: si el turno cambió mientras
/// tanto, el cambio se rechaza en vez de pisar al otro.
/// </summary>
public record CambiarEstadoRequest(
    [Required(ErrorMessage = "Falta el estado que estabas viendo.")]
    EstadoTurno? EstadoActual,

    [Required(ErrorMessage = "Elegí el estado nuevo.")]
    EstadoTurno? Estado);
