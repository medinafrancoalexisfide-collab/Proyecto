using Proyecto.Api.Data;
using Proyecto.Api.Models;
using Proyecto.Api.Repositories;

namespace Proyecto.Api.Services;

/// <summary>
/// Reglas de los turnos (docs/dominio.md, reglas 1 a 3): qué días se pueden pedir, un turno por día, un turno activo
/// por cliente. Los chequeos dan mensajes claros; si dos pedidos llegan juntos, los índices únicos de la base frenan al
/// segundo y acá se traduce a un mensaje.
/// </summary>
public class TurnoService(TurnoRepository turnos, TimeProvider reloj)
{
    private const int IntentosCodigo = 3;

    public async Task<DisponibilidadRespuesta> Disponibilidad()
    {
        var hoy = CalendarioTurnos.HoyEnArgentina(reloj);
        var desde = CalendarioTurnos.PrimerDiaPedible(hoy);
        var hasta = CalendarioTurnos.UltimoDiaPedible(hoy);
        return new DisponibilidadRespuesta(desde, hasta, await turnos.FechasTomadas(desde, hasta));
    }

    public async Task<TurnoPedidoRespuesta> Pedir(string clienteId, PedirTurnoRequest pedido)
    {
        var fecha = pedido.Fecha!.Value; // [Required] ya garantiza que vino
        var hoy = CalendarioTurnos.HoyEnArgentina(reloj);

        if (!CalendarioTurnos.EstaEnRango(fecha, hoy))
            throw new ReglaNegocioException(StatusCodes.Status400BadRequest,
                "Elegí una fecha desde mañana y hasta dentro de 60 días.");
        if (!CalendarioTurnos.EsDiaHabil(fecha))
            throw new ReglaNegocioException(StatusCodes.Status400BadRequest, "Solo se toman turnos de lunes a viernes.");

        if (await turnos.ActivoDe(clienteId) is { } activo)
            throw TurnoActivo(activo);
        if (await turnos.FechaTomada(fecha))
            throw FechaOcupada();

        var ahora = reloj.GetUtcNow();
        for (var intento = 1; ; intento++)
        {
            var turno = new Turno
            {
                Codigo = CodigoSeguimiento.Generar(),
                ClienteId = clienteId,
                Fecha = fecha,
                Direccion = pedido.Direccion.Trim(),
                Localidad = pedido.Localidad.Trim(),
                Observaciones = string.IsNullOrWhiteSpace(pedido.Observaciones) ? null : pedido.Observaciones.Trim(),
                Estado = EstadoTurno.EnEspera,
                CreadoEn = ahora,
                ActualizadoEn = ahora,
            };

            try
            {
                await turnos.Agregar(turno);
                return new TurnoPedidoRespuesta(CodigoSeguimiento.Formatear(turno.Codigo), turno.Fecha, turno.Estado);
            }
            catch (ConflictoUnicoException e) when (e.Indice == AppDbContext.IndiceFechaOcupada)
            {
                throw FechaOcupada(); // otro cliente la tomó en el mismo instante
            }
            catch (ConflictoUnicoException e) when (e.Indice == AppDbContext.IndiceClienteConActivo)
            {
                throw await TurnoActivoActual(clienteId); // el mismo cliente mandó dos pedidos juntos
            }
            catch (ConflictoUnicoException e) when (e.Indice == AppDbContext.IndiceCodigo && intento < IntentosCodigo)
            {
                // Código repetido (1 en un billón): se prueba con otro.
            }
        }
    }

    private async Task<ReglaNegocioException> TurnoActivoActual(string clienteId) =>
        await turnos.ActivoDe(clienteId) is { } activo
            ? TurnoActivo(activo)
            : new ReglaNegocioException(StatusCodes.Status409Conflict, "Ya tenés un turno activo.");

    private static ReglaNegocioException TurnoActivo(Turno activo) =>
        new(StatusCodes.Status409Conflict,
            $"Ya tenés un turno activo (código {CodigoSeguimiento.Formatear(activo.Codigo)}).");

    private static ReglaNegocioException FechaOcupada() =>
        new(StatusCodes.Status409Conflict, "Esa fecha ya está tomada. Elegí otra.");
}
