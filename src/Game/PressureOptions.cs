using Newtonsoft.Json;
using PeterHan.PLib.Options;

namespace Baiye.PressureFlow
{
    [JsonObject(MemberSerialization.OptIn), RestartRequired]
    public sealed class PressureOptions
    {
        [JsonProperty, Option("STRINGS.BAIYEPRESSURE.OPTIONS.LIQUID.NAME", "STRINGS.BAIYEPRESSURE.OPTIONS.LIQUID.TOOLTIP"), Limit(1f, 20f)]
        public float LiquidPower { get; set; } = 5f;
        [JsonProperty, Option("STRINGS.BAIYEPRESSURE.OPTIONS.GAS.NAME", "STRINGS.BAIYEPRESSURE.OPTIONS.GAS.TOOLTIP"), Limit(1f, 20f)]
        public float GasPower { get; set; } = 5f;
        public static float LiquidMaximum { get; private set; } = 5f;
        public static float GasMaximum { get; private set; } = 5f;
        public static void Load()
        {
            var options = POptions.ReadSettings<PressureOptions>() ?? new PressureOptions();
            LiquidMaximum = PressureRules.ClampPower(options.LiquidPower);
            GasMaximum = PressureRules.ClampPower(options.GasPower);
        }
    }
}
