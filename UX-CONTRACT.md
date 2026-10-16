# 原生交互约定

功能权威来源：docs/superpowers/specs/2026-10-16-pressure-flow-design.md 与 2026-10-17-thermostat-handpainted-design.md。视觉来源：DESIGN.md。

| Capability | Canonical owner | Source of truth | Allowed variants | Verification |
|---|---|---|---|---|
| Form | ONI SliderSideScreen, KSlider/KNumberInputField | PressurePump flow bounds | integer1–20 | native contracts; game keyboard/IME acceptance |
| Temperature | ONI SliderSideScreen and GameUtil unit conversion | PressureThermostat targetKelvin | current C/F/K; saved Kelvin; copy target | native unit/serialization/copy component contracts; game menu acceptance |
| Scrollbar | ONI DetailsScreen | original game UI | original behavior | game720p/1080p acceptance |
| Select/Listbox | PLib Options; no custom selection popup | PressureOptions | native PLib options only | native API/build; game options acceptance |

控件复用游戏字体、输入、焦点和皮肤。中文默认词条带英文回退；目标流量使用kg/s，工作功率使用W。设置变化只作用当前选中建筑，复制设置保存倍率，切换选择不把旧目标应用到新目标。未知/无效输入在领域层归一化。界面不包含网页、CRUD、日期、账户权限、远程请求或异步提交。

PLib 选项共四项：两种泵的最高功耗倍率，以及液体/气体恒温器各自工作功率。恒温器目标默认25°C，物态安全区间在当前物质的状态说明中显示；超界停机而不悄悄改成另一温度。原生 CopyBuildingSettings 负责复制入口，组件保存/复制目标值。永久 IN/OUT 与箭头表示固定输运方向，冷热灯仅表示工作状态。

箭头表示网络规定的流向；高压/普通端使用形状与标签区别，堵塞不反转箭头。没有额外的玩家流向开关。
