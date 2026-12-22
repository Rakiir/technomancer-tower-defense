# Architecture

## Two layers

| Layer | Assembly | Folder | Depends on |
|---|---|---|---|
| Simulation (logic) | `Technomancer.Core` (`noEngineReferences: true`) | `Assets/Scripts/Core` | nothing |
| Presentation | `Technomancer.Game` | `Assets/Scripts/Game` | Core, UnityEngine |
| Tooling | `Technomancer.Editor` (Editor only) | `Assets/Scripts/Editor` | Core, Game, UnityEditor |
| Tests | `Technomancer.Tests` (Editor only) | `Assets/Tests/EditMode` | Core, NUnit |

All rules of the game live in Core: maps, pathing, combat, upgrades, waves, economy, scoring, saving and
the state machine. Core cannot reference UnityEngine. That rule lets the whole game be tested and
simulated headlessly. The NUnit suite runs both in Unity and under `dotnet test`, and `tools/SimLab` runs
a bot through complete games for balance work. The Unity layer reads Core state, draws it, plays sound, and
turns taps into commands.

### Fixed-step simulation

`GameFlow.Update(realDt)` advances `GameSession.Tick` in fixed 1/60 s steps, scaled by the 1×/2×/3× game speed.
It clamps long frames to 0.25 s and runs at most 12 steps per frame, so a hitch never becomes a death spiral.
The same seed and the same commands give the same run, because randomness comes from a PCG32 `Rng`
derived per subsystem.

### Events

`GameSession` raises plain C# events (enemy spawned, damaged, killed or escaped, tower built, upgraded or sold,
shots, pulses, beams, wave started or completed, lives and credits changed, run ended). `BattlefieldView`,
`EffectsController`, `AudioManager` and `HudScreen` subscribe to them. Core never calls into the presentation layer.

## Requested managers and where they live

| Manager | Implementation |
|---|---|
| GameManager | `Game/GameManager.cs` (Unity composition root, input, app lifecycle) delegating to `Core/Session/GameFlow.cs` |
| MapGenerator | `Core/Map/MapGenerator.cs` + `RoadPatterns.cs`, `MapValidator.cs`, `PlacementRules.cs` |
| RoadController | `Game/Rendering/RoadController.cs` (road visuals and portals); path data in `Core/Map/RoadPath.cs` |
| WaveManager | `Core/Waves/WaveManager.cs` (spawning) + `WaveGenerator.cs` (endless budget composition) |
| EnemyController | `Game/Rendering/EnemyController.cs` (visuals); logic in `Core/Combat/Enemy.cs` |
| TowerController | `Game/Rendering/TowerController.cs` (visuals); logic in `Core/Combat/Tower.cs`, `Targeting.cs` |
| ProjectileController | `Game/Rendering/ProjectileController.cs`; logic in `Core/Combat/Projectile.cs` |
| EconomyManager | `Core/Economy/EconomyManager.cs` |
| UpgradeManager | `Core/Economy/UpgradeManager.cs` |
| ScoreManager | `Core/Scoring/ScoreManager.cs` (+ `HighScores.cs`: top 10 and statistics) |
| AudioManager | `Game/Audio/AudioManager.cs`; synthesis in `Core/Audio/MusicSynth.cs`, `SfxSynth.cs` |
| SaveManager | `Core/Save/SaveManager.cs` (+ `FileSaveStorage`, `SaveData.cs`, `MiniJson.cs`) |
| UIManager | `Game/UI/UIManager.cs` + one class per screen |

Game states (`Core/State/GameStateMachine.cs`): MainMenu, Preparing, Playing, WaveIntermission, Paused and GameOver.
Allowed transitions are listed in a table, and `GameFlow` is the only code that changes state.

## Configuration

`GameConfig` holds `TowerDefinition[6]`, `EnemyDefinition[4]`, `MapSettings`, `WaveSettings`, `EconomySettings`,
`ScoringSettings` and `SimulationSettings`. All are serializable plain classes. In Unity they are wrapped by the
ScriptableObjects `TowerConfig`, `EnemyConfig`, `WaveConfig`, `GameBalanceConfig` and the root `ConfigDatabase`
(`Resources/TechnomancerConfig`). `ConfigProvider` clones the asset data into a runtime `GameConfig` and validates it.
If the assets are missing or invalid, it falls back to `DefaultGameConfig`.

## Maps (hybrid procedural)

A road is a chain of straight legs. Each map has one turn angle (15, 30, 45, 60, 75 or 90 degrees) and every corner
uses it, to the left or right. A road has `MapSettings.minTurns` to `maxTurns` corners (8 to 16).

1. Pick the map's style: a turn angle and one of five patterns, by the weights in `RoadPatterns.StyleWeights`. They
   follow a review of 100 maps: about 70% of maps turn by 75 or 90 degrees and about 70% cross themselves, while 15 and
   45 degree maps are rare. A pattern with weight 0 is not used with that angle.
2. The patterns are Serpentine (runs joined by bends), Spiral, Staircase, Loop (circles round and crosses
   itself) or Weave (free-form, crosses itself one to three times). The pattern decides which way each corner turns.
   Leg lengths are drawn at random until the road fits. 15 degree maps are
   always Serpentine, because 16 turns of 15 degrees are only 240 degrees in total.
3. Randomize orientation (mirror and transpose).
4. Validate. Checks cover continuity, exactly one entrance and one exit on the border, the road staying on screen,
   one shared corner angle, length and turn limits, sections either crossing at 45 degrees or more or staying apart, clear
   portals, a minimum buildable fraction, and a minimum number of useful tower spots.
5. Place the entrance and exit portals.
6. Prefer good maps: at least `goodRoadLength` (30) units of road, and a tower spot with at least `goodSpotCoverage` (12)
   units of road within `bestSpotRange` (2.7, the Machine Gun's range). Only `plainMapChance` (10%) of the valid
   candidates that fall short are kept, which leaves about one plain map in six.

Enemies store only their distance along the road, so a crossing offers no choice: they always continue on their own
section. `RoadOutline` draws the later section passing over the earlier one.

If 800 attempts fail, a known-good serpentine is used. In 2,000 maps this fallback never triggered. The seed is
stored with each high score, and "Retry map" replays it exactly.

## Rendering

Rendering uses no sprites or textures. Shapes come from `Core/Visual/ShapeLibrary` as vector outlines.
`NeonMeshBuilder` turns them into vertex-colored meshes with a bright core strip and a soft glow strip, drawn with a
custom additive shader. Meshes are cached per shape, color and size. Enemies, towers and projectiles are pooled
GameObjects. Effects use three shared `ParticleSystem`s with `Emit`, so there are no per-effect allocations.
The UI is a small retained-mode toolkit (`UIKit.cs`) of TextMesh labels and generated panels, drawn by a
pixel-space UI camera. Input goes to UI elements first, then to the battlefield.

## Audio

Everything is synthesized. `MusicSynth` is a streaming, allocation-free synthwave generator: pads, filtered bass,
arpeggios with delay, lead and drums, moving through Intro, Build, Groove, Breakdown and Peak sections with six
chord progressions and key changes, so the music doesn't loop audibly. `SfxSynth` pre-renders one clip per
sound. `AudioManager` throttles repeated sounds, caps voices, and applies separate music and SFX volume and mute settings.

## Save file

`persistentDataPath/technomancer_save.dat` holds `TTDSAVE <version> <fnv1a> <length>` followed by JSON. Writes go to a
temp file and are then swapped in, with the previous file kept as a backup. A corrupt main file is set aside as
`.corrupt` and the backup is loaded. If both are bad, the game starts fresh and keeps the corrupt copy. Values are
range-checked when loaded.
