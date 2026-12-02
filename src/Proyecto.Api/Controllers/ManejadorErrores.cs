using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Proyecto.Api.Services;

namespace Proyecto.Api.Controllers;

/// <summary>
/// Convierte una ReglaNegocioException en una respuesta HTTP con formato ProblemDetails, con el mensaje en "detail".
/// Así los controladores no repiten try/catch. Cualquier otro error sigue siendo un 500 sin detalles internos.
/// </summary>
public class ManejadorErrores(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext http, Exception exception, CancellationToken ct)
    {
        if (exception is not ReglaNegocioException regla) return false;

        http.Response.StatusCode = regla.CodigoHttp;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = http,
            ProblemDetails = new ProblemDetails { Status = regla.CodigoHttp, Detail = regla.Message },
        });
    }
}
