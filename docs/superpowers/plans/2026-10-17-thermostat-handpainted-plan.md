# Thermostats and hand-painted buildings Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Deliver16 native-style buildings including two wall-embedded, state-preserving gas/liquid thermostats with isolated flow and revised original art.
**Architecture:** Native graph/flow/power/UI remain owners. Cache local directed-device barrier edges; thermostat transport changes only accepted output packets and uses native mixing/disease operations. Artwork is pre-baked into bounded KAnim atlases.
**Tech Stack:** Existing C#/Harmony/PLib/netstandard2.1, local .NET8 test host, Python/Pillow+existing Kanimal. No install/download/runtime dependency additions.
**Spec:** ../specs/2026-10-17-thermostat-handpainted-design.md

## Global Constraints
- Stable existing IDs; append Thermostat enum at7,16 catalog entries; do not rename14 saved identities.
- Thermostats2×1, liquid480W/gas240W default configurable0–10000W; target298.15K default; allowed1–10000K, safe phase margin1K. Same-class pipe ends only.
- No direct upstream temperature edit, no ambient heat injection/storage, no phase conversion, no transport without power/automation. Matching temp passes without active power demand.
- Original hand-painted appearance; medium silhouettes retained. No new per-frame effects; native art clips preserved.
- Work only in this repository on feature/pressure-flow. No game/Steam/sibling/install/publication changes.

## Review Focus
1. Adjacent endpoint pipes must not bypass thermostat or existing two-cell valves, and removal must restore original intended edge without opening a formerly disconnected edge.
2. Normal/high endpoint identity may change after construction/load; native source/sink classification must update without endless rebuilds or class bridging.
3. Output old-temperature contents, mismatched elements, partially full destinations and one-germ splits preserve mass/state and do not rewrite upstream or old output temperature.
4. Disabled, no-power, passthrough, blocked and invalid target states must consistently update native active demand; saved/copy values and temperature units remain valid.
5. Art direction, actual compiled UV/bounds/seams/clip names and wall-layer placement are different validation layers; screenshots/concepts are not runtime proof.

## Task1: Rules and local graph barriers
**Files:** src/Core/ThermostatRules.cs; src/Game/PressureRegistry.cs; tests/Regression/Program.cs; tests/TransportNative/Program.cs.
**Interfaces:** ThermostatRules.ClampTarget(float kelvin), ClampWatts(float value,float fallback), TargetAllowed(float target,float low,float high), NeedsConditioning(float actual,float target); Registry.RegisterBarrier(type,a,b),UnregisterBarrier(...),TransferConditioned(flow,source,dest,requested,target).
- [x] RED rules:finite sanitation,298.15default,1/10000limits,1K phase margin,both heating/cooling and tolerance; barrier exact pair/both directions/all orientations, original mask restoration, no unrelated pair opened.
- [x] Implement smallest cached barrier+accepted packet helper. RED conditioned actual native packets:1000germs/partialcapacity/zeroaccept/wrongelement/oldoutputtemp, preserved source temp and exact final target.
- [x] GREEN pure/native transport tests; record scope and commit.

## Task2: Thermostat lifecycle and native building/UI/power
**Files:** src/Game/PressureThermostat.cs; PressureBuildings.cs; PressureComponents.cs; PressureDevices.cs; PressureOptions.cs; PressureStrings.cs; src/Core/PressureCatalog.cs; tests/Native/BuildingContracts.cs.
**Consumes:** Task1 rules/registry plus native API research.
- [ ] RED16uniqueconfigs, thermostat size/rotations/embeddinglayer/noheat/thermal0, serialized target, native unit control, power defaults, ordinary/high ownership gate.
- [ ] Implement component lifecycle, cached updater/endpoint objects, native Operational/EnergyConsumer and state-change status; copy/save/disable cleanup. Preserve phase by current element boundaries; only same-class endpoints work.
- [ ] Integrate source/sink rebuild changes and graph barriers for directional two-cell devices; no per-tick topology rebuild/reflection/settings reads.
- [ ] GREEN build and all core/native suites; commit.

## Task3: Hand-painted art direction and16compiled assets
**Files:** tools/build-assets.py; verify-assets.py; art/**; anim/**; docs/art-preview.png; pipe-connections-preview.png; docs/art-assets.md; DESIGN.md.
**Consumes:** fixed names/footprints/clips from spec; independent of C# implementation.
- [ ] Author concrete style prototype and inspect it at full and game-size scale. Change outlines/material/volume/assembly; medium silhouettes and HP/LP labels remain clear. Concept images explicitly labeled if used.
- [ ] Generate two embedded thermostat assets and revise all14 existing recipes. Preserve separate moving pump part and native aliases; no whole-body fidgeting.
- [ ] Compile16assets; verify real ANIM/BILD,UV/alpha/frames/bounds,medium silhouette,seams,all16connected states,thermostat direction/status clips; inspect actual decoded frames.
- [ ] Record source/atlas footprint budgets and commit.

## Task4: Integration, review and0.2.0candidate
**Files:** README.md; CHANGELOG.md; docs/verification.md; docs/playtest.md; docs/review.md; tools/package.ps1; mod_info.yaml.
- [ ] Final all-suite and compiled-art checks; benchmark barrier hot path if changed, allocations separated from real FPS.
- [ ] Fresh independent whole-branch review, address material findings failure-first, document game-only limits.
- [ ] Package16assettriplets plus allowlist user docs/DLLs/metadata/PLib license, verify hashes and finalDLL equality, retain0.1.1ZIP. Commit and show real preview+candidate links.
