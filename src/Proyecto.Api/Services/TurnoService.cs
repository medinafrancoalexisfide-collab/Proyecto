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

    // ---------- Admin (ola 5) ----------

    /// <summary>
    /// Todos los turnos para el admin. Filtro: un estado (ej. "Confirmado"), "Activos" o "Todos" (o nada).
    /// </summary>
    public async Task<IReadOnlyList<TurnoAdminRespuesta>> Listar(string? filtro)
    {
        var estados = FiltroDeEstado(filtro);
        var hoy = CalendarioTurnos.HoyEnArgentina(reloj);
        return [.. (await turnos.ListarConCliente(estados)).Select(t => ParaAdmin(t, hoy))];
    }

    /// <summary>
    /// Única puerta para cambiar el estado de un turno (regla 4 de docs/dominio.md).
    /// </summary>
    public async Task<TurnoAdminRespuesta> CambiarEstado(int id, CambiarEstadoRequest pedido)
    {
        var visto = pedido.EstadoActual!.Value; // [Required] ya garantiza que vinieron
        var hacia = pedido.Estado!.Value;

        var turno = await turnos.BuscarConCliente(id)
            ?? throw new ReglaNegocioException(StatusCodes.Status404NotFound, "No existe ese turno.");
        var hoy = CalendarioTurnos.HoyEnArgentina(reloj);

        if (turno.Estado != visto) throw CambioMientrasTanto();

        if (!TransicionesTurno.EsActivo(turno.Estado))
            throw Conflicto($"El turno está {Nombre(turno.Estado)} y ya no cambia de estado.");
        if (turno.Estado == hacia)
            throw Conflicto($"El turno ya está {Nombre(hacia)}.");
        if (!TransicionesTurno.EsValida(turno.Estado, hacia))
            throw Conflicto($"Un turno {Nombre(turno.Estado)} no puede volver a {Nombre(hacia)}.");
        if (hacia == EstadoTurno.Instalado && !TransicionesTurno.PuedeMarcarseInstalado(turno.Fecha, hoy))
            throw Conflicto($"Todavía no es la fecha del turno ({turno.Fecha:dd/MM/yyyy}): se puede marcar Instalado desde ese día.");

        var ahora = reloj.GetUtcNow();
        // El UPDATE solo se aplica si el estado sigue siendo el que leímos: si otro lo cambió en el medio, no lo pisa.
        if (!await turnos.CambiarEstado(id, turno.Estado, hacia, ahora)) throw CambioMientrasTanto();

        turno.Estado = hacia;
        turno.ActualizadoEn = ahora;
        return ParaAdmin(turno, hoy);
    }

    private static readonly string[] NombresDeEstado = Enum.GetNames<EstadoTurno>();

    private static IReadOnlyCollection<EstadoTurno>? FiltroDeEstado(string? filtro)
    {
        if (string.IsNullOrEmpty(filtro) || filtro == "Todos") return null;
        if (filtro == "Activos") return [.. Enum.GetValues<EstadoTurno>().Where(TransicionesTurno.EsActivo)];
        // Comparación exacta contra los nombres: Enum.TryParse aceptaría "1" o "enespera", y eso no es un filtro válido.
        if (NombresDeEstado.Contains(filtro)) return [Enum.Parse<EstadoTurno>(filtro)];
        throw new ReglaNegocioException(StatusCodes.Status400BadRequest, "El filtro de estado no es válido.");
    }

    private static TurnoAdminRespuesta ParaAdmin(Turno t, DateOnly hoy) => new(
        t.Id,
        CodigoSeguimiento.Formatear(t.Codigo),
        t.Fecha,
        t.Estado,
        TransicionesTurno.Siguientes(t.Estado, t.Fecha, hoy),
        t.Direccion,
        t.Localidad,
        t.Observaciones,
        new ClienteDeTurnoRespuesta(t.Cliente!.Nombre, t.Cliente.Apellido, t.Cliente.Cuit, t.Cliente.Telefono, t.Cliente.Email!),
        t.ActualizadoEn);

    /// <summary>Nombre para mostrar: "En espera", no "EnEspera".</summary>
    private static string Nombre(EstadoTurno estado) => estado switch
    {
        EstadoTurno.EnEspera => "En espera",
        EstadoTurno.EnPresupuesto => "En presupuesto",
        _ => estado.ToString(),
    };

    private static ReglaNegocioException Conflicto(string mensaje) => new(StatusCodes.Status409Conflict, mensaje);

    private static ReglaNegocioException CambioMientrasTanto() =>
        Conflicto("El turno cambió mientras tanto. Recargá la lista.");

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
