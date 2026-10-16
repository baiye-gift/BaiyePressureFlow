# Pressure Flow Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [x]`) syntax for tracking.

**Goal:** Build and package the independent compact pressure-flow transport mod described in the approved conversation.

**Architecture:** Keep the native flow simulation and utility graph, add cached per-cell high-pressure identities and explicit adapter-authorized cross-class edges, and scope capacity/connection/save patches to those identities. Native pumps, valves, vents, energy and UI own their established behavior; original artwork and event-driven cached visuals provide a distinct identity.

**Tech Stack:** C# netstandard2.1, installed game assemblies/Harmony, existing PLib, local .NET8.0.425 SDK for tests, bundled Python/Pillow and existing Kanimal compiler for original assets. No downloaded runtime dependencies.

**Spec:** ../specs/2026-10-16-pressure-flow-design.md; visual context in ../../../DESIGN.md.

## Global Constraints

- New repository only: D:\缺氧mod开发\BaiyePressureFlow; no changes to sibling mods, game binaries, workshop files, enabled lists, install state or public services.
- Fourteen building definitions; pumps1x2, setpoint1–20x, liquid10–200kg/s and gas0.5–10kg/s, high pipes200kg/20kg per cell.
- Default setpoint1x=240W and20x=1200W; two configurable maximum power multipliers default5, finite range1–20; use setpoint rather than measured flow.
- Same-medium pipes share the original construction layer, cannot overlap or directly join across classes; adapter is the sole conditional cross-class connection.
- Preserve mass/temperature/germs, vanilla capacities and native update/threading. Do not temporarily mutate shared MaxMass or install a second bespoke flow solver.
- Native UI/fonts, original graphite/ochre/coral cartoon industrial artwork; no per-cell Canvas, Update, particles, new font or network dependency.
- Offline/native managed tests and artwork previews are distinct from game acceptance. User authorization covers completing this plan and development continuously.

## Review Focus

1. Large saved packets loaded before buildings register must not be truncated to vanilla capacity; add native deserialization test in Task2.
2. Destination capacity must be used at adapter edges in both orientations, including full and unlike-element destinations; add native transfer tests in Task2/5.
3. Physical connection masks and utility graph must agree after removal/replacement and two adjacent adapter objects; add topology/lifecycle tests in Task2/5.
4. Rounding must not delete germs repeatedly when a high packet is split into small packets; add native and hand-calculated conservation tests in Task2/5.
5. Setpoint edits/copy/load and global balance configuration must update native energy demand while output supply changes do not; add pump contracts in Task3/5.

## Task1: Independent repository and pure rules

**Files:** PressureFlow.csproj; src/Core/PressureRules.cs; tests/Regression/{Regression.csproj,Program.cs}; tools/{build.ps1,test.ps1}; mod.yaml; mod_info.yaml; .gitignore.

**Interfaces:** `PressureRules.BaseMass(bool gas)`, `Capacity(bool gas,bool high)`, `PumpRate(bool gas,float multiplier)`, `Power(float multiplier,float maximumPowerMultiplier)`, `ClampMultiplier(float value)`, `ClampPower(float value)`. All return float, pure/no Unity.

- [x] Write and run failing behavioral tests for1x/20x limits,50% setpoint interpolation, NaN/infinity repair, ordinary/high capacities and throughput. Examples: liquid20x=200kg/s; gas20x=10kg/s; flow10.5x=720W at maximum5x if the public power helper is used continuously; pump stored integer settings normalize separately. Input sanitation explicitly tested.
- [x] Implement finite bounds and pure formulas; run full regression suite. Native building settings use whole multipliers, core formula remains linear.
- [x] Build against real assemblies using existing `.tooling/dotnet8/dotnet.exe`; commit only this new repository's files.

## Task2: Native capacity, graph isolation and adapter lifecycle

**Files:** src/Game/PressureRegistry.cs; src/Game/PressurePatches.cs; tests/Native/{Native.csproj,Program.cs}; docs/native-patch-map.md.

**Consumes:** Task1 pure rules; real `ConduitFlow`, `UtilityNetworkManager`, Harmony and native packet structure.
**Produces:** namespace `Baiye.PressureFlow`; `PressureRegistry.RegisterPipe(ConduitType,int)`, `UnregisterPipe(ConduitType,int)`, `RegisterAdapter(ConduitType,int highCell,int lowCell)`, `UnregisterAdapter(...)`, `IsHigh(ConduitType,int)`, `Capacity(ConduitFlow,int)`, `CanConnect(ConduitType,int,int)`, `Clear()`. Names may be adjusted only with a recorded coordinated interface update.

- [x] Characterize real native callsites and record exact IL matches. Write failing native tests that inject200kg into a marked liquid cell, only10kg into ordinary, and split at a permitted high→low boundary without losing remainder.
- [x] Implement constant-time cell registry and cached adapter edges, lifecycle cleanup, and scoped Harmony patches for native injection, neighbour transfer, fullness, merge, save restoration and phase damage. Preserve originals when no high content is involved.
- [x] Write failing real-graph tests: adjacent mixed classes disconnected, adapter edge connects only its own intended pair, reverse layout follows native direction, removal disconnects, gas/liquid isolated and boundary cells do not wrap rows.
- [x] Filter actual physical connection masks before graph rebuilding and matching visible connections. Use native masks/updater ordering; no per-tick network traversal. Test patch installation/expected match failures before reporting compatibility.
- [x] Run native suite and regression; retain RED/GREEN evidence and commit.

## Task3: Fourteen building definitions, native pump control and options

**Files:** src/Game/{PressureMod.cs,PressureBuildings.cs,PressureComponents.cs,PressurePump.cs,PressureOptions.cs,PressureStrings.cs}; UX-CONTRACT.md; premium-ui.json; tests/Native/BuildingContracts.cs.

**Consumes:** Registry fromTask2 and pure rules; asset names fixed as `baiye_pressure_{liquid,gas}_{pump,pipe,bridge,valve,shutoff,adapter,vent}`.
**Produces:** unique stable prefab IDs `BaiyePressure{Liquid,Gas}{Pump,Pipe,Bridge,Valve,Shutoff,Adapter,Vent}` and event-owned high-pressure markers. Root metadata ID `Baiye.PressureFlow`.

- [x] Write failing behavioral contracts for all prefab registrations, dimensions, isolated native definitions, specific shared layers, rotated adapter endpoints, native components, original packet capacity not modified, side-screen settings and finite power curve.
- [x] Implement configurations and native pumping/energy/automation. Expose native `ISingleSliderControl`/`ISliderControl` interface for integer setpoint, per-building serialization/copy, setpoint-only native wattage updates. Instantiate settings once; no per-tick JSON or power interpolation.
- [x] Register only two PLib power settings. Add Chinese and English copy, real built-in status icons, material-derived thermal behavior, early liquid/gas regulation tech placement and descriptions explaining adapter requirements.
- [x] Registry marker registration/cleanup must happen before required native connection computations; build preview must not pollute completed registry. Bridge/valve/vent ports accept high pipes only; vanilla consumers accept low only.
- [x] Document canonical Unity UI ownership; run build, full regression and native contracts; commit.

## Task4: Original artwork, Kanim and cached visuals

**Files:** art/{palette.json,source/}; tools/{build-assets.py,build-assets.ps1,verify-assets.py}; anim/assets/<fourteen-names>/; src/Game/PressureVisuals.cs; docs/art-preview.png.

**Consumes:** exact Task3 asset names/footprints, DESIGN.md. Native pipe visualizer owns graph masks; changes use cached animation names and local invalidation.

- [x] Create asset validator with initially missing-art failures; generate original separated mechanical components from documented palette at256px/cell.
- [x] Assemble pipe connection masks and building-specific ui/place/off/on/idle clips plus native pump/valve/vent clip names verified from installed native component calls. Adapter has four orientations by native rotation, distinct HP/LP ports and one directional arrow selected from native permitted-flow data.
- [x] Compile using existing trusted Kanimal; validate real ANIM/BILD symbol/frame/UV references, all connection states, bounds and alpha. Keep output atlas sizes bounded, no duplicated atlas per connection mask.
- [x] Generate standalone contact sheet at native footprint and inspect images; correct seams/readability/silhouettes. Runtime artwork has no optional preview tooling dependency.
- [x] Run asset verification, build/native contracts and commit.

## Task5: Integration, conservation and measured overhead

**Files:** tests/Native/TransportScenarios.cs; tests/Regression/Performance.cs; tools/benchmark.ps1; docs/{verification.md,playtest.md,performance.json}.

- [x] Add and run missing failing regressions for multi-source/sink, branch/bridge routing, loop, reversed adapters, packet remainder,1-germ split, partial destination, wrong element, save-before-registration, reconstruction and multi-world cleanup.
- [x] Integrate and fix actual native paths; do not substitute mock transport for native executable checks. Run patched/unpatched differential baseline for normal-only networks.
- [x] Warm baseline and mixed1000/10000-cell fixtures, measure hot-path allocations/time, separate registry lookup and native simulation costs. Confirm no per-cell UI/Update callbacks and no steady-state allocations introduced by own helper paths. Record actual scope rather than FPS claims.
- [x] Run full suites once on final source state; list Unity/native-sim/game acceptance separately with concrete in-game steps. Commit evidence and source.

## Task6: Independent review, repairs and package

**Files:** README.md; CHANGELOG.md; tools/package.ps1; dist/BaiyePressureFlow-0.1.0.zip and.sha256; docs/review.md.

- [x] Dispatch fresh independent read-only review of the whole implementation, plan/spec and test evidence, with special attention to the five Review Focus entries. Fix concrete important findings with failing regression first; retain outcomes.
- [x] Run final release build, regression/native/asset checks and native UI static audit. Record game-only limitations candidly; no install/launch/publication.
- [x] Package only mod DLL, required PLib DLL/license, metadata, animation assets and short user docs. Exclude game DLLs, local paths, test binaries, caches and personal development data. Verify ZIP entries and hashes, output standalone SHA256.
- [x] Commit finished source and give clickable package/design/preview links with concise actual verification results.

## Completion record and implementation path adjustments

Completed 2026-10-16; final source committed with the candidate. Executable transport scenarios live in `tests/TransportNative/Program.cs`, not the proposed Native/TransportScenarios.cs. Benchmark lives in that host plus tools/benchmark.ps1, not pure Regression/Performance.cs; actual native execution is required. Building contracts are in tests/Native/BuildingContracts.cs. Docs record these changes and the exact proof limits. No full Unity save/load, live game compatibility or thermal/FPS acceptance is checked off here; those remain explicitly unexecuted in docs/playtest.md.

Independent review found four P2 issues (preview identity, arrow ordering, valve feedback, on_flow asset); each gained a failing check, repair and passing re-review. Final results: core6, building6, transport21, assets6167. Release has zero errors and two documented framework-reference warnings. Package verified51 entries. Task5's bridge check executes the native transfer helper; full bridge priority/render/UI behavior remains a game acceptance item.
