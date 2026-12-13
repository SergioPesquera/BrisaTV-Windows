# Licencia y código fuente

Brisa TV para Windows, el instalador y el actualizador se distribuyen bajo **GNU GPL versión 3 o posterior**. El texto se incluye en [LICENSE](LICENSE). Se ofrecen sin garantía, en los términos de esa licencia.

## Qué contiene el instalador

El archivo Instalar-BrisaTV.exe incorpora los binarios propios para ARM64 y x64, el código fuente completo de Brisa TV y del instalador, el script de compilación, documentación y avisos. Puedes consultar la copia de **Ajustes → Licencias y código fuente** o descargar **Fuentes-BrisaTV.zip** de la misma publicación. El archivo README.md detalla cómo recompilar. No se incluye ninguna suscripción ni contenido audiovisual.

## Dependencias descargadas durante la instalación

Cada instalación descarga de origen los componentes para la arquitectura detectada. El instalador verifica los hashes antes de extraerlos. Los binarios de terceros no se alojan en la publicación de Brisa TV. Las URL y huellas están en [Instalador.cs](Distribucion/Instalador.cs).

- **libmpv**. El proyecto mpv se distribuye por defecto bajo GPL-2.0-or-later. Conservamos los [avisos de mpv](Distribucion/mpv-Copyright.txt), la [GPL](Distribucion/mpv-LICENSE.GPL.txt) y la [LGPL](Distribucion/mpv-LICENSE.LGPL.txt) del proyecto. Se usa la [compilación de shinchiro del 10 de diciembre de 2026](https://github.com/shinchiro/mpv-winbuild-cmake/releases/tag/20261210), archivos mpv-dev-aarch64 y mpv-dev-x86_64. Se extrae libmpv-2.dll. [Código de mpv, revisión afd386480c](https://github.com/mpv-player/mpv/tree/afd386480c27e8556e9fdef503a9ca82ab754d4f) · [Descargar fuentes](https://github.com/mpv-player/mpv/archive/afd386480c27e8556e9fdef503a9ca82ab754d4f.zip) · [Recetas de compilación y dependencias](https://github.com/shinchiro/mpv-winbuild-cmake/tree/75033c1e5b207aee88d0c44a5839331ba64dfb5d) · [FFmpeg](https://github.com/FFmpeg/FFmpeg/tree/a08586ab61540afbf523538f6896af8969a22483).
- **Microsoft .NET Runtime y Windows Desktop Runtime 10.0.16**. Se descargan de builds.dotnet.microsoft.com y se extraen en la subcarpeta runtime de la versión. [Código de .NET](https://github.com/dotnet/runtime/tree/v10.0.16) · [Windows Forms](https://github.com/dotnet/winforms/tree/v10.0.16) · [Licencia](https://github.com/dotnet/runtime/blob/v10.0.16/LICENSE.TXT) · [Avisos de terceros](https://github.com/dotnet/runtime/blob/v10.0.16/THIRD-PARTY-NOTICES.TXT).
- **VLC** es opcional, se utiliza únicamente si el usuario lo ha instalado y seleccionado. [VideoLAN](https://www.videolan.org/vlc/).
- El instalador usa .NET Framework y tar.exe de Windows. La prueba local genera una señal sintética, sin descargas de vídeo. **Probar vídeo de Mux** solo conecta con [Mux](https://test-streams.mux.dev/) cuando el usuario selecciona esa opción.

Si redistribuyes los archivos de terceros por tu cuenta, revisa las licencias y obligaciones de código correspondiente de las versiones concretas que redistribuyes.
