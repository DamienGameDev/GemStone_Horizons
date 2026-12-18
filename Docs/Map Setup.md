# Map scene setup

Open `Assets/Scenes/Map.unity` and press Play to preview the map. From Main Menu, **Play** opens the same scene. The map's status bar shows lives and coins beside the menu button. The dropdown has **Main Menu**, **Account**, and **Settings**. Account and Settings open over the current map. Close the dropdown with **Close** or by tapping outside it.

The project requests portrait orientation. The map canvas uses the device safe area and keeps the generated grid proportional. Settings currently includes a sound toggle saved on the device.

## Inspector settings

Select **Map Canvas** and find its **World Map** component.

| Setting | Prototype default | Purpose |
| --- | --- | --- |
| Level Cap | 20 | Last level in the campaign. |
| World Seed | 4826 | Reproduces the same map sizes, terrain, and routes when the settings match. |
| Minimum Levels Per Map | 5 | Smallest regular map. |
| Maximum Levels Per Map | 9 | Largest regular map. The last map can be shorter so the campaign stops at the cap. |
| Ground Tiles and path textures | Medieval tile set | Reassign the ground, straight, corner, and end textures to preview another biome. |
| Decoration Tiles | Medieval tiles 53–56 | Crates that can appear on terrain cells away from the route. |
| Decorations Per Map | 3 | Number of off-path decoration tiles to place. Set to zero for a plain map. |

The scene uses a seven-column by nine-row UI grid. Terrain tiles render under the level markers. Tap a marker to open its details. The first level is available in the preview, and the others show the previous level required to unlock them. Previous and Next let you inspect each generated map.

## Gameplay wiring still pending

- Launch a match-three board from the level overlay and persist level completion before unlocking the next level.
- Replace the **5 / 5** lives and **0** coins preview values with saved values. The planned refill interval is five minutes per life.
- Award coins after levels and connect the balance to power-ups.
- Add biome tilesets as assets become available. Keep the world seed and the generation settings associated with saved progress so updates can preserve existing routes.
