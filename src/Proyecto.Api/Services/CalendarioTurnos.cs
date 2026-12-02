namespace Proyecto.Api.Services;

/// <summary>
/// Reglas de qué días se pueden pedir (docs/dominio.md, regla 3): lunes a viernes, desde mañana hasta hoy + 60, en hora
/// de Argentina. Clase pura: recibe "hoy" como dato, así se prueba con cualquier fecha sin depender del reloj real.
/// </summary>
public static class CalendarioTurnos
{
    public const int DiasHaciaAdelante = 60;

    // Argentina no tiene horario de verano (UTC-3 todo el año). Nombre IANA y, de respaldo, el de Windows.
    private static readonly TimeZoneInfo ZonaArgentina = BuscarZona("America/Argentina/Buenos_Aires", "Argentina Standard Time");

    public static bool EstaEnRango(DateOnly fecha, DateOnly hoy) =>
        fecha > hoy && fecha <= hoy.AddDays(DiasHaciaAdelante);

    public static bool EsDiaHabil(DateOnly fecha) =>
        fecha.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday);

    public static bool EsPedible(DateOnly fecha, DateOnly hoy) => EstaEnRango(fecha, hoy) && EsDiaHabil(fecha);

    public static DateOnly PrimerDiaPedible(DateOnly hoy)
    {
        var dia = hoy.AddDays(1);
        while (!EsDiaHabil(dia)) dia = dia.AddDays(1);
        return dia;
    }

    public static DateOnly UltimoDiaPedible(DateOnly hoy)
    {
        var dia = hoy.AddDays(DiasHaciaAdelante);
        while (!EsDiaHabil(dia)) dia = dia.AddDays(-1);
        return dia;
    }

    /// <summary>La fecha de hoy en Argentina, sin importar en qué país esté el servidor.</summary>
    public static DateOnly HoyEnArgentina(TimeProvider reloj) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(reloj.GetUtcNow(), ZonaArgentina).DateTime);

    private static TimeZoneInfo BuscarZona(params string[] ids)
    {
        foreach (var id in ids)
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zona)) return zona;
        }
        return TimeZoneInfo.CreateCustomTimeZone("Argentina", TimeSpan.FromHours(-3), "Argentina", "Argentina");
    }
}
