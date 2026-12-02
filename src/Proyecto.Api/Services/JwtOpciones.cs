namespace Proyecto.Api.Services;

/// <summary>Configuración del JWT (sección "Jwt"). La Clave es secreta: user-secrets en local, panel en producción.</summary>
public class JwtOpciones
{
    public string Clave { get; set; } = "";
    public string Emisor { get; set; } = "";
    public string Audiencia { get; set; } = "";
    public int MinutosVigencia { get; set; } = 60;
}
