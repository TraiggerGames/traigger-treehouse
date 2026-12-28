# Traigger VTuber Studio

[English](README.en.md) · **Español**

**Un estudio VTuber todo en uno para el ecosistema Apple, sin OBS.** Tu personaje 2D sigue tu cara, tu voz y tu cuerpo; compones la escena con vídeos, una capturadora HDMI o la web; y lo envías a FaceTime, Zoom o Meet como cámara, lo compartes por SharePlay o lo emites a Twitch y YouTube.

Funciona en **iPhone, iPad, Vision Pro y Mac**, con versiones experimentales para **Windows y Android** (panel propio, cara recibida por la red). Está hecho por y para **Traigger**, un VTuber zorro furro (personaje propio de su autor, **no reutilizable**), pero puedes **meter tu propio personaje** sin programar: parte de la [plantilla libre](Examples/Plantilla) y [crea un paquete de personaje](docs/PAQUETES_DE_PERSONAJE.md).

👉 **[Inicio rápido](docs/INICIO_RAPIDO.md)**: instalar, que siga tu cara, atajos y gestos.

## Qué hace

| | iPhone / iPad | Vision Pro | Mac |
|---|---|---|---|
| Seguimiento de cara (TrueDepth / ARKit) | ✅ | — (no hay cámara de cara para apps) | ✅ su cámara o un iPhone/iPad |
| Cuerpo, manos y piernas (Vision / LiDAR) | ✅ | ✅ cabeza y manos | ✅ su cámara o un iPhone/iPad |
| Boca, emociones y gestos por la voz (en el dispositivo) | ✅ | ✅ | ✅ |
| Olfateo de gato, orejas, cola y gestos inferidos | ✅ | ✅ | ✅ |
| Escenas, layout y carteles (BRB, «empezamos pronto»…) | ✅ | ✅ | ✅ |
| Vídeo (MKV, SMB/NAS, fototeca) con subtítulos generados y traducidos | ✅ | ✅ | ✅ |
| Capturadora HDMI (UVC) con baja latencia | ✅ captura | ✅ recibe por Wi-Fi | ✅ captura |
| Navegador web | ✅ | ✅ inmersivo | — |
| Cámara virtual «Traigger» y micrófono virtual | envía al Mac | — | ✅ |
| Compartir en FaceTime / SharePlay | ✅ pantalla completa | ✅ ventana para compartir | ✅ cámara virtual |
| Emisión a Twitch / YouTube (RTMP, sin OBS) | ✅ | ✅ | ✅ |
| Fondos 360° / HDRI inmersivos | — | ✅ | — |
| Paquetes de personaje (tu propio VTuber) | ✅ | ✅ | ✅ |

Todo el reconocimiento de voz, emociones y sonidos se hace **en el dispositivo**; nada de tu voz o tu cara sale del aparato salvo lo que tú emitas.

## Empezar

1. Instala **Unity 6000.7.1f1** con los módulos de iOS, visionOS y macOS, y **Xcode 26** o posterior.
2. Descarga las bibliotecas de terceros que no van en el repositorio (VLCKit y, opcional, MediaPipe). Las baja de su web oficial, comprueba su firma SHA-256 y las coloca en su sitio:

   ```bash
   Tools/fetch_thirdparty.sh
   MacCamera/MoviePlugin/build.sh   # plugin del Mac / Mac plugin
   ```

   Detalles, licencias y cómo sustituirlas por tu propia versión: [docs/TERCEROS.md](docs/TERCEROS.md).
3. Abre la carpeta del proyecto en Unity Hub y la escena `Assets/Traigger/Scenes/Treehouse.unity`.
4. Pulsa Play para probar en el editor (con **Traigger Control**, la app de Mac de `NativeUI/Control`, tienes la misma interfaz que en el iPhone).
5. Para compilar en cada plataforma sigue [docs/COMPILAR.md](docs/COMPILAR.md). Necesitas tu propia cuenta de desarrollador de Apple para firmar.

## Tu propio personaje

<img src="Examples/DonCarton/preview.png" width="160" align="right" alt="Don Cartón">

Un personaje es una carpeta con sus piezas en PNG y un `character.json`. No hace falta Unity ni programar.

Para empezar está **Don Cartón**, el VTuber genérico hecho con cajas de mudanza. Viene en la app y es CC0: úsalo tal cual o
píntale encima para hacer el tuyo. 👉 **[Pon tu propio personaje](docs/TU_PERSONAJE.md)**

**Traigger y Kou no se pueden usar**: son personajes de sus autores ([LICENSE-ART.md](LICENSE-ART.md)).

## Estructura

| Carpeta | Contenido |
|---|---|
| `Assets/Traigger/Runtime` | El estudio en Unity (C#): rig, seguimiento, emociones, escenas, salidas |
| `Assets/Traigger/Plugins/Apple` | Código nativo compartido: reproductor (libVLC), capturadora, emisión RTMP, clips, subtítulos |
| `Assets/Traigger/Plugins/Apple/UI` | La interfaz SwiftUI, igual en iPhone/iPad, Vision Pro y Mac |
| `Assets/Traigger/Plugins/iOS`, `visionOS` | Partes propias de cada plataforma |
| `Assets/Traigger/Editor/VisionHost~` | Host nativo de Vision Pro (ventanas, espacios inmersivos, SharePlay) |
| `MacCamera` | Cámara virtual (CMIO), micrófono virtual (HAL) y app «Traigger Camera» del Mac |
| `NativeUI/Control` | Traigger Control: la interfaz para el editor de Unity en el Mac |
| `Examples` | `DonCarton` y `Plantilla` (CC0, para empezar el tuyo) |
| `docs` | Documentación |

Más detalle en [docs/ARQUITECTURA.md](docs/ARQUITECTURA.md).

## Documentación

Todo está en [`docs/`](docs/README.md): [inicio rápido](docs/INICIO_RAPIDO.md), [guía de uso](docs/GUIA_DE_USO.md), [compilar](docs/COMPILAR.md), [bibliotecas de terceros](docs/TERCEROS.md), [tu personaje](docs/TU_PERSONAJE.md), [formato de personajes](docs/PAQUETES_DE_PERSONAJE.md), [outfits](docs/TRAJES.md), [skins 3D](docs/PIELES_3D.md), [arquitectura](docs/ARQUITECTURA.md), [red y protocolos](docs/RED_Y_PROTOCOLOS.md) y [solución de problemas](docs/SOLUCION_DE_PROBLEMAS.md).

## Colaborar

Ideas, errores, traducciones y personajes nuevos son bienvenidos: lee [CONTRIBUTING.md](CONTRIBUTING.md).

## Licencias

- Código: **MIT**, ver [`LICENSE`](LICENSE). Úsalo, modifícalo y publícalo libremente, también en tus propios proyectos.
- **Traigger** (personaje, nombre y arte): **todos los derechos reservados**, ver [`LICENSE-ART.md`](LICENSE-ART.md). No se permite usarlo ni hacerse pasar por él.
- Modelo 3D de **Kou** y el Traigger 3D basado en él: no se incluyen en el repositorio.
- Plantilla `Examples/Plantilla`: CC0 1.0 (dominio público).
- Terceros: VLCKit / libVLC (LGPL 2.1, enlazado dinámicamente) y MediaPipe (Apache 2.0, opcional). No se incluyen: se descargan con `Tools/fetch_thirdparty.sh`. Ver [docs/TERCEROS.md](docs/TERCEROS.md).

## Movimiento y VRChat

[Captura local, conexión entre dispositivos y preparación del avatar](docs/MOVIMIENTO_VRCHAT.md)
