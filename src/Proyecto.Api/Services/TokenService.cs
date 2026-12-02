using System.Security.Claims;
using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Proyecto.Api.Models;

namespace Proyecto.Api.Services;

/// <summary>
/// Crea el JWT de una sesión. El token lleva quién es (sub), su rol y su nombre, firmado con la clave secreta:
/// si alguien cambia una letra del contenido, la firma deja de coincidir y la API lo rechaza.
/// </summary>
public class TokenService(IOptions<JwtOpciones> opciones)
{
    private readonly JwtOpciones _jwt = opciones.Value;

    public SesionRespuesta Crear(Usuario usuario, string rol)
    {
        // Sin milisegundos: el JWT guarda segundos, así la respuesta y el token dicen exactamente lo mismo.
        var ahora = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var expira = ahora.AddMinutes(_jwt.MinutosVigencia);

        var token = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _jwt.Emisor,
            Audience = _jwt.Audiencia,
            Subject = new ClaimsIdentity(
            [
                new Claim("sub", usuario.Id),
                new Claim("role", rol),
                new Claim("name", usuario.Nombre),
            ]),
            IssuedAt = ahora.UtcDateTime,
            NotBefore = ahora.UtcDateTime,
            Expires = expira.UtcDateTime,
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.Clave)), SecurityAlgorithms.HmacSha256),
        });

        return new SesionRespuesta(token, expira, usuario.Nombre, rol);
    }
}
