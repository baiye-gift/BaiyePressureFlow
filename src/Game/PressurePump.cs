using System;
using KSerialization;
using UnityEngine;

namespace Baiye.PressureFlow
{
    [SerializationConfig(MemberSerialization.OptIn)]
    public sealed class PressurePump : KMonoBehaviour, ISingleSliderControl
    {
        [Serialize] float flowMultiplier = 1f;
        public bool Gas;
        ElementConsumer intake;
        EnergyConsumer energy;
        Storage storage;
        public float Multiplier => PressureRules.WholeMultiplier(flowMultiplier);
        public float TargetRate => PressureRules.PumpRate(Gas, Multiplier);
        public float TargetWatts => PressureRules.Power(Multiplier, Gas ? PressureOptions.GasMaximum : PressureOptions.LiquidMaximum);

        protected override void OnSpawn()
        {
            base.OnSpawn();
            intake = GetComponent<ElementConsumer>(); energy = GetComponent<EnergyConsumer>(); storage = GetComponent<Storage>();
            Subscribe((int)GameHashes.CopySettings, OnCopySettings);
            Apply();
        }
        protected override void OnCleanUp() { Unsubscribe((int)GameHashes.CopySettings, OnCopySettings); intake=null; energy=null; storage=null; base.OnCleanUp(); }
        void OnCopySettings(object data)
        {
            var other = (data as GameObject)?.GetComponent<PressurePump>();
            if (other != null && other.Gas == Gas) { flowMultiplier = other.Multiplier; Apply(); }
        }
        void Apply()
        {
            flowMultiplier = Multiplier;
            if (ReferenceEquals(intake,null)) return;
            float rate = TargetRate;
            intake.consumptionRate = rate;
            intake.capacityKG = storage.capacityKg = 2f * rate;
            intake.RefreshConsumptionRate();
            if (!ReferenceEquals(energy,null)) energy.BaseWattageRating = TargetWatts;
        }
        public string SliderTitleKey => "STRINGS.BAIYEPRESSURE.FLOW.NAME";
        public string SliderUnits => "×";
        public int SliderDecimalPlaces(int index) => 0;
        public float GetSliderMin(int index) => 1;
        public float GetSliderMax(int index) => 20;
        public float GetSliderValue(int index) => Multiplier;
        public void SetSliderValue(float value, int index) { float next = PressureRules.WholeMultiplier(value); if (next != flowMultiplier) { flowMultiplier = next; Apply(); } }
        public string GetSliderTooltipKey(int index) => "STRINGS.BAIYEPRESSURE.FLOW.TOOLTIP";
        public string GetSliderTooltip(int index) => PressureText.T("目标流量：", "Target flow: ") + TargetRate.ToString("0.##") + " kg/s\n" + PressureText.T("工作功率：", "Working power: ") + TargetWatts.ToString("0") + " W\n" + PressureText.T("按设定流量计费；供给不足不降低工作功率。", "Power follows the setpoint, even with insufficient fluid supply.");
    }
}
