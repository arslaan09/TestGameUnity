# Standing Wave

A 3D arena roguelite where the floor is a real-time wave simulation. You are the **Tuner**: stomp, chime and dash to send ripples across a glowing crystal lattice. Ripples bounce off walls, bend around pillars and add together where they meet, so you launch, surf and shatter the **Dissonants** by aiming interference instead of bullets, and every impact plays a note of a procedural soundtrack.

Meshes, shaders, UI, particles and **all audio** are generated in code; there are no imported character, environment, audio or font assets.

## Visual direction
Grounded cinematic sci-fi: an industrial resonance-containment chamber, a practical field suit, and restrained energy effects. The default palette is deep steel `#10171D`, deck `#1B262D`, alloy `#3B474F`, ceramic `#C9D1D4`, amber `#E9AA5C`, and signal teal `#74D4D0`. Cool haze and soft overhead light balance the amber warning lamps. All visible colors and materials are generated procedurally; the look is intentionally stylized rather than photorealistic.

## Play
Runs are about 12-15 minutes: ten Movements, one boss (The Discord), a tuning pick between Movements, instant restart, and a Daily Seed. Spend Shards in the Studio on palettes, starting tunings and Dissonance heat.

Controls: see [CONTROLS.md](CONTROLS.md).

## Build and test
Unity 6000.6.11f1 (Unity 6.6), URP. Open the project in the Editor, or from the command line (Unity CLI):

```bash
tools/compile.sh          # recompile in the open Editor, show console state
tools/test.sh editor      # EditMode tests (21)
tools/test.sh playmode    # PlayMode smoke tests (boot, clear Movement 1 with a scripted bot)
unity command script eval 'StandingWave.EditorTools.ProjectSetup.Run();' --project-path .   # regenerate scenes/materials
unity command script eval 'StandingWave.EditorTools.ReleaseBuild.BuildMac();' --project-path .
```

## Layout
`Assets/_Game/{Scripts,Shaders,Resources,Scenes,Settings,Tests,Editor}`; assemblies Core, Gameplay, Audio, UI, Editor, Tests.EditMode, Tests.PlayMode. Design notes and tuning values: [DEV_LOG.md](DEV_LOG.md).

## Status
Version 0.1.0. See [CHANGELOG.md](CHANGELOG.md) for what is and is not done.
