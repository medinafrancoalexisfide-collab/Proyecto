# Publico una versión nueva con un botón en GitHub Actions
Hito: verificado · ola aceptada por Franco (2026-12-03). «Integrado» sin marcar: lo marca Franco.

## Objetivo y alcance
Hoy publicar son 6 comandos en la terminal de Franco. La ola 7 lo convierte en **un botón**: en GitHub → Actions →
«Publicar» → *Run workflow*. GitHub corre las pruebas y, solo si pasan, publica en MonsterASP con Web Deploy (el
mismo método y el mismo perfil que hoy) y comprueba que el sitio responda la versión nueva.

Por qué vale la pena: no depende de la compu de Franco, siempre publica exactamente lo que está en `main` (no algo sin
commitear), y nunca publica algo con pruebas en rojo.

Afuera:
- **Publicar solo en cada push.** Siempre es a mano, con el botón: publicar es irreversible del lado del público y lo
  decide Franco (`CLAUDE.md`, punto 7).
- **Migraciones de la base.** Siguen a mano en SSMS (`docs/deploy.md`). El workflow no toca la base.
- El webhook de deploy automático de MonsterASP (es pago).

## Lo que ya se sabe y lo que no
- **Se sabe** (documentación de MonsterASP): el plan gratis permite Web Deploy, FTP y Git; solo el webhook es pago.
  MonsterASP tiene una guía oficial para GitHub Actions.
- **Incierto 1:** si los servidores de GitHub llegan al puerto de Web Deploy (`site113731.siteasp.net:8172`).
  MonsterASP podría bloquear esas direcciones. Solo se sabe probando.
- **Incierto 2:** si la máquina Windows de GitHub trae Web Deploy instalado (lo usa `dotnet publish` con el perfil).
- Por eso el **primer paso** de la implementación es un diagnóstico **sin clave**: un workflow que solo mira si
  existe Web Deploy y si se puede abrir una conexión al puerto 8172. No publica nada. Si falla algo, paro, te muestro
  el resultado y decidimos (por ejemplo, dejar la ola como «no se puede en el plan gratis» y seguir publicando a mano).

## Criterios
Esta ola no tiene reglas de negocio nuevas, así que **no lleva pruebas xUnit nuevas**: la evidencia es la corrida
real del workflow y el sitio publicado.

1. **Diagnóstico** (sin clave): en un runner Windows de GitHub, Web Deploy está instalado y el puerto 8172 de
   MonsterASP responde.
2. Existe el workflow **«Publicar»** que solo se lanza a mano (*Run workflow*) y solo publica desde `main`.
3. Primero corre **las mismas pruebas del CI** (contra SQL Server). Si alguna falla, **no publica**.
4. Publica con `dotnet publish -p:PublishProfile=MonsterASP`, el mismo perfil que hoy; la clave sale del secreto
   `MONSTER_PASS` de GitHub y **no aparece en el log** (GitHub la tapa con `***`).
5. Al final **comprueba** que `https://turnosaires.runasp.net/api/salud` responda la versión del `.csproj`. Si no, la
   corrida queda en rojo.
6. Dos publicaciones a la vez no se pisan (la segunda espera a la primera).
7. Evidencia real: Franco aprieta el botón para la 0.9.0, la corrida queda en verde y `/api/salud` dice 0.9.0.
8. `docs/deploy.md` explica el botón como forma principal y deja los 6 comandos como plan B.

## Toca
- `.github/workflows/ci.yml`: se le agrega `workflow_call` para que «Publicar» reutilice las mismas pruebas (sin
  copiar el archivo).
- `.github/workflows/publicar.yml` (nuevo) y, solo para el criterio 1, un workflow de diagnóstico que se borra después.
- `docs/deploy.md`, `README.md`. Versión **0.9.0**. **Sin cambios en la API, en Angular ni en la base.**

## Decisiones (propuestas, a aprobar)
- **Sin acciones de terceros.** La guía de MonsterASP usa `rasmusbuchholdt/simply-web-deploy`, una acción hecha por
  una persona particular. Le daríamos la clave de Web Deploy a código ajeno que puede cambiar en cualquier momento.
  En su lugar: el mismo `dotnet publish` con el perfil que ya usamos y conocemos. Solo acciones oficiales de GitHub
  (`checkout`, `setup-dotnet`, `setup-node`), que ya usa el CI.
- **La clave de Web Deploy se guarda como secreto de GitHub** (`MONSTER_PASS`). La carga **Franco** desde la web
  (Settings → Secrets and variables → Actions); yo nunca la veo. Qué implica:
  - GitHub la guarda cifrada y la tapa en los logs; nadie la puede leer de vuelta, ni Franco.
  - Cualquiera con permiso de escritura en el repo podría escribir un workflow que la use. Hoy el repo es privado y
    el único con acceso es Franco: está bien. **Si algún día se suma alguien, hay que pensarlo.**
  - Si se filtrara: se cambia la clave en el panel de MonsterASP y en el secreto, y la vieja deja de servir.
- **Publicar corre en Windows** (`windows-latest`), porque Web Deploy es de Windows. Las pruebas siguen en Linux, como
  el CI. Costo: el repo privado tiene 2.000 minutos gratis por mes y los de Windows cuentan doble; una publicación
  usa unos 5 minutos (≈10 de la cuota). Alcanza de sobra.
- **Antes de publicar, el botón pregunta** «¿Hay migraciones nuevas y ya las aplicaste en SSMS?», con las opciones
  «No hay migraciones nuevas» / «Sí, ya las apliqué» / «Todavía no». Con «Todavía no», no publica. Es un recordatorio
  para no publicar código que espera una base que todavía no cambió (la base sigue a mano).
- La publicación manual (6 comandos) **queda como plan B**, por si GitHub o el puerto fallan algún día.
- Versión **0.9.0**, para que la primera publicación desde Actions se distinga en `/api/salud`.

## Decisiones de Franco (2026-12-03)
- Preguntó si era seguro. Respuesta: el riesgo no desaparece, se muda de «su compu» a «su cuenta de GitHub»; aceptable
  para un repo privado con un solo dueño, **con dos agregados**, aprobados:
  - **Requisito:** la cuenta de GitHub de Franco con verificación en dos pasos (2FA) activada **antes** de cargar el
    secreto `MONSTER_PASS`.
  - **Permisos mínimos** en el workflow (`permissions: contents: read`): aunque algo saliera mal, no puede modificar
    el repo.
- Aprobó hacer la ola «total este proyecto es de prueba»: el valor principal es aprender CI/CD.

## Evidencia
- **Criterio 1, diagnóstico sin clave** (run `47108590184`, `windows-latest` = Windows Server 2025):
  - Web Deploy instalado: `C:Program FilesIISMicrosoft Web Deploy V3msdeploy.exe` (versión 9.0.9419.0).
  - `site113731.siteasp.net:8172` (178.63.129.220): TCP abierto desde GitHub.
  - `https://site113731.siteasp.net:8172/msdeploy.axd` sin clave → `401`: el servicio responde y el certificado
    valida (si no, habría fallado antes).
  - Los dos inciertos quedaron resueltos. El workflow de diagnóstico se borró después.
- **Implementado:** `.github/workflows/publicar.yml` (botón, solo `main`, pregunta por migraciones, permisos
  `contents: read`, `concurrency`, reutiliza `ci.yml` con `workflow_call`, publica en Windows, controla la clave sin
  mostrarla y comprueba la versión al final). `ci.yml` ahora también tiene `permissions: contents: read`.
  Versión 0.9.0. `docs/deploy.md`: el botón como forma principal y la terminal como plan B.
- **CI** con el `ci.yml` nuevo: run `47108798029` verde, 179/179 (commit `0775adc`).
- **El freno funciona** (run `47109206818`, lanzado con «Todavía no»): «Controles antes de empezar» falló con «Primero
  aplicá las migraciones en SSMS…»; Pruebas y Publicar quedaron *skipped*; el sitio siguió en 0.8.0.
- **Criterio 7, primera publicación con el botón** (Franco, 2026-12-03: 2FA confirmado, cargó `MONSTER_PASS` y lanzó
  «Publicar» con «No hay migraciones nuevas»). Run `47110044218`, verde, unos 4 minutos y medio:
  - Controles: 3 s. Pruebas: 179/179 (2 min 13 s). Publicar en Windows: 1 min 51 s.
  - Web Deploy: «Total changes: 42 (0 added, 28 deleted, 14 updated)». La comprobación final respondió 0.9.0 al
    primer intento.
  - La clave aparece solo como `MONSTER_PASS: ***` en el log.
  - Desde afuera: `/api/salud` → 0.9.0; el `main-*.js` que pide `index.html` responde 200; `/admin/turnos` y
    `/consulta` sirven Angular; HSTS sigue presente.
- **Los 28 archivos borrados:** eran copias comprimidas (`.br` y `.gz`) que se habían ido acumulando en la carpeta de
  publicación de la compu de Franco, incluidas versiones viejas de `main-*.js` (del 2026-12-02) que ya no existían.
  La app sirve archivos con `UseStaticFiles`, que **no** usa esas copias (la compresión la hace IIS: pedido con
  `Accept-Encoding: br` → 153 KB en vez de 342 KB). La máquina de GitHub arranca limpia cada vez, así que publica
  solo lo necesario: es una mejora, no una pérdida.

## Próximo paso
Ninguno: con la ola 7 aceptada, el plan quedó completo. Lo que sigue (si algún día) está en `docs/estado.md`, «Cambios propuestos».
