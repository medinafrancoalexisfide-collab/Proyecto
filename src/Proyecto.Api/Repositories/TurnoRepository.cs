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
