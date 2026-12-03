using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Proyecto.Api.Controllers;
using Proyecto.Api.Data;
using Proyecto.Api.Models;
using Proyecto.Api.Repositories;
using Proyecto.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// ---------- Base de datos ----------
// La cadena de conexión sale de configuración (user-secrets en local). Se lee recién cuando se usa la base.
builder.Services.AddDbContext<AppDbContext>((sp, opciones) =>
    opciones.UseSqlServer(sp.GetRequiredService<IConfiguration>().GetConnectionString("Default")));

// ---------- Identity: usuarios, roles, contraseñas, bloqueo ----------
builder.Services
    .AddIdentityCore<Usuario>(o =>
    {
        // Largo antes que complejidad: 8 caracteres, sin obligar mayúsculas ni símbolos.
        o.Password.RequiredLength = 8;
        o.Password.RequireDigit = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
        o.Password.RequiredUniqueChars = 1;

        o.User.RequireUniqueEmail = true;

        // 5 contraseñas malas seguidas bloquean la cuenta 15 minutos (frena a quien prueba claves al azar).
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        o.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager();

// ---------- JWT ----------
// Si falta la clave o es corta, la app no arranca (mejor fallar al inicio que firmar tokens débiles).
builder.Services.AddOptions<JwtOpciones>()
    .Bind(builder.Configuration.GetSection("Jwt"))
    .Validate(o => Encoding.UTF8.GetByteCount(o.Clave) >= 32, "Falta Jwt:Clave o tiene menos de 32 caracteres.")
    .ValidateOnStart();

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
builder.Services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOpciones>>((o, jwt) =>
    {
        o.MapInboundClaims = false; // usa los nombres de claims del token tal cual ("sub", "role", ...)
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Value.Emisor,
            ValidateAudience = true,
            ValidAudience = jwt.Value.Audiencia,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Value.Clave)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),
            NameClaimType = "sub",
            RoleClaimType = "role",
        };
    });
builder.Services.AddAuthorization();

// ---------- Errores ----------
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorErrores>();

// ---------- Capas: repositorios y servicios ----------
builder.Services.AddSingleton(TimeProvider.System); // el reloj real; las pruebas unitarias usan uno falso
builder.Services.AddScoped<TurnoRepository>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<TurnoService>();
builder.Services.AddScoped<SemillaAdmin>();

// ---------- Límites por IP: consulta pública, registro y login ----------
builder.Services.AddLimitesPorIp(builder.Configuration);

// ---------- HSTS: "a este sitio entrá siempre por HTTPS" ----------
// 30 días y sin subdominios (runasp.net no es nuestro). .NET no la manda a localhost ni por http.
builder.Services.AddHsts(o =>
{
    o.MaxAge = TimeSpan.FromDays(30);
    o.IncludeSubDomains = false;
    o.Preload = false;
});

// Los enums (ej. EstadoTurno) viajan en el JSON como texto: "EnEspera", no 0.
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();

var app = builder.Build();

// ---------- Primer admin ----------
// Antes de atender pedidos: si no hay ningún admin, lo crea con la configuración. Si falla (ej. la base no responde),
// se anota en el log y la app arranca igual: el resto del sitio no depende del admin.
using (var scope = app.Services.CreateScope())
{
    try
    {
        await scope.ServiceProvider.GetRequiredService<SemillaAdmin>()
            .Sembrar(app.Configuration["AdminInicial:Email"], app.Configuration["AdminInicial:Password"]);
    }
    catch (Exception e)
    {
        app.Logger.LogError(e, "No se pudo correr la semilla del admin inicial.");
    }
}

app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

// Cabeceras de seguridad. CSP: solo se ejecutan scripts de este mismo sitio (frena la mayoría de los XSS que podrían
// robar el token). 'unsafe-inline' solo en estilos, porque Angular inyecta los estilos de los componentes.
app.Use(async (http, next) =>
{
    http.Response.Headers.ContentSecurityPolicy =
        "default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'";
    http.Response.Headers.XContentTypeOptions = "nosniff";
    http.Response.Headers["Referrer-Policy"] = "no-referrer"; // otros sitios no ven de qué página venimos
    await next();
});

if (!app.Environment.IsDevelopment())
{
    app.UseHsts(); // en desarrollo no: el navegador recordaría HTTPS para localhost y molestaría con otros proyectos
}

app.UseHttpsRedirection();

// Sirve el Angular compilado que está en wwwroot (index.html, .js, .css).
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter(); // solo actúa en los endpoints con [EnableRateLimiting] (consulta, registro y login)

app.MapControllers();

// Una URL /api/... que no existe es un error de la API: 404, nunca la página de Angular.
app.Map("/api/{**resto}", () => Results.NotFound());

// Cualquier otra ruta (ej. /mis-turnos) la resuelve Angular en el navegador: devolvemos index.html.
app.MapFallbackToFile("index.html");

app.Run();
