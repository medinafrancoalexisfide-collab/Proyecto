# Pedir un turno eligiendo una fecha libre y recibir el código
Hito: verificado · ola aceptada por Franco (2026-12-02). «Integrado» sin marcar: lo marca Franco.

## Objetivo y alcance
Un cliente con sesión elige un día libre en un calendario, completa la dirección y recibe su código de seguimiento.
Es la primera ola con las reglas centrales del negocio: un turno por día, un turno activo por cliente, solo días
hábiles dentro de los próximos 60 días.

Afuera: ver la lista de mis turnos y cancelar (ola 4), admin (ola 5), consulta pública (ola 6), feriados.

## Pantallas
```
/inicio                                   /pedir-turno
┌────────────────────────────────┐        ┌──────────────────────────────────────┐
│ Hola, Franco                   │        │ Pedir turno                          │
│ [Pedir turno de instalación]   │        │   ◀  diciembre 2026  ▶               │
└────────────────────────────────┘        │  Lu Ma Mi Ju Vi Sá Do                │
                                          │       1  2 [3][4] 5  6               │
/turno-pedido (confirmación)              │  [7] 8̶ [9][10][11] 12 13             │
┌────────────────────────────────┐        │  ...                                 │
│ ¡Listo! Pediste tu turno       │        │  [n] = elegible   n̶ = tomado         │
│ Código:  K7QM-3XPA             │        │  gris = fin de semana / fuera de rango│
│ Fecha:   jueves 10/12/2026     │        │ Fecha elegida: jueves 10/12/2026     │
│ Estado:  En espera             │        │ Dirección  [____________________]    │
│ Guardá el código para          │        │ Localidad  [____________________]    │
│ consultar el estado.           │        │ Observaciones (opcional) [_______]   │
│ [Volver al inicio]             │        │ [Pedir turno]                        │
└────────────────────────────────┘        └──────────────────────────────────────┘
```
El calendario se navega con teclado (flechas, Enter) y los días no elegibles no se pueden seleccionar.

## Criterios
Pruebas xUnit escritas primero. «Hoy» se fija en las pruebas con un reloj falso, para que no dependan del día real.

1. Fechas pedibles (unitaria, reloj fijo): con hoy = miércoles, hoy no es pedible; mañana sí; sábado y domingo no;
   el día 60 sí; el día 61 no; el pasado no. Con hoy = viernes, el primer día pedible es el lunes.
2. «Hoy» se calcula en hora de Argentina (unitaria): a las 22:00 de Argentina (01:00 UTC del día siguiente) «mañana»
   sigue siendo el día siguiente de Argentina, no el de UTC.
3. Código (unitaria): 8 caracteres, solo del alfabeto sin 0/O/1/I; se muestra `XXXX-XXXX`.
4. `GET /api/turnos/disponibilidad` → `200` con primer y último día pedible y la lista de fechas tomadas (sin datos de
   quién las tomó). Sin sesión → `401`.
5. `POST /api/turnos` con fecha libre y datos válidos → `201` con código, fecha y estado `En espera`; queda guardado
   con el cliente del token.
6. Fecha fin de semana, hoy, pasada o más allá de 60 días → `400` con mensaje.
7. Fecha ya tomada por otro cliente → `409` «Esa fecha ya está tomada. Elegí otra.»
8. Cliente con un turno activo pide otro → `409` «Ya tenés un turno activo (código XXXX-XXXX).»
9. **Carrera real:** dos clientes piden la misma fecha al mismo tiempo → exactamente uno recibe `201` y el otro `409`
   (lo frena el índice único de la base, no solo el chequeo del servicio).
10. Un turno `Cancelado` libera la fecha: otro cliente puede pedirla (se prepara poniendo el estado a mano en la base,
    porque cancelar llega en la ola 4). Y un cliente con su único turno cancelado puede pedir otro.
11. Dirección o localidad vacías, u observaciones de más de 500 caracteres → `400` con el mensaje del campo.
12. Un `Administrador` no puede pedir turnos → `403`.
13. Navegador (local): desde `/inicio` → «Pedir turno» → el calendario muestra deshabilitados fines de semana y fechas
    tomadas → elijo un día, completo la dirección → veo la confirmación con el código. Si vuelvo a pedir, veo el
    mensaje de turno activo con mi código.
14. Publicado (0.3.0, migración aplicada por Franco en SSMS): criterio 13 en producción.

## Toca
- Dominio: entidad Turno y EstadoTurno (`docs/dominio.md`), reglas 1, 2 y 3. Flujo «Solicitar turno».
- Arquitectura nueva: primer **repositorio propio** (`TurnoRepository`), `TimeProvider` de .NET para «hoy», segunda
  migración (y segundo script para producción).

## Decisiones (propuestas, a aprobar)
- **Estado guardado como texto** (`EnEspera`, `EnPresupuesto`, `Confirmado`, `Instalado`, `Cancelado`) y no como
  número: en SSMS se lee sin tabla de referencia, y los índices filtrados quedan legibles.
- **Índices únicos filtrados** en la base: `Fecha` donde `Estado <> 'Cancelado'` y `ClienteId` donde `Estado IN
  ('EnEspera','EnPresupuesto','Confirmado')`. Más `Codigo` único.
- **Reglas de fechas en una clase pura** (`CalendarioTurnos`): recibe «hoy» y responde si una fecha es pedible. Se
  prueba sin base ni HTTP.
- **«Hoy» con `TimeProvider`** (incluido en .NET): la app usa el reloj real; las pruebas, uno falso escrito por
  nosotros (sin paquetes nuevos).
- **Zona horaria:** `America/Argentina/Buenos_Aires` (con `Argentina Standard Time` como respaldo en Windows).
- **El repositorio traduce el choque con un índice único** en un error propio («fecha ocupada» / «turno activo»); el
  servicio lo convierte en el mensaje para el usuario.
- **Código:** se genera con `RandomNumberGenerator` (azar criptográfico, no adivinable). Se guarda sin guion; si choca
  con otro (1 en un billón), se genera otro.
- **Dirección y localidad en texto libre.** Sin lista de localidades.
- La disponibilidad pide sesión: solo la usa quien va a pedir turno.
- Versión 0.3.0.

## Decisiones de Franco (2026-12-02)
- Aprobó la ficha y las decisiones propuestas.
- **Calendario propio** en Angular (grilla del mes, días no elegibles deshabilitados, teclado), sin librerías.

## Decisiones (agregadas al implementar)
- Las pruebas de integración calculan las fechas a partir del «hoy» real de Argentina, sin reemplazar el reloj de toda
  la app: Identity y el JWT también usan la hora, y congelarla podría hacer vencer tokens en las pruebas. El reloj falso
  se usa en las unitarias de `CalendarioTurnos`, que es donde viven las reglas de fechas.

## Evidencia
- **Pruebas primero** (2026-12-02): con las clases vacías, 33 de 74 fallaron. Pasaron las 39 anteriores y las 2 que
  insertan directo en la base (los índices ya los creaba la migración: confirma que la base sola frena las violaciones).
- **Después del código:** `dotnet test` → 75/75 (17 de calendario, 3 de código, 16 de turnos por HTTP + 39 anteriores).
  Se agregó una prueba del repositorio que fuerza el choque con el índice y comprueba que dice cuál chocó: en la carrera,
  según el orden de llegada, el segundo pedido puede frenarse en el servicio o en la base.
- **Carrera** (criterio 9) corrida 10 veces seguidas: 10/10.
- **Base de desarrollo:** migración `Turnos` aplicada; índices `IX_Turnos_Fecha_NoCancelado` (`[Estado]<>'Cancelado'`),
  `IX_Turnos_Cliente_Activo` (`[Estado] IN (...)`), `IX_Turnos_Codigo`.
- **Navegador, camino real** (criterio 13; Edge headless por CDP): 12/12. Otro cliente toma un día por API → aparece
  tachado y deshabilitado; ningún sábado/domingo habilitado; la flecha → saltea el día tomado (lunes 7 → miércoles 9 con
  el martes 8 tomado); Enter elige; pedir → confirmación con código y «En espera»; pedir otro → «Ya tenés un turno activo
  (código …)»; consola sin errores. Capturas: `evidencia/ola-3-calendario.png`, `ola-3-confirmacion.png`,
  `ola-3-turno-activo.png`.
  - El primer intento falló en «Enter elige»: era el script de prueba (CDP necesita el carácter `\r` para que Enter
    active el botón), no la app.
- **Script de producción** `db/migraciones.sql`: simulado el paso real (script viejo → nuevo → nuevo otra vez) sobre una
  base descartable: sin errores; 2 migraciones, 3 índices, 2 roles.
- Versión 0.3.0.
- **CI:** run `46995495139` verde, 75/75 pruebas (commit `50866ba`), contra SQL Server en contenedor.
- **Migración en producción** (Franco, SSMS, 2026-12-02): `db/migraciones.sql` aplicado; `__EFMigrationsHistory`
  muestra 2 filas (`_Inicial` y `_Turnos`).
- **Publicado** 0.3.0 por Franco con Web Deploy. Comprobado desde afuera: `GET /api/salud` → versión 0.3.0;
  `/api/turnos` sin token → 401; ruta de Angular `/pedir-turno` → sirve la app.
- **Criterio 14** (Franco, en producción, con su cuenta): pidió un turno y lo recibió con código; al pedir otro en otra
  fecha, la app muestra «Ya tenés un turno activo (código …)».
- Observación de Franco al probar: en la realidad un cliente podría necesitar varios turnos (varios equipos, uno que
  llega más tarde). **Por ahora se deja así**; anotado como cambio propuesto en `docs/estado.md`.

## Próximo paso
Franco acepta (o no) la ola 3 y elige la próxima: 4, 5 o 6.
