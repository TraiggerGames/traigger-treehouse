# Inicio rápido

[English](QUICK_START.md) · **Español**

Lo justo para ver a tu personaje moverse. Para todo lo demás está la [guía de uso](GUIA_DE_USO.md).

## 1. Instalar

No hay descargas ya compiladas: se compila con Unity siguiendo [COMPILAR.md](COMPILAR.md). En resumen:

1. Instala **Unity 6000.7.1f1** y, para los aparatos de Apple, **Xcode**.
2. Ejecuta `Tools/fetch_thirdparty.sh` para bajar las bibliotecas que faltan. En el Mac, ejecuta después `MacCamera/MoviePlugin/build.sh`.
3. Abre el proyecto en Unity y usa el menú **Traigger** para compilar tu plataforma.

## 2. Elegir personaje

**Inicio → Personaje.** Elige a **Don Cartón**, el genérico libre, o pon [el tuyo](TU_PERSONAJE.md) con **Importar…**

> Traigger, Kou y sus versiones son personajes de sus autores: vienen para probar la app o ni siquiera se incluyen, y **no se
> pueden usar** en directos, vídeos ni otros proyectos ([licencia](../LICENSE-ART.md)).

## 3. Que siga tu cara

| Aparato | Qué usa |
|---|---|
| iPhone / iPad con Face ID | Su propia cámara: cara, ojos, boca y lengua, también con poca luz |
| Mac | Su cámara o, mejor, la cara enviada desde un iPhone |
| Vision Pro | Cabeza y manos; la boca sigue tu voz |
| Windows / Android | La cara enviada desde un iPhone o iPad de la misma red |

**Del iPhone al Mac:** abre **Traigger Camera** en el Mac. En el iPhone ve a **Seguimiento → Cara desde otro aparato**, activa **Enviar mi cara** y elige el Mac.

**Si el personaje mira torcido:** mira al frente y pulsa **K**, o **Seguimiento → Calibrar posición de la cara**.

## 4. Atajos de teclado

| Tecla | Acción |
|---|---|
| **1–8** | Neutral, sorpresa, enfado, pícaro, carrillos, tristeza, alegría, lengua |
| **0** | Volver a seguir tu cara |
| **W** | Saludar, sin dejar de seguirte |
| **A** | Dar un abrazo |
| **K** | Calibrar la posición de la cara |
| **O** | Ventana transparente encima de todo (solo Mac; mantén ⌥ para moverla) |
| **Flechas**, **Z / C** | Girar, asentir e inclinar la cabeza |
| **Q / E** | Levantar un brazo |
| **Espacio**, **B** | Abrir la boca, cerrar los ojos |
| **M** | Mirar con el ratón |
| **F**, **T**, **R** | Encuadre, seguimiento sí/no, pose neutra |

## 5. Gestos con la mano

En iPhone, iPad, Mac y Vision Pro:

❤️ carrillos · 👍 alegría · 👎 tristeza · ✌️ pícaro · 🙌 sorpresa · ✊ enfado · 🤘 lengua · ✋ saludar

## 6. Salir en una llamada o en directo

- **FaceTime, Zoom, Meet (Mac):** abre **Traigger Camera**, elige **Instalar cámara** y luego selecciona la cámara «Traigger» en la llamada.
- **Twitch, YouTube:** pestaña **Directo**.

## Qué cambia entre plataformas

| | iPhone / iPad | Mac | Vision Pro | Windows / Android |
|---|---|---|---|---|
| Saludar, abrazar y calibrar | ✅ | ✅ | ✅ | ✅ |
| Gestos con la mano | ✅ | ✅ | ✅ | — |
| Ventana transparente | — | ✅ | ✅ | — |
| Estado | Probado | Probado | Probado | Experimental, sin probar en aparatos reales |

¿Algo no va? Mira la [solución de problemas](SOLUCION_DE_PROBLEMAS.md).
