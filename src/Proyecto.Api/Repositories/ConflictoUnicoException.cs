namespace Proyecto.Api.Repositories;

/// <summary>
/// La base rechazó un guardado porque chocó con un índice único (ej. dos turnos el mismo día).
/// Indice dice cuál: el servicio decide qué mensaje darle al usuario.
/// </summary>
public class ConflictoUnicoException(string indice, Exception interna)
    : Exception($"Choque con el índice único {indice}.", interna)
{
    public string Indice { get; } = indice;
}
