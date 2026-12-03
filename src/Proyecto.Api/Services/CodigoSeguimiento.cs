using System.Security.Cryptography;

namespace Proyecto.Api.Services;

/// <summary>
/// Código de seguimiento del turno: 8 caracteres al azar, sin 0/O/1/I (se confunden al dictarlos).
/// Usa el generador criptográfico: a diferencia de Random, no se puede predecir el próximo código.
/// </summary>
public static class CodigoSeguimiento
{
    public const string Alfabeto = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static string Generar() => RandomNumberGenerator.GetString(Alfabeto, 8);

    /// <summary>Como lo escribe una persona → como se guarda: "k7qm-3xpa" → "K7QM3XPA".</summary>
    public static string Normalizar(string escrito) =>
        escrito.Replace("-", "").Replace(" ", "").Trim().ToUpperInvariant();

    /// <summary>¿Tiene la forma de un código? 8 caracteres, todos del alfabeto (ya normalizado).</summary>
    public static bool EsValido(string normalizado) => normalizado.Length == 8 && normalizado.All(Alfabeto.Contains);

    /// <summary>"K7QM3XPA" → "K7QM-3XPA".</summary>
    public static string Formatear(string codigo) => $"{codigo[..4]}-{codigo[4..]}";
}
