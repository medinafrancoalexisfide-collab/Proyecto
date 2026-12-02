# Mostrar un saludo de la API en el sitio publicado
Hito: diseñado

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
(pendiente)

## Próximo paso
Crear la solución y escribir la prueba de `/api/salud`.
