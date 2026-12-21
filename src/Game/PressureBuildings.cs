using TUNING;
using UnityEngine;

namespace Baiye.PressureFlow
{
    /// <summary>Reuse native component recipes, while owning a fresh definition for every prefab.</summary>
    public abstract class PressureBuildingConfig : IBuildingConfig
    {
        protected abstract bool Gas { get; }
        protected abstract PressureKind Kind { get; }
        public PressureSpec Spec => PressureCatalog.Get(Gas, Kind);
        IBuildingConfig NativeConfig()
        {
            switch (Kind)
            {
                case PressureKind.Pump: return Gas ? (IBuildingConfig)new GasPumpConfig() : new LiquidPumpConfig();
                case PressureKind.Pipe: return Gas ? (IBuildingConfig)new GasConduitConfig() : new LiquidConduitConfig();
                case PressureKind.Bridge: return Gas ? (IBuildingConfig)new GasConduitBridgeConfig() : new LiquidConduitBridgeConfig();
                case PressureKind.Valve: return Gas ? (IBuildingConfig)new GasValveConfig() : new LiquidValveConfig();
                case PressureKind.Shutoff: return Gas ? (IBuildingConfig)new GasLogicValveConfig() : new LiquidLogicValveConfig();
                case PressureKind.Vent: return Gas ? (IBuildingConfig)new GasVentConfig() : new LiquidVentConfig();
                default: return null;
            }
        }
        public override BuildingDef CreateBuildingDef()
        {
            var spec = Spec;
            var native = NativeConfig();
            var def = native != null ? native.CreateBuildingDef() : BuildingTemplates.CreateBuildingDef(spec.Id,2,1,spec.Anim,30,10f,new[]{50f},MATERIALS.REFINED_METALS,1600f,BuildLocationRule.Anywhere,BUILDINGS.DECOR.NONE,NOISE_POLLUTION.NONE);
            ConfigureDefinition(def,spec);
            def.AnimFiles = new[]{Assets.GetAnim(spec.Anim)};
            def.GenerateOffsets(spec.Width,spec.Height);
            return def;
        }
        public static void ConfigureDefinition(BuildingDef def, PressureSpec spec)
        {
            bool gas = spec.Gas;
            var type = gas ? ConduitType.Gas : ConduitType.Liquid;
            def.PrefabID = spec.Id;
            def.WidthInCells = spec.Width; def.HeightInCells = spec.Height;
            def.Mass = new[]{spec.ConstructionMass};
            def.MassForTemperatureModification = spec.ConstructionMass;
            def.MaterialCategory = spec.Kind == PressureKind.Pipe ? MATERIALS.ANY_BUILDABLE : spec.Kind == PressureKind.Vent ? MATERIALS.ALL_METALS : MATERIALS.REFINED_METALS;
            def.ThermalConductivity = 1f;
            def.ViewMode = gas ? OverlayModes.GasConduits.ID : OverlayModes.LiquidConduits.ID;
            def.AudioCategory = "Metal";
            bool signal=spec.Kind==PressureKind.Pump||spec.Kind==PressureKind.Shutoff||spec.Kind==PressureKind.Vent||spec.Kind==PressureKind.Thermostat;
            def.LogicInputPorts=signal?LogicOperationalController.CreateSingleInputPortList(new CellOffset(0,0)):null;
            def.LogicOutputPorts=null;
            // Native configs registered their original IDs before PrefabID changed.
            // Register both the completed and UnderConstruction tags for our own ID.
            var overlay = gas ? OverlayScreen.GasVentIDs : OverlayScreen.LiquidVentIDs;
            GeneratedBuildings.RegisterWithOverlay(overlay, spec.Id);
            if (spec.Kind == PressureKind.Pipe)
            {
                def.ObjectLayer = gas ? ObjectLayer.GasConduit : ObjectLayer.LiquidConduit;
                def.TileLayer = gas ? ObjectLayer.GasConduitTile : ObjectLayer.LiquidConduitTile;
                def.ReplacementLayer = gas ? ObjectLayer.ReplacementGasConduit : ObjectLayer.ReplacementLiquidConduit;
                def.Upgradeable = false;
            }
            if (spec.Kind == PressureKind.Pump)
            {
                def.UtilityOutputOffset = new CellOffset(0,1); def.PowerInputOffset = new CellOffset(0,0);
                def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0,0));
                def.EnergyConsumptionWhenActive = 240f;
            }
            if (spec.Kind == PressureKind.Valve || spec.Kind == PressureKind.Shutoff)
            {
                def.UtilityInputOffset = new CellOffset(0,0); def.UtilityOutputOffset = new CellOffset(1,0);
                def.PermittedRotations = PermittedRotations.R360;
                if (spec.Kind == PressureKind.Shutoff)
                {
                    def.PowerInputOffset = new CellOffset(1,0);
                    def.LogicInputPorts = LogicOperationalController.CreateSingleInputPortList(new CellOffset(0,0));
                }
            }
            if (spec.Kind == PressureKind.Thermostat)
            {
                def.ObjectLayer=gas?ObjectLayer.GasConduitConnection:ObjectLayer.LiquidConduitConnection;
                def.BuildLocationRule=BuildLocationRule.Conduit;def.SceneLayer=Grid.SceneLayer.Front;
                def.UtilityInputOffset=new CellOffset(0,0);def.UtilityOutputOffset=new CellOffset(1,0);
                def.InputConduitType=type;def.OutputConduitType=type;def.PermittedRotations=PermittedRotations.R360;
                def.Floodable=false;def.Entombable=false;def.Overheatable=false;def.RequiresPowerInput=true;
                def.PowerInputOffset=new CellOffset(0,0);def.EnergyConsumptionWhenActive=gas?PressureOptions.GasThermostatPower:PressureOptions.LiquidThermostatPower;
                def.SelfHeatKilowattsWhenActive=0;def.ExhaustKilowattsWhenActive=0;def.ThermalConductivity=0;
                def.LogicInputPorts=LogicOperationalController.CreateSingleInputPortList(new CellOffset(0,0));
            }
            if (spec.Kind == PressureKind.Adapter)
            {
                def.ObjectLayer = gas ? ObjectLayer.GasConduitConnection : ObjectLayer.LiquidConduitConnection;
                def.SceneLayer = Grid.SceneLayer.Front;
                def.InputConduitType = ConduitType.None; def.OutputConduitType = ConduitType.None;
                def.UtilityInputOffset = new CellOffset(0,0); def.UtilityOutputOffset = new CellOffset(1,0);
                def.Floodable = false; def.Entombable = false; def.Overheatable = false;
                def.PermittedRotations = PermittedRotations.R360; def.RequiresPowerInput = false;
            }
        }
        public override void ConfigureBuildingTemplate(GameObject go, Tag prefab_tag)
        {
            NativeConfig()?.ConfigureBuildingTemplate(go,prefab_tag);
            if (Kind == PressureKind.Adapter || Kind == PressureKind.Thermostat) BuildingConfigManager.Instance.IgnoreDefaultKComponent(typeof(RequiresFoundation),prefab_tag);
        }
        public override void DoPostConfigurePreview(BuildingDef def, GameObject go)
        {
            NativeConfig()?.DoPostConfigurePreview(def,go); AddPreview(go);
        }
        void AddPreview(GameObject go) {if(Kind==PressureKind.Pipe)go.AddOrGet<PressurePipePreview>().Gas=Gas;else if(Kind==PressureKind.Adapter)go.AddOrGet<PressureAdapterPorts>().Gas=Gas;}
        public override void DoPostConfigureUnderConstruction(GameObject go) { NativeConfig()?.DoPostConfigureUnderConstruction(go); AddPreview(go); }
        public override void DoPostConfigureComplete(GameObject go)
        {
            NativeConfig()?.DoPostConfigureComplete(go);
            if(Kind==PressureKind.Adapter)
            {
                Remove<BuildingConduitEndpoints>(go);Remove<ConduitConsumer>(go);Remove<ConduitDispenser>(go);Remove<RequireInputs>(go);Remove<RequireOutputs>(go);
                go.AddOrGet<PressureAdapter>().Gas=Gas;go.AddOrGet<PressureAdapterPorts>().Gas=Gas;return;
            }
            if (Kind==PressureKind.Thermostat)
            {
                Remove<BuildingConduitEndpoints>(go);Remove<ConduitConsumer>(go);Remove<ConduitDispenser>(go);Remove<RequireOutputs>(go);
                go.GetComponent<RequireInputs>()?.SetRequirements(true,false);
                go.AddOrGet<CopyBuildingSettings>();
                var thermostat=go.AddOrGet<PressureThermostat>();thermostat.Gas=Gas;return;
            }
            var marker = go.AddOrGet<PressureBuilding>(); marker.Gas = Gas; marker.Kind = Kind;
            if (Kind == PressureKind.Pump) { var control = go.AddOrGet<PressurePump>(); control.Gas = Gas; }
            if (Kind == PressureKind.Valve || Kind == PressureKind.Shutoff)
            {
                var valve = go.GetComponent<ValveBase>();
                valve.maxFlow = PressureRules.Capacity(Gas,true); valve.CurrentFlow = valve.maxFlow;
                go.AddOrGet<PressureValveControl>();
            }
        }
        static void Remove<T>(GameObject go) where T:UnityEngine.Component {var component=go.GetComponent<T>();if(!ReferenceEquals(component,null))Object.DestroyImmediate(component);}
    }
    public sealed class PressureLiquidThermostatConfig:PressureBuildingConfig {protected override bool Gas=>false;protected override PressureKind Kind=>PressureKind.Thermostat;}
    public sealed class PressureGasThermostatConfig:PressureBuildingConfig {protected override bool Gas=>true;protected override PressureKind Kind=>PressureKind.Thermostat;}
    public sealed class PressureLiquidPumpConfig : PressureBuildingConfig { protected override bool Gas=>false; protected override PressureKind Kind=>PressureKind.Pump; }
    public sealed class PressureGasPumpConfig : PressureBuildingConfig { protected override bool Gas=>true; protected override PressureKind Kind=>PressureKind.Pump; }
    public sealed class PressureLiquidPipeConfig : PressureBuildingConfig { protected override bool Gas=>false; protected override PressureKind Kind=>PressureKind.Pipe; }
    public sealed class PressureGasPipeConfig : PressureBuildingConfig { protected override bool Gas=>true; protected override PressureKind Kind=>PressureKind.Pipe; }
    public sealed class PressureLiquidBridgeConfig : PressureBuildingConfig { protected override bool Gas=>false; protected override PressureKind Kind=>PressureKind.Bridge; }
    public sealed class PressureGasBridgeConfig : PressureBuildingConfig { protected override bool Gas=>true; protected override PressureKind Kind=>PressureKind.Bridge; }
    public sealed class PressureLiquidValveConfig : PressureBuildingConfig { protected override bool Gas=>false; protected override PressureKind Kind=>PressureKind.Valve; }
    public sealed class PressureGasValveConfig : PressureBuildingConfig { protected override bool Gas=>true; protected override PressureKind Kind=>PressureKind.Valve; }
    public sealed class PressureLiquidShutoffConfig : PressureBuildingConfig { protected override bool Gas=>false; protected override PressureKind Kind=>PressureKind.Shutoff; }
    public sealed class PressureGasShutoffConfig : PressureBuildingConfig { protected override bool Gas=>true; protected override PressureKind Kind=>PressureKind.Shutoff; }
    public sealed class PressureLiquidAdapterConfig : PressureBuildingConfig { protected override bool Gas=>false; protected override PressureKind Kind=>PressureKind.Adapter; }
    public sealed class PressureGasAdapterConfig : PressureBuildingConfig { protected override bool Gas=>true; protected override PressureKind Kind=>PressureKind.Adapter; }
    public sealed class PressureLiquidVentConfig : PressureBuildingConfig { protected override bool Gas=>false; protected override PressureKind Kind=>PressureKind.Vent; }
    public sealed class PressureGasVentConfig : PressureBuildingConfig { protected override bool Gas=>true; protected override PressureKind Kind=>PressureKind.Vent; }
}
