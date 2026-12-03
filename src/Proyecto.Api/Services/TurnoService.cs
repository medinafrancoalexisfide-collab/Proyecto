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

    // ---------- Cliente: mis turnos y cancelar (ola 4) ----------

    public async Task<IReadOnlyList<MiTurnoRespuesta>> MisTurnos(string clienteId) =>
        [.. (await turnos.DeCliente(clienteId)).Select(ParaCliente)];

    /// <summary>
    /// El cliente cancela su turno activo. Un turno de otro cliente da 404, igual que uno que no existe: así nadie
    /// puede averiguar códigos ajenos probando.
    /// </summary>
    public async Task<MiTurnoRespuesta> Cancelar(string clienteId, string codigo)
    {
        var turno = await turnos.BuscarDeCliente(clienteId, CodigoSeguimiento.Normalizar(codigo))
            ?? throw NoExiste();

        if (!TransicionesTurno.EsActivo(turno.Estado))
            throw Conflicto($"Este turno está {Nombre(turno.Estado)} y ya no se puede cancelar.");

        await Aplicar(turno, EstadoTurno.Cancelado, CalendarioTurnos.HoyEnArgentina(reloj));
        return ParaCliente(turno);
    }

    private static MiTurnoRespuesta ParaCliente(Turno t) => new(
        CodigoSeguimiento.Formatear(t.Codigo), t.Fecha, t.Estado, t.Direccion, t.Localidad, t.Observaciones,
        PuedeCancelar: TransicionesTurno.EsActivo(t.Estado));

    // ---------- Consulta pública (ola 6) ----------

    /// <summary>
    /// Fecha y estado de un turno, por código (cualquier estado) o por CUIT (solo el activo). Sin datos personales.
    /// Por CUIT, "sin cuenta" y "sin turno activo" responden igual: no se revela qué CUITs son clientes.
    /// </summary>
    public async Task<ConsultaRespuesta> Consultar(ConsultaRequest pedido)
    {
        var porCodigo = !string.IsNullOrWhiteSpace(pedido.Codigo);
        var porCuit = !string.IsNullOrWhiteSpace(pedido.Cuit);
        if (porCodigo == porCuit)
            throw new ReglaNegocioException(StatusCodes.Status400BadRequest, "Consultá por código o por CUIT.");

        Turno? turno;
        if (porCodigo)
        {
            var codigo = CodigoSeguimiento.Normalizar(pedido.Codigo!);
            if (!CodigoSeguimiento.EsValido(codigo))
                throw new ReglaNegocioException(StatusCodes.Status400BadRequest, "El código tiene 8 caracteres, por ejemplo K7QM-3XPA.");
            turno = await turnos.BuscarPorCodigo(codigo)
                ?? throw new ReglaNegocioException(StatusCodes.Status404NotFound, "No encontramos un turno con ese código.");
        }
        else
        {
            if (!CuitValidador.EsValido(pedido.Cuit!))
                throw new ReglaNegocioException(StatusCodes.Status400BadRequest, "El CUIT no es válido.");
            turno = await turnos.ActivoDeCuit(CuitValidador.Normalizar(pedido.Cuit!))
                ?? throw new ReglaNegocioException(StatusCodes.Status404NotFound, "No hay un turno activo para ese CUIT.");
        }

        return new ConsultaRespuesta(turno.Fecha, turno.Estado);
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
    /// El admin cambia el estado. estadoActual es el que estaba viendo: si no coincide, alguien lo cambió antes.
    /// Las reglas y el guardado están en Aplicar, la misma puerta que usa el cliente al cancelar.
    /// </summary>
    public async Task<TurnoAdminRespuesta> CambiarEstado(int id, CambiarEstadoRequest pedido)
    {
        var visto = pedido.EstadoActual!.Value; // [Required] ya garantiza que vinieron
        var hacia = pedido.Estado!.Value;

        var turno = await turnos.BuscarConCliente(id) ?? throw NoExiste();
        var hoy = CalendarioTurnos.HoyEnArgentina(reloj);

        if (turno.Estado != visto) throw CambioMientrasTanto();

        if (!TransicionesTurno.EsActivo(turno.Estado))
            throw Conflicto($"El turno está {Nombre(turno.Estado)} y ya no cambia de estado.");

        await Aplicar(turno, hacia, hoy);
        return ParaAdmin(turno, hoy);
    }

    /// <summary>
    /// La puerta única para cambiar un estado (regla 4 de docs/dominio.md), la usan el admin y el cliente: valida la
    /// transición y la guarda solo si el estado en la base sigue siendo el que se leyó.
    /// </summary>
    private async Task Aplicar(Turno turno, EstadoTurno hacia, DateOnly hoy)
    {
        if (turno.Estado == hacia)
            throw Conflicto($"El turno ya está {Nombre(hacia)}.");
        if (!TransicionesTurno.EsValida(turno.Estado, hacia))
            throw Conflicto($"Un turno {Nombre(turno.Estado)} no puede volver a {Nombre(hacia)}.");
        if (hacia == EstadoTurno.Instalado && !TransicionesTurno.PuedeMarcarseInstalado(turno.Fecha, hoy))
            throw Conflicto($"Todavía no es la fecha del turno ({turno.Fecha:dd/MM/yyyy}): se puede marcar Instalado desde ese día.");

        var ahora = reloj.GetUtcNow();
        // El UPDATE solo se aplica si el estado sigue siendo el que leímos: si otro lo cambió en el medio, no lo pisa.
        if (!await turnos.CambiarEstado(turno.Id, turno.Estado, hacia, ahora)) throw CambioMientrasTanto();

        turno.Estado = hacia;
        turno.ActualizadoEn = ahora;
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

    private static ReglaNegocioException NoExiste() => new(StatusCodes.Status404NotFound, "No existe ese turno.");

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
