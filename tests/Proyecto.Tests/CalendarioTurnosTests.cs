using Proyecto.Api.Services;

namespace Proyecto.Tests;

/// <summary>
/// Criterios 1 y 2 de la ola 3. Días de referencia (calculados a mano):
/// 2026-12-02 miércoles · 12-03 jueves · 12-04 viernes · 12-05 sábado · 12-06 domingo · 12-07 lunes ·
/// 2027-01-29 viernes · 01-31 domingo · 02-04 jueves · 02-05 viernes.
/// </summary>
public class CalendarioTurnosTests
{
    private static DateOnly D(string iso) => DateOnly.Parse(iso);

    private static readonly DateOnly Miercoles = D("2026-12-02");

    [Theory]
    [InlineData("2026-12-03", true)]   // mañana (jueves)
    [InlineData("2026-12-04", true)]   // viernes
    [InlineData("2026-12-07", true)]   // lunes
    [InlineData("2026-12-02", false)]  // hoy
    [InlineData("2026-11-30", false)]  // pasado
    [InlineData("2026-12-05", false)]  // sábado
    [InlineData("2026-12-06", false)]  // domingo
    public void Pedible_con_hoy_miercoles(string fecha, bool esperado) =>
        Assert.Equal(esperado, CalendarioTurnos.EsPedible(D(fecha), Miercoles));

    [Fact]
    public void El_dia_60_es_pedible_y_el_61_no()
    {
        var domingo = D("2026-12-06");
        Assert.True(CalendarioTurnos.EsPedible(D("2027-02-04"), domingo));  // +60, jueves
        Assert.False(CalendarioTurnos.EsPedible(D("2027-02-05"), domingo)); // +61, viernes
    }

    [Theory]
    [InlineData("2026-12-02", "2026-12-03")] // miércoles → jueves
    [InlineData("2026-12-04", "2026-12-07")] // viernes → lunes
    [InlineData("2026-12-05", "2026-12-07")] // sábado → lunes
    public void Primer_dia_pedible(string hoy, string esperado) =>
        Assert.Equal(D(esperado), CalendarioTurnos.PrimerDiaPedible(D(hoy)));

    [Theory]
    [InlineData("2026-12-06", "2027-02-04")] // +60 es jueves → ese mismo
    [InlineData("2026-12-02", "2027-01-29")] // +60 es domingo → el viernes anterior
    public void Ultimo_dia_pedible(string hoy, string esperado) =>
        Assert.Equal(D(esperado), CalendarioTurnos.UltimoDiaPedible(D(hoy)));

    [Theory]
    [InlineData("2026-12-03T01:00:00Z", "2026-12-02")] // 22:00 en Argentina: sigue siendo el 2
    [InlineData("2026-12-03T02:59:00Z", "2026-12-02")] // 23:59 en Argentina
    [InlineData("2026-12-03T03:00:00Z", "2026-12-03")] // 00:00 en Argentina: ya es el 3
    public void Hoy_se_calcula_en_hora_de_Argentina(string utc, string esperado) =>
        Assert.Equal(D(esperado), CalendarioTurnos.HoyEnArgentina(new RelojFijo(DateTimeOffset.Parse(utc))));
}

/// <summary>Reloj falso: siempre devuelve la misma hora. Escrito acá para no sumar paquetes.</summary>
public sealed class RelojFijo(DateTimeOffset ahora) : TimeProvider
{
    public override DateTimeOffset GetUtcNow() => ahora;
}
