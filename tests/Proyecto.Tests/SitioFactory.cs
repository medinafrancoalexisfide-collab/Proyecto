using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Proyecto.Tests;

/// <summary>
/// Levanta la API real en memoria (sin abrir puertos) con un wwwroot falso de una carpeta temporal,
/// para no depender de que Angular esté compilado.
/// </summary>
public sealed class SitioFactory : WebApplicationFactory<Program>
{
    public const string MarcaIndex = "<!-- index de prueba -->";

    private readonly string _wwwroot = Path.Combine(Path.GetTempPath(), "proyecto-tests-" + Guid.NewGuid().ToString("N"));

    public SitioFactory()
    {
        Directory.CreateDirectory(_wwwroot);
        File.WriteAllText(Path.Combine(_wwwroot, "index.html"), MarcaIndex);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseWebRoot(_wwwroot);
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (Directory.Exists(_wwwroot)) Directory.Delete(_wwwroot, recursive: true);
    }
}
