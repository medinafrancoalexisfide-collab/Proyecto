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

    /// <summary>"K7QM3XPA" → "K7QM-3XPA".</summary>
    public static string Formatear(string codigo) => $"{codigo[..4]}-{codigo[4..]}";
}
