using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Proyecto.Api.Services;

/// <summary>
/// Límites de pedidos por IP, con el rate limiting que trae .NET (sin paquetes). Ventana fija de 1 minuto.
/// - "consulta": la consulta pública (ola 6). Consulta:PorMinuto, 10 si no está configurado.
/// - "cuenta": registro y login, con un contador compartido entre los dos (Cierre, hallazgo H1). Cuenta:PorMinuto, 10.
///   Frena a quien prueba CUITs o emails en el registro, o contraseñas contra muchas cuentas en el login.
/// Cada política tiene su propio contador. Viven en memoria: si la app se reinicia se pierden, y eso solo regala un minuto.
/// </summary>
public static class LimitesPorIp
{
    public const string Consulta = "consulta";
    public const string Cuenta = "cuenta";

    private static readonly Dictionary<string, string> Mensajes = new()
    {
        [Consulta] = "Hiciste muchas consultas seguidas. Probá de nuevo en un minuto.",
        [Cuenta] = "Hiciste muchos intentos seguidos. Probá de nuevo en un minuto.",
    };

    public static IServiceCollection AddLimitesPorIp(this IServiceCollection services, IConfiguration config)
    {
        var consultasPorMinuto = config.GetValue("Consulta:PorMinuto", 10);
        var intentosPorMinuto = config.GetValue("Cuenta:PorMinuto", 10);

        return services.AddRateLimiter(o =>
        {
            o.AddPolicy(Consulta, http => PorIp(http, consultasPorMinuto));
            o.AddPolicy(Cuenta, http => PorIp(http, intentosPorMinuto));

            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (contexto, ct) =>
            {
                var http = contexto.HttpContext;
                var politica = http.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
                http.Response.Headers.RetryAfter = "60";
                await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Detail = Mensajes.GetValueOrDefault(politica ?? "", "Hiciste muchos pedidos seguidos. Probá de nuevo en un minuto."),
                    },
                });
            };
        });
    }

    /// <summary>Una "cuenta" por IP. Sin IP (no debería pasar detrás de IIS) comparten una sola: más estricto, no menos.</summary>
    private static RateLimitPartition<string> PorIp(HttpContext http, int porMinuto) =>
        RateLimitPartition.GetFixedWindowLimiter(
            http.Connection.RemoteIpAddress?.ToString() ?? "sin-ip",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = porMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 });
}
