namespace Proyecto.Api.Services;

/// <summary>
/// Valida y normaliza CUIT/CUIL.
/// Regla del dígito verificador (AFIP): los 10 primeros dígitos se multiplican por 5,4,3,2,7,6,5,4,3,2 y se suman.
/// Verificador = 11 - (suma % 11). Si da 11, el verificador es 0. Si da 10, el número no es válido.
/// </summary>
public static class CuitValidador
{
    private static readonly int[] Pesos = [5, 4, 3, 2, 7, 6, 5, 4, 3, 2];

    /// <summary>Saca guiones y espacios: "20-12345678-6" → "20123456786". No valida.</summary>
    public static string Normalizar(string? cuit) =>
        (cuit ?? "").Replace("-", "").Replace(" ", "");

    public static bool EsValido(string? cuit)
    {
        var numero = Normalizar(cuit);
        if (numero.Length != 11 || !numero.All(char.IsAsciiDigit)) return false;

        var suma = 0;
        for (var i = 0; i < 10; i++)
            suma += (numero[i] - '0') * Pesos[i];

        var verificador = 11 - suma % 11;
        if (verificador == 10) return false;
        if (verificador == 11) verificador = 0;

        return numero[10] - '0' == verificador;
    }
}
