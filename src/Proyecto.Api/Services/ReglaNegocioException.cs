namespace Proyecto.Api.Services;

/// <summary>
/// Una regla del negocio no se cumple (ej. CUIT repetido). El servicio la lanza con el código HTTP y un mensaje para
/// el usuario; ManejadorErrores la convierte en una respuesta ProblemDetails.
/// </summary>
public class ReglaNegocioException(int codigoHttp, string mensaje) : Exception(mensaje)
{
    public int CodigoHttp { get; } = codigoHttp;
}
