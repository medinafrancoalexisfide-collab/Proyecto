using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Proyecto.Api.Data;
using Proyecto.Api.Models;

namespace Proyecto.Api.Repositories;

/// <summary>Acceso a la tabla Turnos. Sin reglas de negocio: solo guarda y busca.</summary>
public class TurnoRepository(AppDbContext db)
{
    private static readonly EstadoTurno[] Activos = [EstadoTurno.EnEspera, EstadoTurno.EnPresupuesto, EstadoTurno.Confirmado];

    public Task<List<DateOnly>> FechasTomadas(DateOnly desde, DateOnly hasta) =>
        db.Turnos
            .Where(t => t.Estado != EstadoTurno.Cancelado && t.Fecha >= desde && t.Fecha <= hasta)
            .OrderBy(t => t.Fecha)
            .Select(t => t.Fecha)
            .ToListAsync();

    public Task<bool> FechaTomada(DateOnly fecha) =>
        db.Turnos.AnyAsync(t => t.Fecha == fecha && t.Estado != EstadoTurno.Cancelado);

    public Task<Turno?> ActivoDe(string clienteId) =>
        db.Turnos.FirstOrDefaultAsync(t => t.ClienteId == clienteId && Activos.Contains(t.Estado));

    /// <summary>Turnos con los datos del cliente, ordenados por fecha. Sin estados = todos.</summary>
    public Task<List<Turno>> ListarConCliente(IReadOnlyCollection<EstadoTurno>? estados) =>
        db.Turnos
            .AsNoTracking()
            .Include(t => t.Cliente)
            .Where(t => estados == null || estados.Contains(t.Estado))
            .OrderBy(t => t.Fecha)
            .ThenBy(t => t.Id)
            .ToListAsync();

    /// <summary>Los turnos de un cliente, del más nuevo al más viejo.</summary>
    public Task<List<Turno>> DeCliente(string clienteId) =>
        db.Turnos
            .AsNoTracking()
            .Where(t => t.ClienteId == clienteId)
            .OrderByDescending(t => t.Fecha)
            .ThenByDescending(t => t.Id)
            .ToListAsync();

    /// <summary>Busca por código, pero solo entre los turnos de ese cliente (uno ajeno da null, igual que uno inexistente).</summary>
    public Task<Turno?> BuscarDeCliente(string clienteId, string codigo) =>
        db.Turnos.AsNoTracking().FirstOrDefaultAsync(t => t.ClienteId == clienteId && t.Codigo == codigo);

    public Task<Turno?> BuscarPorCodigo(string codigo) =>
        db.Turnos.AsNoTracking().FirstOrDefaultAsync(t => t.Codigo == codigo);

    /// <summary>El turno activo del cliente con ese CUIT (o null, tenga o no cuenta).</summary>
    public Task<Turno?> ActivoDeCuit(string cuit) =>
        db.Turnos.AsNoTracking().FirstOrDefaultAsync(t => t.Cliente!.Cuit == cuit && Activos.Contains(t.Estado));

    public Task<Turno?> BuscarConCliente(int id) =>
        db.Turnos.AsNoTracking().Include(t => t.Cliente).FirstOrDefaultAsync(t => t.Id == id);

    /// <summary>
    /// Cambia el estado solo si todavía está en <paramref name="desde"/> (un UPDATE con esa condición). Devuelve false
    /// si no actualizó nada: alguien lo cambió antes. Así dos cambios al mismo tiempo no se pisan.
    /// </summary>
    public async Task<bool> CambiarEstado(int id, EstadoTurno desde, EstadoTurno hacia, DateTimeOffset ahora) =>
        await db.Turnos
            .Where(t => t.Id == id && t.Estado == desde)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.Estado, hacia)
                .SetProperty(t => t.ActualizadoEn, ahora)) == 1;

    /// <summary>Guarda el turno. Si choca con un índice único, lanza ConflictoUnicoException diciendo cuál.</summary>
    public async Task Agregar(Turno turno)
    {
        db.Turnos.Add(turno);
        try
        {
            await db.SaveChangesAsync();
        }
        catch (DbUpdateException e) when (e.InnerException is SqlException { Number: 2601 or 2627 } sql)
        {
            db.Entry(turno).State = EntityState.Detached; // que un reintento no vuelva a mandar este
            var indice = new[] { AppDbContext.IndiceFechaOcupada, AppDbContext.IndiceClienteConActivo, AppDbContext.IndiceCodigo }
                .FirstOrDefault(i => sql.Message.Contains(i)) ?? "desconocido";
            throw new ConflictoUnicoException(indice, e);
        }
    }
}
