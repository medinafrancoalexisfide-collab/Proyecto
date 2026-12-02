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
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Usuario>(u =>
        {
            u.Property(x => x.Nombre).HasMaxLength(100);
            u.Property(x => x.Apellido).HasMaxLength(100);
            u.Property(x => x.Cuit).HasMaxLength(11).IsFixedLength();
            u.Property(x => x.Telefono).HasMaxLength(30);

            // Regla: un CUIT por cuenta. La base lo garantiza aunque lleguen dos registros al mismo tiempo.
            u.HasIndex(x => x.Cuit).IsUnique();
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
