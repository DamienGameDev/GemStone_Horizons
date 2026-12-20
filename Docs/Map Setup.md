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

The scene uses a seven-column by nine-row UI grid. Terrain tiles render under the level markers. Tap a marker to open its details. Level 1 is available from the start, and completing a level unlocks the next one on this device. Completed levels can be replayed. Previous and Next let you inspect each generated map.

The level-clear screen offers **Next Level**, **Retry**, and **Back to Map**. Next Level generates a new board in the same Level scene. Retry restarts the current board with the same seed. At the campaign cap, the result shows **Campaign complete** and offers Retry and Back to Map.

## Dynamic difficulty

Open **Level** and select **Dynamic Difficulty System** in the Hierarchy. Its presets group move budgets, timer lengths, gem pool sizes, and target counts. Move budgets run from 10 to 35 in steps of five. Presets use 4–7 gem types and 1–3 targets, with every target included in the board's gem pool.

The game saves each level's seed, goals, gem pool, and limit when the player first opens it. Retry and replay use that setup. The system scores recent progression attempts using the share of moves or time left on wins and target progress on losses. It shifts at most one tier at a time, and the change applies to newly opened levels. Level 1 starts with a move limit. The Inspector controls when timed levels become eligible and how often they appear after that.

The profiles and recent scores stay in local player preferences. The script can factor in remaining lives once the life system supplies those values. The starter presets still need balancing on phones and tablets.

## Gameplay wiring still pending

- Replace the **5 / 5** lives and **0** coins preview values with saved values. The planned refill interval is five minutes per life.
- Award coins after levels and connect the balance to power-ups.
- Add biome tilesets as assets become available. Keep the world seed and the generation settings associated with saved progress so updates can preserve existing routes.
