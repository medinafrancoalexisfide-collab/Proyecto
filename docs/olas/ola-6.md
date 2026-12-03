# Sin iniciar sesión, consulto fecha y estado con el código o el CUIT
Hito: verificado · ola aceptada por Franco (2026-12-03). «Integrado» sin marcar: lo marca Franco.

## Objetivo y alcance
Cualquier persona, sin cuenta ni sesión, consulta cómo va un turno: escribe el código de seguimiento o el CUIT y ve
**solo la fecha y el estado**. Sirve, por ejemplo, para que un familiar del cliente o el propio cliente desde otro
celular sepa cuándo vienen, sin tener que iniciar sesión.

Es la primera ruta anónima que lee turnos, así que el foco está en **no filtrar datos**: nada de nombre, dirección,
teléfono ni email, y un **límite de consultas por IP** para que nadie pueda probar CUITs en masa (lo pide `CLAUDE.md`).

Afuera: notificaciones, ver más datos del turno, consultar varios turnos de un CUIT (cambio propuesto de varios
turnos, «por ahora se deja así»).

## Pantallas
```
Barra superior (siempre): «Consultar turno» ·  Ingresar / Hola + Salir

/consulta (sin sesión)
┌──────────────────────────────────────────┐
│ Consultar turno                          │
│ (•) Por código   ( ) Por CUIT            │
│ Código [K7QM-3XPA__________]             │
│ [Consultar]                              │
│ ┌──────────────────────────────────────┐ │
│ │ jueves, 10/12/2026                   │ │
│ │ Estado: Confirmado                   │ │
│ └──────────────────────────────────────┘ │
│ ¿Sos cliente? Ingresá para ver tus turnos│
└──────────────────────────────────────────┘
```
Mensajes: «No encontramos un turno con ese código.» · «No hay un turno activo para ese CUIT.» · «Hiciste muchas
consultas seguidas. Probá de nuevo en un minuto.»

## Criterios
Pruebas xUnit escritas primero.

1. **Por código** → `200` con **solo** `fecha` y `estado` (la respuesta no tiene otros campos). Sirve en cualquier
   estado (también `Cancelado` o `Instalado`). Acepta el código con o sin guion y en minúsculas.
2. Código que no existe → `404` «No encontramos un turno con ese código.» Código mal formado (no son 8 caracteres
   válidos) → `400` «El código tiene 8 caracteres, por ejemplo K7QM-3XPA.»
3. **Por CUIT** (con o sin guiones) con un turno activo → `200` con la fecha y el estado **de ese turno activo**.
4. CUIT sin turno activo **y** CUIT sin cuenta → la **misma** respuesta: `404` «No hay un turno activo para ese CUIT.»
   (no se revela si ese CUIT tiene cuenta).
5. CUIT con dígito verificador inválido → `400` «El CUIT no es válido.»
6. Ni código ni CUIT, o los dos a la vez → `400` «Consultá por código o por CUIT.»
7. Anónimo: funciona sin sesión (y también con sesión, de cliente o admin).
8. **Límite por IP:** más de N consultas en un minuto desde la misma IP → `429` «Hiciste muchas consultas seguidas.
   Probá de nuevo en un minuto.» El límite es solo para la consulta: el login y el resto no se ven afectados.
9. Navegador (local): sin sesión, «Consultar turno» en la barra → por código veo fecha y estado → por CUIT veo el
   activo → con datos que no existen veo los mensajes → al pasar el límite veo el aviso de esperar. Consola sin
   errores.
10. Publicado (0.7.0): Franco consulta desde el celular, sin sesión, con su código y con su CUIT. Yo pruebo el límite
    desde afuera con un código inventado (no escribe nada) hasta ver el `429`, y Franco, desde su celular, **sigue
    pudiendo consultar**: eso demuestra que el límite es por IP y no uno solo para todo el mundo.

## Toca
- Dominio: regla 5 («la consulta pública no muestra datos personales»). Flujo «Consultar estado».
- API: `ConsultaController` (nuevo, anónimo), `TurnoService.Consultar`, `TurnoRepository` (buscar por código y
  activo por CUIT), DTOs nuevos, **rate limiting** en `Program.cs`. **Sin migración.**
- Angular: página `/consulta`, enlace en la barra superior y en «Ingresar».

## Decisiones (propuestas, a aprobar)
- **`POST /api/consulta` con el código o el CUIT en el cuerpo**, no en la URL. Lo que va en la URL queda guardado en
  el historial del navegador y en los logs del servidor; el CUIT es un dato personal y no queremos que quede ahí.
  Es un `POST` que no cambia nada (solo lee): poco común, pero es la forma simple de no dejar el CUIT en la URL.
- **La respuesta es un DTO con dos campos, `Fecha` y `Estado`.** No existe forma de que salga otro dato por accidente:
  el DTO no lo tiene (por eso la API nunca devuelve entidades, ver `CLAUDE.md`).
- **Por CUIT, «sin cuenta» y «sin turno activo» responden igual.** Si respondieran distinto, alguien podría averiguar
  qué CUITs son clientes de la empresa.
- **Límite: 10 consultas por minuto por IP** (ventana fija de 1 minuto), con el **rate limiting que ya trae .NET**
  (sin paquetes nuevos). Con 10 por minuto, probar CUITs a mano no rinde, y una persona normal no llega nunca. El
  número sale de configuración (`Consulta:PorMinuto`) por si hay que ajustarlo sin tocar código.
  - El contador vive en memoria y se pierde si la app se reinicia (ver «nada de estado en memoria que importe» en
    `CLAUDE.md`): está bien, porque perderlo solo regala un minuto, no rompe nada.
  - La IP es la que ve la app detrás de IIS en MonsterASP. Si ahí todos los pedidos llegaran con la misma IP, el
    límite sería uno solo para todos: por eso el criterio 10 lo prueba en producción con dos conexiones distintas.
- **Por código se muestra cualquier estado** (incluido Cancelado e Instalado); por CUIT solo el activo (ya decidido en
  el dominio).
- Versión **0.7.0**.

## Decisiones de Franco (2026-12-02)
- Aprobó la ficha y las decisiones propuestas.
- **Límite: 10 consultas por minuto por IP**, como se propuso.

## Decisiones (agregadas al implementar)
- **El código se valida antes de buscar:** 8 caracteres del alfabeto sin ambiguos; si no, `400` (no gasta una consulta a
  la base en algo que no puede existir).
- **El límite se configura en `Services/LimiteConsulta.cs` (hoy `Services/LimitesPorIp.cs`, desde el Cierre)** y responde `429` con `ProblemDetails` en español y la
  cabecera `Retry-After: 60`. Sin IP (no debería pasar detrás de IIS), todos comparten una sola cuenta: más estricto,
  no menos.
- **Pruebas del límite por IP:** en las pruebas no hay IP real; un filtro **solo de pruebas** (`IpDePrueba`) la toma de
  una cabecera para simular dos personas. La app real nunca lo registra. Las demás pruebas usan un límite muy alto para
  no frenarse entre ellas.
- **Pantalla con `FormsModule`** (formularios de plantilla de Angular, incluidos en Angular): son dos campos sin
  validaciones propias, más simple que un formulario reactivo.

## Evidencia
- **Pruebas primero** (2026-12-02): 19 de 172 fallaron (las nuevas); las 153 anteriores pasaron.
- **Después del código:** `dotnet test` → 172/172.
- **Navegador, camino real** (criterio 9; Edge headless por CDP, límite real de 10): 11/11. Sin sesión, «Consultar
  turno» en la barra → por código (en minúsculas y sin guion) veo fecha y estado → la página no muestra nombre,
  dirección ni teléfono → por CUIT (con guiones) veo el activo → CUIT sin turno y código inexistente muestran sus
  mensajes → la consulta 10 pasa y la 11 muestra «Hiciste muchas consultas seguidas…» → en celular (390 px) no se
  desborda → consola sin errores. Capturas: `evidencia/ola-6-por-codigo.png`, `ola-6-por-cuit.png`,
  `ola-6-limite.png`, `ola-6-celular.png`.
  - Con sesión, en celular, la barra ocupa dos renglones pero entra y se lee (comprobado aparte).
- **Sin migración:** la base no cambia.
- Versión 0.7.0.
- **CI:** run `47021685959` verde, 172/172 (commit `00c44ea`).
- **Producción** (Franco publicó 0.7.0, 2026-12-03; Web Deploy avisó `BACKUP_FAILED`: MonsterASP no pudo hacer su
  copia previa del sitio, el deploy terminó bien). Comprobado desde afuera: `/api/salud` → 0.7.0; `/consulta` sirve
  Angular; CSP presente.
- **Límite en producción** (desde mi conexión, código inventado, nada se escribe): consultas 1–10 → 404; 11 y 12 → 429
  con «Hiciste muchas consultas seguidas…» y `Retry-After: 60`; el login sigue respondiendo 401 (no afectado). Con un
  proceso que mantuvo mi conexión bloqueada 6 minutos: pasaron exactamente 10 por minuto (60 en total) y 74 recibieron
  429.
- **Criterio 10** (Franco, celular con datos móviles, sin sesión): consultó su código y su CUIT y vio fecha y estado.
  - La primera prueba de Franco fue después de que terminó mi bloqueo: demostraba la consulta, pero no el «por IP».
    Se repitió: bloqueé de nuevo mi conexión desde las 08:49:59 y Franco consultó a las 08:50. En las dos ventanas de
    un minuto que cubren las 08:50, a mi conexión le pasaron las **10** consultas completas (08:50:01–08:50:10 y
    08:50:57–08:51:06). Con un límite único para todo el sitio, la consulta de Franco habría ocupado uno de esos
    lugares (me habrían pasado 9) o lo habría frenado. Conclusión: **el límite es por IP** detrás de IIS en MonsterASP.

## Próximo paso
Franco acepta (o no) la ola 6. Después: Cierre (y la ola 7, opcional).
