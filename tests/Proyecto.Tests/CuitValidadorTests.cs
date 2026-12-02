using Proyecto.Api.Services;

namespace Proyecto.Tests;

/// <summary>
/// Dígito verificador: se multiplican los 10 primeros dígitos por 5,4,3,2,7,6,5,4,3,2 y se suma.
/// Verificador = 11 - (suma % 11); si da 11 es 0; si da 10 el número no es válido.
/// Los valores de abajo están calculados a mano con esa regla (no con el código que se prueba).
/// </summary>
public class CuitValidadorTests
{
    [Theory]
    [InlineData("20123456786")]    // 2·5+0·4+1·3+2·2+3·7+4·6+5·5+6·4+7·3+8·2 = 148; 148 % 11 = 5; 11-5 = 6
    [InlineData("20-12345678-6")]  // con guiones
    [InlineData("20 12345678 6")]  // con espacios
    [InlineData("33693450239")]    // CUIT de la AFIP
    [InlineData("20000000060")]    // suma 22; 22 % 11 = 0; 11-0 = 11 → verificador 0
    public void Cuit_valido(string cuit) => Assert.True(CuitValidador.EsValido(cuit));

    [Theory]
    [InlineData("20123456787")]    // verificador equivocado
    [InlineData("20000000010")]    // suma 12; 12 % 11 = 1; 11-1 = 10 → ningún verificador sirve
    [InlineData("2012345678")]     // 10 dígitos
    [InlineData("201234567860")]   // 12 dígitos
    [InlineData("20.12345678.6")]  // separador no permitido
    [InlineData("2O123456786")]    // letra O en vez de cero
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Cuit_invalido(string? cuit) => Assert.False(CuitValidador.EsValido(cuit));

    [Theory]
    [InlineData("20-12345678-6", "20123456786")]
    [InlineData(" 20 12345678 6 ", "20123456786")]
    [InlineData("20123456786", "20123456786")]
    public void Normalizar_saca_guiones_y_espacios(string entrada, string esperado) =>
        Assert.Equal(esperado, CuitValidador.Normalizar(entrada));
}
