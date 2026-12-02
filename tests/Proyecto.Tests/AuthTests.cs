using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Proyecto.Api.Models;

namespace Proyecto.Tests;

/// <summary>Criterios 1 a 9 de la ola 2 (docs/olas/ola-2.md), por HTTP contra la API real y SQL Server real.</summary>
[Collection("Api")]
public class AuthTests(ApiFactory factory)
{
    private readonly HttpClient _cliente = factory.CreateClient();

    // ---------- Ayudas ----------

    private sealed record Sesion(string Token, DateTimeOffset Expira, string Nombre, string Rol);
    private sealed record Yo(string Nombre, string Apellido, string Email, string Rol);

    /// <summary>Datos de registro válidos y únicos (cada prueba usa su propio email y CUIT).</summary>
    private static Dictionary<string, string> NuevoRegistro()
    {
        var cuit = CuitDePrueba.Generar();
        return new()
        {
            ["nombre"] = "Franco",
            ["apellido"] = "Medina",
            ["cuit"] = $"{cuit[..2]}-{cuit[2..10]}-{cuit[10]}", // con guiones, como lo escribe una persona
            ["telefono"] = "3764 123456",
            ["email"] = $"prueba-{Guid.NewGuid():N}@ejemplo.com",
            ["password"] = "unaclavelarga",
        };
    }

    private Task<HttpResponseMessage> Registrar(object datos) => _cliente.PostAsJsonAsync("/api/auth/registro", datos);

    private Task<HttpResponseMessage> Ingresar(string email, string password) =>
        _cliente.PostAsJsonAsync("/api/auth/login", new { email, password });

    private async Task<HttpResponseMessage> PedirYo(string? token)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Get, "/api/auth/yo");
        if (token is not null) pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return await _cliente.SendAsync(pedido);
    }

    private static async Task<string> Detalle(HttpResponseMessage r) => await r.Content.ReadAsStringAsync();

    // ---------- 1. Registro válido ----------

    [Fact]
    public async Task Registro_valido_crea_cliente_con_cuit_sin_guiones()
    {
        var datos = NuevoRegistro();

        var respuesta = await Registrar(datos);

        Assert.Equal(HttpStatusCode.Created, respuesta.StatusCode);
        var sesion = await respuesta.Content.ReadFromJsonAsync<Sesion>();
        Assert.False(string.IsNullOrEmpty(sesion!.Token)); // al registrarse ya queda con sesión
        Assert.Equal(Roles.Cliente, sesion.Rol);

        using var scope = factory.Services.CreateScope();
        var usuarios = scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>();
        var usuario = await usuarios.FindByEmailAsync(datos["email"]);
        Assert.NotNull(usuario);
        Assert.Equal(datos["cuit"].Replace("-", ""), usuario.Cuit);
        Assert.True(await usuarios.IsInRoleAsync(usuario, Roles.Cliente));
    }

    // ---------- 2. CUIT inválido ----------

    [Theory]
    [InlineData("20-12345678-7")] // verificador equivocado
    [InlineData("2012345678")]    // 10 dígitos
    public async Task Registro_con_cuit_invalido_da_400(string cuit)
    {
        var datos = NuevoRegistro();
        datos["cuit"] = cuit;

        var respuesta = await Registrar(datos);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("El CUIT no es válido", await Detalle(respuesta));
    }

    // ---------- 3. Repetidos ----------

    [Fact]
    public async Task Registro_con_email_repetido_da_409()
    {
        var primero = NuevoRegistro();
        Assert.Equal(HttpStatusCode.Created, (await Registrar(primero)).StatusCode);
        var segundo = NuevoRegistro();
        segundo["email"] = primero["email"].ToUpperInvariant(); // mismo email con otras mayúsculas

        var respuesta = await Registrar(segundo);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("Ya existe una cuenta con ese email", await Detalle(respuesta));
    }

    [Fact]
    public async Task Registro_con_cuit_repetido_da_409()
    {
        var primero = NuevoRegistro();
        Assert.Equal(HttpStatusCode.Created, (await Registrar(primero)).StatusCode);
        var segundo = NuevoRegistro();
        segundo["cuit"] = primero["cuit"].Replace("-", ""); // mismo CUIT escrito sin guiones

        var respuesta = await Registrar(segundo);

        Assert.Equal(HttpStatusCode.Conflict, respuesta.StatusCode);
        Assert.Contains("Ya existe una cuenta con ese CUIT", await Detalle(respuesta));
    }

    // ---------- 4. Contraseña corta y campos vacíos ----------

    [Fact]
    public async Task Registro_con_password_corta_da_400()
    {
        var datos = NuevoRegistro();
        datos["password"] = "1234567";

        var respuesta = await Registrar(datos);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains("al menos 8 caracteres", await Detalle(respuesta));
    }

    [Theory]
    [InlineData("nombre", "El nombre es obligatorio")]
    [InlineData("apellido", "El apellido es obligatorio")]
    [InlineData("telefono", "El teléfono es obligatorio")]
    [InlineData("email", "El email es obligatorio")]
    [InlineData("cuit", "El CUIT es obligatorio")]
    public async Task Registro_con_campo_vacio_da_400_con_su_mensaje(string campo, string mensaje)
    {
        var datos = NuevoRegistro();
        datos[campo] = "";

        var respuesta = await Registrar(datos);

        Assert.Equal(HttpStatusCode.BadRequest, respuesta.StatusCode);
        Assert.Contains(mensaje, await Detalle(respuesta));
    }

    // ---------- 5. Login correcto ----------

    [Fact]
    public async Task Login_correcto_devuelve_token_de_60_minutos_con_rol()
    {
        var datos = NuevoRegistro();
        await Registrar(datos);

        var respuesta = await Ingresar(datos["email"], datos["password"]);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var sesion = await respuesta.Content.ReadFromJsonAsync<Sesion>();
        Assert.Equal("Franco", sesion!.Nombre);
        Assert.Equal(Roles.Cliente, sesion.Rol);

        var jwt = new JsonWebToken(sesion.Token);
        Assert.Equal(TimeSpan.FromMinutes(60), jwt.ValidTo - jwt.IssuedAt);
        Assert.Equal(Roles.Cliente, jwt.GetClaim("role").Value);
        Assert.Equal(sesion.Expira.UtcDateTime, jwt.ValidTo, TimeSpan.FromSeconds(1));
    }

    // ---------- 6. Login incorrecto: mismo mensaje ----------

    [Fact]
    public async Task Login_con_email_inexistente_o_password_mala_da_401_con_el_mismo_mensaje()
    {
        var datos = NuevoRegistro();
        await Registrar(datos);

        var noExiste = await Ingresar($"nadie-{Guid.NewGuid():N}@ejemplo.com", "unaclavelarga");
        var claveMala = await Ingresar(datos["email"], "otraclavelarga");

        Assert.Equal(HttpStatusCode.Unauthorized, noExiste.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, claveMala.StatusCode);
        Assert.Contains("Email o contraseña incorrectos", await Detalle(noExiste));
        Assert.Contains("Email o contraseña incorrectos", await Detalle(claveMala));
    }

    // ---------- 7. Bloqueo ----------

    [Fact]
    public async Task Cinco_passwords_malas_bloquean_la_cuenta_aunque_despues_sea_la_buena()
    {
        var datos = NuevoRegistro();
        await Registrar(datos);

        for (var i = 0; i < 5; i++)
            await Ingresar(datos["email"], "otraclavelarga");
        var conLaBuena = await Ingresar(datos["email"], datos["password"]);

        Assert.NotEqual(HttpStatusCode.OK, conLaBuena.StatusCode);
        Assert.Contains("Cuenta bloqueada temporalmente", await Detalle(conLaBuena));
    }

    // ---------- 8. /api/auth/yo ----------

    [Fact]
    public async Task Yo_sin_token_da_401()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await PedirYo(null)).StatusCode);
    }

    [Fact]
    public async Task Yo_con_token_alterado_da_401()
    {
        var datos = NuevoRegistro();
        var sesion = await (await Registrar(datos)).Content.ReadFromJsonAsync<Sesion>();
        var partes = sesion!.Token.Split('.');
        // Cambiamos el contenido (payload) sin volver a firmar: la firma ya no coincide.
        var payloadFalso = Base64UrlEncoder.Encode("{\"sub\":\"otro\",\"role\":\"Administrador\"}");
        var alterado = $"{partes[0]}.{payloadFalso}.{partes[2]}";

        Assert.Equal(HttpStatusCode.Unauthorized, (await PedirYo(alterado)).StatusCode);
    }

    [Fact]
    public async Task Yo_con_token_vencido_da_401()
    {
        var datos = NuevoRegistro();
        await Registrar(datos);
        string id;
        using (var scope = factory.Services.CreateScope())
            id = (await scope.ServiceProvider.GetRequiredService<UserManager<Usuario>>().FindByEmailAsync(datos["email"]))!.Id;

        // Token bien firmado, pero que venció hace 2 horas.
        var vencido = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = ApiFactory.Emisor,
            Audience = ApiFactory.Audiencia,
            Subject = new ClaimsIdentity([new Claim("sub", id), new Claim("role", Roles.Cliente)]),
            IssuedAt = DateTime.UtcNow.AddHours(-3),
            NotBefore = DateTime.UtcNow.AddHours(-3),
            Expires = DateTime.UtcNow.AddHours(-2),
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(ApiFactory.ClaveJwt)), SecurityAlgorithms.HmacSha256),
        });

        Assert.Equal(HttpStatusCode.Unauthorized, (await PedirYo(vencido)).StatusCode);
    }

    [Fact]
    public async Task Yo_con_token_valido_devuelve_mis_datos()
    {
        var datos = NuevoRegistro();
        var sesion = await (await Registrar(datos)).Content.ReadFromJsonAsync<Sesion>();

        var respuesta = await PedirYo(sesion!.Token);

        Assert.Equal(HttpStatusCode.OK, respuesta.StatusCode);
        var yo = await respuesta.Content.ReadFromJsonAsync<Yo>();
        Assert.Equal("Franco", yo!.Nombre);
        Assert.Equal("Medina", yo.Apellido);
        Assert.Equal(datos["email"], yo.Email);
        Assert.Equal(Roles.Cliente, yo.Rol);
    }

    // ---------- 9. Nada de datos internos en las respuestas ----------

    [Fact]
    public async Task Las_respuestas_no_incluyen_hash_ni_datos_internos()
    {
        var datos = NuevoRegistro();
        var registro = await Detalle(await Registrar(datos));
        var login = await Ingresar(datos["email"], datos["password"]);
        var loginJson = await Detalle(login);
        var token = (await login.Content.ReadFromJsonAsync<Sesion>())!.Token;
        var yo = await Detalle(await PedirYo(token));

        foreach (var json in new[] { registro, loginJson, yo })
        {
            foreach (var prohibido in new[] { "passwordHash", "securityStamp", "concurrencyStamp", datos["password"] })
                Assert.DoesNotContain(prohibido, json, StringComparison.OrdinalIgnoreCase);
        }
    }
}

/// <summary>Genera CUITs válidos al azar para que cada prueba tenga el suyo (independiente del código probado).</summary>
internal static class CuitDePrueba
{
    private static readonly int[] Pesos = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];

    public static string Generar()
    {
        while (true)
        {
            var base10 = "20" + Random.Shared.Next(10_000_000, 99_999_999);
            var suma = base10.Select((c, i) => (c - '0') * Pesos[i]).Sum();
            var verificador = 11 - suma % 11;
            if (verificador == 10) continue; // ese número no tiene verificador válido: probamos otro
            return base10 + (verificador == 11 ? 0 : verificador);
        }
    }
}
