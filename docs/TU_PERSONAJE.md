# Pon tu propio personaje

[English](YOUR_CHARACTER.md) · **Español**

<img src="../Examples/DonCarton/preview.png" width="220" align="right" alt="Don Cartón, un VTuber hecho con cajas">

**Traigger, Kou y sus versiones no se pueden usar**: son personajes de sus autores ([licencia del arte](../LICENSE-ART.md)).
Para todo lo demás está **Don Cartón**, el VTuber genérico oficial. Viene dentro de la app, cuesta 0 € y es de dominio
público (CC0): úsalo, cámbialo o recíclalo en el contenedor azul.

## Usar a Don Cartón

**Inicio → Personaje → Don Cartón (genérico).** Ya parpadea, habla, saluda (**W**) y abraza (**A**).

## Convertirlo en tu personaje

No hace falta programar ni tener Unity.

1. Copia la carpeta [`Examples/DonCarton`](../Examples/DonCarton) y ponle el nombre de tu personaje.
2. Abre los PNG en tu programa de dibujo y pinta encima. **Mantén el nombre, el tamaño y el fondo transparente.**
3. En `character.json`, cambia `name`, `author` y `license`.
4. Comprime la carpeta en un `.zip`. Si quieres, cambia la extensión a `.traigger`.
5. En la app: **Inicio → Personaje → Importar…**

| Archivo | Qué es |
|---|---|
| `HeadBase` | Cabeza, sin ojos ni boca |
| `EyeLeft`, `EyeRight`, `Eyebrows`, `Mouth` | Cara. La boca se dibuja abierta |
| `CheekLeft`, `CheekRight` | Mofletes |
| `FrontHair`, `BackHair` | Pelo por delante y por detrás |
| `EarLeft`, `EarRight`, `Tail` | Orejas y cola |
| `Shirt`, `Shorts` | Cuerpo |
| `ArmLeft`, `ArmRight`, `LegLeft`, `LegRight` | Brazos y piernas |

Izquierda y derecha son las de la pantalla. ¿Tu personaje no tiene cola? Borra su bloque de `layers` en `character.json`.

## Si quieres ir más allá

- Otras proporciones, más piezas o más huesos: [formato completo](PAQUETES_DE_PERSONAJE.md).
- Plantilla con forma humanoide, también CC0: [`Examples/Plantilla`](../Examples/Plantilla).
- Don Cartón está dibujado con un script: [`Tools/don_carton.py`](../Tools/don_carton.py).
- ¿En 3D? Elige **Don Cartón 3D** en la lista o [prepara tu modelo](PIELES_3D.md#don-cartón-3d-el-ejemplo-libre).

Usa solo dibujos tuyos o con permiso de su autor.
