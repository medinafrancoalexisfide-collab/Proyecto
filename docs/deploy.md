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

## Cada vez: publicar

1. Generar el paquete:

   ```bash
   dotnet publish src/Proyecto.Api -c Release -o publicacion
   ```

2. Subirlo. Hay dos formas gratis:

   **A) FTP (con FileZilla).** Los datos de FTP están en el panel del sitio.
   - Primero subir un archivo `app_offline.htm` a la raíz del sitio: apaga la app mientras se copian los archivos
     (si no, Windows tiene la `.dll` en uso y no deja reemplazarla).
   - Subir **todo el contenido** de `publicacion/` a la raíz del sitio.
   - Borrar `app_offline.htm`. La app vuelve a arrancar sola.

   **B) Web Deploy (desde Visual Studio).** En el panel se descarga el perfil de publicación (`.publishsettings`); en
   Visual Studio: clic derecho en `Proyecto.Api` → Publicar → Importar perfil. Web Deploy maneja solo el apagado y
   encendido.

3. Comprobar: abrir `https://<nombre>.runasp.net` → tiene que decir «Hola desde la API · versión X», con la versión
   recién publicada.

## Credenciales

Usuario y contraseña de FTP / Web Deploy **nunca** van al repo ni a los docs. Quedan en el panel de MonsterASP (y, si
algún día hacemos la ola 7, en GitHub Secrets).
