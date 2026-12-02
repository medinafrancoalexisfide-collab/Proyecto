# Mostrar un saludo de la API en el sitio publicado
Hito: verificado · ola aceptada por Franco (2026-12-02). «Integrado» sin marcar: lo marca Franco.

## Objetivo y alcance
Probar el camino completo desde el día 1: Angular → API → publicación en MonsterASP, con repo y CI. Si el deploy tiene
sorpresas (memoria, rutas, configuración), aparecen ahora y no con el login a medio hacer.

Afuera: base de datos, login, reglas de turnos.

## Criterios
1. `GET /api/salud` → `200` con `{ "estado": "ok", "version": "<versión>" }`. Se comprueba con prueba xUnit de
   integración (`WebApplicationFactory`) escrita antes del código.
2. Abro `/` → la página de Angular muestra «Hola desde la API · versión X», traído de `/api/salud`. Se comprueba en el
   navegador, en local y publicado.
3. Abro una ruta de Angular inexistente en el servidor (ej. `/cualquier-cosa`) → la API devuelve `index.html`, no 404.
   Prueba xUnit.
4. Push a GitHub → el CI compila Angular y .NET y corre las pruebas, en verde. Se comprueba con el link del run.
5. Publicado en `<sitio>.runasp.net` (con el OK de Franco) → criterio 2 se cumple ahí. Captura + URL.

## Toca
Arquitectura base: estructura de carpetas, `wwwroot`, configuración de GC, CI. Sin entidades del dominio.

## Decisiones
- `/api/salud` va solo en el controlador, sin servicio: no tiene reglas ni datos. Las capas aparecen en la ola 2 cuando
  hay algo que poner.
- `dotnet publish` compila Angular solo (un target en el `.csproj`), así publicar es un solo comando.
- `wwwroot` no se versiona: es resultado de compilar Angular.

## Evidencia
- Pruebas primero: antes del código, 2 de 3 fallaron (`/api/salud` y ruta de Angular → 404). La de `/api/no-existe`
  ya pasaba (todo daba 404); queda como guardia de la ruta de respaldo.
- Después del código: `dotnet test` → 3/3 (local, 2026-12-02).
- Camino real local: app publicada con `dotnet publish` y corrida como en producción → `/api/salud` 200
  `{"estado":"ok","version":"0.1.0"}`, `/` sirve Angular, `/cualquier-cosa` 200, `/api/no-existe` 404. Captura en
  Edge: `docs/olas/evidencia/ola-1-local.png` (criterio 2 en local).
- Modo desarrollo: `ng serve` reenvía `/api/salud` a la API (respuesta comprobada en `localhost:4200`).
- CI: repo privado `medinafrancoalexisfide-collab/Proyecto`, run 46959262085 en verde, 3/3 pruebas, paquete armado
  (criterio 4).
- Commit: `2c58a58`.
- Publicación (criterio 5, 2026-12-02): Franco publicó por Web Deploy desde la terminal con el perfil
  `MonsterASP.pubxml` («Compilación realizado correctamente en 66,6s»). Comprobado desde afuera en
  `http://turnosaires.runasp.net`: `/api/salud` 200 `{"estado":"ok","version":"0.1.0"}`, `/` sirve Angular,
  `/cualquier-cosa` 200, `/api/no-existe` 404. Captura: `docs/olas/evidencia/ola-1-publicado.png`.
- HTTPS: todavía no responde (`https://turnosaires.runasp.net` sin conexión). Edge, con su HTTPS automático, bloquea
  la versión `http` (`ERR_BLOCKED_BY_CLIENT`); la captura se sacó desactivando esa función. Depende del ticket de
  soporte; es requisito antes de publicar la ola 2 (login).

## Decisiones (agregadas al implementar)
- El repo usa el email `noreply` de GitHub como autor de commits (Franco tiene activada la privacidad de email y
  GitHub rechazaba el push).
- npm avisa que bloqueó scripts de instalación de `lmdb` y `msgpackr-extract` (dependencias opcionales del caché de
  compilación de Angular). La compilación funciona sin ellos; no se habilitan.

## Próximo paso
Franco revisa y acepta (o no) la ola 1. Pendiente fuera de la ola: ticket de HTTPS a MonsterASP.
