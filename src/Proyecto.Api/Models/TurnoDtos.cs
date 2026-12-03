using System.ComponentModel.DataAnnotations;

namespace Proyecto.Api.Models;

public record PedirTurnoRequest(
    [Required(ErrorMessage = "Elegí una fecha.")]
    DateOnly? Fecha,

    [Required(ErrorMessage = "La dirección es obligatoria.")]
    [StringLength(200, ErrorMessage = "La dirección puede tener hasta 200 caracteres.")]
    string Direccion,

    [Required(ErrorMessage = "La localidad es obligatoria.")]
    [StringLength(100, ErrorMessage = "La localidad puede tener hasta 100 caracteres.")]
    string Localidad,

    [StringLength(500, ErrorMessage = "Las observaciones pueden tener hasta 500 caracteres.")]
    string? Observaciones);

/// <summary>Qué días se pueden pedir. "Tomadas" no dice quién las tomó.</summary>
public record DisponibilidadRespuesta(DateOnly Desde, DateOnly Hasta, IReadOnlyList<DateOnly> Tomadas);

/// <summary>
/// Un turno visto por su cliente. <see cref="PuedeCancelar"/> lo calcula la API (Angular no repite la regla).
/// Sin datos del cliente: ya sabe quién es.
/// </summary>
public record MiTurnoRespuesta(
    string Codigo,
    DateOnly Fecha,
    EstadoTurno Estado,
    string Direccion,
    string Localidad,
    string? Observaciones,
    bool PuedeCancelar);

/// <summary>Confirmación del turno pedido. Código con guion (XXXX-XXXX).</summary>
public record TurnoPedidoRespuesta(string Codigo, DateOnly Fecha, EstadoTurno Estado);
