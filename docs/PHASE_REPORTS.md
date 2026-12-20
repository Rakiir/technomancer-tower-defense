# Phase completion reports

These reports cover version 1.0.0 development. One limit applies to all of them. The development
environment had no Unity Editor, Android SDK or device, because the network allowlist blocks Unity downloads.
What was verified, and how:

- **Gameplay logic:** 83 NUnit tests on the engine-independent core, run with `dotnet test`. The same
  files form the Unity EditMode test assembly.
- **Unity layer:** compiled with no errors or warnings against the Unity 2021.3 engine-module and 2021.1 editor
  reference assemblies (`Tests/UnityCompileCheck`). This catches API and syntax errors. It does not prove
  runtime behavior, layout or visuals.
- **Maps and balance:** headless tools in `tools/SimLab`.

Not yet verified: running in the Unity Editor (2022.3), producing an APK, how the screens actually look,
how the music sounds, and frame rate on a real device. These are listed as outstanding below. The first
person to open the project in Unity should run through the checklist at the end of this file.

---

## Phase 1: Foundation and architecture

**Summary.** The project is split into an engine-independent simulation (`Technomancer.Core`, with
`noEngineReferences`) and a thin Unity presentation layer (`Technomancer.Game`). The simulation is
fixed-step (1/60 s) and deterministic, and owns a table-driven state machine (MainMenu, Preparing, Playing,
WaveIntermission, Paused, GameOver). Configuration is data (`GameConfig`) wrapped in ScriptableObjects. Object
pools cover enemies, projectiles and their views, and a uniform spatial grid speeds up targeting. The game
is portrait-locked and uses an orthographic camera that fits the field to any aspect ratio and safe area.

**Files.** `Assets/Scripts/Core/**`, `Assets/Scripts/Game/GameManager.cs`, `Bootstrap.cs`, `Config/*`,
`Rendering/CameraController.cs`, the `*.asmdef` files, and `docs/ARCHITECTURE.md`.

**Tests.** `GameFlowTests` (state transitions, run lifecycle, restart, suspend, frame-hitch clamping, valid
default config) and `EnemyTests.EnemiesArePooled` / `TowerCombatTests.ProjectilesArePooledAndCleanedUp`.

**Known issues.** None known.

---

## Phase 2: Visual foundation and UI

**Summary.** The game uses a neon vector renderer: procedural shapes become core and glow meshes drawn with
an additive shader. The palette follows the spec for background, towers, enemies and UI. Effects use pooled
particle systems. A retained-mode UI toolkit (TextMesh labels with the Orbitron and Rajdhani fonts, chamfered
panels, buttons, sliders) drives these screens: Main Menu (animated summoning-circle background), HUD (wave,
lives, credits, speed, pause, tower tray, tower inspector, placement bar; it stays out of the play field),
Pause, Game Over, High Scores, Settings and Confirm.

**Files.** `Assets/Scripts/Game/Rendering/*`, `Assets/Scripts/Game/UI/*`, `Assets/Scripts/Core/Visual/*`,
`Assets/Resources/Shaders/*` and `Assets/Resources/Fonts/*`.

**Tests.** The Unity compile check passes. Visual layout has **not** been seen running.

**Known issues / outstanding.** Layout constants (sizes in reference pixels at 1080 px width) may need small
adjustments after the first look on a device.

---

## Phase 3: Hybrid procedural maps

**Summary.** Six patterns (Serpentine, Zigzag, Spiral, Sweep, Staircase, Loop) go through randomized
orientation and proportions, then modifications (jitter, filleted or spline corners), then validation, then
entrance and exit placement, with a deterministic fallback. Placement rules keep a buffer around the road,
prevent tower overlap, and block the portals. The placement ghost shows valid or invalid feedback. The seed is
stored with each high score, and Retry replays the same map.

**Files.** `Assets/Scripts/Core/Map/*`, `Game/Rendering/RoadController.cs`, `Game/Input/PlacementController.cs`
and `tools/SimLab`.

**Tests.** `MapGenerationTests`: 1,000 seeds valid, deterministic per seed, varied, continuous, validator rejects
self-intersecting, disconnected or cramped roads, smooth traversal, placement rules, and spatial index versus brute force.
`SimLab maps 2000`: **0 fallbacks**, 1.85 attempts on average, 3.8 ms per map, all six patterns appear in
roughly equal numbers (314–348 each), minimum buildable fraction 0.20, minimum of 51 useful tower spots, road
length 24.1–54.3 units. SVG previews of the generated maps were inspected by eye.

**Known issues.** None known.

---

## Phase 4: Enemies

**Summary.** There are four enemy types in ScriptableObjects: Standard, Scout (fast and fragile), Tank (very
high health, from wave 4) and Armored (flat armor plus resistance, from wave 8). Movement is smooth along the
resampled road. Players get 20 lives and lose one per escape, with no regeneration. At zero lives the run
ends and spawning stops. Enemies show idle, move, damage-flash and death visuals.

**Files.** `Core/Combat/Enemy.cs`, `DamageCalculator.cs`, `Core/Config/EnemyDefinition.cs` and
`Game/Rendering/EnemyController.cs`.

**Tests.** All 9 `EnemyTests` pass. They cover speed, distinct roles, exactly one life per escape, game over
stopping spawns, single reward on death, armor behavior, armor pierce and execute, slow, and pooling.

**Known issues.** None known.

---

## Phase 5: Towers

**Summary.** There are six towers matching the relative stats in the spec. Railgun is a slow heavy shot.
Machine Gun fires 7.4 shots per second. Burst fires 3 shots 0.5 s apart with splash, then has a 3 s cooldown.
Thumper is a radial pulse. Laser is a sustained piercing beam with a 7.5 s recharge. Sniper fires 6-shot
bursts 0.5 s apart with a 5 s cooldown. Towers auto-target with First, Last, Strongest, Weakest or Closest,
and re-evaluate targets every 0.15 s instead of every frame. Projectiles use swept collision so they never
tunnel through enemies.

**Files.** `Core/Combat/Tower.cs`, `Targeting.cs`, `Projectile.cs`, `EnemyGrid.cs`, `Core/Config/TowerDefinition.cs`,
`DefaultGameConfig.cs` and `Game/Rendering/TowerController.cs`, `ProjectileController.cs`.

**Tests.** All 16 `TowerCombatTests` pass. They cover fire rates and burst patterns for each tower, area and
pierce damage, range limits, priorities, idle and resume, no tunneling, and pooling.

**Known issues.** None known.

---

## Phase 6: Upgrades

**Summary.** Level 1 is the base tower. At level 2 the player chooses one of two mutually exclusive
specializations, and level 3 enhances that choice. The pairs are Railgun Penetrator/Overcharger, MG
Accelerator/Overpressure, Burst Fragmentation/Concentration, Thumper Resonance/Disruption, Laser
Amplification/Diffraction and Sniper Executioner/Ballistic. The first tap on an upgrade previews its stats and
cost, and the second tap buys it. Effects apply immediately. Each specialization is visible through its emblem,
level pips and head shape. There is no respec. Selling refunds 70% of total investment.

**Files.** `Core/Economy/UpgradeManager.cs`, `Core/Config/TowerDefinition.cs`, `Game/UI/HudScreen.cs` and
`Game/Rendering/TowerController.cs`.

**Tests.** All 6 `UpgradeTests` pass. They cover distinct functional paths, specialization-specific effects,
exclusivity and the level cap, cost and immediate effect, insufficient credits, and the 70% refund.

**Known issues.** None known.

---

## Phase 7: Endless waves and economy

**Summary.** Each wave gets a point budget (Scout 1, Standard 2, Tank 5, Armored 8) of
`9 + 4.5·n + 0.85·n^1.72`, where n is the wave number minus 1. The introduction schedule is waves 1–3
Standard and Scout, Tanks debut at wave 4, and Armored at wave 8. Enemies arrive in groups. There is a 15 s
intermission, a completion reward of `25 + 3·wave`, and an early-start bonus of 1.5 credits per second skipped.
Credits come only from kills, waves and early starts. Every run starts with 180 credits. Difficulty grows
mostly through **quantity**. Health grows as `1 + 0.065·n + 0.002·n²` (×9 at wave 50, while the budget grows
×61). Speed rises slowly to a cap of ×1.35, armor increases every 10 waves, and the composition shifts toward
heavier enemies. Kill rewards taper over time to keep the economy meaningful.

**Files.** `Core/Waves/*`, `Core/Economy/EconomyManager.cs` and `Core/Config/Settings.cs`.

**Tests.** All 10 `WaveEconomyTests` pass, including "quantity grows faster than health".
Balance bot (`SimLab sim`): building nothing loses at wave 3. A mixed strategy that fills the map with
maxed towers reaches waves 74–81. Single-tower strategies are listed in the balance table below.

**Known issues.** Balance comes from a bot. Human playtesting will likely want adjustments, and all values are
in the config assets.

---

## Phase 8: Scoring and records

**Summary.** Points: Standard 20, Scout 10, Tank 100, Armored 50, wave completion 100 × wave, a lives bonus,
and early-start points. All are configurable. The local top 10 records score, wave, kills, lives, duration,
seed, pattern and date. Lifetime statistics track runs, kills (by type), highest wave and score, play time,
towers built (by type) and upgrades. Data is saved to a checksummed file.

**Files.** `Core/Scoring/*`, `Core/Save/*` and `Game/UI/HighScoresScreen.cs`, `GameOverScreen.cs`.

**Tests.** All 11 `ScoreSaveTests` pass. They cover configured values, top-10 sorting and tie-breaks, round
trip, recovery from backup, garbage and truncated files, sanitizing, write failures that never throw, reset
that keeps settings, and file storage.

**Known issues.** None known.

---

## Phase 9: Audio and effects

**Summary.** The soundtrack is an original streaming synthwave generator that moves through Intro, Build,
Groove, Breakdown and Peak sections. It has six chord progressions, key changes, and randomized arrangement,
so it is long and does not repeat. There are 17 synthesized sound effects: one per tower, plus enemy destroyed,
build, upgrade, sell, invalid placement, explosion, escape, wave start, wave clear, game over and UI. Repeated sounds are throttled and
voices are capped to limit clutter. Visual effects cover muzzle flashes, impacts, pulses, beams, deaths,
build and upgrade bursts, escape flashes and wave banners. Music and SFX have separate volume and mute.

**Files.** `Core/Audio/*` and `Game/Audio/AudioManager.cs`, `Game/Rendering/EffectsController.cs`.

**Tests.** All 3 `AudioSynthTests` pass. Every SFX renders without clipping, NaN or silence. The music stays
bounded and changes over time, and rendering music allocates nothing per call.

**Known issues / outstanding.** No one has listened to the audio yet. It is tested numerically only.

---

## Phase 10: Testing, performance and release

**Summary.** Release setup is in place. `ProjectSetup` configures the project on first open: product name
"Technomancer Tower Defense", package `io.github.rakiir.technomancertd`, version 1.0.0 (code 1), portrait only,
IL2CPP ARMv7+ARM64, minimum API level 23, icon, dark launch screen, no internet permission, and analytics and
crash reporting off. `BuildScript` handles menu and command-line APK and AAB builds with optional release signing.
The save file is validated against corruption, and scores and statistics can be reset. The project includes
the GPL-3.0 license, README, CHANGELOG and a CI workflow (tests, compile check, map validation, plus an
optional GameCI Android build).

**Performance notes.** The simulation is allocation-light: pooled entities, a spatial grid, cached meshes,
shared particle systems, and allocation-free music rendering. Map generation takes about 4 ms. A headless
late-game run (wave 80, about 400 enemies per wave, 70+ maxed towers) simulates much faster than real time on
one desktop core.

**Outstanding (needs Unity and a device).**

1. Open in Unity 2022.3 LTS and confirm auto-setup ran (`Assets/Scenes/Main.unity` and the config assets exist).
2. Run EditMode tests in the Test Runner.
3. Play in the editor at 1080×1920, 1080×2400 and 1536×2048 (tablet) and check that no UI overlaps the field.
4. Build the APK and play on a mid-range phone. Check for 60 fps in late waves, touch placement, the back
   button, and that progress survives app switching.
5. Listen to music and SFX levels.
6. Create a release keystore and build a signed AAB.

## Balance snapshot (headless bot)

| Strategy | Average wave reached |
|---|---|
| No towers | 3 |
| Mixed, all towers | 78 (74–81) |
| Railgun only | 78 (71–85) |
| Machine Gun only | 44 (37–51) |
| Burst only | 57.5 (54–61) |
| Thumper only | 51 (49–53) |
| Laser only | 84.5 (78–91) |
| Sniper only | 81.5 (75–88) |

Every tower can carry a run alone well past the point where Tanks and Armored are common. Machine Gun and
Thumper are cheaper early-game and support towers, and fall off sooner when used alone. The mixed bot spreads
credits across weaker towers, so it scores below the best single-tower bots. A human player who mixes towers
deliberately should do better. Late-game balance between towers is the first thing to revisit after playtesting.
