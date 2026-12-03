using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Proyecto.Api.Models;
using Proyecto.Api.Services;

namespace Proyecto.Tests;

/// <summary>
/// Criterios 1 a 3 (semilla del primer admin) y 15 (CUIT opcional) de la ola 5.
/// La ApiFactory arranca con AdminInicial configurado, así que al empezar estas pruebas la semilla ya corrió una vez.
/// </summary>
[Collection("Api")]
public class AdminInicialTests(ApiFactory factory)
{
    private sealed record Sesion(string Token, DateTimeOffset Expira, string Nombre, string Rol);

    private Task<HttpResponseMessage> Login(string email, string password) =>
        factory.CreateClient().PostAsJsonAsync("/api/auth/login", new { email, password });

    /// <summary>Corre la semilla a mano (como si la app arrancara otra vez) y devuelve lo que escribió en el log.</summary>
    private async Task<LoggerDePrueba<SemillaAdmin>> Sembrar(string? email, string? password)
    {
        using var scope = factory.Services.CreateScope();
        var log = new LoggerDePrueba<SemillaAdmin>();
        var semilla = new SemillaAdmin(scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>(), log);
        await semilla.Sembrar(email, password);
        return log;
    }

    private async Task<T> ConUsuarios<T>(Func<UserManager<Usuario>, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>());
    }

    // ---------- 1. Al arrancar se crea el admin ----------

    [Fact]
    public async Task Al_arrancar_se_crea_el_admin_inicial_sin_cuit_y_puede_ingresar()
    {
        var respuesta = await Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(Roles.Administrador, (await respuesta.Content.ReadFromJsonAsync<Sesion>())!.Rol);

        var admin = await ConUsuarios(u => u.FindByEmailAsync(ApiFactory.AdminEmail));
        Assert.NotNull(admin);
        Assert.Null(admin.Cuit);
        Assert.Equal([Roles.Administrador], await ConUsuarios(u => u.GetRolesAsync(admin)));
    }

    // ---------- 2. Arrancar otra vez no cambia nada ----------

    [Fact]
    public async Task Arrancar_otra_vez_no_crea_otro_admin_ni_cambia_la_contrasena()
    {
        var otroEmail = $"otro-admin-{Guid.NewGuid():N}@ejemplo.com";

        await Sembrar(ApiFactory.AdminEmail, "una-clave-distinta-123"); // mismo email, otra clave
        await Sembrar(otroEmail, "una-clave-distinta-123");             // ya hay admin: no crea otro

        Assert.Equal(HttpStatusCode.OK, (await Login(ApiFactory.AdminEmail, ApiFactory.AdminPassword)).StatusCode);
        Assert.Null(await ConUsuarios(u => u.FindByEmailAsync(otroEmail)));
        Assert.Equal(1, await ConUsuarios(async u =>
            (await u.GetUsersInRoleAsync(Roles.Administrador)).Count(x => x.Email == ApiFactory.AdminEmail)));
    }

    // ---------- 3. Sin configuración, o con datos que no corresponden ----------

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("alguien@ejemplo.com", null)]
    [InlineData(null, "una-clave-larga")]
    public async Task Sin_configuracion_no_crea_nada_y_deja_un_aviso(string? email, string? password)
    {
        var antes = await ConUsuarios(u => u.Users.CountAsync());

        var log = await Sembrar(email, password);

        Assert.Equal(antes, await ConUsuarios(u => u.Users.CountAsync()));
        Assert.Contains(log.Mensajes, m => m.Nivel == LogLevel.Warning && m.Texto.Contains("AdminInicial"));
        if (password is { Length: > 0 }) Assert.DoesNotContain(log.Mensajes, m => m.Texto.Contains(password));
    }

    [Fact]
    public async Task Si_el_email_es_de_un_cliente_no_lo_convierte_en_admin_y_la_clave_no_aparece_en_el_log()
    {
        var email = $"cliente-{Guid.NewGuid():N}@ejemplo.com";
        var registro = await factory.CreateClient().PostAsJsonAsync("/api/auth/registro", new
        {
            nombre = "Ana", apellido = "Cliente", cuit = CuitDePrueba.Generar(), telefono = "1", email, password = "unaclavelarga",
        });
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);

        var log = await Sembrar(email, "clave-secreta-que-no-se-loguea");

        var cliente = (await ConUsuarios(u => u.FindByEmailAsync(email)))!;
        Assert.Equal([Roles.Cliente], await ConUsuarios(u => u.GetRolesAsync(cliente)));
        Assert.Contains(log.Mensajes, m => m.Nivel == LogLevel.Error);
        Assert.DoesNotContain(log.Mensajes, m => m.Texto.Contains("clave-secreta-que-no-se-loguea"));
        // Y sigue entrando con su propia contraseña.
        Assert.Equal(HttpStatusCode.OK, (await Login(email, "unaclavelarga")).StatusCode);
    }

    [Fact]
    public async Task La_app_arranca_aunque_no_haya_admin_configurado()
    {
        await using var sinAdmin = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("AdminInicial:Email", "");
            b.UseSetting("AdminInicial:Password", "");
        });

        var respuesta = await sinAdmin.CreateClient().GetAsync("/api/salud");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
    }

    // ---------- 15. CUIT opcional (decisión A1) ----------

    [Fact]
    public async Task Pueden_existir_varias_cuentas_sin_cuit_pero_no_dos_con_el_mismo_cuit()
    {
        Usuario Nuevo(string? cuit) => new()
        {
            UserName = $"u-{Guid.NewGuid():N}@ejemplo.com", Email = $"u-{Guid.NewGuid():N}@ejemplo.com", Nombre = "X", Cuit = cuit,
        };

        var sinCuit1 = await ConUsuarios(u => u.CreateAsync(Nuevo(null), "unaclavelarga"));
        var sinCuit2 = await ConUsuarios(u => u.CreateAsync(Nuevo(null), "unaclavelarga"));
        Assert.True(sinCuit1.Succeeded);
        Assert.True(sinCuit2.Succeeded);

        var cuit = CuitDePrueba.Generar();
        Assert.True((await ConUsuarios(u => u.CreateAsync(Nuevo(cuit), "unaclavelarga"))).Succeeded);
        await Assert.ThrowsAsync<DbUpdateException>(() => ConUsuarios(u => u.CreateAsync(Nuevo(cuit), "unaclavelarga")));
    }
}

/// <summary>Logger que guarda los mensajes en una lista, para revisar qué se escribió.</summary>
internal sealed class LoggerDePrueba<T> : ILogger<T>
{
    public List<(LogLevel Nivel, string Texto)> Mensajes { get; } = [];

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) =>
        Mensajes.Add((logLevel, formatter(state, exception) + (exception is null ? "" : " " + exception)));
}
