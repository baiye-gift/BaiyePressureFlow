namespace Baiye.PressureFlow
{
    public static class PressureText
    {
        public static string T(string zh, string en) => Localization.GetLocale()?.Code?.StartsWith("zh") != false ? zh : en;
        public static void Register()
        {
            foreach (var spec in PressureCatalog.All)
            {
                string medium = T(spec.Gas ? "气体" : "液体", spec.Gas ? "Gas " : "Liquid ");
                string[] zh = { "两格泵", "管道", "管桥", "调节阀", "开关阀", "转接头", "排口" };
                string[] en = { "Pump", "Pipe", "Bridge", "Valve", "Shutoff", "Adapter", "Vent" };
                string name = T("高压" + medium + zh[(int)spec.Kind], "Pressure " + medium + en[(int)spec.Kind]);
                string key = "STRINGS.BUILDINGS.PREFABS." + spec.Id.ToUpperInvariant();
                Strings.Add(key + ".NAME", name);
                Strings.Add(key + ".DESC", T("精密压紧件组成的紧凑输运设备。", "Compact transport hardware with precision pressure clamps."));
                string effect;
                switch (spec.Kind)
                {
                    case PressureKind.Pump: effect = T("占地1×2。流量为原版大泵的1～20倍，工作耗电按设定倍率计算。仅连接高压管道，支持自动化。", "1x2 footprint. Adjustable 1–20x standard pump flow. Working power follows the configured setpoint. High-pressure output only; supports automation."); break;
                    case PressureKind.Pipe: effect = T("容量为原版管道20倍，换热由建造材料属性决定。只能接同介质高压管件；连接普通管必须使用转接头，交叉必须使用管桥。", "20x standard capacity. Heat exchange follows construction material. Connects matching pressure fittings only; use an adapter for standard pipes and a bridge for crossings."); break;
                    case PressureKind.Adapter: effect = T("高压端接高压管，普通端接原版管，支持旋转。流向由管道网络决定，无需设置方向。按接收端容量分包，堵塞时停止，不额外储存流体。", "Rotatable high/standard adapter. Network topology determines direction. Transfers only what the receiving pipe can hold, stops when blocked, and adds no storage."); break;
                    case PressureKind.Vent: effect = T("直接排放高压管道内的流体，保留原版普通排口的环境超压停止规则。", "Emits directly from pressure pipes. Retains the standard vent's ambient overpressure limit."); break;
                    default: effect = T("仅连接同介质的高压管道。额定流量为原版管道的20倍。", "Connects matching pressure pipes only. Rated for 20x standard pipe throughput."); break;
                }
                Strings.Add(key + ".EFFECT", effect);
            }
            Strings.Add("STRINGS.BAIYEPRESSURE.FLOW.NAME", T("目标流量倍率", "Target flow multiplier"));
            Strings.Add("STRINGS.BAIYEPRESSURE.FLOW.TOOLTIP", T("调整目标流量，工作功率按设定值计算。", "Adjust target flow. Working power follows this setpoint."));
            foreach (string medium in new[] { "LIQUID", "GAS" })
            {
                Strings.Add("STRINGS.BAIYEPRESSURE.OPTIONS." + medium + ".NAME", T((medium == "LIQUID" ? "液泵" : "气泵") + "最高耗电倍率", (medium == "LIQUID" ? "Liquid" : "Gas") + " pump maximum power multiplier"));
                Strings.Add("STRINGS.BAIYEPRESSURE.OPTIONS." + medium + ".TOOLTIP", T("20倍流量时相对原版240W的耗电倍率。默认5，即1200W；1倍流量仍为240W。修改后重新启动游戏。", "Power relative to the standard 240W pump at 20x flow. Default5 =1200W; 1x flow remains240W. Restart after changing."));
            }
        }
    }
}
