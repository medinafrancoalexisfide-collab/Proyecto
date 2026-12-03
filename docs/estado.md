# Estado del plan

Única fuente del estado. Es lo primero que se lee al retomar.

Actualizado: 2026-12-03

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
| 7 | Publico una versión nueva con un botón en GitHub Actions | 1 | aceptada (Franco, 2026-12-03) · ficha `docs/olas/ola-7.md` |
| Cierre | Suite completa, revisión de seguridad y prueba en producción | 4, 5, 6 | aceptada (Franco, 2026-12-03) · ficha `docs/olas/cierre.md` |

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
| Ola 7 (deploy desde Actions) | Queda en el plan como opcional. (Resuelto en la ola 7: MonsterASP gratis acepta Web Deploy desde GitHub Actions.) |

## Decisiones pendientes (de Franco)

Ninguna por ahora.

## Cambios propuestos (ideas para más adelante)

| Idea | De dónde sale | Estado | Qué movería |
|---|---|---|---|
| Aclarar en «Cambiar a» del admin por qué no aparece Instalado (ej. «Instalado: desde el 10/12») | Franco, en la prueba final del Cierre (2026-12-03) | **Para más adelante.** | Solo Angular (`admin/admin-turnos.ts`); la regla B1 ya la protege la API. |
| Varios turnos activos por cliente (ej. varios equipos, uno que llega más tarde por envío) | Franco, al probar la ola 3 (2026-12-02) | **Por ahora se deja así.** Reabre la decisión cerrada «un turno activo por cliente». | Regla 2 de `docs/dominio.md` (pasa a «hasta N» o sin límite); migración que quita `IX_Turnos_Cliente_Activo` (el tope N quedaría en el servicio); consulta por CUIT (ola 6) devuelve una lista; cancelar (ola 4) elige cuál turno. |

## Deuda consciente

| Deuda | Motivo |
|---|---|
| JWT sin refresh token; vence a los 60 min | Menos código y menos superficie mientras aprendemos. Se revisa si molesta en el uso. |
| Sin recuperación de contraseña (no hay emails) | Fuera de alcance. Si el admin olvida la suya, hay que resetearla en la base con cuidado. |
| Hosting gratis: 256 MB, sin emails, contadores del límite en memoria | Límites de MonsterASP gratis (ver `CLAUDE.md`). Si la app se reinicia, el límite por IP vuelve a cero: solo regala un minuto. |
| Un error de JSON mal formado responde en inglés (H5) y `X-Powered-By` visible (H4) | Decidido dejarlo así en el Cierre: no filtra datos. |
| Riesgo aceptado: bloquear la cuenta de otro fallando 5 veces su login (H6) | Costo del bloqueo de Identity; el límite por IP lo frena en ritmo. |

## Próximo paso

**Plan completo:** olas 0–7 y el Cierre aceptados por Franco (2026-12-03). En producción: 0.9.0, publicada con el
botón «Publicar» de GitHub Actions (ver `docs/deploy.md`).

Si algún día se retoma: elegir una idea de «Cambios propuestos», escribir su ficha y que Franco la apruebe.

HTTPS: **activo** desde el 2026-12-02 (comprobado: certificado Let's Encrypt `*.runasp.net` válido).

Sitio: `turnosaires.runasp.net` (MonsterASP `site113731`). Repo: `medinafrancoalexisfide-collab/Proyecto` (**público** desde el 2026-12-03, decisión de Franco tras revisar el historial: sin secretos ni emails personales). Con escaneo de secretos y protección al hacer push activados, y los pull requests de otros piden aprobación de Franco para correr el CI.
