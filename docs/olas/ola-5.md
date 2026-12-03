# Como admin, veo todos los turnos y les cambio el estado
Hito: verificado · ola aceptada por Franco (2026-12-02). «Integrado» sin marcar: lo marca Franco.

## Objetivo y alcance
La empresa empieza a usar el sistema: el administrador entra con su cuenta, ve todos los turnos con los datos del
cliente (para llamarlo) y los avanza de estado: `En espera → En presupuesto → Confirmado → Instalado`, o los cancela.
El primer admin se crea solo al arrancar la app, con email y contraseña de configuración (nunca en el repo).

Afuera: que el cliente vea sus turnos y cancele (ola 4), consulta pública (ola 6), crear más admins desde la pantalla,
editar fecha o dirección de un turno, borrar turnos.

## Pantallas
```
/admin/turnos
┌──────────────────────────────────────────────────────────────────────────────────┐
│ Turnos                                      Estado: [Activos ▾]                  │
│                                                    (Activos / En espera / ... /  │
│                                                     Instalado / Cancelado / Todos)│
│ Fecha        Código     Cliente           Teléfono   Dirección            Estado │
│ ju 10/12/26  K7QM-3XPA  Medina, Franco    3764...    Av. Uruguay 1234,    En espera
│                         CUIT 20-...-5               Posadas                       │
│                         Obs.: segundo piso           [En presupuesto ▾] [Cambiar] │
│ ...                                                                              │
└──────────────────────────────────────────────────────────────────────────────────┘
```
- Al iniciar sesión, el admin va a `/admin/turnos`; el cliente sigue yendo a `/inicio`. Un cliente que escribe
  `/admin/turnos` a mano vuelve a `/inicio` (y la API igual le responde `403`).
- El desplegable de cada fila ofrece **solo los estados válidos** desde el actual. Los turnos `Instalado` y `Cancelado`
  no tienen desplegable (son finales).
- Pasar a `Cancelado` o `Instalado` pide confirmación («¿Cancelar el turno K7QM-3XPA? No se puede deshacer»), porque no
  tiene vuelta atrás.
- Ordenados por fecha, los más próximos primero.

## Criterios
Pruebas xUnit escritas primero.

**Primer admin (semilla)**
1. Al arrancar con `AdminInicial:Email` y `AdminInicial:Password` configurados y sin ningún admin → se crea la cuenta con
   rol `Administrador` y puede iniciar sesión (el JWT dice `role: Administrador`).
2. Al arrancar otra vez → no crea otro ni cambia la contraseña (la semilla solo actúa si no hay ningún admin).
3. Sin configuración → la app arranca igual y deja un aviso en el log (sin admin no se rompe el resto del sitio). La
   contraseña **nunca** aparece en el log.

**Ver todos los turnos**
4. `GET /api/admin/turnos` como admin → `200` con todos los turnos (de todos los clientes) y los datos del cliente:
   nombre, apellido, CUIT, teléfono, email; y del turno: código, fecha, dirección, localidad, observaciones, estado.
   Ordenados por fecha.
5. `?estado=Confirmado` filtra por ese estado; `?estado=Activos` trae los tres activos; sin filtro, todos. Un estado
   inexistente → `400`.
6. Sin sesión → `401`. Como cliente → `403`.

**Cambiar estado** (regla 4 del dominio: `TurnoService.CambiarEstado` es la única puerta)
7. Transiciones válidas (unitaria, todas las combinaciones): hacia adelante sí, saltando pasos también
   (`En espera → Confirmado`); hacia atrás no; desde `Instalado` o `Cancelado`, nada; al mismo estado, no;
   a `Cancelado` desde cualquier activo, sí.
8. `PUT /api/admin/turnos/{id}/estado` con una transición válida → `200` con el turno actualizado; se guarda la fecha y
   hora del cambio (`ActualizadoEn`).
9. Transición inválida → `409` con mensaje («Un turno Confirmado no puede volver a En espera.»). Turno inexistente →
   `404`. Como cliente → `403`.
10. Cancelar libera la fecha: después de que el admin cancela, otro cliente puede pedir ese día; y el cliente del turno
    cancelado puede pedir uno nuevo.
11. **Cambio simultáneo:** si el turno cambió de estado entre que el admin lo vio y apretó «Cambiar» (otra pestaña, o
    el cliente cancelando en la ola 4), el segundo cambio no pisa al primero → `409` «El turno cambió mientras tanto.
    Recargá la lista.»
12. Marcar `Instalado` un turno cuya fecha todavía no llegó (en hora de Argentina) → `409` «Todavía no es la fecha del
    turno (dd/mm/aaaa): se puede marcar Instalado desde ese día.» Desde su fecha en adelante, sí. El desplegable no
    ofrece `Instalado` antes de la fecha.

**CUIT opcional para el admin** (decisión A1)
15. Pueden existir varias cuentas sin CUIT (los admins) y el índice único sigue frenando dos cuentas con el mismo CUIT.
    El registro de clientes sigue exigiendo un CUIT válido (pruebas de la ola 2, sin cambios).

**Camino real**
13. Navegador (local): ingreso como admin → caigo en `/admin/turnos` → veo el turno que pidió un cliente → lo paso a
    `En presupuesto` y después a `Confirmado` → filtro por `Confirmado` y aparece → lo cancelo (con confirmación) → la
    fecha vuelve a estar libre en el calendario del cliente. Un cliente que entra a `/admin/turnos` vuelve a `/inicio`.
14. Publicado (0.5.0): Franco configura el admin inicial en MonsterASP, aplica el script de la base si hace falta y
    repite el criterio 13 en producción.

## Toca
- Dominio: reglas 4 (transiciones) y 6 (el admin ve todos). Flujos «Crear primer admin», «Ver todos los turnos» y
  «Cambiar estado».
- API: `Services/SemillaAdmin.cs` (nuevo), `TurnoService.CambiarEstado` y `Listar`, `TurnoRepository` (consultas
  nuevas), `Controllers/AdminTurnosController.cs` (nuevo, `[Authorize(Roles = Administrador)]`), DTOs nuevos.
- Angular: página `/admin/turnos`, guard por rol, a dónde va cada rol al iniciar sesión.
- Configuración: `AdminInicial:Email` y `AdminInicial:Password` en user-secrets (local) y como variables de entorno
  `AdminInicial__Email` y `AdminInicial__Password` en MonsterASP (las cargás vos).

## Decisiones (propuestas, a aprobar)
- **Las transiciones válidas viven en una clase pura** (`TransicionesTurno`), igual que `CalendarioTurnos` en la ola 3:
  se prueba sin base ni HTTP. El servicio la usa; nadie más cambia el estado.
- **Cambio simultáneo sin columna nueva:** el `UPDATE` se hace con la condición «donde el estado todavía es el que
  vi» (`ExecuteUpdateAsync` de EF Core). Si no actualizó ninguna fila, alguien lo cambió antes → `409`. Es la forma más
  simple de que dos cambios no se pisen, y prepara el terreno para la ola 4 (el cliente cancela mientras el admin
  confirma).
- **El admin se identifica por id del turno** en la URL (`/api/admin/turnos/15/estado`), no por el código: el código es
  para el cliente y la consulta pública.
- **Sin paginación:** con un turno por día hábil son unos 250 por año; la lista entra entera. Si algún día molesta, se
  agrega.
- **La semilla corre al arrancar** (antes de atender pedidos), usando `UserManager` de Identity, que hashea la
  contraseña. Si el email ya existe como cliente, **no** lo convierte en admin (log de error): un admin se crea a
  propósito, no por casualidad.
- **Después del primer arranque podés borrar la variable `AdminInicial__Password`** de MonsterASP: la cuenta ya quedó
  creada y la contraseña solo vive hasheada en la base. Así no queda un secreto de más dando vueltas.
- Versión 0.5.0.

## Decisiones de Franco (2026-12-02)
- Aprobó la ficha y las decisiones propuestas.
- **A1: el CUIT pasa a ser opcional en la base.** El admin no tiene CUIT; el cliente lo sigue necesitando al registrarse.
  Migración nueva (`CuitOpcional`): la columna acepta vacío (NULL) y el índice único ignora los vacíos. Franco corre el
  script en producción antes de publicar.
- **B1: `Instalado` solo desde la fecha del turno** (hoy o antes, en hora de Argentina).

## Decisiones (agregadas al implementar)
- **La lista manda `estadosPosibles`** de cada turno, calculados por la API: el desplegable de Angular muestra eso y no
  repite las reglas. Así no puede haber un Angular que ofrezca algo que la API rechaza.
- **El pedido de cambio lleva el estado que el admin estaba viendo** (`estadoActual`). Si no coincide con la base → 409
  sin tocar nada; y el `UPDATE` además se condiciona a ese estado (cubre el caso de dos pedidos simultáneos).
- **Al arrancar, la semilla corre antes de atender pedidos**; si falla (ej. la base no responde) queda en el log y la app
  arranca igual. En las pruebas, la base se migra antes de arrancar la app, porque la semilla ya la necesita.
- **Guards por rol en Angular:** el admin que entra a una pantalla de cliente va a `/admin/turnos` y al revés. Es
  comodidad: la seguridad real es la API (401/403).
- **Tabla ancha:** las pantallas de formularios siguen a 28rem; la del admin usa hasta 72rem.

## Evidencia
- **Pruebas primero** (2026-12-02): con las clases vacías, 63 de 139 fallaron. Pasaron las 75 anteriores y 1 nueva
  («la app arranca sin admin configurado», que con la semilla vacía ya se cumplía; queda como protección).
- **Después del código:** `dotnet test` → 139/139 (36 de transiciones, 9 de semilla y CUIT, 19 de admin por HTTP + 75
  anteriores).
- **Cambios simultáneos** (criterio 11) corridos 10 veces seguidas: 10/10.
- **Base de desarrollo:** migración `CuitOpcional` aplicada. Al arrancar, el log dice «Admin inicial creado.» y la
  contraseña no aparece en el log (buscada en el archivo completo).
- **Navegador, camino real** (criterio 13; Edge headless por CDP): 14/14. El admin entra y cae en `/admin/turnos`; ve
  el turno con nombre, CUIT, teléfono, dirección y observaciones; las opciones de un turno futuro no incluyen Instalado;
  En espera → En presupuesto → Confirmado sin pedir confirmación; filtro Confirmado muestra solo confirmados; cancelar
  pide confirmación (si digo que no, no cambia; si digo que sí, se cancela); en el filtro Cancelado no tiene opciones;
  el cliente ve la fecha libre otra vez en su calendario; un cliente en `/admin/turnos` vuelve a `/inicio`; consola sin
  errores. Capturas: `evidencia/ola-5-lista.png`, `ola-5-confirmado.png`, `ola-5-cancelado.png`.
  - La primera captura mostró la tabla cortada: el ancho de `main` (de `app.css`) le ganaba a la regla global. Se
    corrigió y se volvió a correr: 14/14.
- **Script de producción** `db/migraciones.sql`: simulado sobre una base descartable (script viejo → cliente con CUIT
  → script nuevo → nuevo otra vez): sin errores; 3 migraciones; `Cuit` acepta NULL; índice con filtro
  `([Cuit] IS NOT NULL)`; el CUIT del cliente previo se conserva; dos cuentas sin CUIT entran; un CUIT repetido se
  rechaza.
- Versión 0.5.0.
- **CI:** run `47006135740` verde, 139/139 (commit `c13fb77`).
- **Producción** (Franco, 2026-12-02): variables `AdminInicial__Email` y `AdminInicial__Password` cargadas, `db/migraciones.sql`
  aplicado en SSMS y 0.5.0 publicada con Web Deploy. Comprobado desde afuera (sin escribir datos): `/api/salud` → 0.5.0;
  `/api/admin/turnos` sin token o con token falso → 401; `/api/turnos/disponibilidad` sin token → 401; login con email
  inexistente → 401 (la base conecta); `/admin/turnos` sirve Angular y el JS publicado incluye la pantalla nueva;
  `/api/nada` → 404; cabeceras CSP y nosniff presentes.
- **Criterio 14** (Franco, en producción, 2026-12-02): entró como admin, vio su turno de cliente, lo pasó a Cancelado
  → desapareció de los activos y la fecha volvió a estar disponible para pedir.
- Franco decidió **dejar por ahora la variable `AdminInicial__Password`** en el panel (anotado como deuda en
  `docs/estado.md`).

## Próximo paso
Franco acepta (o no) la ola 5 y elige la próxima: 4 o 6.
