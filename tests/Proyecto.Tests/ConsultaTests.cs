using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Proyecto.Api.Data;
using Proyecto.Api.Models;
using Proyecto.Api.Services;

namespace Proyecto.Tests;

/// <summary>
/// Criterios 1 a 8 de la ola 6: consulta pública por código o CUIT. Por HTTP contra la API real, sin sesión.
/// </summary>
[Collection("Api")]
public class ConsultaTests(ApiFactory factory)
{
    // ---------- Ayudas ----------

    private sealed record Sesion(string Token, DateTimeOffset Expira, string Nombre, string Rol);
    private sealed record Cliente(HttpClient Http, string Id, string Cuit);

    private async Task<Cliente> NuevoCliente()
    {
        var cuit = CuitDePrueba.Generar();
        var email = $"consulta-{Guid.NewGuid():N}@ejemplo.com";
        var http = factory.CreateClient();
        var registro = await http.PostAsJsonAsync("/api/auth/registro", new
        {
            nombre = "Ana", apellido = "Secreta", cuit, telefono = "3764 999888", email, password = "unaclavelarga",
        });
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await registro.Content.ReadFromJsonAsync<Sesion>())!.Token);

        using var scope = factory.Services.CreateScope();
        var id = (await scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>().FindByEmailAsync(email))!.Id;
        return new Cliente(http, id, cuit);
    }

    /// <summary>Carga un turno con un código real (del alfabeto sin ambiguos) y devuelve el código sin guion.</summary>
    private async Task<string> TurnoEnLaBase(string clienteId, DateOnly fecha, EstadoTurno estado = EstadoTurno.EnEspera)
    {
        var turno = new Turno
        {
            Codigo = CodigoSeguimiento.Generar(),
            ClienteId = clienteId,
            Fecha = fecha,
            Direccion = "Calle Privada 123",
            Localidad = "Posadas",
            Observaciones = "Dato que no se muestra",
            Estado = estado,
            CreadoEn = DateTimeOffset.UtcNow,
            ActualizadoEn = DateTimeOffset.UtcNow,
        };
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.Turnos.Add(turno);
        await db.SaveChangesAsync();
        return turno.Codigo;
    }

    private static Task<HttpResponseMessage> Consultar(HttpClient http, string? codigo = null, string? cuit = null) =>
        http.PostAsJsonAsync("/api/consulta", new { codigo, cuit });

    private static async Task<JsonObject> Json(HttpResponseMessage r) =>
        JsonNode.Parse(await r.Content.ReadAsStringAsync())!.AsObject();

    private static async Task<string> SinTraceId(HttpResponseMessage r)
    {
        var json = await Json(r);
        json.Remove("traceId");
        return json.ToJsonString();
    }

    private static string ConGuion(string codigo) => codigo[..4] + "-" + codigo[4..];

    private static string CuitConGuiones(string cuit) => $"{cuit[..2]}-{cuit[2..10]}-{cuit[10..]}";

    // ---------- 1. Por código: solo fecha y estado ----------

    [Theory]
    [InlineData("con guion")]
    [InlineData("sin guion")]
    [InlineData("minusculas")]
    public async Task Por_codigo_devuelve_solo_fecha_y_estado(string forma)
    {
        var cliente = await NuevoCliente();
        var fecha = Fechas.Lejana();
        var codigo = await TurnoEnLaBase(cliente.Id, fecha, EstadoTurno.Confirmado);
        var escrito = forma switch
        {
            "con guion" => ConGuion(codigo),
            "sin guion" => codigo,
            _ => ConGuion(codigo).ToLowerInvariant(),
        };

        var respuesta = await Consultar(factory.CreateClient(), codigo: escrito);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var json = await Json(respuesta);
        Assert.Equal(["fecha", "estado"], json.Select(p => p.Key)); // ningún otro campo
        Assert.Equal(fecha.ToString("yyyy-MM-dd"), (string?)json["fecha"]);
        Assert.Equal("Confirmado", (string?)json["estado"]);
    }

    [Theory]
    [InlineData(EstadoTurno.Cancelado)]
    [InlineData(EstadoTurno.Instalado)]
    public async Task Por_codigo_sirve_en_cualquier_estado(EstadoTurno estado)
    {
        var cliente = await NuevoCliente();
        var codigo = await TurnoEnLaBase(cliente.Id, Fechas.Pasada(), estado);

        var respuesta = await Consultar(factory.CreateClient(), codigo: codigo);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(estado.ToString(), (string?)(await Json(respuesta))["estado"]);
    }

    // ---------- 2. Código inexistente o mal formado ----------

    [Fact]
    public async Task Un_codigo_que_no_existe_da_404()
    {
        var respuesta = await Consultar(factory.CreateClient(), codigo: CodigoSeguimiento.Generar());

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Contains("No encontramos un turno con ese código.", await respuesta.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("ABC")]          // corto
    [InlineData("K7QM-3XPAA")]   // largo
    [InlineData("K7QM-3XP0")]    // el 0 no está en el alfabeto
    [InlineData("K7QM-3XP!")]
    public async Task Un_codigo_mal_formado_da_400(string codigo)
    {
        var respuesta = await Consultar(factory.CreateClient(), codigo: codigo);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("El código tiene 8 caracteres, por ejemplo K7QM-3XPA.", await respuesta.Content.ReadAsStringAsync());
    }

    // ---------- 3. Por CUIT: el turno activo ----------

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Por_cuit_devuelve_fecha_y_estado_del_turno_activo(bool conGuiones)
    {
        var cliente = await NuevoCliente();
        await TurnoEnLaBase(cliente.Id, Fechas.Pasada(), EstadoTurno.Cancelado); // uno viejo, que no es el activo
        var fechaActivo = Fechas.Lejana();
        await TurnoEnLaBase(cliente.Id, fechaActivo, EstadoTurno.EnPresupuesto);

        var respuesta = await Consultar(factory.CreateClient(), cuit: conGuiones ? CuitConGuiones(cliente.Cuit) : cliente.Cuit);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var json = await Json(respuesta);
        Assert.Equal(["fecha", "estado"], json.Select(p => p.Key));
        Assert.Equal(fechaActivo.ToString("yyyy-MM-dd"), (string?)json["fecha"]);
        Assert.Equal("EnPresupuesto", (string?)json["estado"]);
    }

    // ---------- 4. Sin activo y sin cuenta responden igual ----------

    [Fact]
    public async Task Un_cuit_sin_turno_activo_y_uno_sin_cuenta_dan_la_misma_respuesta()
    {
        var conCuentaSinActivo = await NuevoCliente();
        await TurnoEnLaBase(conCuentaSinActivo.Id, Fechas.Pasada(), EstadoTurno.Instalado);
        var sinCuenta = CuitDePrueba.Generar();

        var a = await Consultar(factory.CreateClient(), cuit: conCuentaSinActivo.Cuit);
        var b = await Consultar(factory.CreateClient(), cuit: sinCuenta);

        Assert.Equal(HttpStatusCode.NotFound, a.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, b.StatusCode);
        Assert.Contains("No hay un turno activo para ese CUIT.", await a.Content.ReadAsStringAsync());
        Assert.Equal(await SinTraceId(a), await SinTraceId(b));
    }

    // ---------- 5 y 6. Datos inválidos ----------

    [Fact]
    public async Task Un_cuit_con_digito_verificador_invalido_da_400()
    {
        var valido = CuitDePrueba.Generar();
        var invalido = valido[..10] + ((valido[10] - '0' + 1) % 10);

        var respuesta = await Consultar(factory.CreateClient(), cuit: invalido);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("El CUIT no es válido.", await respuesta.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "  ")]
    [InlineData("K7QM-3XPA", "20123456786")]
    public async Task Sin_dato_o_con_los_dos_da_400(string? codigo, string? cuit)
    {
        var respuesta = await Consultar(factory.CreateClient(), codigo, cuit);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("Consultá por código o por CUIT.", await respuesta.Content.ReadAsStringAsync());
    }

    // ---------- 7. Anónimo, y también con sesión ----------

    [Fact]
    public async Task Funciona_sin_sesion_y_tambien_con_sesion_de_cliente_o_admin()
    {
        var cliente = await NuevoCliente();
        var codigo = await TurnoEnLaBase(cliente.Id, Fechas.Lejana());
        var admin = factory.CreateClient();
        var login = await admin.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword });
        admin.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await login.Content.ReadFromJsonAsync<Sesion>())!.Token);

        Assert.Equal(HttpStatusCode.OK, (await Consultar(factory.CreateClient(), codigo: codigo)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Consultar(cliente.Http, codigo: codigo)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Consultar(admin, codigo: codigo)).StatusCode);
    }

    // ---------- 8. Límite por IP ----------

    [Fact]
    public async Task Pasado_el_limite_por_ip_da_429_pero_otra_ip_y_el_login_siguen_andando()
    {
        // App propia con límite 3 por minuto. En las pruebas no hay IP real: un filtro solo de prueba la toma de una
        // cabecera, para simular dos personas distintas.
        await using var conLimite = factory.WithWebHostBuilder(b =>
        {
            b.UseSetting("Consulta:PorMinuto", "3");
            b.ConfigureServices(s => s.AddSingleton<IStartupFilter, IpDePrueba>());
        });
        HttpClient Desde(string ip)
        {
            var http = conLimite.CreateClient();
            http.DefaultRequestHeaders.Add(IpDePrueba.Cabecera, ip);
            return http;
        }
        var a = Desde("10.0.0.1");
        var b = Desde("10.0.0.2");
        var codigo = CodigoSeguimiento.Generar(); // no existe: la consulta no escribe nada

        var dentroDelLimite = new List<HttpStatusCode>();
        for (var i = 0; i < 3; i++) dentroDelLimite.Add((await Consultar(a, codigo: codigo)).StatusCode);
        var pasada = await Consultar(a, codigo: codigo);
        var otraIp = await Consultar(b, codigo: codigo);
        var login = await a.PostAsJsonAsync("/api/auth/login", new { email = "nadie@ejemplo.com", password = "unaclavelarga" });

        Assert.All(dentroDelLimite, c => Assert.Equal(HttpStatusCode.NotFound, c));
        Assert.Equal(HttpStatusCode.TooManyRequests, pasada.StatusCode);
        Assert.Contains("Hiciste muchas consultas seguidas. Probá de nuevo en un minuto.", await pasada.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.NotFound, otraIp.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
    }
}

/// <summary>
/// Solo para pruebas: pone como IP del pedido la que viene en la cabecera X-Ip-Prueba. Corre antes que todo lo de
/// Program.cs (por eso es un IStartupFilter). La app real nunca lo registra.
/// </summary>
internal sealed class IpDePrueba : IStartupFilter
{
    public const string Cabecera = "X-Ip-Prueba";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use(async (http, siguiente) =>
        {
            if (http.Request.Headers.TryGetValue(Cabecera, out var ip)) http.Connection.RemoteIpAddress = IPAddress.Parse(ip!);
            await siguiente();
        });
        next(app);
    };
}
