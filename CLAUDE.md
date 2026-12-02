# Constitución del proyecto «Proyecto»

Sistema de turnos para una empresa de instalación de aires acondicionados. Es un proyecto **para aprender**: lo
importante es entender cada decisión, no ir rápido.

## Roles de trabajo

- **Franco** es el líder técnico: define, revisa y aprueba. Es junior, así que cada decisión técnica se le explica
  **en simple y con el porqué**.
- **El agente (IA)** programa, propone y espera. No decide en lugar de Franco lo que cambia el alcance, una decisión
  cerrada o algo irreversible.

## Método: FDD liviano (skill `fdd`)

1. **Leer primero, en este orden:** `docs/estado.md` (dónde estamos), `docs/dominio.md` (qué es cada cosa y qué no se
   rompe) y la ficha de la ola en curso (`docs/olas/`).
2. **Olas verticales cortas.** Cada ola entrega algo usable de punta a punta (Angular → API → base) y probado.
3. **Una ola por vez.** Al cerrar una ola, el agente presenta la evidencia y **espera la aprobación de Franco** antes de
   empezar la siguiente.
4. **Las pruebas se escriben primero** para las reglas de negocio de la ola (xUnit), y se ven fallar antes del código.
5. **Nada se da por hecho sin evidencia**: salida de pruebas, captura o URL comprobada. Lo afirmado sin evidencia
   cuenta como no hecho.
6. **Hitos:** diseñado → implementado → verificado → integrado. **«Integrado» lo marca Franco, nunca el agente.**
   Verde no es aceptado.
7. **Lo irreversible se propone y espera:** publicar en MonsterASP, tocar la base de producción, crear o borrar el repo,
   credenciales reales.
8. **El doc manda antes que el código:** si un cambio va a contradecir este archivo o `docs/dominio.md`, primero se
   corrige el doc con la aprobación de Franco.
9. **Lo mínimo necesario.** Antes de agregar una librería: ¿lo resuelve .NET/Angular? Toda dependencia nueva tiene que
   ser gratis y se consulta.

## Decisiones cerradas (no se reabren sin Franco)

| Tema | Decisión | Por qué |
|---|---|---|
| Costo | Todo gratis: hosting, base, librerías, herramientas | Proyecto de aprendizaje |
| Backend | ASP.NET Core Web API, .NET 10, C# | Stack que Franco conoce |
| Base de datos | SQL Server + EF Core, migraciones con `dotnet-ef` | Mismo motor en local (SSMS) y en el hosting |
| Frontend | Angular, compilado al `wwwroot` de la app .NET | Un solo sitio, un solo deploy |
| Arquitectura | Capas: Vista (Angular) → Controlador → Servicio → Repositorio → Modelo | Simple y conocida; nada de Clean Architecture ni microservicios |
| Pruebas | xUnit | Herramienta que Franco conoce |
| Repo y CI | GitHub + GitHub Actions | Gratis para repos públicos y privados con límite |
| Hosting | MonsterASP.NET plan gratis | Gratis, soporta .NET y SQL Server |
| Login | ASP.NET Core Identity + JWT | Decisión de Franco (2026-12-02) para aprender el patrón más usado |
| Visita/instalación | Un solo turno por pedido | Simplifica: un turno = un día ocupado |
| Estados | En espera → En presupuesto → Confirmado → Instalado; Cancelado | Ver `docs/dominio.md` |
| Días | Lunes a viernes, desde mañana hasta 60 días; sin tabla de feriados | Simple; si cae un feriado, el admin cancela |
| Turnos por cliente | Uno activo a la vez | Evita acaparar fechas |
| CUIT | En la cuenta, único, con dígito verificador | Sirve para la consulta pública |
| Primer admin | Semilla al arrancar, con email y contraseña de configuración | Nunca en el repo |
| Código de seguimiento | 8 caracteres al azar sin ambiguos (ej. `K7QM-3XPA`) | No se puede adivinar el de otro |
| Consulta pública | Por código o CUIT; muestra solo fecha y estado | Sin datos personales |

## Límites del hosting (MonsterASP.NET gratis)

- 1 sitio y 1 base SQL Server de 1 GB. Subdominio `.runasp.net`.
- 256 MB de RAM → la app usa el recolector de basura de estación de trabajo (`ServerGarbageCollector=false`) y no
  guarda cachés grandes en memoria. La app se puede reiniciar seguido: **nada de estado en memoria** que importe.
- **No manda emails** → sin confirmación de cuenta ni recuperación de contraseña por mail.
- **No tiene tareas programadas** → nada que dependa de un proceso que corra solo.
- **HTTPS se pide por ticket de soporte** → es requisito antes de publicar el login (un JWT viaja en cada pedido).
- **Deploy por Web Deploy o FTP.** El deploy automático por webhook de GitHub es pago.

## Arquitectura

```
src/Proyecto.Api/          ASP.NET Core Web API (también sirve Angular desde wwwroot)
  Controllers/             Controlador: HTTP ↔ servicio. Sin reglas de negocio.
  Services/                Servicio: reglas de negocio. Acá viven las validaciones del dominio.
  Repositories/            Repositorio: acceso a datos con EF Core. Sin reglas de negocio.
  Models/                  Modelo: entidades y DTOs.
  Data/                    DbContext y migraciones.
src/Proyecto.Web/          Angular. `ng build` deja el resultado en src/Proyecto.Api/wwwroot.
tests/Proyecto.Tests/      xUnit.
docs/                      dominio.md, estado.md y fichas de cada ola (docs/olas/).
```

Reglas de capas:

- El controlador **solo** llama a servicios. El servicio **solo** llama a repositorios. Nadie se saltea una capa.
- Las reglas de negocio están **en el servicio** y, cuando son invariantes de datos (una fecha = un turno), **también
  en la base** con un índice único. La base es la última defensa ante dos pedidos al mismo tiempo.
- La API devuelve DTOs, nunca entidades de EF directamente (evita filtrar datos personales por accidente).
- Errores: las reglas violadas devuelven `400`/`409` con `ProblemDetails` y un mensaje en español para el usuario.
- Fechas de turno: `DateOnly`. «Hoy» y «mañana» se calculan en hora de Argentina (`America/Argentina/Buenos_Aires`),
  nunca con la hora del servidor.
- Secretos (cadena de conexión, clave JWT, admin inicial): `dotnet user-secrets` en local, variables de entorno /
  configuración del panel en MonsterASP. **Nunca en el repo.**

### Login (Identity + JWT)

- Identity guarda usuarios y roles (`Cliente`, `Administrador`) en SQL Server y hashea las contraseñas.
- `POST /api/auth/login` devuelve un JWT firmado (HMAC-SHA256, clave de configuración) que vence a los **60 minutos**.
  Sin refresh token por ahora: al vencer, se vuelve a iniciar sesión (deuda consciente, ver `docs/estado.md`).
- Angular guarda el token y lo agrega con un interceptor. Riesgo conocido: un XSS podría leerlo. Mitigación: Angular
  escapa el HTML por defecto, no se usa `innerHTML` con datos del usuario, y se envía una cabecera
  Content-Security-Policy.
- Bloqueo de cuenta tras 5 intentos fallidos (Identity). Contraseña mínima de 8 caracteres.
- Endpoints protegidos con `[Authorize(Roles = ...)]`. La consulta pública es anónima y tiene límite de pedidos por IP
  (rate limiting incluido en .NET) para que no se pueda barrer CUITs.

## Pruebas

- Reglas de negocio: pruebas unitarias xUnit sobre los servicios.
- Camino real: pruebas de integración con `WebApplicationFactory` contra **SQL Server de verdad** (local: tu instancia;
  CI: contenedor de SQL Server en GitHub Actions). No se usa SQLite ni base en memoria para simular SQL Server: los
  índices únicos filtrados se comportan distinto.
- Las pruebas usan una base propia que crean y borran; **nunca** tocan la base de desarrollo ni la de producción.

## Fuera de alcance (por ahora)

Pagos, emails, notificaciones, catálogo de productos, varios técnicos o varias instalaciones por día, feriados,
recuperación de contraseña.
