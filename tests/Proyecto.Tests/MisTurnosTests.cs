using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Proyecto.Api.Data;
using Proyecto.Api.Models;

namespace Proyecto.Tests;

/// <summary>
/// Criterios 1 a 8 de la ola 4: el cliente ve sus turnos y cancela el activo. Por HTTP contra la API real.
/// Los turnos se cargan directo en la base cuando hace falta un estado o una fecha que el cliente no puede pedir.
/// </summary>
[Collection("Api")]
public class MisTurnosTests(ApiFactory factory)
{
    // ---------- Ayudas ----------

    private sealed record Sesion(string Token, DateTimeOffset Expira, string Nombre, string Rol);
    private sealed record TurnoPedido(string Codigo, DateOnly Fecha, string Estado);
    private sealed record MiTurno(string Codigo, DateOnly Fecha, string Estado, string Direccion, string Localidad,
        string? Observaciones, bool PuedeCancelar);
    private sealed record TurnoAdmin(int Id, string Codigo, string Estado);

    private sealed record Cliente(HttpClient Http, string Id, string Email);

    private async Task<Cliente> NuevoCliente()
    {
        var email = $"mis-turnos-{Guid.NewGuid():N}@ejemplo.com";
        var http = factory.CreateClient();
        var registro = await http.PostAsJsonAsync("/api/auth/registro", new
        {
            nombre = "Ana", apellido = "Prueba", cuit = CuitDePrueba.Generar(), telefono = "1", email, password = "unaclavelarga",
        });
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await registro.Content.ReadFromJsonAsync<Sesion>())!.Token);

        using var scope = factory.Services.CreateScope();
        var id = (await scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>().FindByEmailAsync(email))!.Id;
        return new Cliente(http, id, email);
    }

    private async Task<HttpClient> Admin()
    {
        var http = factory.CreateClient();
        var login = await http.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await login.Content.ReadFromJsonAsync<Sesion>())!.Token);
        return http;
    }

    /// <summary>Carga un turno directo en la base y devuelve su código sin guion (como se guarda).</summary>
    private async Task<string> TurnoEnLaBase(string clienteId, DateOnly fecha, EstadoTurno estado = EstadoTurno.EnEspera)
    {
        var turno = new Turno
        {
            Codigo = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            ClienteId = clienteId,
            Fecha = fecha,
            Direccion = "Av. Uruguay 1234",
            Localidad = "Posadas",
            Observaciones = "Segundo piso",
            Estado = estado,
            CreadoEn = DateTimeOffset.UtcNow.AddDays(-1),
            ActualizadoEn = DateTimeOffset.UtcNow.AddDays(-1),
        };
        await EnLaBase(async db => { db.Turnos.Add(turno); return await db.SaveChangesAsync(); });
        return turno.Codigo;
    }

    private async Task<T> EnLaBase<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<Turno> Leer(string codigo) =>
        EnLaBase(db => db.Turnos.AsNoTracking().SingleAsync(t => t.Codigo == codigo.Replace("-", "")));

    private static string ConGuion(string codigo) => codigo[..4] + "-" + codigo[4..];

    private static async Task<List<MiTurno>> MisTurnos(HttpClient http)
    {
        var respuesta = await http.GetAsync("/api/turnos/mios");
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<List<MiTurno>>())!;
    }

    private static Task<HttpResponseMessage> Cancelar(HttpClient http, string codigo) =>
        http.PostAsync($"/api/turnos/{codigo}/cancelar", null);

    private static async Task<string> Texto(HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

    private static async Task<string> SinTraceId(HttpResponseMessage r)
    {
        var json = System.Text.Json.Nodes.JsonNode.Parse(await Texto(r))!.AsObject();
        json.Remove("traceId");
        return json.ToJsonString();
    }

    // ---------- 1. Ver mis turnos ----------

    [Fact]
    public async Task Mis_turnos_trae_solo_los_mios_en_todos_los_estados_del_mas_nuevo_al_mas_viejo()
    {
        var yo = await NuevoCliente();
        var otro = await NuevoCliente();
        var activo = await TurnoEnLaBase(yo.Id, Fechas.Lejana());
        var cancelado = await TurnoEnLaBase(yo.Id, Fechas.Pasada(), EstadoTurno.Cancelado);
        var instalado = await TurnoEnLaBase(yo.Id, Fechas.Pasada(), EstadoTurno.Instalado);
        var ajeno = await TurnoEnLaBase(otro.Id, Fechas.Lejana());

        var respuesta = await yo.Http.GetAsync("/api/turnos/mios");
        var json = await Texto(respuesta);
        var lista = (await respuesta.Content.ReadFromJsonAsync<List<MiTurno>>())!;

        Assert.Equal([ConGuion(activo), ConGuion(cancelado), ConGuion(instalado)], lista.Select(t => t.Codigo));
        Assert.Equal(lista.Select(t => t.Fecha).OrderDescending(), lista.Select(t => t.Fecha));
        Assert.Equal([true, false, false], lista.Select(t => t.PuedeCancelar));
        Assert.Equal(["EnEspera", "Cancelado", "Instalado"], lista.Select(t => t.Estado));
        var primero = lista[0];
        Assert.Equal(("Av. Uruguay 1234", "Posadas", "Segundo piso"), (primero.Direccion, primero.Localidad, primero.Observaciones));
        Assert.DoesNotContain(ajeno, json.Replace("-", ""));
        Assert.DoesNotContain(otro.Email, json);
    }

    [Fact]
    public async Task Sin_turnos_la_lista_viene_vacia()
    {
        var yo = await NuevoCliente();

        Assert.Empty(await MisTurnos(yo.Http));
    }

    // ---------- 2. Solo el cliente ----------

    [Fact]
    public async Task Sin_sesion_da_401_y_como_admin_da_403()
    {
        var yo = await NuevoCliente();
        var codigo = await TurnoEnLaBase(yo.Id, Fechas.Lejana());
        var anonimo = factory.CreateClient();
        var admin = await Admin();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/turnos/mios")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Cancelar(anonimo, codigo)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await admin.GetAsync("/api/turnos/mios")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Cancelar(admin, codigo)).StatusCode);
        Assert.Equal(EstadoTurno.EnEspera, (await Leer(codigo)).Estado);
    }

    // ---------- 3. Cancelar mi turno activo ----------

    [Theory]
    [InlineData(EstadoTurno.EnEspera)]
    [InlineData(EstadoTurno.EnPresupuesto)]
    [InlineData(EstadoTurno.Confirmado)]
    public async Task Cancelo_mi_turno_activo_en_cualquier_estado_activo(EstadoTurno estado)
    {
        var yo = await NuevoCliente();
        var codigo = await TurnoEnLaBase(yo.Id, Fechas.Lejana(), estado);
        var antes = await Leer(codigo);

        var respuesta = await Cancelar(yo.Http, ConGuion(codigo));

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var turno = (await respuesta.Content.ReadFromJsonAsync<MiTurno>())!;
        Assert.Equal("Cancelado", turno.Estado);
        Assert.False(turno.PuedeCancelar);
        var despues = await Leer(codigo);
        Assert.Equal(EstadoTurno.Cancelado, despues.Estado);
        Assert.True(despues.ActualizadoEn > antes.ActualizadoEn);
    }

    // ---------- 4. El código como venga ----------

    [Theory]
    [InlineData("con guion")]
    [InlineData("sin guion")]
    [InlineData("minusculas")]
    public async Task El_codigo_se_acepta_con_o_sin_guion_y_en_minusculas(string forma)
    {
        var yo = await NuevoCliente();
        var codigo = await TurnoEnLaBase(yo.Id, Fechas.Lejana());
        var escrito = forma switch
        {
            "con guion" => ConGuion(codigo),
            "sin guion" => codigo,
            _ => ConGuion(codigo).ToLowerInvariant(),
        };

        Assert.Equal(HttpStatusCode.OK, (await Cancelar(yo.Http, escrito)).StatusCode);
        Assert.Equal(EstadoTurno.Cancelado, (await Leer(codigo)).Estado);
    }

    // ---------- 5. Cancelar libera ----------

    [Fact]
    public async Task Cancelar_libera_la_fecha_y_me_deja_pedir_otro()
    {
        var yo = await NuevoCliente();
        var otro = await NuevoCliente();
        var fecha = Fechas.Siguiente();
        var pedido = await yo.Http.PostAsJsonAsync("/api/turnos", new { fecha, direccion = "x", localidad = "x" });
        Assert.Equal(HttpStatusCode.Created, pedido.StatusCode);
        var codigo = (await pedido.Content.ReadFromJsonAsync<TurnoPedido>())!.Codigo;

        Assert.Equal(HttpStatusCode.OK, (await Cancelar(yo.Http, codigo)).StatusCode);

        var otroPideLaFecha = await otro.Http.PostAsJsonAsync("/api/turnos", new { fecha, direccion = "x", localidad = "x" });
        var yoPidoOtro = await yo.Http.PostAsJsonAsync("/api/turnos", new { fecha = Fechas.Siguiente(), direccion = "x", localidad = "x" });
        Assert.Equal(HttpStatusCode.Created, otroPideLaFecha.StatusCode);
        Assert.Equal(HttpStatusCode.Created, yoPidoOtro.StatusCode);
    }

    // ---------- 6. Turno ajeno o inexistente ----------

    [Fact]
    public async Task El_turno_de_otro_cliente_da_404_igual_que_uno_que_no_existe()
    {
        var yo = await NuevoCliente();
        var otro = await NuevoCliente();
        var ajeno = await TurnoEnLaBase(otro.Id, Fechas.Lejana());

        var deOtro = await Cancelar(yo.Http, ConGuion(ajeno));
        var inventado = await Cancelar(yo.Http, "ZZZZ-ZZZZ");
        var basura = await Cancelar(yo.Http, "abc");

        Assert.All([deOtro, inventado, basura], r => Assert.Equal(HttpStatusCode.NotFound, r.StatusCode));
        Assert.Contains("No existe ese turno.", await Texto(deOtro));
        // Misma respuesta (fuera del traceId, que cambia en cada pedido): no se revela que el turno existe.
        Assert.Equal(await SinTraceId(inventado), await SinTraceId(deOtro));
        Assert.Equal(EstadoTurno.EnEspera, (await Leer(ajeno)).Estado);
    }

    // ---------- 7. Turnos finales ----------

    [Theory]
    [InlineData(EstadoTurno.Instalado, "Este turno está Instalado y ya no se puede cancelar.")]
    [InlineData(EstadoTurno.Cancelado, "Este turno está Cancelado y ya no se puede cancelar.")]
    public async Task Un_turno_instalado_o_cancelado_no_se_puede_cancelar(EstadoTurno estado, string mensaje)
    {
        var yo = await NuevoCliente();
        var codigo = await TurnoEnLaBase(yo.Id, Fechas.Pasada(), estado);

        var respuesta = await Cancelar(yo.Http, codigo);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains(mensaje, await Texto(respuesta));
        Assert.Equal(estado, (await Leer(codigo)).Estado);
    }

    // ---------- 8. Cliente y admin al mismo tiempo ----------

    [Fact]
    public async Task Si_cliente_y_admin_cambian_el_turno_a_la_vez_ninguna_respuesta_miente()
    {
        var admin = await Admin();
        var resultados = new List<string>();

        // Varias rondas, para que se den distintos órdenes de llegada.
        for (var ronda = 0; ronda < 5; ronda++)
        {
            var yo = await NuevoCliente();
            var codigo = await TurnoEnLaBase(yo.Id, Fechas.Lejana());
            var id = (await (await admin.GetAsync("/api/admin/turnos?estado=EnEspera")).Content.ReadFromJsonAsync<List<TurnoAdmin>>())!
                .Single(t => t.Codigo == ConGuion(codigo)).Id;

            var respuestas = await Task.WhenAll(
                Cancelar(yo.Http, codigo),
                admin.PutAsJsonAsync($"/api/admin/turnos/{id}/estado", new { estadoActual = "EnEspera", estado = "Confirmado" }));
            var (cliente, delAdmin) = (respuestas[0].StatusCode, respuestas[1].StatusCode);
            var final = (await Leer(codigo)).Estado;
            resultados.Add($"cliente {(int)cliente}, admin {(int)delAdmin} → {final}");

            // El cliente recibió OK ⇔ el turno quedó cancelado.
            Assert.Equal(cliente == HttpStatusCode.OK, final == EstadoTurno.Cancelado);
            if (cliente == HttpStatusCode.Conflict)
            {
                Assert.Contains("El turno cambió mientras tanto", await Texto(respuestas[0]));
                Assert.Equal(HttpStatusCode.OK, delAdmin);
                Assert.Equal(EstadoTurno.Confirmado, final);
            }
            Assert.Contains(cliente, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
            Assert.Contains(delAdmin, new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        }
    }
}
