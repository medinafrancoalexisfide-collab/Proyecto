# Registrarme, iniciar sesión y ver mi nombre
Hito: verificado · ola aceptada por Franco (2026-12-02). «Integrado» sin marcar: lo marca Franco.

## Objetivo y alcance
Un visitante crea su cuenta de cliente, inicia sesión y ve «Hola, <nombre>». Es la base de todo lo que sigue: desde
la ola 3, cada acción del cliente necesita saber quién es.

Entra por primera vez: SQL Server con EF Core (primera migración), Identity (usuarios, roles, contraseñas) y JWT.

Afuera: turnos, admin (la semilla del admin va en la ola 5), recuperar contraseña, editar el perfil, refresh token.

## Pantallas
```
/registro                         /ingresar                       /inicio (requiere sesión)
┌───────────────────────────┐     ┌───────────────────────────┐    ┌───────────────────────────┐
│ Crear cuenta              │     │ Ingresar                  │    │ Hola, Franco        [Salir]│
│ Nombre    [__________]    │     │ Email      [__________]   │    │                           │
│ Apellido  [__________]    │     │ Contraseña [__________]   │    │ (en la ola 3: pedir turno)│
│ CUIT/CUIL [__________]    │     │ [Ingresar]                │    └───────────────────────────┘
│ Teléfono  [__________]    │     │ ¿No tenés cuenta? Creala  │
│ Email     [__________]    │     └───────────────────────────┘
│ Contraseña[__________]    │
│ [Crear cuenta]            │     Errores en rojo debajo de cada campo o arriba del formulario.
│ ¿Ya tenés cuenta? Ingresá │     Botón deshabilitado mientras se envía.
└───────────────────────────┘
```
Al crear la cuenta se inicia sesión sola y va a `/inicio`. Barra superior simple: «Ingresar» o «Hola, X · Salir».

## Criterios
Pruebas xUnit escritas primero, contra SQL Server real, salvo donde dice navegador.

1. Registro con datos válidos → `201`; la cuenta queda con rol `Cliente` y el CUIT guardado sin guiones.
2. CUIT con dígito verificador inválido, o que no tenga 11 dígitos → `400` con «El CUIT no es válido». (Unitaria sobre
   el validador con CUITs reales conocidos, más integración.)
3. Email ya registrado → `409` «Ya existe una cuenta con ese email». CUIT ya registrado → `409` «Ya existe una cuenta
   con ese CUIT».
4. Contraseña de menos de 8 caracteres o campos obligatorios vacíos → `400` con el mensaje de cada campo.
5. Login correcto → `200` con token, vencimiento y nombre. El token dura 60 minutos y lleva el rol.
6. Login con email inexistente o contraseña mala → `401` con el **mismo** mensaje «Email o contraseña incorrectos»
   (no revela si el email existe).
7. 5 contraseñas malas seguidas → la cuenta se bloquea 15 minutos; incluso con la contraseña buena responde «Cuenta
   bloqueada temporalmente».
8. `GET /api/auth/yo` sin token o con token vencido/alterado → `401`; con token válido → `200` con nombre y rol.
9. Las respuestas nunca incluyen el hash de la contraseña ni datos de otros usuarios (se comprueba el JSON).
10. Navegador (local): me registro → veo «Hola, <nombre>»; recargo la página y sigo con sesión; «Salir» → vuelvo a
    `/ingresar`; entrar a `/inicio` sin sesión → me manda a `/ingresar`.
11. La cabecera Content-Security-Policy está presente y la app funciona con ella (navegador, consola sin errores).
12. Publicado (requiere HTTPS activo): criterio 10 en `https://turnosaires.runasp.net`.

## Toca
- Dominio: entidad Usuario (`docs/dominio.md`), flujos Registrarse e Iniciar sesión.
- Arquitectura nueva: `Data/` (DbContext + migraciones), Identity, JWT, CSP. Capas Controlador → Servicio →
  Repositorio por primera vez.
- CI: agrega un contenedor de SQL Server para las pruebas.

## Decisiones (propuestas, a aprobar)
- **Paquetes** (todos gratis, de Microsoft): `Microsoft.EntityFrameworkCore.SqlServer`, `...EntityFrameworkCore.Design`,
  `Microsoft.AspNetCore.Identity.EntityFrameworkCore`, `Microsoft.AspNetCore.Authentication.JwtBearer`. `dotnet-ef`
  como herramienta local del repo (versión fija, no global).
- **El `UserManager` de Identity hace de repositorio de usuarios.** Ya es la capa que guarda y busca usuarios en la
  base; envolverlo en otro repositorio sería código que solo pasa llamadas. El servicio (`AuthService`) lo usa como
  usaría un repositorio. Los repositorios propios aparecen en la ola 3 (turnos).
- **Contraseña:** mínimo 8 caracteres, sin obligar mayúscula/símbolo. Hoy se recomienda largo antes que complejidad
  (las reglas de «una mayúscula y un símbolo» llevan a `Password1!`).
- **Roles** `Cliente` y `Administrador` creados por la migración (datos fijos, no secretos).
- **CSP:** `default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; frame-ancestors 'none'`.
  `'unsafe-inline'` solo para estilos, porque Angular inyecta los estilos de componentes; los scripts quedan solo
  del propio sitio.
- **Bases:** desarrollo `TurnosAires` en tu SQL Server local. Pruebas: cada corrida crea `TurnosAires_Tests_<id>` y la
  borra al terminar. CI: contenedor `mcr.microsoft.com/mssql/server` (gratis, edición Developer) con una clave solo de
  prueba.
- **Secretos:** clave JWT y cadena de conexión con `dotnet user-secrets` en local. En MonsterASP: **incierto**, falta
  ver dónde el panel permite variables de entorno; si no, en el `web.config` del servidor (nunca en el repo).

## Decisiones de Franco (2026-12-02)
- Aprobó la ficha y las decisiones propuestas de arriba.
- **Migraciones en producción: script idempotente** (`dotnet ef migrations script --idempotent`) que Franco revisa y
  corre en SSMS contra la base de MonsterASP. La app **no** migra sola al arrancar.
- **SQL Server local: instancia `localhost`** (la principal). No se tocan las otras bases que tiene ahí.

## Evidencia
- **Pruebas primero** (2026-12-02): con los servicios vacíos, 37 de 39 fallaron (CUIT: `NotImplementedException`;
  auth: 404 porque no había controlador).
- **Hallazgo en la ola 1:** `Ruta_de_Angular_devuelve_index_html` también falló. Las pruebas corrían en ambiente
  Development, que suma el `wwwroot` real del proyecto; en la ola 1 pasó solo porque Angular todavía no estaba
  compilado. Arreglo: la fábrica de pruebas usa el ambiente `Pruebas`. Comprobado que pasa con el `wwwroot` real
  presente.
- **Después del código:** `dotnet test` → 39/39 (17 de CUIT, 19 de auth, 3 de salud) contra SQL Server local. Las bases
  `TurnosAires_Tests_*` se borran solas (comprobado con `sys.databases`).
- **Base de desarrollo:** `TurnosAires` creada con la migración `Inicial`: roles `Cliente` y `Administrador`, índice
  único `IX_AspNetUsers_Cuit`.
- **Navegador, camino real** (criterios 10 y 11; Edge headless manejado por CDP, API en `localhost:5035`): 10/10 pasos.
  Sin sesión `/inicio` → `/ingresar`; CUIT inválido muestra el mensaje; registro → «Hola, Franco»; recargar mantiene
  la sesión; Salir → `/ingresar`; contraseña mala muestra el mensaje; login → «Hola, Franco»; token adulterado → la app
  cierra la sesión; consola sin errores. Capturas: `evidencia/ola-2-registro-error.png`, `evidencia/ola-2-inicio.png`.
- **Hallazgo de CSP:** la primera corrida mostró que la CSP bloqueaba un script inline que Angular agrega para cargar
  los estilos (`inlineCritical`), y la app quedaba **sin estilos**. Arreglo: se desactivó `inlineCritical` en
  `angular.json` (no se aflojó la CSP). Segunda corrida limpia.
- **Script de producción** `db/migraciones.sql` (idempotente): corrido 2 veces sobre una base descartable → sin
  errores, 2 roles, 1 migración, 8 tablas. Necesita `QUOTED_IDENTIFIER ON` (SSMS lo trae así; `sqlcmd` necesita `-I`).
- **CI** con contenedor SQL Server 2025: run 46974874018 en verde, 39/39 (commit `53e7892`).
- **HTTPS activo** (2026-12-02): certificado Let's Encrypt `*.runasp.net` válido.
- **Base de producción** (2026-12-02): Franco creó `db84689` en MonsterASP y corrió `db/migraciones.sql` en SSMS
  («2 filas afectadas», «1 fila afectada»); `SELECT Name FROM AspNetRoles` → Cliente, Administrador. Las advertencias
  de «900 bytes» en `PK_AspNetUserLogins/UserRoles/UserTokens` son normales en Identity: las claves son dos columnas de
  hasta 450 caracteres, pero guardan GUIDs de 36. Remote access quedó deshabilitado.
- **Secretos en el servidor:** variables de entorno `Jwt__Clave` y `ConnectionStrings__Default` (servidor local
  `db84689.databaseasp.net`) cargadas por Franco en *Scripting → Advanced settings → Environment variables*. La clave JWT
  la generó con `RandomNumberGenerator` directo al portapapeles (no pasó por el chat).
- **Publicado 0.2.0** (2026-12-02), comprobado desde afuera sin escribir datos: `/api/salud` → `0.2.0`; login con email
  inexistente → 401 «Email o contraseña incorrectos» (la app consulta la base de producción); `/api/auth/yo` sin token
  → 401; CUIT inválido → 400; CSP y `nosniff` presentes por HTTPS.
- **Criterio 12, prueba de Franco en producción** (2026-12-02): se registró con sus datos, vio «Hola, Franco», recargó
  y siguió con sesión, salió, volvió a ingresar; con 5 contraseñas malas vio el mensaje de bloqueo de 15 minutos.

## Decisiones (agregadas al implementar)
- Bloqueo de cuenta responde `423 Locked` con «Cuenta bloqueada temporalmente…».
- Registro devuelve `201` con la sesión (token) para entrar directo a `/inicio`.
- Si asignar el rol falla, se borra la cuenta recién creada (no quedan cuentas sin rol).
- `inlineCritical: false` en Angular para respetar la CSP sin `unsafe-inline` en scripts.
- Versión 0.2.0.
- **Collation distinto entre ambientes (Franco, 2026-12-02: se deja así).** Local `Modern_Spanish_CI_AS` (distingue
  acentos); producción `Modern_Spanish_CI_AI` (no los distingue). No afecta las reglas actuales: el CUIT son dígitos e
  Identity compara emails normalizados.
- La clave de la base de producción quedó visible en el chat el 2026-12-02; se recomendó a Franco cambiarla.

## Próximo paso
Franco revisa y acepta (o no) la ola 2. Después: proponer la ficha de la ola 3 (pedir turno).
