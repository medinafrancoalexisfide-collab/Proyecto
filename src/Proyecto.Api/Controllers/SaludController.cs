using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace Proyecto.Api.Controllers;

/// <summary>Indica que la API está viva y qué versión corre. No tiene reglas ni datos, por eso no usa servicio.</summary>
[ApiController]
[Route("api/salud")]
public class SaludController : ControllerBase
{
    public sealed record SaludRespuesta(string Estado, string Version);

    private static readonly string Version = ObtenerVersion();

    [HttpGet]
    public ActionResult<SaludRespuesta> Get() => new SaludRespuesta("ok", Version);

    private static string ObtenerVersion()
    {
        // InformationalVersion puede venir como "0.1.0+<hash del commit>": mostramos solo la parte legible.
        var info = typeof(SaludController).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        return info.Split('+')[0];
    }
}
