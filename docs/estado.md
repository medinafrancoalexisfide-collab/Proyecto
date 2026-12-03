# Estado del plan

Única fuente del estado. Es lo primero que se lee al retomar.

Actualizado: 2026-12-02

## Objetivo

Sistema web de turnos para instalación de aires acondicionados, publicado en MonsterASP.NET, con CI en GitHub
Actions. Ver `CLAUDE.md` y `docs/dominio.md`.

## Olas

Estados de una ola: propuesta → aprobada → en curso → entregada → **aceptada (la marca Franco)**.

| Ola | Resultado para el usuario | Depende de | Estado |
|---|---|---|---|
| 0 | Constitución, dominio, estado y README escritos | — | aceptada (Franco, 2026-12-02) |
| 1 | Abro `turnosaires.runasp.net` y veo un mensaje que Angular trajo de la API | 0 | aceptada (Franco, 2026-12-02) · ficha `docs/olas/ola-1.md` |
| 2 | Me registro como cliente, inicio sesión y veo «Hola, <nombre>» | 1 | aceptada (Franco, 2026-12-02) · ficha `docs/olas/ola-2.md` |
| 3 | Como cliente, pido un turno eligiendo una fecha libre y recibo mi código | 2 | aceptada (Franco, 2026-12-02) · ficha `docs/olas/ola-3.md` |
| 4 | Como cliente, veo mis turnos con su estado y cancelo el activo | 3 | aceptada (Franco, 2026-12-02) · ficha `docs/olas/ola-4.md` |
| 5 | Como admin, veo todos los turnos y les cambio el estado | 3 | aceptada (Franco, 2026-12-02) · ficha `docs/olas/ola-5.md` |
| 6 | Sin iniciar sesión, consulto fecha y estado con el código o el CUIT | 3 | aceptada (Franco, 2026-12-03) · ficha `docs/olas/ola-6.md` |
| 7 | Publico una versión nueva con un botón en GitHub Actions | 1 | propuesta (opcional) |
| Cierre | Suite completa, revisión de seguridad y prueba en producción | 4, 5, 6 | diseñada, espera aprobación de las correcciones · ficha `docs/olas/cierre.md` |

Las olas 4, 5 y 6 no dependen entre sí: el orden entre ellas lo elige Franco.

### Ola 1 · Hola mundo publicado (detalle)

**Criterio observable:** abro la URL de MonsterASP y la página de Angular muestra «Hola desde la API · versión X»,
que vino de `GET /api/salud`.

Incluye:
- Solución .NET 10 con `Proyecto.Api`, proyecto Angular y `Proyecto.Tests`.
- `GET /api/salud` devuelve estado y versión (prueba xUnit escrita primero, contra la app real con
  `WebApplicationFactory`).
- Angular llama a ese endpoint y muestra la respuesta. `ng build` deja el resultado en `wwwroot`; la API sirve el sitio
  y responde `index.html` para las rutas de Angular.
- Repo `Proyecto` en GitHub (lo creo yo, con tu OK) y CI: en cada push compila Angular, compila .NET y corre las
  pruebas.
- Publicación **manual** en MonsterASP (Web Deploy o FTP), guiada paso a paso para que la aprendas. Se publica con tu
  OK.
- Pedido del ticket de HTTPS a soporte (lo mandás vos; te dejo el texto).

Queda afuera: base de datos, login, cualquier regla de turnos.

**Evidencia esperada:** salida de `dotnet test` y del CI en verde, captura de la página publicada y la URL.

## Decisiones tomadas en la revisión de la ola 0

Franco aprobó el 2026-12-02 («me parece perfecto») los documentos, las 6 decisiones técnicas propuestas y estas tres
propuestas:

| Tema | Decisión |
|---|---|
| Tests del frontend | Las reglas viven en la API y se prueban con xUnit; Angular se verifica por el camino real (navegador). Sin tests de Angular por ahora. |
| Contraseña olvidada | Fuera de alcance (no hay mails). Si hace falta, una ola futura: el admin genera una contraseña temporal. |
| Ola 7 (deploy desde Actions) | Queda en el plan como opcional. **Incierto:** falta comprobar que MonsterASP gratis acepte Web Deploy desde afuera. Mientras tanto se publica a mano. |

## Decisiones pendientes (de Franco)

Ninguna por ahora.

## Cambios propuestos (ideas para más adelante)

| Idea | De dónde sale | Estado | Qué movería |
|---|---|---|---|
| Varios turnos activos por cliente (ej. varios equipos, uno que llega más tarde por envío) | Franco, al probar la ola 3 (2026-12-02) | **Por ahora se deja así.** Reabre la decisión cerrada «un turno activo por cliente». | Regla 2 de `docs/dominio.md` (pasa a «hasta N» o sin límite); migración que quita `IX_Turnos_Cliente_Activo` (el tope N quedaría en el servicio); consulta por CUIT (ola 6) devuelve una lista; cancelar (ola 4) elige cuál turno. |

## Deuda consciente

| Deuda | Motivo |
|---|---|
| JWT sin refresh token; vence a los 60 min | Menos código y menos superficie mientras aprendemos. Se revisa si molesta en el uso. |
| `AdminInicial__Password` sigue en el panel de MonsterASP después de crear el admin | Franco la deja como recordatorio (2026-12-02). Ojo: cambiarla **no** cambia la contraseña del admin (la semilla no toca un admin existente). Plan: guardarla en un gestor de contraseñas y borrar la variable. |

## Próximo paso

Ola 6 aceptada. Cierre: revisión de seguridad hecha; Franco aprueba las correcciones (`docs/olas/cierre.md`).

HTTPS: **activo** desde el 2026-12-02 (comprobado: certificado Let's Encrypt `*.runasp.net` válido).

Sitio: `turnosaires.runasp.net` (MonsterASP `site113731`). Repo: `medinafrancoalexisfide-collab/Proyecto` (privado).
