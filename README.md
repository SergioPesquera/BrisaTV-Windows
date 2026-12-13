# Brisa TV para Windows

[**Descargar el instalador**](https://github.com/SergioPesquera/BrisaTV-Windows/releases/latest/download/Instalar-BrisaTV.exe) · [Versiones y sumas SHA-256](https://github.com/SergioPesquera/BrisaTV-Windows/releases/latest) · [Licencias y fuentes](DEPENDENCIAS.md)

Reproductor de listas IPTV M3U y M3U8 con búsqueda, favoritos, historial y secciones para directos, películas y series. Utiliza mpv con Direct3D 11 y decodificación por hardware cuando la GPU y el formato lo permiten.

**Brisa TV no proporciona canales ni suscripciones.** Necesitas una lista propia o autorizada con direcciones HTTP o HTTPS.

## Primer uso

1. Ejecuta **Instalar-BrisaTV.exe**. El instalador elige ARM64 para Snapdragon o x64 para Intel y AMD. No hace falta una cuenta de GitHub.
2. Pulsa **Instalar Brisa TV**. Se descargan unos 100 MB desde Microsoft y GitHub. La instalación es solo para tu usuario y verifica el vídeo antes de crear el acceso directo.
3. Pulsa **Abrir Brisa TV**. En **Ajustes**, pega la URL de tu lista o abre un archivo M3U. También puedes importar un perfil activo compatible de IPTV Expert, previa confirmación.
4. Selecciona un canal. Si todavía no tienes lista, **Ajustes → Probar vídeo de Mux** abre un vídeo de prueba público.

Usa Windows 11 de 64 bits con Direct3D 11, .NET Framework 4.8 y la utilidad tar de Windows. El instalador descarga una copia local de .NET Desktop y mpv, sin cambiar tu instalación global. No necesitas instalar VLC. La versión x64 se ha probado mediante emulación en Windows ARM64.

El instalador no lleva firma de editor Authenticode. Windows puede mostrar un aviso de editor desconocido. Comprueba el origen de la descarga y compara la huella con `SHA256SUMS.txt` de la misma versión.

```powershell
Get-FileHash .\Instalar-BrisaTV.exe -Algorithm SHA256
```

## Ver la televisión

| Acción | Tecla |
| --- | --- |
| Buscar en toda la lista | Ctrl + F |
| Canal anterior o siguiente | Ctrl + ↑ o ↓ |
| Pausar o reanudar, si la emisión lo permite | Espacio |
| Activar o silenciar el audio | M |
| Pantalla completa | F11 |
| Salir de pantalla completa | Esc |

La estrella guarda un favorito. El botón de parada libera la conexión. Si aparecen pausas frecuentes, selecciona **Estable** en el búfer de red y vuelve a abrir el canal. Un búfer mayor añade retardo. En una interrupción temporal se intenta reconectar hasta cuatro veces. Ante un rechazo de acceso comprueba la suscripción y el límite de sesiones.

La resolución que se muestra corresponde al vídeo recibido. La indicación HDR identifica una señal PQ o HLG. Para verla en HDR también se necesita una pantalla compatible y el modo HDR de Windows activado.

## Actualizaciones y privacidad

- El instalador ofrece actualizaciones automáticas. Al abrir la app, como máximo una vez al día, se consulta la última publicación estable de este repositorio en GitHub. Se comprueban el identificador de repositorio, el autor, la cuenta que subió el archivo, la versión, el tamaño y la huella SHA-256 que comunica GitHub. La confianza depende de GitHub y de la cuenta del editor.
- La nueva versión se prepara aparte. Cierra la aplicación y usa **Inicio → Brisa TV (Windows)** para abrirla. Puedes desactivar la comprobación desde **Ajustes** o pulsar **Buscar actualización**. Las descargas de componentes también se contrastan con las huellas fijadas en el instalador.
- La app almacena la lista, favoritos, historial y ajustes en `%LOCALAPPDATA%\BrisaTV`, protegidos por DPAPI para el usuario actual de Windows. Las credenciales de la lista no se incluyen en las consultas de actualización. Cada proveedor recibe las solicitudes de su propio contenido. Prefiere HTTPS. Evita publicar enlaces privados o capturas con datos de acceso.
- Para eliminar los datos locales usa **Ajustes → Borrar mis datos**. Para quitar la aplicación abre **Configuración de Windows → Aplicaciones → Aplicaciones instaladas → Brisa TV (Windows)**. Cierra antes el reproductor. La desinstalación conserva tus datos locales si no los has eliminado.

## Compilación y pruebas

Con Windows, PowerShell, el SDK .NET 10 y el compilador de .NET Framework 4.8, ejecuta desde la raíz del código fuente:

```powershell
.\Compilar.ps1 -Destino .\dist
```

Usa un destino nuevo para cada compilación. Se generan el instalador universal, **Fuentes-BrisaTV.zip** y **SHA256SUMS.txt**. El instalador contiene el programa para ambas arquitecturas y el código necesario para recompilarlo. Los componentes externos se descargan en el equipo de destino. Las referencias concretas se conservan en [Dependencias](DEPENDENCIAS.md).

Para probar la instalación en una carpeta temporal sin registrar la aplicación ni abrir listas, usa uno de estos modos. Necesitan Internet para descargar las dependencias.

```powershell
$p = Start-Process .\dist\Instalar-BrisaTV.exe -ArgumentList '--probar' -Wait -PassThru
$p.ExitCode
```

- `--probar` elige automáticamente la arquitectura y valida la reproducción de vídeo sintético.
- `--probar-x64` comprueba la ruta x64.
- `--probar-ciclo` ensaya el cambio desde una versión anterior simulada, el traspaso del acceso directo y la retirada de archivos en una carpeta temporal.

Un resultado 0 significa éxito. El reproductor instalado admite `BrisaTV.exe --comprobar` para una comprobación local sin red. Si creas una distribución independiente, cambia en Updates.cs el repositorio, su ID y el ID del editor o desactiva el actualizador.

## Licencia

[GNU GPL versión 3 o posterior](LICENSE). Se incluye una copia del código y los avisos desde **Ajustes → Licencias y código fuente**.
