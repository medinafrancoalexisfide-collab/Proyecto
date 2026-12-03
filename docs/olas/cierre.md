# Cierre: suite completa, revisión de seguridad y prueba final en producción
Hito: verificado (criterios 1–7 con evidencia) · falta que Franco acepte el Cierre. «Integrado» lo marca Franco.

## Objetivo y alcance
Cerrar el plan con tres cosas:
1. **Revisión de seguridad** de todo el sistema (código, configuración, dependencias, historial del repo y el sitio
   publicado), con los hallazgos ordenados por importancia.
2. **Correcciones** de lo que valga la pena arreglar (las aprueba Franco), con pruebas primero como siempre.
3. **Prueba final de punta a punta en producción** con un recorrido que toque todas las olas, y la documentación final
   (README, estado).

Afuera: funciones nuevas. La ola 7 (deploy desde Actions) sigue opcional y aparte.

## Revisión de seguridad (2026-12-03, solo lectura)

### Lo que está bien (comprobado)
| Tema | Cómo se comprobó |
|---|---|
| Sin secretos en el repo | Búsqueda de patrones de claves en **todo el historial** de git: nada. El único `appsettings.Development.json` versionado solo tiene niveles de log. La clave del SQL del CI es de un contenedor descartable. |
| Dependencias sin vulnerabilidades conocidas | `dotnet list package --vulnerable --include-transitive` → ninguna. `npm audit` → 0. |
| JWT | Token falso → 401; token con `alg: none` → 401; vence a los 60 min; firma con clave de ≥ 32 bytes o la app no arranca. |
| Permisos por rol | Cada controlador tiene su `[Authorize(Roles = …)]`; solo salud, registro, login y consulta son anónimos (a propósito). Probado con 401/403 en cada ola. |
| Turnos ajenos | Un cliente no ve ni cancela turnos de otro (404 igual que inexistente). Probado. |
| El token no se escapa | El interceptor de Angular solo lo agrega a pedidos a `/api/`. |
| XSS | Sin `innerHTML` ni `bypassSecurity` en Angular; CSP `default-src 'self'` activa en producción. |
| HTTPS | Certificado válido; `http://` redirige a `https://`. |
| Errores | Las reglas responden `ProblemDetails` en español; OpenAPI no está expuesto en producción (404). |
| Consulta pública | Solo fecha y estado; límite por IP comprobado en producción (ola 6). |
| Contraseñas | Hasheadas por Identity; mínimo 8; bloqueo tras 5 fallos. La del admin no aparece en el log. |

### Hallazgos
| # | Importancia | Hallazgo | Propuesta |
|---|---|---|---|
| H1 | **Importante** | **El registro revela si un CUIT o un email ya tiene cuenta, y no tiene límite.** Intentar registrarse con un CUIT responde «Ya existe una cuenta con ese CUIT»: alguien podría probar CUITs sin freno y averiguar quiénes son clientes, justo lo que la ola 6 quiso evitar. Además, el login no tiene límite por IP: el bloqueo es por cuenta, así que se pueden probar contraseñas comunes contra muchas cuentas distintas. | **Límite por IP también en registro y login** (10 por minuto por IP, el mismo mecanismo de la ola 6). Una persona real nunca llega; probar en masa deja de rendir. No elimina el mensaje (el cliente necesita saber por qué no puede registrarse), pero lo pone al mismo nivel de protección que la consulta. |
| H2 | **Importante** | **Falta HSTS.** El sitio redirige de `http://` a `https://`, pero el navegador no recuerda que debe ir siempre por HTTPS: en un wifi público, alguien en el medio podría interceptar ese primer pedido sin cifrar. | Agregar la cabecera `Strict-Transport-Security` (fuera de desarrollo, 30 días, **sin** subdominios porque `runasp.net` no es nuestro). Ojo, el porqué de no exagerar: mientras dure, los navegadores que la vieron **no** abren el sitio sin HTTPS; si algún día el certificado fallara, el sitio no abriría en esos navegadores hasta que se arregle. Con 30 días el riesgo es acotado. |
| H3 | Menor | Falta `Referrer-Policy`: si algún día hay un enlace a otro sitio, ese sitio vería de qué página veníamos. | Agregar `Referrer-Policy: no-referrer` junto con H2 (una línea). |
| H4 | Menor | IIS agrega `X-Powered-By: ASP.NET` (dice con qué está hecho el sitio). | **Dejar así**: esconderlo no protege de nada real y pide un `web.config` propio. |
| H5 | Menor | Un JSON roto responde mensajes técnicos en inglés. No filtra datos y Angular nunca manda JSON roto. | **Dejar así.** |
| H6 | Menor | Quien sepa el email de un cliente puede bloquearle la cuenta 15 minutos fallando 5 veces. Es el costo conocido del bloqueo de Identity. | **Aceptar** (H1 lo frena en ritmo). Anotar como riesgo conocido. |
| H7 | **Resuelto** (Franco, 2026-12-03) | `AdminInicial__Password` seguía en el panel de MonsterASP. | Franco guardó la clave aparte y **borró la variable**. |
| H8 | **Resuelto** (Franco, 2026-12-03) | Acceso remoto de la base: tiene que estar **Disabled** cuando no se usa SSMS. | Franco lo dejó en **Disabled**. |
| — | Aceptado antes | Token en `localStorage` y `'unsafe-inline'` en estilos. | Ya decidido en `CLAUDE.md` (mitigado con CSP y el escape de Angular). |

## Criterios
1. **H1:** registro y login con más de 10 pedidos por minuto desde la misma IP → `429` con mensaje en español; otra
   IP sigue pudiendo; la consulta pública y el resto no cambian. (Pruebas primero.)
2. **H2 y H3:** fuera de desarrollo, las respuestas traen `Strict-Transport-Security: max-age=2592000` (sin
   `includeSubDomains`) y `Referrer-Policy: no-referrer`. (Pruebas primero.)
3. Suite completa verde en local y en CI.
4. Publicado (0.8.0): compruebo desde afuera las cabeceras nuevas y el límite del login (con un email inventado:
   no bloquea ninguna cuenta real).
5. **Prueba final de punta a punta en producción** (Franco, con sus cuentas): el cliente pide un turno → el admin lo ve
   y lo pasa a Confirmado → la consulta pública (sin sesión) muestra Confirmado → el cliente lo ve Confirmado en «Mis
   turnos» y lo cancela → el admin lo ve Cancelado y la fecha queda libre.
6. Franco resuelve H7 y H8.
7. Documentación final: README (qué hace, cómo correrlo, cómo publicar), `docs/estado.md` con el plan cerrado y la
   deuda que queda.

## Decisiones (propuestas, a aprobar)
- Corregir **H1, H2 y H3**; dejar **H4 y H5**; aceptar **H6**.
- El límite de registro y login usa el mismo mecanismo y el mismo número que la consulta (10 por minuto por IP), con
  su propio contador (no se comparte con la consulta).
- Versión **0.8.0**. Sin migración.

## Decisiones de Franco (2026-12-03)
- Aprobó corregir H1, H2 y H3 y dejar H4–H6 como se propuso.
- openseec.com: **por ahora no se usa** (es un servicio externo de análisis al que habría que subir el código; no se
  encontró quién lo hace ni sus términos).
- Después del Cierre, encarar la ola 7.

## Evidencia
- **Revisión de seguridad** (solo lectura): ver la sección de arriba.
- **Pruebas primero:** 6 de las 7 pruebas nuevas fallaron (HSTS ×3, Referrer-Policy ×2, límite de registro/login).
  La séptima («el límite de la consulta mantiene su mensaje») ya pasaba: queda como protección al tocar el límite.
- **Después del código:** `dotnet test` → 179/179.
  - `Services/LimiteConsulta.cs` pasó a `Services/LimitesPorIp.cs` con dos políticas: `consulta` y `cuenta`
    (registro + login, contador compartido), cada una con su mensaje.
  - HSTS con `UseHsts` fuera de desarrollo (en desarrollo no: el navegador recordaría HTTPS para localhost).
- Versión 0.8.0.
- **CI:** run `47103553820` verde, 179/179 (commit `fbedc5c`).
- **Producción** (Franco publicó 0.8.0, 2026-12-03). Criterio 4, comprobado desde afuera:
  - `/api/salud` → 0.8.0. Por HTTPS: `Strict-Transport-Security: max-age=2592000`, `Referrer-Policy: no-referrer`
    y la CSP. `http://` sigue redirigiendo (307) a `https://`.
  - Login con un email inventado (no bloquea cuentas reales): intentos 1–10 → 401; 11 y 12 → 429 «Hiciste muchos
    intentos seguidos…» con `Retry-After: 60`. La consulta desde la misma IP sigue respondiendo (404 con código
    inventado): contadores separados.
- **Criterio 5, prueba final** (Franco, 2026-12-03, con sus cuentas en producción): pidió un turno → el admin lo pasó
  a Confirmado → la consulta sin sesión mostró Confirmado → en «Mis turnos» figuraba Confirmado y lo canceló → el
  admin lo vio Cancelado y la fecha volvió a estar libre. «Funciona todo».
  - Observación de Franco: en un turno Confirmado, «Cambiar a» solo ofrecía Cancelado, no Instalado. **Es la regla
    B1 de la ola 5** (Instalado solo desde la fecha del turno; el turno era futuro). Y el filtro «Instalado» de arriba
    solo *muestra* turnos en ese estado, no cambia nada. Como un turno se pide desde mañana, Instalado se ve en
    producción recién el día de un turno. Franco decidió anotar como idea una aclaración en pantalla
    («Instalado: desde el dd/mm»), **para más adelante** (ver `docs/estado.md`).
- **Criterio 6:** Franco borró `AdminInicial__Password` del panel (H7) y dejó el acceso remoto de la base en Disabled
  (H8).
- **Criterio 7:** README final (qué hace, sitio, cómo correrlo, probar y publicar, seguridad) y `docs/estado.md` con
  el plan cerrado y la deuda que queda.

## Próximo paso
Franco acepta (o no) el Cierre. Después: ficha de la ola 7 (opcional), para aprobar antes de escribir código.
