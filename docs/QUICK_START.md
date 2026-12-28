# Quick start

**English** · [Español](INICIO_RAPIDO.md)

Just enough to see your character move. The app and the [full guide](GUIA_DE_USO.md) are in Spanish, so button names are given as they appear on screen.

## 1. Install

There are no prebuilt downloads. You build the app with Unity, as explained in [COMPILAR.md](COMPILAR.md) (Spanish). In short:

1. Install **Unity 6000.7.1f1** and, for Apple devices, **Xcode**.
2. Run `Tools/fetch_thirdparty.sh` to download the missing libraries. On a Mac, then run `MacCamera/MoviePlugin/build.sh`.
3. Open the project in Unity and use the **Traigger** menu to build for your platform.

## 2. Choose a character

**Inicio → Personaje** (Home → Character). Pick **Don Cartón**, the free generic one, or add [your own](YOUR_CHARACTER.md) with **Importar…** (Import).

> Traigger, Kou and their versions belong to their authors. They are only there to test the app, or not included at all, and
> **may not be used** in streams, videos or other projects ([licence](../LICENSE-ART.md), Spanish).

## 3. Track your face

| Device | What it uses |
|---|---|
| iPhone / iPad with Face ID | Its own camera: face, eyes, mouth and tongue, even in low light |
| Mac | Its camera or, better, your face sent from an iPhone |
| Vision Pro | Head and hands; the mouth follows your voice |
| Windows / Android | Your face sent from an iPhone or iPad on the same network |

**From iPhone to Mac:** open **Traigger Camera** on the Mac. On the iPhone go to **Seguimiento → Cara desde otro aparato** (Tracking → Face from another device), turn on **Enviar mi cara** (Send my face) and choose the Mac.

**If the character looks off to one side:** look straight ahead and press **K**, or use **Seguimiento → Calibrar posición de la cara** (Calibrate face position).

## 4. Keyboard shortcuts

| Key | Action |
|---|---|
| **1–8** | Neutral, surprise, anger, smirk, puffed cheeks, sadness, joy, tongue |
| **0** | Follow your face again |
| **W** | Wave, while still tracking you |
| **A** | Give a hug |
| **K** | Calibrate face position |
| **O** | Transparent window on top of everything (Mac only; hold ⌥ to move it) |
| **Arrows**, **Z / C** | Turn, nod and tilt the head |
| **Q / E** | Raise an arm |
| **Space**, **B** | Open the mouth, close the eyes |
| **M** | Look with the mouse |
| **F**, **T**, **R** | Framing, tracking on/off, neutral pose |

## 5. Hand gestures

On iPhone, iPad, Mac and Vision Pro:

❤️ puffed cheeks · 👍 joy · 👎 sadness · ✌️ smirk · 🙌 surprise · ✊ anger · 🤘 tongue · ✋ wave

## 6. Use it in a call or a live stream

- **FaceTime, Zoom, Meet (Mac):** open **Traigger Camera**, choose **Instalar cámara** (Install camera), then select the “Traigger” camera in the call.
- **Twitch, YouTube:** the **Directo** (Live) tab.

## Differences between platforms

| | iPhone / iPad | Mac | Vision Pro | Windows / Android |
|---|---|---|---|---|
| Wave, hug and calibrate | ✅ | ✅ | ✅ | ✅ |
| Hand gestures | ✅ | ✅ | ✅ | — |
| Transparent window | — | ✅ | ✅ | — |
| Status | Tested | Tested | Tested | Experimental, not tested on real devices |

Something wrong? See [troubleshooting](SOLUCION_DE_PROBLEMAS.md) (Spanish).
