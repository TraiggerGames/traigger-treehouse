# Skins 3D (experimental)

Además del rig 2D, Traigger puede mover un **modelo 3D con esqueleto**. Aparece en **Inicio → Personaje** con el prefijo
`3d:`. El primero fue `SkyPaw`, el Traigger 3D hecho con Meshy y Blender, que **no se incluye en el repositorio** (derechos reservados).

## Don Cartón 3D: el ejemplo libre

`DonCarton3D` es CC0 y viene en el repositorio. Lo construye entero [`Tools/don_carton_3d.py`](../Tools/don_carton_3d.py)
(textura, malla, huesos y cara), así que puedes cambiar medidas o colores y volver a crearlo. Va en cuatro mallas (`Head`, `Body`, `Arms`, `Legs`) y sirve de banco
de pruebas para mallas, pesos, formas y materiales:

```bash
python3 Tools/don_carton_3d.py
```

Necesita Pillow, NumPy y Blender (`BLENDER=/ruta/a/blender` si no está en el PATH). Para usar **tu modelo** con todo el movimiento:

1. Usa los nombres de huesos de `bones()` (`Hips`, `Upper Arm.L`, `Index Proximal.R`, `Tail1`…). El modelo mira hacia -Y en Blender.
2. Usa los nombres de formas de `SHAPES`: parpadeo, vocales, sonrisa, lengua y los detalles `Traigger_…`.
3. Texturas: `<Nombre>_color.png` y, si quieres, `<Nombre>_normal.png` (relieve). `_mask.png` (verde = sombra, alfa = brillo) la usa
   la luz con volumen de Don Cartón (`_Real` en `Skin3D.shader`), que también lee la sombra guardada en el color de los vértices.
4. Copia el FBX y las texturas a `Assets/Traigger/Resources/Skins3D/<Nombre>/`, con un `instalado.txt`, y añade `<Nombre>` a
   `Available` en `Skin3DAvatar.cs`.

Compruébalo sin cámara con `PawPreview.CheckDonCarton` (imágenes en `Validation/DonCarton3D`).

La app también admite `Perridan` (modelo de Kou, hecho en Blender/VRChat; todos los derechos reservados al autor).
**Ni este modelo ni `PerridanCustom` están en el repositorio**: hace falta el permiso de Kou. Sin su carpeta no salen en la lista; si la tienes, añade dentro un `instalado.txt` con cualquier texto. Tiene varios
materiales, así que usa una textura por material (`Perridan_Body_color.png`, `_Clothes_`, `_Hair_`; los ojos usan la del cuerpo),
sus huesos de Blender (`Upper Arm.L`, `Ear1.L`, `Tail1`…, ver `Alias` en `Skin3DAvatar.cs`) y sus formas propias de parpadeo
(`Blink_L/R`), boca (`vrc.v_aa`, `vrc.v_ou`) y sonrisa (`HappyMouth`) en vez de las texturas `_closed`/`_blinkmask`.

`PerridanCustom` es una copia con su propio FBX y texturas para editar (ver su `LEEME.md`); `PerridanCustom_hide.txt` oculta prendas por nombre de malla. Si le falta una textura, usa la de Perridan.

Los dos comparten esqueleto y formas, así que usan el mismo movimiento: brazos con codo, muñeca y dedos, piernas, mirada,
lengua, pelo y todas las poses de la boca de ARKit (`Skin3DAvatar.Face.cs`). Kou añade los cordones y faldones de la
sudadera (`Skin3DAvatar.Jacket.cs`). Con el modelo instalado, **Traigger → Pruebas → Comprobar Kou 3D** guarda una imagen de
cada pose en `Validation/Kou3D`.

## Archivos

```
Assets/Traigger/Resources/Skins3D/<Nombre>/
    <Nombre>.fbx             modelo con esqueleto y formas (blendshapes)
    <Nombre>_color.png       textura de color
    <Nombre>_normal.png      (opcional) mapa de normales
    <Nombre>_closed.png      (opcional) la misma textura con ojos y boca cerrados pintados
    <Nombre>_blinkmask.png   (opcional) máscara: R = ojo derecho, G = ojo izquierdo, B = boca
```

El importador (`Editor/Skin3DImport.cs`) configura el FBX solo: tipo Generic (conserva la piel), lectura activada,
blendshapes y texturas ASTC. El sombreado es toon (`Skins3D/Skin3D.shader`).

## Lo que espera el modelo

| | Nombres |
|---|---|
| Huesos del cuerpo | `Hips`, `Spine`, `Neck`, `Head`, `LeftUpperArm`, `LeftLowerArm`, `LeftHand`, `RightUpperArm`, `RightLowerArm`, `RightHand` |
| Física (opcional) | `Tail1`…`Tail5`, `LeftEar`, `RightEar` (muelles) |
| Referencia | Un nodo `headfront` delante de la cara (marca hacia dónde mira) |
| Formas de la boca | `MouthClosed`, `MouthNarrow` (boca en «o»), `MouthFill` (rellena el hueco de la boca), `Smile` |

El parpadeo y la boca cerrada del todo se hacen **por textura** (`_closed` + `_blinkmask`) para no deformar mallas muy
troceadas. La cabeza y el cuello siguen la cara; los brazos, la expresión y el seguimiento; la cola y las orejas, sus
muelles.

## Preparar un modelo con Blender

Los scripts de `Tools/Skins3D` (ver su README) hacen el trabajo con Blender 5 en segundo plano:

1. `shapes.py`: crea las formas de la boca.
2. `closed.py`: pinta la textura de ojos y boca cerrados y su máscara.
3. `rig.py`: añade los huesos de cola y orejas con sus pesos y exporta el FBX.
4. `render.py`, `posetest.py`: renders para comprobarlo.

Las posiciones de ojos y boca están medidas para SkyPaw: para otro modelo hay que volver a medirlas en los scripts.

## Problemas conocidos

- Si la barbilla se hunde al hablar, la piel de la barbilla tiene pesos del cuello o los hombros: el script la pasa a
  `Head` al cargar (`FixCollar` en `Skin3DAvatar.cs`) y lo indica en la consola («skin 3D cuello: …»).
- Los skins 3D solo están en el rig incluido en la app, no en paquetes `.traigger`.

### Kou · ropa y materiales de la copia editable

En **Personaje → Traigger 3D VR → Camiseta de Kou** puedes elegir la camiseta lisa, usar la huella o importar un PNG o JPG. Para que el dibujo quede recortado sobre la tela, usa un PNG con transparencia. En la interfaz nativa el lado largo se limita a 1536 píxeles. En el editor de Unity puedes importar desde el panel de depuración.

El dibujo se centra en el pecho. Ajusta el tamaño y la altura sin reiniciar el estudio. Volver a la camiseta lisa conserva la última imagen. Importar otra la reemplaza. Unity guarda una copia local en su directorio de datos persistentes y recuerda la elección por dispositivo.

El panel envía tres órdenes por el puente existente.

| Orden | Parámetros |
| --- | --- |
| `shirt.design` | `s` admite `plain`, `paw` y `custom` |
| `shirt.import` | `s` contiene la ruta local de una imagen PNG o JPG legible por Unity |
| `shirt.fit` | `f` controla la escala de 0,5 a 1,2 e `i` la altura de −100 a 100 |

`KouClothing` usa coordenadas del pecho en reposo en el canal UV adicional de una copia de la camiseta. El estampado se mezcla con el color antes de iluminar la tela. Las demás prendas conservan sus propios materiales. `KouSneakers` genera las zapatillas y los calcetines tobilleros al cargar el avatar y los vincula a los huesos de cada pie y pantorrilla. El FBX permanece intacto.

Para revisar el resultado, importa una imagen asimétrica con texto, gira el avatar y levanta ambos brazos. Comprueba que se lee de frente, no aparece en la espalda y se conserva al volver a abrir el estudio. Las imágenes de Validation/Kou muestran la geometría y los colores base sin la iluminación final.
