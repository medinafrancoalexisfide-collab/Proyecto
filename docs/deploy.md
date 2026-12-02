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

## Cada vez: publicar con Web Deploy desde la terminal (forma principal)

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

1. Una sola vez: crear la base SQL Server en el panel de MonsterASP y anotar servidor, nombre de base y usuario (la
   clave no va a ningún archivo del repo).
2. Cada vez que hay migraciones nuevas, regenerar el script:

   ```powershell
   dotnet ef migrations script --idempotent --project src/Proyecto.Api --output db/migraciones.sql
   ```

3. Abrir `db/migraciones.sql` en **SSMS** conectado a la base de MonsterASP, revisarlo y ejecutarlo. Es idempotente:
   saltea lo que ya está aplicado. Necesita `QUOTED_IDENTIFIER ON`, que SSMS trae por defecto (con `sqlcmd` hay que
   usar `-I`).
4. Configuración en el servidor (cadena de conexión `ConnectionStrings:Default` y `Jwt:Clave`): **pendiente de definir
   cómo**. Opciones a mirar en el panel: variables de entorno del sitio. Ojo: el perfil borra del servidor los archivos
   que no están en el paquete, así que un `appsettings.Production.json` subido a mano se borraría en el próximo deploy.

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
