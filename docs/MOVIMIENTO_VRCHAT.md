# Movimiento compartido y Traigger 3D

## Prueba sin iPhone

Abre la aplicación de Mac en `Builds/Traigger VTuber Studio.app`. Esc abre Traigger Control. Elige Traigger 3D y activa Seguimiento. En **Ajustar → Pose**, prueba el saludo y el paso. Cada gesto dura cinco segundos. **Mostrar patitas y dedos** levanta los pies. Para mantener las almohadillas a la vista, activa **Sin zapatillas** y ajusta **Mover dedos de los pies**. En **Ajustar → Movimiento compartido**, activa **Cámara del Mac** y concede el permiso de cámara. Desactiva el interruptor para liberar la cámara. Cierra la ventana de control si necesitas detener la webcam.

Para revisar la detección, activa **Mostrar esqueleto** en Pose. El esquema dibuja hombros, codos, muñecas, caderas, rodillas y tobillos sobre la salida. Apágalo antes de emitir. Si solo ves la cara, aleja la cámara hasta que entren los dos hombros. Para las piernas deben verse las caderas, las rodillas y los tobillos. Comprueba los dos lados de forma independiente, cruza una mano delante del pecho y vuelve a reposo. Compara el esquema con el avatar. La profundidad de una webcam convencional es una estimación.

## Qué aporta cada dispositivo

| Equipo | Captura local | Alternativa |
| --- | --- | --- |
| Mac y MacBook | Traigger Control usa la cámara predeterminada, Vision 2D y, desde macOS 14, Vision 3D. Cara aproximada por puntos faciales. | Recibir datos de un iPhone o iPad. |
| iPhone y iPad | En modo de cara ARKit, activa Captura corporal frontal. Desde iOS 17 Vision estima profundidad y utiliza la muestra TrueDepth si llega. El modo de cuerpo trasero conserva la sesión independiente de ARKit. | Recibir del Mac u otro dispositivo cuando la cámara esté ocupada o no haya Face ID. |
| Vision Pro | Sensores de cabeza y manos del espacio inmersivo. Los dedos locales tienen prioridad cuando hay muestras recientes. | Recibir la cara y el cuerpo de una cámara externa por red. |

Los dedos de cámara se estiman a partir de la curvatura visible. Las partes ocultas no se miden. La silueta 2D utiliza ángulos. El modelo 3D utiliza también la profundidad. El modo HDMI con MediaPipe no genera por sí mismo el esqueleto frontal de ARKit.

## Red local

1. Activa seguimiento en ambos equipos. Usa una red privada de confianza. No abras puertos en el router.
2. En el receptor, abre **Ajustar → Movimiento compartido**, introduce la IPv4 privada del emisor y pulsa **Recibir**.
3. En el emisor escribe la IP del receptor y pulsa **Enviar**. La sesión transmite medidas faciales y corporales sin cifrar por UDP 49984. El filtro por dirección no autentica al emisor. No se envían imágenes ni audio por este canal.
4. Si el receptor también va a manejar VRChat, cambia el campo a la IP del PC y pulsa **Enviar expresiones por OSC**. El receptor puede seguir activo. **Detener conexión** cierra ambos canales de este panel. Los servicios anteriores de retransmisión son independientes.

El panel de Mac se conecta al motor en el propio ordenador mediante TCP 47820. No ejecutes el editor en Play y el reproductor a la vez. El paquete UDP versión 1 admite una cara, 58 valores corporales o ambos. Una pose remota caduca a los 350 ms. OSC usa UDP 9000 con parámetros float bajo `/avatar/parameters/` y las claves TTJaw, TTBlinkL, TTBlinkR, TTSmile, TTLookX y TTLookY. El envío OSC controla expresiones, no trackers de cuerpo entero.

## Pruebas portátiles

En Windows x64 y Android ARM64, abre **Panel → Inicio** con Traigger 3D. Prueba los gestos sin cámara y comprueba que al terminar vuelve a reposo. Para comprobar los dedos, alterna entre las zapatillas y los pies descubiertos. Para capturar movimiento usa otro equipo de la misma red. El reproductor nativo de Apple no está disponible en estos sistemas.

En Unity, **Traigger → Compilar Windows x64** genera la carpeta completa en `Builds/Windows`. Distribuye todo su contenido junto. **Traigger → Compilar Android ARM64** genera `Builds/Android/TraiggerTreehouse.apk`. En visores Android solo se contempla una ventana plana experimental, pendiente de comprobar en hardware.

## Avatar de VRChat

Los dedos de los pies y las almohadillas se crean en tiempo de ejecución. Para llevarlos a otro proyecto hay que incorporarlos a la malla y al esqueleto exportados. El FBX original se conserva intacto.

El FBX base es `Assets/Traigger/Resources/Skins3D/PerridanCustom/PerridanCustom.fbx`. El comando **Traigger → Exportar → Preparar y verificar Humanoid** genera copias en `Assets/TraiggerVR`, escribe `Traigger-auditoria.txt` y sincroniza los archivos fuente con `VRChat/Assets`. Mantén los cambios manuales en otra carpeta. La regeneración sustituye los prefabs generados.

El subproyecto `VRChat` usa Unity 2022.3.22f1. Gestiona las dependencias con Creator Companion y el SDK oficial de avatares. Abre esa carpeta por separado. Tras resolver el SDK, usa **Traigger → VRChat → Generar avatares con SDK**. El generador configura descriptor, visemas, físicas, parámetros y capas FX. En PC incluye interruptores de sudadera y pañuelo. Los materiales son adaptaciones de las texturas base. No se incluyen los scripts de Unity de Treehouse en el avatar.

La variante Quest omite los renderizadores de la sudadera y el pañuelo y usa texturas Android ASTC a 1024. Conserva 42 544 triángulos. Aún requiere optimización y revisión de rendimiento. Sin el SDK, el material móvil usa Standard solo para previsualizar. Antes de publicar comprueba el shader móvil, expresiones, orientación de ojos, solapamiento de prendas, límites de PhysBones, altura y rendimiento con el SDK real. No se ha publicado ni vinculado ningún avatar.

## Comprobaciones

- **Traigger → Pruebas → Movimiento compartido y OSC** comprueba UDP local, datos inválidos, formato OSC, la transición a solo cara y el apagado.
- **Traigger → Pruebas → Comprobar cuerpo kemono segmentado** comprueba el dibujo articulado. Las capturas son de poses fijas.
- En la copia Humanoid verifica que no haya mandíbula asignada al pelo, que Chest apunte a Chest y que pulgar, índice, corazón y meñique coincidan en ambos lados.
- Xcode compila iOS con Unity-iPhone y visionOS con NativeHost. Mac necesita Traigger Control. Si se regenera su proyecto, el script NativeUI/Control/make_project.rb incluye el puente MacPose.mm.
