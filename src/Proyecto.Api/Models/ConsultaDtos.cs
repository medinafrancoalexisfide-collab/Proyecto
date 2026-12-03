namespace Proyecto.Api.Models;

/// <summary>Consulta pública: se manda el código o el CUIT (uno de los dos). Va en el cuerpo y no en la URL.</summary>
public record ConsultaRequest(string? Codigo, string? Cuit);

/// <summary>
/// Lo único que ve la consulta pública (regla 5 de docs/dominio.md). Este DTO no tiene más campos a propósito: no hay
/// forma de que salga un nombre, una dirección o un teléfono por accidente.
/// </summary>
public record ConsultaRespuesta(DateOnly Fecha, EstadoTurno Estado);
