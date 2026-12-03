# Publicar en MonsterASP.NET (plan gratis)

Publicar es **irreversible del lado del público**: lo hace Franco, o el agente con su OK explícito.

> **Incierto:** los nombres exactos de los menús del panel de MonsterASP no se comprobaron todavía. Esta guía se
> corrige con lo que veamos la primera vez.

## Una sola vez: preparar el sitio

1. Crear la cuenta gratis en MonsterASP.NET y un sitio con subdominio `<nombre>.runasp.net`.
2. En la configuración del sitio, elegir **.NET 10** como runtime (si lo pide).
3. Pedir **HTTPS** por ticket de soporte. Texto sugerido:

   > Hola, quisiera activar el certificado SSL/HTTPS para mi sitio `<nombre>.runasp.net` (plan gratuito).
   > ¡Gracias!

4. Anotar en `docs/estado.md` la URL del sitio (no las credenciales).

## Cada vez: publicar con el botón de GitHub Actions (forma principal, desde la ola 7)

Workflow `.github/workflows/publicar.yml`. Corre las mismas pruebas del CI y, solo si pasan, publica con el mismo
perfil de Web Deploy que la terminal y comprueba que `/api/salud` responda la versión del `.csproj`.

**Una sola vez:**
1. Cuenta de GitHub con verificación en dos pasos (2FA) activada: Settings → *Password and authentication*.
2. En el repo: Settings → *Secrets and variables* → *Actions* → *New repository secret*. Nombre `MONSTER_PASS`,
   valor: la clave de WebDeploy del panel de MonsterASP. GitHub la guarda cifrada y no la deja leer de vuelta.

**Cada vez:**
1. Si hay migraciones nuevas: aplicarlas antes en SSMS (sección «Base de datos en producción», más abajo).
2. En GitHub: *Actions* → **Publicar** → *Run workflow* (rama `main`) → elegir la respuesta sobre migraciones →
   *Run workflow*.
3. Esperar el verde (unos minutos). Si queda en rojo, el paso que falló dice por qué; si fallaron las pruebas, no se
   publicó nada.

Si se cambia la clave en el panel, hay que actualizar también el secreto `MONSTER_PASS`.

## Plan B: publicar con Web Deploy desde la terminal

Sitio: `turnosaires.runasp.net` · `site113731` · servidor `site113731.siteasp.net:8172`. Perfil:
`src/Proyecto.Api/Properties/PublishProfiles/MonsterASP.pubxml` (sin contraseña).

Requisito una sola vez: en el panel → Deploy → *Visual Studio access* → WebDeploy **Enabled**.

En la terminal de VS Code (PowerShell), parado en la carpeta del proyecto:

```powershell
# 1. Se abre una ventana de Windows: pegar la clave (Ctrl+V funciona) y Aceptar.
$cred = Get-Credential -UserName site113731 -Message "Clave WebDeploy de MonsterASP"

# 2. Pasarla a la variable que lee el perfil.
$env:MONSTER_PASS = $cred.GetNetworkCredential().Password

# 3. Control: el largo tiene que coincidir con la clave del panel (0 = no se cargó).
"Largo: " + $env:MONSTER_PASS.Length

# 4. Control: tiene que dar False (esos caracteres se rompen al pasarlos a msdeploy).
"Tiene caracteres conflictivos: " + ($env:MONSTER_PASS -match "[,;%`$@'`"]")

# 5. Publicar: compila Angular, arma el paquete y lo sube.
dotnet publish src/Proyecto.Api -c Release -p:PublishProfile=MonsterASP

# 6. Borrar la clave de la terminal.
Remove-Item Env:MONSTER_PASS
```

Comprobar: abrir el sitio → «Hola desde la API · versión X».

### Problemas conocidos

| Síntoma | Causa | Qué hacer |
|---|---|---|
| `ERROR_USER_UNAUTHORIZED` (401) | La clave llegó vacía o mal. Pegar con Ctrl+V en `Read-Host -AsSecureString` dentro de la terminal de VS Code deja la variable vacía. | Usar `Get-Credential` (paso 1) y revisar los pasos 3 y 4. No reintentar muchas veces seguidas. |
| `ERROR_CERTIFICATE_VALIDATION_FAILED` | Pasó una vez, justo después de activar WebDeploy; al rato el certificado (`*.siteasp.net`, Let's Encrypt) validaba bien. Causa exacta no confirmada. | Esperar unos minutos y reintentar. **No** activar `AllowUntrustedCertificate`: mandaría la clave sin comprobar a quién. |

## Base de datos en producción (desde la ola 2)

Las migraciones **no** se aplican solas: Franco revisa y corre el script.

1. Una sola vez (hecho el 2026-12-02): base `db84689`. Servidor para la app (acceso local):
   `db84689.databaseasp.net`. Servidor para SSMS (acceso remoto, solo mientras se usa):
   `db84689.public.databaseasp.net,1433`. Usuario `db84689`. Collation `Modern_Spanish_CI_AI` (local es `CI_AS`).
2. Cada vez que hay migraciones nuevas, regenerar el script:

   ```powershell
   dotnet ef migrations script --idempotent --project src/Proyecto.Api --output db/migraciones.sql
   ```

3. En el panel de la base: **Remote access → Enabled**.
4. **SSMS** → conectar a `db84689.public.databaseasp.net,1433`, autenticación SQL Server, usuario `db84689`, Cifrar:
   Obligatorio. Abrir `db/migraciones.sql`, **elegir la base `db84689` en la lista desplegable (no `master`)**,
   revisarlo y ejecutarlo. Es idempotente: saltea lo ya aplicado. Necesita `QUOTED_IDENTIFIER ON`, que SSMS trae por
   defecto (con `sqlcmd` hay que usar `-I`). Las advertencias de «900 bytes» en tablas de Identity son normales.
5. **Remote access → Disabled** al terminar.

## Configuración secreta en el servidor

En el panel del sitio: **Scripting → Advanced settings → Environment variables**. Los `__` equivalen a `:` de la
configuración de .NET:

| Variable | Valor |
|---|---|
| `Jwt__Clave` | Clave al azar de 48 bytes en base64. Se genera sin mostrarla: `$b = New-Object byte[] 48; [Security.Cryptography.RandomNumberGenerator]::Create().GetBytes($b); [Convert]::ToBase64String($b) \| Set-Clipboard` |
| `ConnectionStrings__Default` | `Server=db84689.databaseasp.net,1433;Database=db84689;User Id=db84689;Password=<clave>;Encrypt=True;TrustServerCertificate=True;` — la clave sin comillas; `=`, `#` y `@` están bien, `;` no (comprobado). |
| `AdminInicial__Email` | Email del primer administrador (desde la ola 5). |
| `AdminInicial__Password` | Su contraseña: mínimo 8 caracteres, generada al azar y guardada en tu gestor de contraseñas. **Después del primer arranque se puede borrar**: la cuenta ya quedó creada y la contraseña vive solo hasheada en la base. |

**Primer admin (ola 5):** al arrancar, si no hay ningún administrador, la app lo crea con esas dos variables. Si ya hay
uno, no hace nada (no crea otro ni cambia contraseñas). Nunca convierte en admin la cuenta de un cliente. La contraseña
no se escribe en el log.

No usar un `appsettings.Production.json` subido a mano: el perfil borra del servidor lo que no está en el paquete.

Comprobar después de publicar, sin escribir datos: `/api/salud` muestra la versión nueva y
`POST /api/auth/login` con un email inexistente responde 401 (si la base no conecta, sería 500).

## Alternativa: FTP

1. Generar el paquete:

   ```bash
   dotnet publish src/Proyecto.Api -c Release -o publicacion
   ```

2. Subirlo por FTP (con FileZilla) a la carpeta `\wwwroot` del sitio. Servidor `site113731.siteasp.net`, usuario
   `site113731`, contraseña del panel.
   - Primero subir un archivo `app_offline.htm` a la raíz del sitio: apaga la app mientras se copian los archivos
     (si no, Windows tiene la `.dll` en uso y no deja reemplazarla).
   - Subir **todo el contenido** de `publicacion/` a la raíz del sitio.
   - Borrar `app_offline.htm`. La app vuelve a arrancar sola.

## Credenciales

Usuario y contraseña de FTP / Web Deploy **nunca** van al repo ni a los docs. Quedan en el panel de MonsterASP (y, si
algún día hacemos la ola 7, en GitHub Secrets).
