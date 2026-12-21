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
                string[] zh = { "两格泵", "管道", "管桥", "调节阀", "开关阀", "转接头", "排口", "恒温器" };
                string[] en = { "Pump", "Pipe", "Bridge", "Valve", "Shutoff", "Adapter", "Vent", "Thermostat" };
                string name = spec.Kind==PressureKind.Thermostat?T("绝热"+medium+"恒温器","Adiabatic "+medium+"Thermostat"):T("高压" + medium + zh[(int)spec.Kind], "Pressure " + medium + en[(int)spec.Kind]);
                string key = "STRINGS.BUILDINGS.PREFABS." + spec.Id.ToUpperInvariant();
                Strings.Add(key + ".NAME", name);
                Strings.Add(key + ".DESC", T("精密压紧件组成的紧凑输运设备。", "Compact transport hardware with precision pressure clamps."));
                string effect;
                switch (spec.Kind)
                {
                    case PressureKind.Pump: effect = T("占地1×2。流量为原版大泵的1～20倍，工作耗电按设定倍率计算。仅连接高压管道，支持自动化。", "1x2 footprint. Adjustable 1–20x standard pump flow. Working power follows the configured setpoint. High-pressure output only; supports automation."); break;
                    case PressureKind.Pipe: effect = !spec.Gas ? T("容量 200 千克。可直连普通建筑的标准白色进液口，按建筑原速取液。普通绿口接普通管，两种管之间使用转接头。","200 kg capacity. Feeds standard liquid inlets at the building’s normal rate. Use standard pipes for ordinary outputs and an adapter between pipe types.") : T("容量为原版管道20倍，换热由建造材料属性决定。只能接同介质高压管件；连接普通管必须使用转接头，交叉必须使用管桥。", "20x standard capacity. Heat exchange follows construction material. Connects matching pressure fittings only; use an adapter for standard pipes and a bridge for crossings."); break;
                    case PressureKind.Adapter: effect = T("HP端接高压管，LP端接普通管，支持旋转。两端为独立输入/输出，在侧栏切换HP→LP或LP→HP；阻断背后直通，按出口容量分包输送。堵塞或错接时暂停，无功耗、无内部储存。", "Rotatable high/standard adapter with independent inlet and outlet. Connect HP to pressure pipe and LP to standard pipe. Select HP to LP or LP to HP in the sidebar. Blocks direct bypass and transfers packets within outlet capacity. Pauses for blockage or wrong pipes; no power or internal storage."); break;
                    case PressureKind.Thermostat: effect=T("可嵌墙的两格定向恒温器。支持对应介质的普通或高压管，入口出口需同规格。通电后在原物态内加热或制冷，不向环境转移热量。目标越界、断电或禁用时停止输送。", "Rotatable wall-embedded thermostat. Both ports require matching standard or pressure pipes. Powered heating/cooling preserves the original phase without exchanging heat with the environment. Stops for unsafe targets, power loss or disable."); break;
                    case PressureKind.Vent: effect = T("直接排放高压管道内的流体，保留原版普通排口的环境超压停止规则。", "Emits directly from pressure pipes. Retains the standard vent's ambient overpressure limit."); break;
                    default: effect = T("仅连接同介质的高压管道。额定流量为原版管道的20倍。", "Connects matching pressure pipes only. Rated for 20x standard pipe throughput."); break;
                }
                Strings.Add(key + ".EFFECT", effect);
            }
            Strings.Add("STRINGS.BAIYEPRESSURE.TEMPERATURE.NAME",T("目标出口温度","Target outlet temperature"));
            Strings.Add("STRINGS.BAIYEPRESSURE.TEMPERATURE.TOOLTIP",T("只在当前物质原有状态内调温。","Adjusts temperature within the current material's original phase."));
            Strings.Add("STRINGS.BAIYEPRESSURE.OPTIONS.LIQUIDTHERM.NAME",T("液体恒温器工作功率","Liquid thermostat working power"));
            Strings.Add("STRINGS.BAIYEPRESSURE.OPTIONS.GASTHERM.NAME",T("气体恒温器工作功率","Gas thermostat working power"));
            Strings.Add("STRINGS.BAIYEPRESSURE.OPTIONS.THERM.TOOLTIP",T("单位W；只在实际调温时消耗。原温直通不激活工作功耗。修改后重启游戏。","Watts consumed only while conditioning accepted fluid. Target-temperature pass-through has no active draw. Restart after changing."));
            Strings.Add("STRINGS.BAIYEPRESSURE.FLOW.NAME", T("目标流量倍率", "Target flow multiplier"));
            Strings.Add("STRINGS.BAIYEPRESSURE.FLOW.TOOLTIP", T("调整目标流量，工作功率按设定值计算。", "Adjust target flow. Working power follows this setpoint."));
            foreach (string medium in new[] { "LIQUID", "GAS" })
            {
                Strings.Add("STRINGS.BAIYEPRESSURE.OPTIONS." + medium + ".NAME", T((medium == "LIQUID" ? "液泵" : "气泵") + "最高耗电倍率", (medium == "LIQUID" ? "Liquid" : "Gas") + " pump maximum power multiplier"));
                Strings.Add("STRINGS.BAIYEPRESSURE.OPTIONS." + medium + ".TOOLTIP", T("20倍流量时相对原版240W的耗电倍率。默认5，即1.2 kW；1倍流量仍为240W。修改后重新启动游戏。", "Power relative to the standard 240W pump at 20x flow. Default5 =1.2 kW; 1x flow remains240W. Restart after changing."));
            }
        }
    }
}
