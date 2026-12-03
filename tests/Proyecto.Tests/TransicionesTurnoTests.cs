using Proyecto.Api.Models;
using Proyecto.Api.Services;
using static Proyecto.Api.Models.EstadoTurno;

namespace Proyecto.Tests;

/// <summary>Criterio 7 y 12 de la ola 5: qué cambios de estado se permiten. Unitarias, sin base ni HTTP.</summary>
public class TransicionesTurnoTests
{
    /// <summary>
    /// Las 25 combinaciones (5 estados × 5 estados) con lo que se espera de cada una. La tabla está escrita a mano a
    /// partir de docs/dominio.md, no calculada: así la prueba no repite la lógica que prueba.
    /// </summary>
    public static TheoryData<EstadoTurno, EstadoTurno, bool> TodasLasCombinaciones => new()
    {
        // Desde En espera: hacia adelante (saltando pasos también) o cancelar.
        { EnEspera, EnEspera, false },
        { EnEspera, EnPresupuesto, true },
        { EnEspera, Confirmado, true },
        { EnEspera, Instalado, true },
        { EnEspera, Cancelado, true },
        // Desde En presupuesto: no vuelve a En espera.
        { EnPresupuesto, EnEspera, false },
        { EnPresupuesto, EnPresupuesto, false },
        { EnPresupuesto, Confirmado, true },
        { EnPresupuesto, Instalado, true },
        { EnPresupuesto, Cancelado, true },
        // Desde Confirmado: solo Instalado o Cancelado.
        { Confirmado, EnEspera, false },
        { Confirmado, EnPresupuesto, false },
        { Confirmado, Confirmado, false },
        { Confirmado, Instalado, true },
        { Confirmado, Cancelado, true },
        // Finales: no cambian más.
        { Instalado, EnEspera, false },
        { Instalado, EnPresupuesto, false },
        { Instalado, Confirmado, false },
        { Instalado, Instalado, false },
        { Instalado, Cancelado, false },
        { Cancelado, EnEspera, false },
        { Cancelado, EnPresupuesto, false },
        { Cancelado, Confirmado, false },
        { Cancelado, Instalado, false },
        { Cancelado, Cancelado, false },
    };

    [Theory]
    [MemberData(nameof(TodasLasCombinaciones))]
    public void Solo_se_permiten_las_transiciones_hacia_adelante_o_a_cancelado(EstadoTurno desde, EstadoTurno hacia, bool valida)
    {
        Assert.Equal(valida, TransicionesTurno.EsValida(desde, hacia));
    }

    [Theory]
    [InlineData(EnEspera, true)]
    [InlineData(EnPresupuesto, true)]
    [InlineData(Confirmado, true)]
    [InlineData(Instalado, false)]
    [InlineData(Cancelado, false)]
    public void Activos_son_en_espera_en_presupuesto_y_confirmado(EstadoTurno estado, bool activo)
    {
        Assert.Equal(activo, TransicionesTurno.EsActivo(estado));
    }

    // ---------- Instalado solo desde la fecha (decisión B1) ----------

    private static readonly DateOnly Hoy = new(2026, 12, 9); // miércoles

    [Theory]
    [InlineData(-30, true)]  // fecha pasada
    [InlineData(-1, true)]   // ayer
    [InlineData(0, true)]    // el mismo día
    [InlineData(1, false)]   // mañana
    [InlineData(30, false)]
    public void Instalado_se_puede_marcar_desde_la_fecha_del_turno(int diasDesdeHoy, bool puede)
    {
        Assert.Equal(puede, TransicionesTurno.PuedeMarcarseInstalado(Hoy.AddDays(diasDesdeHoy), Hoy));
    }

    [Fact]
    public void Siguientes_ofrece_solo_estados_validos_en_orden_y_sin_instalado_antes_de_la_fecha()
    {
        var manana = Hoy.AddDays(1);

        Assert.Equal([EnPresupuesto, Confirmado, Cancelado], TransicionesTurno.Siguientes(EnEspera, manana, Hoy));
        Assert.Equal([EnPresupuesto, Confirmado, Instalado, Cancelado], TransicionesTurno.Siguientes(EnEspera, Hoy, Hoy));
        Assert.Equal([Confirmado, Instalado, Cancelado], TransicionesTurno.Siguientes(EnPresupuesto, Hoy.AddDays(-3), Hoy));
        Assert.Equal([Cancelado], TransicionesTurno.Siguientes(Confirmado, manana, Hoy));
        Assert.Equal([Instalado, Cancelado], TransicionesTurno.Siguientes(Confirmado, Hoy, Hoy));
        Assert.Empty(TransicionesTurno.Siguientes(Instalado, Hoy, Hoy));
        Assert.Empty(TransicionesTurno.Siguientes(Cancelado, manana, Hoy));
    }
}
