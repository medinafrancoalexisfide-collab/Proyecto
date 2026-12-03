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
/// Criterios 4 a 12 de la ola 5: el admin ve todos los turnos y les cambia el estado. Por HTTP contra la API real.
/// Los turnos se cargan directo en la base cuando hace falta un estado o una fecha que el cliente no puede pedir
/// (pasada, de hoy o más allá de 60 días).
/// </summary>
[Collection("Api")]
public class AdminTurnosTests(ApiFactory factory)
{
    // ---------- Ayudas ----------

    private sealed record Sesion(string Token, DateTimeOffset Expira, string Nombre, string Rol);
    private sealed record TurnoPedido(string Codigo, DateOnly Fecha, string Estado);
    private sealed record ClienteAdmin(string Nombre, string Apellido, string? Cuit, string Telefono, string Email);
    private sealed record TurnoAdmin(int Id, string Codigo, DateOnly Fecha, string Estado, List<string> EstadosPosibles,
        string Direccion, string Localidad, string? Observaciones, ClienteAdmin Cliente, DateTimeOffset ActualizadoEn);

    private sealed record Cliente(HttpClient Http, string Id, string Email, string Cuit);

    private async Task<HttpClient> Admin()
    {
        var http = factory.CreateClient();
        var login = await http.PostAsJsonAsync("/api/auth/login", new { email = ApiFactory.AdminEmail, password = ApiFactory.AdminPassword });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var sesion = (await login.Content.ReadFromJsonAsync<Sesion>())!;
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", sesion.Token);
        return http;
    }

    private async Task<Cliente> NuevoCliente(string nombre = "Ana", string apellido = "Prueba")
    {
        var cuit = CuitDePrueba.Generar();
        var email = $"admin-turnos-{Guid.NewGuid():N}@ejemplo.com";
        var http = factory.CreateClient();
        var registro = await http.PostAsJsonAsync("/api/auth/registro", new
        {
            nombre, apellido, cuit, telefono = "3764 123456", email, password = "unaclavelarga",
        });
        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (await registro.Content.ReadFromJsonAsync<Sesion>())!.Token);

        using var scope = factory.Services.CreateScope();
        var id = (await scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>().FindByEmailAsync(email))!.Id;
        return new Cliente(http, id, email, cuit);
    }

    /// <summary>Carga un turno directo en la base y devuelve su id.</summary>
    private async Task<int> TurnoEnLaBase(string clienteId, DateOnly fecha, EstadoTurno estado = EstadoTurno.EnEspera,
        string? observaciones = null)
    {
        var turno = new Turno
        {
            Codigo = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant(),
            ClienteId = clienteId,
            Fecha = fecha,
            Direccion = "Av. Uruguay 1234",
            Localidad = "Posadas",
            Observaciones = observaciones,
            Estado = estado,
            CreadoEn = DateTimeOffset.UtcNow.AddDays(-1),
            ActualizadoEn = DateTimeOffset.UtcNow.AddDays(-1),
        };
        await EnLaBase(async db => { db.Turnos.Add(turno); return await db.SaveChangesAsync(); });
        return turno.Id;
    }

    private async Task<T> EnLaBase<T>(Func<AppDbContext, Task<T>> accion)
    {
        using var scope = factory.Services.CreateScope();
        return await accion(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    private Task<Turno> Leer(int id) => EnLaBase(db => db.Turnos.AsNoTracking().SingleAsync(t => t.Id == id));

    private static async Task<List<TurnoAdmin>> Listar(HttpClient http, string? estado = null)
    {
        var respuesta = await http.GetAsync("/api/admin/turnos" + (estado is null ? "" : "?estado=" + estado));
        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        return (await respuesta.Content.ReadFromJsonAsync<List<TurnoAdmin>>())!;
    }

    private static Task<HttpResponseMessage> Cambiar(HttpClient http, int id, string estadoActual, string estado) =>
        http.PutAsJsonAsync($"/api/admin/turnos/{id}/estado", new { estadoActual, estado });

    private static async Task<string> Texto(HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

    // ---------- 4. Ver todos los turnos con los datos del cliente ----------

    [Fact]
    public async Task El_admin_ve_los_turnos_de_todos_los_clientes_con_sus_datos_ordenados_por_fecha()
    {
        var franco = await NuevoCliente("Franco", "Medina");
        var ana = await NuevoCliente("Ana", "Gómez");
        var fechaFranco = Fechas.Lejana();
        var fechaAna = Fechas.Lejana();
        var idFranco = await TurnoEnLaBase(franco.Id, fechaFranco, observaciones: "Segundo piso");
        var idAna = await TurnoEnLaBase(ana.Id, fechaAna);

        var lista = await Listar(await Admin());

        var t = Assert.Single(lista, x => x.Id == idFranco);
        Assert.Matches("^[A-Z0-9]{4}-[A-Z0-9]{4}$", t.Codigo);
        Assert.Equal(fechaFranco, t.Fecha);
        Assert.Equal("EnEspera", t.Estado);
        Assert.Equal("Av. Uruguay 1234", t.Direccion);
        Assert.Equal("Posadas", t.Localidad);
        Assert.Equal("Segundo piso", t.Observaciones);
        Assert.Equal(new ClienteAdmin("Franco", "Medina", franco.Cuit, "3764 123456", franco.Email), t.Cliente);
        Assert.Contains(lista, x => x.Id == idAna && x.Cliente.Email == ana.Email);
        Assert.Equal(lista.Select(x => x.Fecha).Order(), lista.Select(x => x.Fecha));
    }

    // ---------- 5. Filtro por estado ----------

    [Fact]
    public async Task El_filtro_por_estado_trae_solo_ese_estado_activos_o_todos()
    {
        var a = await NuevoCliente();
        var b = await NuevoCliente();
        var c = await NuevoCliente();
        var enEspera = await TurnoEnLaBase(a.Id, Fechas.Lejana());
        var confirmado = await TurnoEnLaBase(b.Id, Fechas.Lejana(), EstadoTurno.Confirmado);
        var instalado = await TurnoEnLaBase(c.Id, Fechas.Pasada(), EstadoTurno.Instalado);
        var cancelado = await TurnoEnLaBase(c.Id, Fechas.Lejana(), EstadoTurno.Cancelado);
        var admin = await Admin();

        var soloConfirmados = await Listar(admin, "Confirmado");
        var activos = await Listar(admin, "Activos");
        var todos = await Listar(admin, "Todos");
        var sinFiltro = await Listar(admin);

        Assert.All(soloConfirmados, x => Assert.Equal("Confirmado", x.Estado));
        Assert.Contains(soloConfirmados, x => x.Id == confirmado);

        Assert.All(activos, x => Assert.Contains(x.Estado, new[] { "EnEspera", "EnPresupuesto", "Confirmado" }));
        Assert.Contains(activos, x => x.Id == enEspera);
        Assert.Contains(activos, x => x.Id == confirmado);

        int[] mios = [enEspera, confirmado, instalado, cancelado];
        Assert.All(mios, id => Assert.Contains(todos, x => x.Id == id));
        Assert.Equal(todos.Select(x => x.Id), sinFiltro.Select(x => x.Id));
    }

    [Theory]
    [InlineData("Cualquiera")]
    [InlineData("1")]
    [InlineData("enespera")]
    public async Task Un_filtro_de_estado_que_no_existe_da_400(string estado)
    {
        var respuesta = await (await Admin()).GetAsync("/api/admin/turnos?estado=" + estado);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("El filtro de estado no es válido.", await Texto(respuesta));
    }

    // ---------- 6. Solo el admin ----------

    [Fact]
    public async Task Sin_sesion_da_401_y_como_cliente_da_403()
    {
        var cliente = await NuevoCliente();
        var id = await TurnoEnLaBase(cliente.Id, Fechas.Lejana());
        var anonimo = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonimo.GetAsync("/api/admin/turnos")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Cambiar(anonimo, id, "EnEspera", "Cancelado")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await cliente.Http.GetAsync("/api/admin/turnos")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Cambiar(cliente.Http, id, "EnEspera", "Cancelado")).StatusCode);
        Assert.Equal(EstadoTurno.EnEspera, (await Leer(id)).Estado);
    }

    // ---------- 8. Cambio válido ----------

    [Fact]
    public async Task Un_cambio_valido_guarda_el_estado_y_la_hora_del_cambio()
    {
        var cliente = await NuevoCliente();
        var id = await TurnoEnLaBase(cliente.Id, Fechas.Lejana());
        var antes = await Leer(id);
        var admin = await Admin();

        var respuesta = await Cambiar(admin, id, "EnEspera", "EnPresupuesto");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var turno = (await respuesta.Content.ReadFromJsonAsync<TurnoAdmin>())!;
        Assert.Equal("EnPresupuesto", turno.Estado);
        Assert.Equal(["Confirmado", "Cancelado"], turno.EstadosPosibles); // fecha lejana: todavía no Instalado
        var despues = await Leer(id);
        Assert.Equal(EstadoTurno.EnPresupuesto, despues.Estado);
        Assert.True(despues.ActualizadoEn > antes.ActualizadoEn);
        Assert.Equal(antes.CreadoEn, despues.CreadoEn);

        // Y sigue: En presupuesto → Confirmado.
        Assert.Equal(HttpStatusCode.OK, (await Cambiar(admin, id, "EnPresupuesto", "Confirmado")).StatusCode);
        Assert.Equal(EstadoTurno.Confirmado, (await Leer(id)).Estado);
    }

    [Fact]
    public async Task Se_pueden_saltar_pasos_hacia_adelante()
    {
        var cliente = await NuevoCliente();
        var id = await TurnoEnLaBase(cliente.Id, Fechas.Lejana());

        var respuesta = await Cambiar(await Admin(), id, "EnEspera", "Confirmado");

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        Assert.Equal(EstadoTurno.Confirmado, (await Leer(id)).Estado);
    }

    // ---------- 9. Cambios inválidos ----------

    public static TheoryData<string, string, string> CambiosInvalidos => new()
    {
        { "Confirmado", "EnEspera", "Un turno Confirmado no puede volver a En espera." },
        { "EnPresupuesto", "EnPresupuesto", "El turno ya está En presupuesto." },
        { "Instalado", "Cancelado", "El turno está Instalado y ya no cambia de estado." },
        { "Cancelado", "EnEspera", "El turno está Cancelado y ya no cambia de estado." },
    };

    [Theory]
    [MemberData(nameof(CambiosInvalidos))]
    public async Task Un_cambio_invalido_da_409_con_mensaje_y_no_cambia_nada(string actual, string nuevo, string mensaje)
    {
        var cliente = await NuevoCliente();
        var estado = Enum.Parse<EstadoTurno>(actual);
        var id = await TurnoEnLaBase(cliente.Id, Fechas.Pasada(), estado);

        var respuesta = await Cambiar(await Admin(), id, actual, nuevo);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains(mensaje, await Texto(respuesta));
        Assert.Equal(estado, (await Leer(id)).Estado);
    }

    [Fact]
    public async Task Un_turno_que_no_existe_da_404()
    {
        var respuesta = await Cambiar(await Admin(), 999_999, "EnEspera", "Cancelado");

        Assert.Equal(HttpStatusCode.NotFound, respuesta.StatusCode);
        Assert.Contains("No existe ese turno.", await Texto(respuesta));
    }

    [Fact]
    public async Task Un_estado_que_no_existe_o_que_falta_da_400()
    {
        var cliente = await NuevoCliente();
        var id = await TurnoEnLaBase(cliente.Id, Fechas.Lejana());
        var admin = await Admin();

        var inventado = await Cambiar(admin, id, "EnEspera", "Terminado");
        var sinEstado = await admin.PutAsJsonAsync($"/api/admin/turnos/{id}/estado", new { estadoActual = "EnEspera" });

        Assert.Equal(HttpStatusCode.BadRequest, inventado.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, sinEstado.StatusCode);
        Assert.Contains("Elegí el estado nuevo.", await Texto(sinEstado));
        Assert.Equal(EstadoTurno.EnEspera, (await Leer(id)).Estado);
    }

    // ---------- 10. Cancelar libera la fecha ----------

    [Fact]
    public async Task Cuando_el_admin_cancela_la_fecha_se_libera_y_el_cliente_puede_pedir_otro()
    {
        var a = await NuevoCliente();
        var b = await NuevoCliente();
        var fecha = Fechas.Siguiente();
        var pedido = await a.Http.PostAsJsonAsync("/api/turnos", new { fecha, direccion = "x", localidad = "x" });
        Assert.Equal(HttpStatusCode.Created, pedido.StatusCode);
        var codigo = (await pedido.Content.ReadFromJsonAsync<TurnoPedido>())!.Codigo;
        var admin = await Admin();
        var id = (await Listar(admin, "EnEspera")).Single(x => x.Codigo == codigo).Id;

        Assert.Equal(HttpStatusCode.OK, (await Cambiar(admin, id, "EnEspera", "Cancelado")).StatusCode);

        var otroPideLaFecha = await b.Http.PostAsJsonAsync("/api/turnos", new { fecha, direccion = "x", localidad = "x" });
        var elMismoPideOtro = await a.Http.PostAsJsonAsync("/api/turnos", new { fecha = Fechas.Siguiente(), direccion = "x", localidad = "x" });
        Assert.Equal(HttpStatusCode.Created, otroPideLaFecha.StatusCode);
        Assert.Equal(HttpStatusCode.Created, elMismoPideOtro.StatusCode);
    }

    // ---------- 11. Cambios que se cruzan ----------

    [Fact]
    public async Task Si_el_turno_cambio_mientras_tanto_el_cambio_se_rechaza_con_409()
    {
        var cliente = await NuevoCliente();
        var id = await TurnoEnLaBase(cliente.Id, Fechas.Lejana());
        var admin = await Admin();
        Assert.Equal(HttpStatusCode.OK, (await Cambiar(admin, id, "EnEspera", "EnPresupuesto")).StatusCode);

        // Otra pestaña todavía muestra "En espera" y quiere cancelarlo.
        var respuesta = await Cambiar(admin, id, "EnEspera", "Cancelado");

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("El turno cambió mientras tanto. Recargá la lista.", await Texto(respuesta));
        Assert.Equal(EstadoTurno.EnPresupuesto, (await Leer(id)).Estado);
    }

    [Fact]
    public async Task Dos_cambios_al_mismo_tiempo_solo_uno_gana_y_el_otro_no_lo_pisa()
    {
        var cliente = await NuevoCliente();
        var id = await TurnoEnLaBase(cliente.Id, Fechas.Lejana());
        var admin1 = await Admin();
        var admin2 = await Admin();

        var respuestas = await Task.WhenAll(
            Cambiar(admin1, id, "EnEspera", "Confirmado"),
            Cambiar(admin2, id, "EnEspera", "Cancelado"));

        Assert.Equal([HttpStatusCode.OK, HttpStatusCode.Conflict], respuestas.Select(r => r.StatusCode).OrderBy(c => c));
        var ganador = respuestas[0].StatusCode == HttpStatusCode.OK ? EstadoTurno.Confirmado : EstadoTurno.Cancelado;
        Assert.Equal(ganador, (await Leer(id)).Estado);
    }

    // ---------- 12. Instalado solo desde la fecha ----------

    [Fact]
    public async Task Instalado_antes_de_la_fecha_da_409_y_no_se_ofrece()
    {
        var cliente = await NuevoCliente();
        var fecha = Fechas.Lejana();
        var id = await TurnoEnLaBase(cliente.Id, fecha, EstadoTurno.Confirmado);
        var admin = await Admin();

        var respuesta = await Cambiar(admin, id, "Confirmado", "Instalado");

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains($"Todavía no es la fecha del turno ({fecha:dd/MM/yyyy}): se puede marcar Instalado desde ese día.",
            await Texto(respuesta));
        Assert.Equal(EstadoTurno.Confirmado, (await Leer(id)).Estado);
        Assert.Equal(["Cancelado"], (await Listar(admin)).Single(x => x.Id == id).EstadosPosibles);
    }

    [Fact]
    public async Task Instalado_desde_la_fecha_del_turno_se_puede()
    {
        var a = await NuevoCliente();
        var b = await NuevoCliente();
        var deHoy = await TurnoEnLaBase(a.Id, Fechas.Hoy, EstadoTurno.Confirmado);
        var pasado = await TurnoEnLaBase(b.Id, Fechas.Pasada());
        var admin = await Admin();

        Assert.Equal(["Instalado", "Cancelado"], (await Listar(admin)).Single(x => x.Id == deHoy).EstadosPosibles);
        Assert.Equal(HttpStatusCode.OK, (await Cambiar(admin, deHoy, "Confirmado", "Instalado")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Cambiar(admin, pasado, "EnEspera", "Instalado")).StatusCode);
        Assert.Equal(EstadoTurno.Instalado, (await Leer(deHoy)).Estado);
        Assert.Equal(EstadoTurno.Instalado, (await Leer(pasado)).Estado);
    }
}
