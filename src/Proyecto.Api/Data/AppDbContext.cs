using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Proyecto.Api.Models;
using NombresRol = Proyecto.Api.Models.Roles; // "Roles" choca con la tabla Roles de IdentityDbContext

namespace Proyecto.Api.Data;

/// <summary>
/// La base de datos. IdentityDbContext ya define las tablas de usuarios y roles (AspNetUsers, AspNetRoles, ...).
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<Usuario>(options)
{
    // Nombres de los índices únicos de Turnos: el repositorio los usa para saber qué regla chocó.
    public const string IndiceFechaOcupada = "IX_Turnos_Fecha_NoCancelado";
    public const string IndiceClienteConActivo = "IX_Turnos_Cliente_Activo";
    public const string IndiceCodigo = "IX_Turnos_Codigo";

    public DbSet<Turno> Turnos => Set<Turno>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Turno>(t =>
        {
            t.Property(x => x.Codigo).HasMaxLength(8).IsFixedLength();
            t.Property(x => x.Direccion).HasMaxLength(200);
            t.Property(x => x.Localidad).HasMaxLength(100);
            t.Property(x => x.Observaciones).HasMaxLength(500);
            // Como texto, para que en SSMS se lea "EnEspera" y no un número.
            t.Property(x => x.Estado).HasConversion<string>().HasMaxLength(20);

            t.HasOne(x => x.Cliente).WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Restrict);

            t.HasIndex(x => x.Codigo).IsUnique().HasDatabaseName(IndiceCodigo);

            // Regla 1: un turno por fecha. Los cancelados no cuentan (liberan el día).
            t.HasIndex(x => x.Fecha).IsUnique().HasDatabaseName(IndiceFechaOcupada)
                .HasFilter("[Estado] <> 'Cancelado'");

            // Regla 2: un turno activo por cliente.
            t.HasIndex(x => x.ClienteId).IsUnique().HasDatabaseName(IndiceClienteConActivo)
                .HasFilter("[Estado] IN ('EnEspera', 'EnPresupuesto', 'Confirmado')");
        });

        builder.Entity<Usuario>(u =>
        {
            u.Property(x => x.Nombre).HasMaxLength(100);
            u.Property(x => x.Apellido).HasMaxLength(100);
            u.Property(x => x.Cuit).HasMaxLength(11).IsFixedLength();
            u.Property(x => x.Telefono).HasMaxLength(30);

            // Regla: un CUIT por cuenta. La base lo garantiza aunque lleguen dos registros al mismo tiempo.
            // El filtro deja afuera las cuentas sin CUIT (los admins), para que puedan ser varias.
            u.HasIndex(x => x.Cuit).IsUnique().HasFilter("[Cuit] IS NOT NULL");
        });

        // Los dos roles existen siempre: los crea la migración. Ids fijos para que la migración no cambie cada vez.
        builder.Entity<IdentityRole>().HasData(
            new IdentityRole
            {
                Id = "6f1c1d1e-0000-4000-8000-000000000001",
                Name = NombresRol.Cliente,
                NormalizedName = NombresRol.Cliente.ToUpperInvariant(),
                ConcurrencyStamp = "rol-cliente",
            },
            new IdentityRole
            {
                Id = "6f1c1d1e-0000-4000-8000-000000000002",
                Name = NombresRol.Administrador,
                NormalizedName = NombresRol.Administrador.ToUpperInvariant(),
                ConcurrencyStamp = "rol-administrador",
            });
    }
}
