# 原生交互约定

功能权威来源：docs/superpowers/specs/2026-10-16-pressure-flow-design.md 与 2026-10-17-thermostat-handpainted-design.md。视觉来源：DESIGN.md。

| Capability | Canonical owner | Source of truth | Allowed variants | Verification |
|---|---|---|---|---|
| Form | ONI SliderSideScreen, KSlider/KNumberInputField | PressurePump flow bounds | integer1–20 | native contracts; game keyboard/IME acceptance |
| Temperature | ONI SliderSideScreen and GameUtil unit conversion | PressureThermostat targetKelvin | current C/F/K; saved Kelvin; copy target | native unit/serialization/copy component contracts; game menu acceptance |
| Valve switch | ONI button side screen | PressureValveControl.isOpen | saved open/closed; regulator keeps its flow target; automated shutoff retains power/signal requirements | native button/save contracts and real managed transfer tests; game menu acceptance |
| Scrollbar | ONI DetailsScreen | original game UI | original behavior | game720p/1080p acceptance |
| Select/Listbox | PLib Options; no custom selection popup | PressureOptions | native PLib options only | native API/build; game options acceptance |

控件复用游戏字体、输入、焦点和皮肤。中文默认词条带英文回退；目标流量使用kg/s，工作功率使用W。设置变化只作用当前选中建筑，复制设置保存倍率，切换选择不把旧目标应用到新目标。未知/无效输入在领域层归一化。界面不包含网页、CRUD、日期、账户权限、远程请求或异步提交。

PLib 选项共四项：两种泵的最高功耗倍率，以及液体/气体恒温器各自工作功率。恒温器目标默认25°C，滑块与说明按入口流体安全物态区间显示；空管显示−50～200°C常用范围，并按游戏设置换算C/F/K。范围切换与打开侧栏均不改写保存目标，超界停机。原生 CopyBuildingSettings 负责复制入口，组件保存/复制目标值。恒温器永久 IN/OUT 与箭头表示固定输运方向，冷热灯仅表示工作状态。

转接头箭头表示侧栏选择的HP→LP或LP→HP方向，堵塞时保持设定。HP/LP规格端用永久标签区分，不因切向交换位置。方向布尔值随存档保存。

转接头在对应管道叠加层显示原生白入/绿出端口，按当前设定交换两侧角色。两个格内仍需实际铺设对应规格管道；设备拥有自己的Sink/Source并阻断底下直接连接。切向只重建自身端点，不搬动已有流体；端点被其他设备占用时暂停。
