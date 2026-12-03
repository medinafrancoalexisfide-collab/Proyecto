using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Proyecto.Api.Data;
using Proyecto.Api.Models;

namespace Proyecto.Tests;

/// <summary>
/// Criterios 4 a 12 de la ola 3, por HTTP contra la API real y SQL Server real.
/// Las fechas se calculan desde el "hoy" real de Argentina, con una cuenta propia de la prueba (no con CalendarioTurnos).
/// Cada prueba toma fechas nuevas de <see cref="Fechas"/> para no chocar con las demás (comparten la base).
/// </summary>
[Collection("Api")]
public class TurnosTests(ApiFactory factory)
{
    // ---------- Ayudas ----------

    private sealed record Sesion(string Token, DateTimeOffset Expira, string Nombre, string Rol);
    private sealed record Disponibilidad(DateOnly Desde, DateOnly Hasta, List<DateOnly> Tomadas);
    private sealed record TurnoPedido(string Codigo, DateOnly Fecha, string Estado);

    private sealed record Cliente(HttpClient Http, string Id, string Email);

    /// <summary>Registra un cliente nuevo y devuelve un HttpClient que ya manda su token.</summary>
    private async Task<Cliente> NuevoCliente()
    {
        var cuit = CuitDePrueba.Generar();
        var email = $"turnos-{Guid.NewGuid():N}@ejemplo.com";
        var http = factory.CreateClient();
        var registro = await http.PostAsJsonAsync("/api/auth/registro", new
        {
            nombre = "Ana", apellido = "Prueba", cuit, telefono = "3764 000000", email, password = "unaclavelarga",
        });
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        var sesion = (await registro.Content.ReadFromJsonAsync<Sesion>())!;
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sesion.Token);

        using var scope = factory.Services.CreateScope();
        var id = (await scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>().FindByEmailAsync(email))!.Id;
        return new Cliente(http, id, email);
    }

    private static Task<HttpResponseMessage> Pedir(HttpClient http, DateOnly? fecha, string direccion = "Av. Siempre Viva 742",
        string localidad = "Posadas", string? observaciones = null) =>
        http.PostAsJsonAsync("/api/turnos", new { fecha, direccion, localidad, observaciones });

    private static async Task<string> Texto(HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

    private async Task<T> EnLaBase<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    // ---------- 4. Disponibilidad ----------

    [Fact]
    public async Task Disponibilidad_sin_sesion_da_401()
    {
        var respuesta = await factory.CreateClient().GetAsync("/api/turnos/disponibilidad");
        Assert.Equal(HttpStatusCode.Unauthorized, respuesta.StatusCode);
    }

    [Fact]
    public async Task Disponibilidad_muestra_rango_y_fechas_tomadas_sin_datos_de_quien()
    {
        var otro = await NuevoCliente();
        var fecha = Fechas.Siguiente();
        var pedido = await (await Pedir(otro.Http, fecha)).Content.ReadFromJsonAsync<TurnoPedido>();
        var yo = await NuevoCliente();

        var respuesta = await yo.Http.GetAsync("/api/turnos/disponibilidad");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var json = await Texto(respuesta);
        var d = (await respuesta.Content.ReadFromJsonAsync<Disponibilidad>())!;
        Assert.Equal(Fechas.PrimerDia, d.Desde);
        Assert.Equal(Fechas.UltimoDia, d.Hasta);
        Assert.Contains(fecha, d.Tomadas);
        Assert.DoesNotContain(otro.Email, json);
        Assert.DoesNotContain(pedido!.Codigo, json);
        Assert.DoesNotContain(pedido.Codigo.Replace("-", ""), json);
    }

    // ---------- 5. Pedir con éxito ----------

    [Fact]
    public async Task Pedir_fecha_libre_crea_turno_en_espera_con_codigo()
    {
        var yo = await NuevoCliente();
        var fecha = Fechas.Siguiente();

        var respuesta = await Pedir(yo.Http, fecha, observaciones: "Segundo piso");

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var turno = (await respuesta.Content.ReadFromJsonAsync<TurnoPedido>())!;
        Assert.Matches(new Regex("^[A-HJ-NP-Z2-9]{4}-[A-HJ-NP-Z2-9]{4}$"), turno.Codigo);
        Assert.Equal(fecha, turno.Fecha);
        Assert.Equal("EnEspera", turno.Estado);

        var guardado = await EnLaBase(db => db.Turnos.SingleAsync(t => t.Codigo == turno.Codigo.Replace("-", "")));
        Assert.Equal(yo.Id, guardado.ClienteId);
        Assert.Equal(fecha, guardado.Fecha);
        Assert.Equal("Posadas", guardado.Localidad);
        Assert.Equal("Segundo piso", guardado.Observaciones);
        Assert.Equal(EstadoTurno.EnEspera, guardado.Estado);
    }

    // ---------- 6. Fechas no pedibles ----------

    public static TheoryData<string, string> FechasNoPedibles => new()
    {
        { "hoy", "desde mañana y hasta dentro de 60 días" },
        { "ayer", "desde mañana y hasta dentro de 60 días" },
        { "dia61", "desde mañana y hasta dentro de 60 días" },
        { "sabado", "de lunes a viernes" },
        { "domingo", "de lunes a viernes" },
    };

    [Theory]
    [MemberData(nameof(FechasNoPedibles))]
    public async Task Pedir_fecha_no_pedible_da_400(string cual, string mensaje)
    {
        var yo = await NuevoCliente();
        var fecha = cual switch
        {
            "hoy" => Fechas.Hoy,
            "ayer" => Fechas.Hoy.AddDays(-1),
            "dia61" => Fechas.Hoy.AddDays(61),
            "sabado" => Fechas.PrimerDiaDeLaSemana(DayOfWeek.Saturday),
            _ => Fechas.PrimerDiaDeLaSemana(DayOfWeek.Sunday),
        };

        var respuesta = await Pedir(yo.Http, fecha);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains(mensaje, await Texto(respuesta));
    }

    // ---------- 7. Fecha tomada ----------

    [Fact]
    public async Task Pedir_fecha_tomada_da_409()
    {
        var otro = await NuevoCliente();
        var yo = await NuevoCliente();
        var fecha = Fechas.Siguiente();
        Assert.Equal(HttpStatusCode.Created, (await Pedir(otro.Http, fecha)).StatusCode);

        var respuesta = await Pedir(yo.Http, fecha);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("Esa fecha ya está tomada. Elegí otra.", await Texto(respuesta));
    }

    // ---------- 8. Un turno activo por cliente ----------

    [Fact]
    public async Task Pedir_con_turno_activo_da_409_con_mi_codigo()
    {
        var yo = await NuevoCliente();
        var primero = (await (await Pedir(yo.Http, Fechas.Siguiente())).Content.ReadFromJsonAsync<TurnoPedido>())!;

        var respuesta = await Pedir(yo.Http, Fechas.Siguiente());

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains($"Ya tenés un turno activo (código {primero.Codigo}).", await Texto(respuesta));
    }

    // ---------- 9. Carrera real y los índices de la base ----------

    [Fact]
    public async Task Dos_clientes_piden_la_misma_fecha_al_mismo_tiempo_y_solo_uno_la_obtiene()
    {
        var a = await NuevoCliente();
        var b = await NuevoCliente();
        var fecha = Fechas.Siguiente();

        var respuestas = await Task.WhenAll(Pedir(a.Http, fecha), Pedir(b.Http, fecha));

        var codigos = respuestas.Select(r => r.StatusCode).OrderBy(c => c).ToArray();
        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], codigos);
        Assert.Equal(1, await EnLaBase(db => db.Turnos.CountAsync(t => t.Fecha == fecha)));
    }

    [Fact]
    public async Task La_base_rechaza_dos_turnos_activos_en_la_misma_fecha_aunque_se_saltee_el_servicio()
    {
        var a = await NuevoCliente();
        var b = await NuevoCliente();
        var fecha = Fechas.Siguiente();

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => EnLaBase(async db =>
        {
            db.Turnos.Add(TurnoDirecto(a.Id, fecha));
            db.Turnos.Add(TurnoDirecto(b.Id, fecha));
            return await db.SaveChangesAsync();
        }));
        Assert.Contains(AppDbContext.IndiceFechaOcupada, error.InnerException!.Message);
    }

    [Fact]
    public async Task La_base_rechaza_dos_turnos_activos_del_mismo_cliente_aunque_se_saltee_el_servicio()
    {
        var a = await NuevoCliente();

        var error = await Assert.ThrowsAsync<DbUpdateException>(() => EnLaBase(async db =>
        {
            db.Turnos.Add(TurnoDirecto(a.Id, Fechas.Siguiente()));
            db.Turnos.Add(TurnoDirecto(a.Id, Fechas.Siguiente()));
            return await db.SaveChangesAsync();
        }));
        Assert.Contains(AppDbContext.IndiceClienteConActivo, error.InnerException!.Message);
    }

    [Fact]
    public async Task El_repositorio_avisa_que_indice_choco_para_que_el_servicio_de_el_mensaje_correcto()
    {
        // En la carrera, el segundo pedido puede frenarse en el chequeo del servicio o en el índice de la base, según
        // el orden en que lleguen. Esta prueba fuerza el camino del índice: el repositorio tiene que decir cuál chocó.
        var a = await NuevoCliente();
        var b = await NuevoCliente();
        var fecha = Fechas.Siguiente();
        Assert.Equal(HttpStatusCode.Created, (await Pedir(a.Http, fecha)).StatusCode);

        using var scope = factory.Services.CreateScope();
        var repo = scope.ServiceProvider.GetRequiredService<Proyecto.Api.Repositories.TurnoRepository>();
        var conFechaOcupada = await Assert.ThrowsAsync<Proyecto.Api.Repositories.ConflictoUnicoException>(
            () => repo.Agregar(TurnoDirecto(b.Id, fecha)));
        var conOtroActivo = await Assert.ThrowsAsync<Proyecto.Api.Repositories.ConflictoUnicoException>(
            () => repo.Agregar(TurnoDirecto(a.Id, Fechas.Siguiente())));

        Assert.Equal(AppDbContext.IndiceFechaOcupada, conFechaOcupada.Indice);
        Assert.Equal(AppDbContext.IndiceClienteConActivo, conOtroActivo.Indice);
    }

    private static Turno TurnoDirecto(string clienteId, DateOnly fecha) => new()
    {
        Codigo = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
        ClienteId = clienteId,
        Fecha = fecha,
        Direccion = "x",
        Localidad = "x",
        CreadoEn = DateTimeOffset.UtcNow,
        ActualizadoEn = DateTimeOffset.UtcNow,
    };

    // ---------- 10. Cancelado libera ----------

    [Fact]
    public async Task Un_turno_cancelado_libera_la_fecha_y_deja_pedir_otro()
    {
        var a = await NuevoCliente();
        var b = await NuevoCliente();
        var fecha = Fechas.Siguiente();
        var turno = (await (await Pedir(a.Http, fecha)).Content.ReadFromJsonAsync<TurnoPedido>())!;

        // Cancelar llega en la ola 4: por ahora se cancela a mano en la base.
        await EnLaBase(async db =>
        {
            var t = await db.Turnos.SingleAsync(x => x.Codigo == turno.Codigo.Replace("-", ""));
            t.Estado = EstadoTurno.Cancelado;
            return await db.SaveChangesAsync();
        });

        Assert.Equal(HttpStatusCode.Created, (await Pedir(b.Http, fecha)).StatusCode);              // otro toma la fecha
        Assert.Equal(HttpStatusCode.Created, (await Pedir(a.Http, Fechas.Siguiente())).StatusCode); // a puede pedir otro
    }

    // ---------- 11. Validación de campos ----------

    [Fact]
    public async Task Pedir_sin_fecha_direccion_o_localidad_o_con_observaciones_largas_da_400()
    {
        var yo = await NuevoCliente();
        var fecha = Fechas.Siguiente();

        var sinFecha = await Pedir(yo.Http, null);
        var sinDireccion = await Pedir(yo.Http, fecha, direccion: "");
        var sinLocalidad = await Pedir(yo.Http, fecha, localidad: "");
        var largas = await Pedir(yo.Http, fecha, observaciones: new string('x', 501));

        Assert.Contains("Elegí una fecha", await Texto(sinFecha));
        Assert.Contains("La dirección es obligatoria", await Texto(sinDireccion));
        Assert.Contains("La localidad es obligatoria", await Texto(sinLocalidad));
        Assert.Contains("hasta 500 caracteres", await Texto(largas));
        Assert.All([sinFecha, sinDireccion, sinLocalidad, largas], r => Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode));
        Assert.Equal(0, await EnLaBase(db => db.Turnos.CountAsync(t => t.ClienteId == yo.Id)));
    }

    // ---------- 12. El admin no pide turnos ----------

    [Fact]
    public async Task Un_administrador_no_puede_pedir_turnos()
    {
        var email = $"admin-{Guid.NewGuid():N}@ejemplo.com";
        using (var scope = factory.Services.CreateScope())
        {
            var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
            var admin = new Usuario { UserName = email, Email = email, Nombre = "Admin" };
            Assert.True((await usuarios.CreateAsync(admin, "unaclavelarga")).Succeeded);
            Assert.True((await usuarios.AddToRoleAsync(admin, Roles.Administrador)).Succeeded);
        }
        var http = factory.CreateClient();
        var sesion = await (await http.PostAsJsonAsync("/api/auth/login", new { email, password = "unaclavelarga" }))
            .Content.ReadFromJsonAsync<Sesion>();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sesion!.Token);

        Assert.Equal(HttpStatusCode.Forbidden, (await http.GetAsync("/api/turnos/disponibilidad")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Pedir(http, Fechas.Siguiente())).StatusCode);
    }
}

/// <summary>
/// Fechas pedibles calculadas por la prueba (no por el código probado): hoy en Argentina, días hábiles entre mañana y
/// hoy + 60. Entrega una distinta en cada llamada, para que las pruebas no se pisen.
/// </summary>
internal static class Fechas
{
    public static readonly DateOnly Hoy = DateOnly.FromDateTime(
        TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Argentina/Buenos_Aires")).DateTime);

    private static readonly List<DateOnly> Habiles = Enumerable.Range(1, 60)
        .Select(n => Hoy.AddDays(n))
        .Where(d => d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
        .ToList();

    private static int _proxima;

    public static DateOnly PrimerDia => Habiles[0];
    public static DateOnly UltimoDia => Habiles[^1];

    public static DateOnly Siguiente() => Habiles[Interlocked.Increment(ref _proxima) - 1];

    private static int _lejana = 100;
    private static int _pasada;

    /// <summary>Más allá de los 60 días: solo para turnos cargados directo en la base (no se pueden pedir).</summary>
    public static DateOnly Lejana() => Hoy.AddDays(Interlocked.Increment(ref _lejana));

    /// <summary>Un día del pasado, distinto en cada llamada (turnos cargados directo en la base).</summary>
    public static DateOnly Pasada() => Hoy.AddDays(-Interlocked.Increment(ref _pasada));

    public static DateOnly PrimerDiaDeLaSemana(DayOfWeek dia) =>
        Enumerable.Range(1, 7).Select(n => Hoy.AddDays(n)).First(d => d.DayOfWeek == dia);
}
