# Thermostat native API evidence (2026-10-17)

Read-only reflection/IL inspection of installed `OxygenNotIncluded_Data/Managed/Assembly-CSharp.dll`.
SHA256: `A58E04D0FFDF89B86FB28B71AD900625B3B539DB30D67F8C6269F73A9F5AE599`.
Inspection helper: `C:/Users/Administrator/.codex/visualizations/2026/10/15/01a14033-1c5c-7003-864c-074fb5f167a9/transport-research-inspect.ps1` (`metadata`, `il`).
This is API/IL evidence, not a game acceptance result. No game was launched or installed.

## Public native signatures

```csharp
// Static factories, same flow object for normal/radiant/insulated native pipes of a medium.
ConduitFlow Conduit.GetFlowManager(ConduitType type);
IUtilityNetworkMgr Conduit.GetNetworkManager(ConduitType type);

void ConduitFlow.AddConduitUpdater(Action<float> callback,
    ConduitFlowPriority priority = ConduitFlowPriority.Default);
void ConduitFlow.RemoveConduitUpdater(Action<float> callback);
bool ConduitFlow.HasConduit(int cell);
ConduitFlow.ConduitContents ConduitFlow.GetContents(int cell);
void ConduitFlow.SetContents(int cell, ConduitFlow.ConduitContents contents);
float ConduitFlow.AddElement(int cell, SimHashes element, float mass,
    float temperature, byte disease_idx, int disease_count);
ConduitFlow.ConduitContents ConduitFlow.RemoveElement(int cell, float delta);
// MaxMass is a public float field; do not hard-code the native capacities.

public FlowUtilityNetwork.NetworkItem(ConduitType conduitType,
    Endpoint endpointType, int cell, UnityEngine.GameObject parent);
void IUtilityNetworkMgr.AddToNetworks(int cell, object item, bool is_endpoint);
void IUtilityNetworkMgr.RemoveFromNetworks(int cell, object item, bool is_endpoint);
object IUtilityNetworkMgr.GetEndpoint(int cell);

int Building.GetUtilityInputCell();
int Building.GetUtilityOutputCell();
CellOffset Building.GetRotatedOffset(CellOffset offset);

bool Operational.IsOperational { get; }
bool Operational.IsFunctional { get; }
bool Operational.IsActive { get; }
void Operational.SetActive(bool value, bool force_ignore = false);
float EnergyConsumer.BaseWattageRating { get; set; }

string GameUtil.GetTemperatureUnitSuffix();
float GameUtil.GetConvertedTemperature(float kelvin, bool roundOutput = false);
float GameUtil.GetTemperatureConvertedFromKelvin(float kelvin,
    GameUtil.TemperatureUnit targetUnit);
float GameUtil.GetTemperatureConvertedToKelvin(float displayedTemperature);
float GameUtil.GetTemperatureConvertedToKelvin(float displayedTemperature,
    GameUtil.TemperatureUnit fromUnit);
```

`Element.lowTemp`, `highTemp`, `state`, `lowTempTransitionTarget`, `highTempTransitionTarget` are public fields. Public `IsLiquid`/`IsGas` mask `state & 3`; extra flags are possible. Do not compare the full `state` directly with `Element.State.Liquid`/`Gas`.

## Registration, wall placement, and rotation

Installed `LiquidConduitBridgeConfig.CreateBuildingDef` / gas counterpart use:

- `BuildLocationRule.Conduit` (8).
- `ObjectLayer.LiquidConduitConnection` (19) or `GasConduitConnection` (15), separate from tile and pipe layers.
- `Floodable = false`, `Entombable = false`, `Overheatable = false`.
- `PermittedRotations.R360` (2).
- Ignore `RequiresFoundation` in `ConfigureBuildingTemplate`.

For a 2x1 footprint, `BuildingDef.GenerateOffsets(2,1)` gives `(0,0)` and `(1,0)`. Put the input/output offsets on these cells. `Building.GetUtilityInputCell` rotates the configured offset via `GetRotatedOffset` and offsets from `GetBottomLeftCell`; use the native utility-cell getters instead of adding world x/y manually. Native bridge ports are 3x1 with offsets `(-1,0)` and `(1,0)`, so copying their offsets into 2x1 is wrong.

`BuildingConduitEndpoints` is the native registration component. Its public `AddEndpoint()` first calls public `RemoveEndPoint()`, creates input `NetworkItem(type, Endpoint.Sink, cell, gameObject)` and output `NetworkItem(type, Endpoint.Source, cell, gameObject)`, then registers each with `AddToNetworks(...,true)`. Its `OnSpawn` calls `AddEndpoint`; its `OnCleanUp` removes endpoints before base cleanup. `BuildingLoader.CreateBuildingComplete` IL 00E6-00FD automatically adds this component whenever either conduit type is nonzero (resolved generic call `AddComponent<BuildingConduitEndpoints>` at 00F7). Do not add duplicate custom native registrations. Native bridge `DoPostConfigureComplete` removes `RequireInputs`, `ConduitConsumer`, `ConduitDispenser`; it retains its native endpoints.

The same building loader automatically creates `EnergyConsumer` for power input, `ConduitConsumer` for gas/liquid input, `RequireInputs` for power or gas/liquid input, and `RequireOutputs` for nonzero output type. A custom direct-flow thermostat must remove competing storage consumers and either configure or remove native pipe-only requirement components, especially when custom high pipes can satisfy its ports. Preserve the power consumer and operational state.

`BuildingLoader.CreateBuildingComplete` performs `Util.PreInit` before `DoPostConfigureComplete`. More precise inspection shows that `Util.PreInit` sets `KMonoBehaviour.isPoolPreInit=true`; `InitializeComponent` invokes `MyAttributes.OnAwake` but skips `OnPrefabInit` in this mode. Do not treat PreInit as completed runtime prefab initialization. Set definition wattage before creation and runtime overrides after EnergyConsumer's own OnPrefabInit has run.

`KMonoBehaviour.OnDestroy` does invoke virtual `OnCleanUp` without checking `isSpawned` (unless exiting or changing scene). Removing `BuildingConduitEndpoints` with `DestroyImmediate` in `DoPostConfigureComplete` therefore can call its cleanup, but is safe for that component: both item fields remain null until `OnSpawn`, and `RemoveEndPoint` null-checks them before reaching Game/network access. This is the supported point to remove default BCE when the custom component owns registrations. Native bridge itself uses the same immediate-removal pattern for its default consumer components.

`UtilityNetworkManager<TNetwork,TItem>` has exactly one endpoint entry per cell per manager. In `AddToNetworks` IL 0009-0060, an existing endpoint logs a warning, destroys it if it is a `KMonoBehaviour`, then overwrites the dictionary entry. `RemoveFromNetworks` IL 0018-0024 removes the dictionary entry by cell without checking that the supplied object is the current owner. Keep registration ownership explicit; guard removals with `ReferenceEquals(manager.GetEndpoint(cell), ownedItem)`. Never register both `BuildingConduitEndpoints` and another native endpoint for the same cell. High/native changes need distinct ownership tracking and removal only from the manager that actually owns the endpoint.

Source/sink registration is what supplies native direction information. Merely calling `AddElement`/`RemoveElement` does not establish the direction graph. Never call native `AddLink(input,output)` for the thermostat: it is a controlled transfer across two separate ends, not an ordinary bidirectional conduit connection.

## Flow, blockage, temperature, and germs

`ConduitBridge.OnSpawn` uses `AddConduitUpdater(ConduitUpdate, Default)`; cleanup unregisters the same target/method delegate. Installed priorities: `First=-100`, `Default=0`, `Dispense=50`, `LastPostUpdate=100`.

`ConduitFlow.Sim200ms` accumulates until 1 second, completes native flow work and `SOAInfo.EndFrame`, then invokes conduit updater callbacks with `dt=1`. Callback naming must not be mistaken for a 200ms transfer rate.

Native bridge transfer order (`ConduitUpdate` IL 0097-00D0): call outlet `AddElement`, then remove only its returned accepted mass from inlet. Missing outlet, incompatible element, full outlet, invalid state/target, or unavailable required power must not mutate the inlet. `AddElement` caps accepted mass to `MaxMass - output.mass`, rejects incompatible nonempty element, mixes temperatures by mass, and merges disease using native disease-info rules.

Two pitfalls for strict preservation:

1. Native bridge germ rounding is not exactly conservative on partial transfers. Bridge sends `floor(moved/originalMass * originalGerms)` to `AddElement`, while `RemoveElement` preserves `floor(remainingMass/originalMass * originalGerms)` in the inlet. These can sum to one less than the original count. To preserve germs exactly, precompute accepted mass, then transfer `originalGerms - floor(remainingMass/originalMass * originalGerms)`, matching the installed `RemoveElement` arithmetic. `AddElement` must receive the exact precomputed accepted mass so it does not apply a second proportional floor; otherwise reconcile snapshots with `SetContents`.
2. If an outlet already contains the same element at a different temperature, native `AddElement(target)` leaves a weighted outlet temperature. Decide explicitly whether the design accepts ordinary mixing or only accepts an empty / already-target outlet. Do not silently recondition the preexisting outlet packet without accounting for that operation.

For stability, validate the actual inlet element/medium and a finite positive Kelvin target within the element's configured stable temperature interval, with a small explicit boundary margin if desired. Reject equality at a transition threshold conservatively. `lowTemp`/`highTemp` are element data, not a universal water temperature rule. Native pipe state-damage code also contains a 10%-capacity mass condition; that exemption is not a reason to allow this thermostat to force unstable targets. Keep the element hash unchanged and block with a status instead of converting it.

## Power and lifecycle

`EnergyConsumer.OnPrefabInit` initializes `BaseWattageRating` from `Building.Def.EnergyConsumptionWhenActive`. Set a configurable override after initialization (e.g. spawn), or set the definition's default before prefab initialization. `get_WattsUsed` is exactly `operational.IsActive ? BaseWattageRating : 0`. `get_WattsNeededWhenActive` falls back to `BuildingDef.EnergyConsumptionWhenActive` when the override is <=0; use `Operational.SetActive(false)` for idle zero draw instead of treating zero wattage as the inactive switch.

Gate temperature-changing transfer on `Operational.IsOperational`, and set active only when accepted positive mass is actually changed in temperature. Empty input, blocked output, invalid target, exact-target pass-through, and absent power should leave `IsActive=false`. `Operational.UpdateOperational` automatically calls `SetActive(false)` when any operational flag becomes false. SetActive itself does not enforce operational permission.

The final requested policy is no transfer without power, including an already-target packet. Use a blanket `Operational.IsOperational` gate before all transfer paths. `IsFunctional` alone is insufficient: it only evaluates Functional flags. `IsOperational` evaluates all flags. Confirmed native flag types are `EnergyConsumer.PoweredFlag = new Operational.Flag("powered", Requirement)`, `LogicOperationalController.LogicOperationalFlag = new Operational.Flag("LogicOperational", Requirement)`, and `BuildingEnabledButton.EnabledFlag = new Operational.Flag("building_enabled", Functional)`.

EnergyConsumer independently maintains its power flag; removing RequireInputs does not remove power gating. Its OnPrefabInit sets IsPowered=false. Its IsPowered setter calls `operational.SetFlag(PoweredFlag,value)`. Its EnergySim200ms sets IsPowered=false when disconnected; the circuit manager updates connection status from actual available supply. In CircuitManager.Sim200msLast, even a zero-watt consumer receives Powered only when the circuit has available generator/battery joules; an empty/unpowered circuit is not automatically accepted because requested watts are zero. The native flag update cadence is 200ms, so connection/power transitions have ordinary native scheduling latency.

For native NoWireConnected/NeedPower statuses, retain RequireInputs and call its public `SetRequirements(true,false)` after removing ConduitConsumer; that keeps power status checks and disables native pipe requirements, while custom connection flags own native/high port compatibility. `CheckRequirements` checks IEnergyConsumer.IsConnected/IsPowered independently of ConduitConsumer and null-checks the consumer before all conduit branches. Retain LogicOperationalController and BuildingEnabledButton for automation/manual control.

`GameUtil.GetTemperatureUnitSuffix()` has no arguments and reads `GameUtil.temperatureUnit`: Celsius=0, Fahrenheit=1, otherwise Kelvin. `GetConvertedTemperature(kelvin,false)` reads the same selected-unit field and does not round. `GetTemperatureConvertedToKelvin(displayedTemperature)` reverses the selected-unit conversion. Use these as a matched UI pair; persist the target in Kelvin. Temperature suffix values are localized LocString values from native STRINGS.

Keep active-state accounting aligned with the native 1s transfer callbacks. A separate 200ms reset immediately after a transfer can undercount its power use; a callback-only flag can remain active until the next flow tick, which is the natural charged interval. Unregister delegates and owned endpoints on cleanup before references become unavailable. Guard partial spawn failures and world shutdown.

For no ambient heat exchange by the thermostat, avoid storage/`AirConditioner` heat-transfer logic, make self/exhaust heat zero, and configure the building thermal conductivity appropriately. Native pipe segments under its ports retain their ordinary insulation/radiant behavior; this API inspection does not prove thermal isolation in the running game.

## Barrier intent and serialization

Confirmed `KAnimGraphTileVisualizer._connections` has `[KSerialization.Serialize]`. Its `Refresh` reads manager `GetConnections` and assigns `Connections`, which writes `_connections`; filtering manager reads therefore writes a blocked false bit back into the future save. Its `OnSpawn` sends that saved `Connections` mask to manager `SetConnections` before refreshing the tile. Static registry intent cannot survive a process/load cycle by itself.

Supported native callback attributes are from `System.Runtime.Serialization`, not KSerialization:

```csharp
[System.Runtime.Serialization.OnSerializing] void BeforeSave() { }
[System.Runtime.Serialization.OnSerialized] void AfterSave() { }
[System.Runtime.Serialization.OnDeserialized] void AfterLoad() { }
```

These are zero-argument instance void methods. Native ConduitFlow uses all three; Building uses OnDeserialized. Installed firstpass `KSerialization.SerializationTemplate.SerializeData` invokes callbacks via `MethodBase.Invoke(obj, null)` before field writes and after completion; `DeserializationMapping.Deserialize` also invokes the deserialized callback with null arguments after member reads. Do not use the usual .NET `StreamingContext` parameter signature. Per-object before-save callbacks cannot safely update another object's field whose serialization order is unknown.

An alternative explored during research is device `[Serialize] bool barrierIntentKnown` plus `[Serialize] bool barrierRequested`, with a registry owner callback that synchronously updates both fields every time raw intent changes, including an explicit false. Known=false means legacy/uninitialized; known=true,false is an intentional disconnection and must never be treated as missing data. At registration, saved known intent would be authoritative; unknown data can sample available raw physical/visual connection masks. This alternative requires owner-specific callback removal and intent notifications to all owners on that edge.

Device persistence alone still has an initialization trap: if a pipe spawns after the device, its saved filtered mask calls SetConnections(false), potentially overwriting restored true intent. Avoid a broad global load heuristic. One robust approach is a narrow `KAnimGraphTileVisualizer.Refresh` postfix that restores only the blocked edge's raw requested bit directly into its backing `_connections` field after native display/event work; never call UpdateConnections/Connections setter from that repair. This makes subsequent pipe saves carry raw intent while rendered/physical masks remain filtered. Combined with the persisted device owner fields, pipe-first and device-first reloads converge, and explicit false survives. If choosing scope suppression around native pipe OnSpawn instead, suppress only initialization writes to restored known barriers and keep explicit UpdateConnections/AddConnection edits authoritative; test new construction as well as reload, because blanket OnSpawn suppression can discard new pipe intent.

Required acceptance cases: initially connected then device placement then save/reload/removal restores the edge; explicitly disconnect under the device then save/reload/removal leaves it disconnected; connect/disconnect edits after reload update the serialized bool; both pipe/device spawn orders; missing/replaced endpoints; repeated save/load cycles. All restore paths must still require valid present nodes and ordinary class compatibility before physically reopening an edge.

Final implementation chooses the native pipe's already-serialized `_connections` as the sole persistent owner, avoiding a second device copy of the same edge state. A narrow transpiler wraps only the single `GetConnections` read in `Refresh` with `StoredConnections`: restore requested barrier bits for physical conduits before the native setter stores them. The native setter's design-mask event keeps those requested bits; actual animation still reads filtered `GetVisualizerString`, and all public physical/display manager reads remain filtered. Existing explicit edit tracking remains authoritative. Thus raw pipe masks restore registry intent whichever object spawns first, including saved false. No serialization callbacks or new device fields were introduced. The production wrapper and its actual Harmony wiring are covered by a failure-first regression for unrelated branch edits, explicit disconnect, both spawn orders and removal; full Unity save/load acceptance remains pending.
