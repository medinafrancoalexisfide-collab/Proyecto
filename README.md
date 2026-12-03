# Proyecto · Turnos de instalación de aires acondicionados

Sistema web de prueba (para aprender) donde los clientes de una empresa de instalación de aires acondicionados piden
turnos de visita e instalación a domicilio, y un administrador los gestiona.

## Qué hace

- **Clientes:** crean su cuenta, inician sesión, piden un turno eligiendo una fecha libre (lunes a viernes, un cliente
  por día), ven sus turnos y pueden cancelar el activo.
- **Administrador:** ve todos los turnos y les cambia el estado (En espera → En presupuesto → Confirmado → Instalado,
  o Cancelado).
- **Consulta pública:** cualquiera puede ver la fecha y el estado de un turno con su código de seguimiento o con el
  CUIT, sin datos personales.

No hace: pagos, emails, notificaciones ni catálogo de productos.

Publicado en https://turnosaires.runasp.net (MonsterASP.NET, plan gratis).

## Tecnologías

| Parte | Tecnología |
|---|---|
| Frontend | Angular (servido desde el `wwwroot` de la API) |
| Backend | ASP.NET Core Web API, .NET 10, C# |
| Login | ASP.NET Core Identity + JWT |
| Base de datos | SQL Server + Entity Framework Core |
| Pruebas | xUnit |
| CI | GitHub Actions |
| Hosting | MonsterASP.NET (plan gratis) |

## Cómo correrlo en local

Requisitos: .NET 10 SDK, Node.js 24 LTS y SQL Server local (`localhost`, autenticación de Windows).

**Una sola vez: herramientas, secretos y base de desarrollo**

```bash
dotnet tool restore   # instala dotnet-ef en la versión fijada por el repo

# Secretos de desarrollo (quedan en tu perfil de Windows, fuera del repo)
dotnet user-secrets set "ConnectionStrings:Default" "Server=localhost;Database=TurnosAires;Trusted_Connection=True;TrustServerCertificate=True" --project src/Proyecto.Api
dotnet user-secrets set "Jwt:Clave" "<al menos 32 caracteres al azar>" --project src/Proyecto.Api
dotnet user-secrets set "AdminInicial:Email" "admin@turnos.local" --project src/Proyecto.Api
dotnet user-secrets set "AdminInicial:Password" "<al menos 8 caracteres>" --project src/Proyecto.Api

# Crea la base TurnosAires con las migraciones
dotnet ef database update --project src/Proyecto.Api
```

**Pruebas** (crean y borran su propia base `TurnosAires_Tests_*`; no tocan `TurnosAires`):

```bash
dotnet test
```

**Desarrollo** (dos terminales; Angular se recarga solo al guardar):

```bash
# Terminal 1: la API en http://localhost:5035
dotnet run --project src/Proyecto.Api

# Terminal 2: Angular en http://localhost:4200 (reenvía /api a la API)
cd src/Proyecto.Web
npm install
npm start
```

Abrí http://localhost:4200.

**Publicación:** con el botón de GitHub Actions (*Actions* → **Publicar** → *Run workflow*): corre las pruebas y, si
pasan, publica por Web Deploy. Plan B: los comandos de la terminal. Paso a paso en [docs/deploy.md](docs/deploy.md). Las migraciones de la base se aplican aparte, con el script
`db/migraciones.sql` en SSMS (también en `docs/deploy.md`).

Para solo armar el paquete en una carpeta, sin subirlo:

```bash
dotnet publish src/Proyecto.Api -c Release -o publicacion
```

## Seguridad (resumen)

- Secretos (base, clave JWT, admin inicial) en `user-secrets` local y en variables del panel de MonsterASP; nunca en
  el repo.
- Login con Identity + JWT de 60 minutos; bloqueo tras 5 intentos fallidos; roles `Cliente` y `Administrador`.
- Límite de 10 pedidos por minuto por IP en registro + login y, aparte, en la consulta pública.
- HTTPS con HSTS (30 días), Content-Security-Policy y `Referrer-Policy: no-referrer`.
- Revisión completa y decisiones en [docs/olas/cierre.md](docs/olas/cierre.md).

## Estructura

```
src/Proyecto.Api/      API ASP.NET Core; sirve también el Angular compilado (wwwroot)
src/Proyecto.Web/      Angular
tests/Proyecto.Tests/  Pruebas xUnit
docs/                  Dominio, estado del plan y fichas de cada ola
```

## Documentación

- [CLAUDE.md](CLAUDE.md): reglas del proyecto y decisiones tomadas.
- [docs/dominio.md](docs/dominio.md): entidades, estados y reglas de negocio.
- [docs/estado.md](docs/estado.md): plan de olas, en qué punto estamos y la deuda que queda.
- [docs/deploy.md](docs/deploy.md): cómo publicar y aplicar migraciones.
- [docs/olas/](docs/olas/): una ficha por ola, con sus decisiones y la evidencia.

## Método de trabajo

Feature-Driven Development liviano para trabajo con IA ([skill fdd](https://github.com/arielelevy/fdd)): olas cortas
y verticales, pruebas primero y evidencia para todo lo que se da por hecho. Cada ola la aprueba el líder técnico.
