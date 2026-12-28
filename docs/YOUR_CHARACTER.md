# Use your own character

**English** · [Español](TU_PERSONAJE.md)

<img src="../Examples/DonCarton/preview.png" width="220" align="right" alt="Don Cartón, a VTuber made of boxes">

**Traigger, Kou and their versions may not be used**: they belong to their authors ([art licence](../LICENSE-ART.md)).
For everything else there is **Don Cartón** (“Mr Cardboard”), the official generic VTuber. He ships inside the app, costs
€0 and is in the public domain (CC0): use him, change him, or put him in the recycling bin.

## Use Don Cartón

**Inicio → Personaje → Don Cartón (genérico)** (Home → Character). He already blinks, talks, waves (**W**) and hugs (**A**).

## Turn him into your character

No coding and no Unity needed.

1. Copy the [`Examples/DonCarton`](../Examples/DonCarton) folder and give it your character's name.
2. Open the PNG files in your drawing app and paint over them. **Keep the file name, size and transparent background.**
3. In `character.json`, change `name`, `author` and `license`.
4. Compress the folder into a `.zip`. You can rename the extension to `.traigger` if you like.
5. In the app: **Inicio → Personaje → Importar…** (Import).

| File | What it is |
|---|---|
| `HeadBase` | Head, without eyes or mouth |
| `EyeLeft`, `EyeRight`, `Eyebrows`, `Mouth` | Face. Draw the mouth open |
| `CheekLeft`, `CheekRight` | Cheeks |
| `FrontHair`, `BackHair` | Hair in front and behind |
| `EarLeft`, `EarRight`, `Tail` | Ears and tail |
| `Shirt`, `Shorts` | Body |
| `ArmLeft`, `ArmRight`, `LegLeft`, `LegRight` | Arms and legs |

Left and right are as seen on screen. No tail? Delete its block from `layers` in `character.json`.

## Going further

- Other proportions, more pieces or more bones: [full format](PAQUETES_DE_PERSONAJE.md) (Spanish).
- A humanoid template, also CC0: [`Examples/Plantilla`](../Examples/Plantilla).
- Don Cartón is drawn by a script: [`Tools/don_carton.py`](../Tools/don_carton.py).
- Going 3D? Pick **Don Cartón 3D** in the list. He is built by [`Tools/don_carton_3d.py`](../Tools/don_carton_3d.py): keep his bone and shape names in your own model.

Only use artwork that is yours or that you have permission to use.
