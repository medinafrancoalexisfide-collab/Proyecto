using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Proyecto.Api.Services;

/// <summary>
/// Límite de consultas públicas por IP, con el rate limiting que trae .NET (sin paquetes).
/// Ventana fija de 1 minuto; el número sale de Consulta:PorMinuto (10 si no está configurado).
/// El contador vive en memoria: si la app se reinicia se pierde, y eso solo regala un minuto.
/// </summary>
public static class LimiteConsulta
{
    public const string Politica = "consulta";

    public static IServiceCollection AddLimiteConsulta(this IServiceCollection services, IConfiguration config)
    {
        var porMinuto = config.GetValue("Consulta:PorMinuto", 10);

        return services.AddRateLimiter(o =>
        {
            o.AddPolicy(Politica, http => RateLimitPartition.GetFixedWindowLimiter(
                // Una "cuenta" por IP. Sin IP (no debería pasar detrás de IIS) comparten una sola: más estricto, no menos.
                http.Connection.RemoteIpAddress?.ToString() ?? "sin-ip",
                _ => new FixedWindowRateLimiterOptions { PermitLimit = porMinuto, Window = TimeSpan.FromMinutes(1), QueueLimit = 0 }));

            o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            o.OnRejected = async (contexto, ct) =>
            {
                var http = contexto.HttpContext;
                http.Response.Headers.RetryAfter = "60";
                await http.RequestServices.GetRequiredService<IProblemDetailsService>().WriteAsync(new ProblemDetailsContext
                {
                    HttpContext = http,
                    ProblemDetails = new ProblemDetails
                    {
                        Status = StatusCodes.Status429TooManyRequests,
                        Detail = "Hiciste muchas consultas seguidas. Probá de nuevo en un minuto.",
                    },
                });
            };
        });
    }
}
