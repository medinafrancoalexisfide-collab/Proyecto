# Como cliente, veo mis turnos con su estado y cancelo el activo
Hito: verificado · ola aceptada por Franco (2026-12-02). «Integrado» sin marcar: lo marca Franco.

## Objetivo y alcance
El cliente deja de depender del admin para saber cómo va su turno o para cancelarlo: ve todos sus turnos (el activo y
los anteriores) con su estado, y puede cancelar el activo. Al cancelar, la fecha queda libre y puede pedir otro.

Afuera: cambiar la fecha o la dirección de un turno (se cancela y se pide otro), varios turnos activos (cambio
propuesto en `docs/estado.md`, «por ahora se deja así»), consulta pública (ola 6), avisos por mail (el hosting no
manda).

## Pantallas
```
/inicio                                  /mis-turnos
┌────────────────────────────────┐       ┌───────────────────────────────────────────┐
│ Hola, Franco                   │       │ Mis turnos                                │
│ [Pedir turno de instalación]   │       │ ┌───────────────────────────────────────┐ │
│ [Mis turnos]                   │       │ │ K7QM-3XPA          [Confirmado]       │ │
└────────────────────────────────┘       │ │ jueves, 10/12/2026                    │ │
                                         │ │ Av. Uruguay 1234, Posadas             │ │
/turno-pedido (confirmación)             │ │ [Cancelar turno]                      │ │
  … + enlace «Ver mis turnos»            │ └───────────────────────────────────────┘ │
                                         │ ┌───────────────────────────────────────┐ │
/pedir-turno con turno activo            │ │ 4HN2-QW7R          [Cancelado]        │ │
  «Ya tenés un turno activo (código …)»  │ │ lunes, 30/11/2026 · …                 │ │
  + enlace «Ver mis turnos»              │ └───────────────────────────────────────┘ │
                                         │ [Pedir turno] (solo si no hay activo)     │
                                         └───────────────────────────────────────────┘
```
- Ordenados por fecha, el más nuevo arriba. Sin turnos: «Todavía no pediste ningún turno» y el botón para pedir.
- «Cancelar turno» solo aparece en el turno activo y pide confirmación («¿Cancelar el turno del jueves 10/12? No se puede
  deshacer»). Después se ve «Cancelado» y aparece el botón «Pedir turno».

## Criterios
Pruebas xUnit escritas primero.

1. `GET /api/turnos/mios` → `200` con **solo mis turnos** (ninguno de otro cliente), en todos los estados, ordenados
   por fecha del más nuevo al más viejo. Cada uno: código, fecha, estado, dirección, localidad, observaciones y
   `puedeCancelar` (lo calcula la API: `true` solo en el activo).
2. Sin sesión → `401`. Como admin → `403` (el admin ya tiene su pantalla).
3. `POST /api/turnos/{codigo}/cancelar` de mi turno activo (`En espera`, `En presupuesto` o `Confirmado`) → `200` con el
   turno `Cancelado`; se guarda la hora del cambio.
4. El código se acepta como se muestra (`K7QM-3XPA`), sin guion o en minúsculas.
5. Cancelar libera: otro cliente puede pedir esa fecha, y yo puedo pedir un turno nuevo.
6. **Turno de otro cliente** → `404` «No existe ese turno.» (igual que un código inventado: no se revela que existe) y
   no cambia nada.
7. Turno `Instalado` o `Cancelado` → `409` «Este turno está Instalado y ya no se puede cancelar.» (o Cancelado).
8. **Cliente y admin al mismo tiempo:** el cliente cancela mientras el admin cambia el estado → ninguna respuesta
   miente: si el cliente recibió `200`, el turno quedó Cancelado; si recibió `409` «El turno cambió mientras tanto.
   Recargá.», quedó lo que puso el admin.
9. Navegador (local): `/inicio` → «Mis turnos» → veo mi turno `En espera` con «Cancelar turno» → lo cancelo (con
   confirmación; si digo que no, no cambia) → queda `Cancelado`, sin botón, y aparece «Pedir turno» → pido otro turno
   en la misma fecha y me lo da. El admin ve el turno como `Cancelado`. En `/pedir-turno`, con un turno activo, el
   mensaje trae el enlace a «Mis turnos».
10. Publicado (0.6.0): criterio 9 en producción.

## Toca
- Dominio: regla 6 («un cliente solo ve y cancela sus propios turnos») y regla 4 (la misma puerta para cambiar el
  estado). Flujos «Ver mis turnos» y «Cancelar turno».
- API: `TurnoService` (`MisTurnos`, `Cancelar`), `TurnoRepository` (consulta por cliente, buscar por código),
  `TurnosController` (dos acciones nuevas), DTO nuevo. **Sin migración**: no cambia la base.
- Angular: página `/mis-turnos`, enlaces desde inicio, confirmación y el mensaje de turno activo.

## Decisiones (propuestas, a aprobar)
- **Cancelar usa la misma puerta que el admin:** el cambio de estado pasa por el mismo código de `TurnoService`, con
  las reglas de `TransicionesTurno` y el `UPDATE` condicionado al estado leído (lo de la ola 5). Así las reglas no se
  duplican y un cliente y el admin no se pisan.
- **El cliente cancela en cualquier estado activo**, también `Confirmado` y también el mismo día: es lo que ya dice el
  dominio («mientras no esté Instalado»). Si en la práctica molesta (ej. cancelan el día de la instalación), se
  propone un límite en otra ola.
- **El cliente identifica el turno por el código** (`/api/turnos/K7QM-3XPA/cancelar`), que es lo que conoce; el admin
  sigue usando el id. Se busca **siempre junto con el cliente del token**: un turno ajeno da lo mismo que uno
  inexistente (`404`), así nadie puede averiguar códigos de otros probando.
- **`POST .../cancelar`** y no un `PUT` del estado: el cliente no elige estados, solo puede hacer una cosa.
- **`puedeCancelar` lo calcula la API**, igual que `estadosPosibles` en la ola 5: Angular no repite reglas.
- **Sin quién canceló:** el admin ve `Cancelado`, sin saber si fue él o el cliente. Guardarlo pediría una columna nueva;
  si hace falta, se agrega después.
- Versión **0.6.0** (la versión sigue el orden de publicación, no el número de ola).

## Decisiones de Franco (2026-12-02)
- Aprobó la ficha y todas las decisiones propuestas, sin cambios.

## Decisiones (agregadas al implementar)
- **La puerta única ahora se llama `Aplicar`** (privada en `TurnoService`): valida la transición y hace el `UPDATE`
  condicionado. `CambiarEstado` (admin) y `Cancelar` (cliente) hacen sus chequeos propios (estado visto, turno propio,
  mensajes) y después pasan por ahí.
- **«Pedir turno» desde Mis turnos solo aparece si no hay turno activo** (lo decide `puedeCancelar` de la API).

## Evidencia
- **Pruebas primero** (2026-12-02): 14 de 153 fallaron (las nuevas); las 139 anteriores pasaron.
- **Después del código:** 152/153. Falló «turno ajeno da 404 igual que uno inexistente»: la API respondía bien, pero la
  prueba comparaba las respuestas completas y cada una trae un `traceId` distinto. Se corrigió la prueba para comparar
  sin el `traceId` → 153/153 (14 nuevas + 139 anteriores).
- **Cliente y admin a la vez** (criterio 8, 5 rondas por corrida) y la carrera de la ola 5, corridas 10 veces: 10/10.
- **Navegador, camino real** (criterio 9; Edge headless por CDP): 14/14. Inicio → «Mis turnos» → mi turno En espera
  con dirección, observaciones y «Cancelar turno»; sin «Pedir turno» mientras hay activo; cancelar pide confirmación
  (si digo que no, no cambia; si digo que sí, queda Cancelado sin botón, con aviso y «Pedir turno»); la fecha está libre
  en el calendario y me la vuelve a dar; Mis turnos muestra el nuevo arriba y el cancelado abajo; con turno activo, el
  error de `/pedir-turno` trae el enlace «Ver mis turnos»; el admin lo ve Cancelado; consola sin errores. Capturas:
  `evidencia/ola-4-mis-turnos.png`, `ola-4-cancelado.png`, `ola-4-dos-turnos.png`, `ola-4-turno-activo.png`.
- **Sin migración:** la base no cambia (no hay script nuevo para producción).
- Versión 0.6.0.
- **CI:** run `47018757020` verde, 153/153 (commit `9be432e`).
- **Producción** (Franco publicó 0.6.0, 2026-12-02). Comprobado desde afuera: `/api/salud` → 0.6.0;
  `/api/turnos/mios` y `POST /api/turnos/{codigo}/cancelar` sin token → 401; `/mis-turnos` sirve Angular con la pantalla
  nueva. (Un primer `curl` al cancelar dio 411: era `curl`, que mandó un POST sin `Content-Length` y lo frenó el
  servidor web; con `Content-Length: 0` → 401. El navegador sí lo manda: la cancelación de Franco funcionó.)
- **Criterio 10** (Franco, en producción, con su cuenta): ve los turnos que pidió en «Mis turnos», canceló el activo y
  quedó «Cancelado».

## Próximo paso
Franco acepta (o no) la ola 4 y elige la próxima: 6 (consulta pública) o el cierre.
