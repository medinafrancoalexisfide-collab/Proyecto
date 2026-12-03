using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace Proyecto.Tests;

/// <summary>
/// Correcciones del Cierre (revisión de seguridad): H1 límite por IP en registro y login; H2 HSTS; H3 Referrer-Policy.
/// </summary>
[Collection("Api")]
public class SeguridadTests(ApiFactory factory)
{
    // ---------- H2 y H3: cabeceras ----------

    /// <summary>
    /// HSTS solo viaja por HTTPS y nunca a "localhost" (así lo define .NET): por eso el cliente de prueba usa una
    /// dirección https con otro nombre.
    /// </summary>
    private HttpClient PorHttps() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://turnos.ejemplo") });

    [Theory]
    [InlineData("/api/salud")]
    [InlineData("/")]
    [InlineData("/consulta")]
    public async Task Por_https_las_respuestas_traen_hsts_de_30_dias_sin_subdominios(string ruta)
    {
        var respuesta = await PorHttps().GetAsync(ruta);

        Assert.True(respuesta.Headers.TryGetValues("Strict-Transport-Security", out var valores), "falta HSTS");
        var hsts = Assert.Single(valores);
        Assert.Equal("max-age=2592000", hsts); // 30 días; sin includeSubDomains: runasp.net no es nuestro
    }

    [Theory]
    [InlineData("/api/salud")]
    [InlineData("/")]
    public async Task Las_respuestas_traen_referrer_policy_no_referrer(string ruta)
    {
        var respuesta = await factory.CreateClient().GetAsync(ruta);

        Assert.True(respuesta.Headers.TryGetValues("Referrer-Policy", out var valores), "falta Referrer-Policy");
        Assert.Equal("no-referrer", Assert.Single(valores));
    }

    // ---------- H1: límite por IP en registro y login ----------

    [Fact]
    public async Task Registro_y_login_tienen_limite_por_ip_separado_de_la_consulta()
    {
        // App propia con límite 3 por minuto para registro + login; la IP la simula IpDePrueba (ver ConsultaTests).
        await using var conLimite = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Cuenta:PorMinuto", "3");
            b.UseSetting("Consulta:PorMinuto", "3");
            b.ConfigureServices(s => s.AddSingleton<IStartupFilter, IpDePrueba>());
        });
        HttpClient Desde(string ip)
        {
            var http = conLimite.CreateClient();
            http.DefaultRequestHeaders.Add(IpDePrueba.Cabecera, ip);
            return http;
        }
        var a = Desde("10.0.1.1");
        var b = Desde("10.0.1.2");
        Task<HttpResponseMessage> Login(HttpClient http) =>
            http.PostAsJsonAsync("/api/auth/login", new { email = "nadie@ejemplo.com", password = "unaclavelarga" });

        // Registro y login comparten el contador: 2 logins + 1 registro = 3.
        var dentro = new[]
        {
            (await Login(a)).StatusCode,
            (await Login(a)).StatusCode,
            (await a.PostAsJsonAsync("/api/auth/registro", new { })).StatusCode, // datos vacíos: 400, pero cuenta
        };
        var loginPasado = await Login(a);
        var registroPasado = await a.PostAsJsonAsync("/api/auth/registro", new { });
        var otraIp = await Login(b);
        var consultaMismaIp = await a.PostAsJsonAsync("/api/consulta", new { codigo = "ZZZZ-ZZZZ" });

        Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.BadRequest], dentro);
        Assert.Equal(HttpStatusCode.TooManyRequests, loginPasado.StatusCode);
        Assert.Contains("Hiciste muchos intentos seguidos. Probá de nuevo en un minuto.", await loginPasado.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.TooManyRequests, registroPasado.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, otraIp.StatusCode);             // otra persona sigue pudiendo
        Assert.Equal(HttpStatusCode.NotFound, consultaMismaIp.StatusCode);        // la consulta tiene su propio contador
    }

    [Fact]
    public async Task El_limite_de_la_consulta_mantiene_su_propio_mensaje()
    {
        await using var conLimite = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Consulta:PorMinuto", "1");
            b.ConfigureServices(s => s.AddSingleton<IStartupFilter, IpDePrueba>());
        });
        var http = conLimite.CreateClient();
        http.DefaultRequestHeaders.Add(IpDePrueba.Cabecera, "10.0.2.1");

        await http.PostAsJsonAsync("/api/consulta", new { codigo = "ZZZZ-ZZZZ" });
        var pasada = await http.PostAsJsonAsync("/api/consulta", new { codigo = "ZZZZ-ZZZZ" });

        Assert.Equal(HttpStatusCode.TooManyRequests, pasada.StatusCode);
        Assert.Contains("Hiciste muchas consultas seguidas. Probá de nuevo en un minuto.", await pasada.Content.ReadAsStringAsync());
    }
}
