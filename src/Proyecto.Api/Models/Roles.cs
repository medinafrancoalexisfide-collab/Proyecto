namespace Proyecto.Api.Models;

/// <summary>Nombres de los roles. Se usan en [Authorize(Roles = ...)] y en la semilla de la base.</summary>
public static class Roles
{
    public const string Cliente = "Cliente";
    public const string Administrador = "Administrador";
}
