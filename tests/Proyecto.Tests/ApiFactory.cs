using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Proyecto.Api.Data;

namespace Proyecto.Tests;

/// <summary>
/// Levanta la API real en memoria (sin abrir puertos) con:
/// - una base SQL Server propia, TurnosAires_Tests_xxxx, que se crea con las migraciones y se borra al terminar;
/// - un wwwroot falso en una carpeta temporal, para no depender de que Angular esté compilado;
/// - una clave JWT solo de prueba;
/// - un admin inicial de prueba (la semilla lo crea al arrancar).
/// El servidor sale de la variable de entorno PRUEBAS_SQLSERVER (en el CI) o, si no está, de localhost con Windows.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string MarcaIndex = "<!-- index de prueba -->";
    public const string ClaveJwt = "clave-solo-para-pruebas-no-usar-en-ningun-lado-0123456789";
    public const string Emisor = "TurnosAires";
    public const string Audiencia = "TurnosAires";
    public const string AdminEmail = "admin-semilla@ejemplo.com";
    public const string AdminPassword = "clave-del-admin-de-prueba";

    private readonly string _wwwroot = Path.Combine(Path.GetTempPath(), "proyecto-tests-" + Guid.NewGuid().ToString("N"));
    public string CadenaConexion { get; }

    public ApiFactory()
    {
        Directory.CreateDirectory(_wwwroot);
        File.WriteAllText(Path.Combine(_wwwroot, "index.html"), MarcaIndex);

        var servidor = Environment.GetEnvironmentVariable("PRUEBAS_SQLSERVER")
            ?? "Server=localhost;Trusted_Connection=True;TrustServerCertificate=True";
        CadenaConexion = new SqlConnectionStringBuilder(servidor)
        {
            InitialCatalog = "TurnosAires_Tests_" + Guid.NewGuid().ToString("N")[..8],
        }.ConnectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Ambiente propio: en "Development" .NET suma el wwwroot real del proyecto (con el Angular compilado) y lee los
        // user-secrets de desarrollo. Las pruebas no tienen que depender de nada de eso.
        builder.UseEnvironment("Pruebas");
        builder.UseWebRoot(_wwwroot);
        builder.UseSetting("ConnectionStrings:Default", CadenaConexion);
        builder.UseSetting("Jwt:Clave", ClaveJwt);
        builder.UseSetting("Jwt:Emisor", Emisor);
        builder.UseSetting("Jwt:Audiencia", Audiencia);
        builder.UseSetting("AdminInicial:Email", AdminEmail);
        builder.UseSetting("AdminInicial:Password", AdminPassword);
        // En las pruebas todos los pedidos llegan sin IP: con el límite real (10/min) se frenarían entre sí. La prueba
        // del límite levanta su propia app con un límite bajo (ConsultaTests).
        builder.UseSetting("Consulta:PorMinuto", "100000");
        builder.UseSetting("Cuenta:PorMinuto", "100000"); // registro y login: idem (la prueba del límite usa su propia app)
    }

    public async Task InitializeAsync()
    {
        // La base se migra ANTES de arrancar la app: al arrancar, la semilla del admin ya la necesita.
        var opciones = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(CadenaConexion).Options;
        await using var db = new AppDbContext(opciones);
        await db.Database.MigrateAsync();
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var scope = Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
        if (Directory.Exists(_wwwroot)) Directory.Delete(_wwwroot, recursive: true);
    }
}

/// <summary>Todas las pruebas de integración comparten una sola ApiFactory (una sola base temporal por corrida).</summary>
[CollectionDefinition("Api")]
public class ApiCollection : ICollectionFixture<ApiFactory>;
