# 原创压力工坊资源

本目录的预览是离线原图排版，不是游戏截图。所有设备轮廓、图层、接箍、标记与机械件由 `tools/build-assets.py` 的原创几何绘制；未读取或分发游戏、参考 Mod、相邻项目的图片。石墨铸件、错位承压筋、赭黄楔夹和珊瑚红高压端构成整套辨识。液体为水滴，气体为三条短气纹；泵的液体叉形吸入口与气体风栅另有结构区别。

## 0.2.0 手绘修订与恒温器

全部14个原有建筑重新绘制，并新增液体、气体恒温器，共16项、48个原生资源文件。源绘制直接修改每个零件的轮廓、装配角度、柱面或折板的明暗面：不均粗的深墨边、弯曲/错位夹具、暖色受光面与冷紫灰硬阴影，加上少量顺着材质的刷痕和限制在零件内部的边缘露底。泵加入毛细管、偏置表盘及刻度件，维持壳体静止、机构单独运动；原有圆管、风道、锥体、格栅各自的体积关系保留。没有整图脏点覆盖层、动态噪声、实时灯光或第三方纹理。

恒温器资源名为 `baiye_pressure_{liquid,gas}_thermostat`，格数2×1，原图10层/帧，图集512×512，9个静态动画：`ui/place/off/on/idle/heating/cooling/passthrough/blocked`。壁挂螺栓耳、铜蛇管、冷侧折鳍与温度表形成独立轮廓。`port_input`、`port_output`和`direction`在所有状态下保持同一位置与图像；米色IN/OUT文字加两个同向箭头随建筑整体四向旋转，不画HP/LP标记，不用冷热颜色冒充压力规格。仅底部`state`帧表达停止、加热、冷却、直通或阻塞；没有环境排热动画。

当前预算为16个图集、96张源PNG，合计3,801,088图集像素（按RGBA32换算14.5MiB），最大图集1024×512，原生48文件合计1,041,220字节。四个阀门将管嘴独立为一个图层，使阀壳移到(0,0)信号格中心时保持两端管轴。阀门图集仍为512×256，图集面积未增加；开关姿态使用静态矩阵变化，不添加逐帧效果。该面积换算不是Unity实际显存测量。

## 0.2.5 自动化口与开关姿态

阀体和控制机构左移126源像素，对准第一格的逻辑输入位置；conduit层保持x128/384的实际管道接点。开启时调节手轮横置、开关阀执行器抬起，关闭时手轮倾转、执行器压下。原生open/closed及on/off别名有不同姿态，控制组件仅状态改变时播放。资源检查分别验证信号格处于阀壳实体内和独立管嘴的中心对齐。

全部8信号输入逐个检查实际编译图中的格中心与周围硬件；9162项断言通过。art/native-decoded/automation-ports-preview.png展示信号位置及四阀开关姿态，port-alignment-preview.png展示四向管格对齐；均为离线解码，非游戏截图。

## 2026-10-18 管轴与端口对齐

直管的结构轮廓和柱面高光使用精确路径，不再通过装饰轮廓的弯曲扰动；夹具、接缝和表面细节保留手绘质感。四向管臂明确绕每格中心旋转。阀门与开关阀将旧管轴y=167映射到原生端口中心y=128，整体纵向压缩到75%，使手轮仍留在一格高度内；左右接箍中心对齐原图x=128/384。液体继续采用细圆管和环箍，气体采用约两倍宽的风道和方扣条。转接头的固定HP/LP接头也对准对应格中心，规格和网络决定流向的行为不变。

新增检查先在旧资源上失败：液阀接箍中心为y=167，液体直管采样轴线介于y=125.5至130.5。修订后全部16套资源重新编译并通过8,246项资源断言，包括真实ANIM/BILD解码直管轴线、阀口中心、全部管格拼缝和32像素介质轮廓区别。`art/native-decoded/port-alignment-preview.png` 将实际编译解码图装到同一格网上，并展示四向旋转；浅色圆点是原生端口格中心，转接头LP侧为普通管示意线。它是离线资源检查，不是游戏截图或Unity运行验收。

先制作并查看 `art/prototypes/handpainted-style.png` 的原尺寸与32像素/格样张，再扩展全套。中文总览为 `docs/art-preview.png`；管道状态为 `docs/pipe-connections-preview.png`；实际编译字节解码总览为 `art/native-decoded/contact-sheet.png`，恒温器的`*-states.png`同时展示五状态与四向旋转。全部为离线预览，未启动游戏，不能替代Unity材质、墙层遮挡、缩放和运行状态验收。

本轮校验检查真实ANIM/BILD的UV、alpha、矩阵、源图像一致性、格数边界、全部管道连接/拼缝/64像素连通性及32像素介质轮廓区分、泵静态待机与独立运动、排口脉冲、转接头固定HP/LP与箭头。新增检查恒温器9状态均为单帧，IN/OUT与箭头不随状态变化，五个状态帧互异，原生资源严格只有16组三件套，总图集面积不超过4,500,000像素。证据在 `.superpowers/thermostat-handpainted/art-red.log`、`art-build.log`、`art-green.log`、`art-budget.json`和`art-reproducible.log`。

## 输出与尺寸

资源名均为 `baiye_pressure_{liquid,gas}_{pump,pipe,bridge,valve,shutoff,adapter,vent,thermostat}`。每项有独立的透明 PNG 图集、`_anim.bytes` 与 `_build.bytes`，位于 `anim/assets/<资源名>/`。运行时不依赖 Python、Pillow 或 Kanimal。

| 建筑 | 格数 | 每种介质图集 | 独立原图层数（含 ui） | 动画数 |
|---|---|---|---|---|
| pump | 1×2 | 512×512 | 3 | 10 |
| pipe | 1×1 | 液 512×256 / 气 512×512 | 11 | 53 |
| bridge | 3×1 | 1024×512 | 2 | 8 |
| valve | 2×1 | 512×256 | 3 | 17 |
| shutoff | 2×1 | 512×256 | 3 | 17 |
| adapter | 2×1 | 512×512 | 7 | 8 |
| vent | 1×1 | 512×256 | 7 | 16 |
| thermostat | 2×1 | 512×512 | 10 | 9 |

源绘制为每格 256 像素，SCML 为每格 100 单位；原图层裁掉透明边，SCML 保留各自正确的坐标。所有建筑以完整宽度中心为 x=0、底边为 y=0；2 格建筑的两个端口中心 x=-50/+50，y=50。与原生偶数宽度建筑相同，最终格定位由 BuildingDef/KBatchedAnimController 的标准偏移管理。ui 图为 128×128。`art/source/<资源名>/` 保存分层 PNG 与 SCML；`art/native-decoded/` 是实际编译字节解码的预览。`art/asset-manifest.json` 由校验器生成，列出尺寸、全部动画名和动画 SHA256。

## 原生组件的动画接口

所有资源有 `ui/place/off/on/idle`。泵的静态壳体与运动机构分层：`working`、`on_loop`、`working_loop` 是相同的 8 帧、12.5 fps 机械循环，`working_pre/working_pst` 是短启停，`off/on/idle` 静止，`on` 表示已供电待机。不要另加逐建筑 Update 驱动它们；交给原生 PoweredActiveController。气泵转子转动，液泵连杆往复，不绘制虚构流体读数。

安装游戏的 IL 已核对：PoweredActiveController 使用 `off/on/working_pre/working_loop/working_pst`；ValveBase 的回退为 `off`，LiquidValveConfig 和 GasValveConfig 设置 `lo/med/hi`；VentController 使用 `off/working_pre/working_loop/working_pst/closed`。阀、开关阀还提供 `open/closed/opening/closing/on_pre/on_pst/off_pre/off_pst/on_flow`。桥提供静态 `working_pre/working_loop/working_pst` 兼容动画。排口提供 `lo/med/hi/open/closed/opening/closing/working_pre/working_loop/working_pst`。

两个排口另外实际包含原生 MeterController 所需的 `meter_target` 符号、`leak` 动画和 `leak_ceiling` 符号。原生控制器隐藏 tracker，仅在真实排放进入 working_loop 时播放独立小滴脉冲，并按实际物质染色；4 帧的末帧完全透明，避免停在残留假流体上。off、closed、place、ui 均无滴流。可保留原生液体排口 `usingDynamicColor=true`、`outputSubstanceAnimName="leak"`、`outputSubstanceTintSymbolName="leak_ceiling"`。这不是粒子系统，没有常驻发光。

## 管道：保留原生连接可视化

原生 `UtilityNetworkManager.GetVisualizerString` 按 **L、R、U、D** 顺序连接字母，无连接为 **None**。`UtilityConnections` 原生数值为 Left=1、Right=2、Up=4、Down=8。每种组合均有同名动画及其 `_place` 预览版，可直接由 `KAnimGraphTileVisualizer` 使用；无需替换原生管道可视化器。

另有可选 `mask_0`…`mask_15`，它们的自定义位定义为 **West=1、East=2、South=4、North=8**，与原生数值的南北位相反。切勿把原生枚举值未经映射直接用作 `mask_` 后缀。

| 自定义 mask | 原生动画 | 自定义 mask | 原生动画 |
|---|---|---|---|
| 0 | None | 8 | U |
| 1 | L | 9 | LU |
| 2 | R | 10 | RU |
| 3 | LR | 11 | LRU |
| 4 | D | 12 | UD |
| 5 | LD | 13 | LUD |
| 6 | RD | 14 | RUD |
| 7 | LRD | 15 | LRUD |

每个管图集有四向 arm、cap/end/straight/elbow/tee/cross 六种中心形态和 ui，共 11 张原图；16 状态通过旋转与组合共享它们。直管不再带逐格大机器接头，弯管有连续弧肩。液管为细圆管与环形接箍，气管为宽风道、分节折板与矩形扣条。编译后的四向 arm 正好触及格边，便于相邻高压管无缝连接。混合管网的连接筛选由实际拓扑负责，美术不自行假装连接。

## 转接头：固定规格，图决定方向

高压端固定在默认左格，普通端固定在默认右格。`port_high` 符号为带 HP 字样的珊瑚红五角标与夹具；`port_low` 是带 LP 字样的圆角灰青标与较细接头。原生四向建筑旋转整体旋转这两个固定端口，不能互换规格。

`arrow_neutral`、`arrow_ltr`、`arrow_rtl` 都是完整已装配动画，只有底部 `arrow` 符号的帧不同；三个箭头帧共用同一图集。左右含义是设备局部坐标：ltr 是默认高压左端→普通右端，rtl 反向；旋转后仍采用设备局部意义。未知、无有效方向时选择 neutral。只在原生允许的方向改变时 `Play` 相应静态动画，缓存上次方向，避免逐帧重播；没有玩家方向切换按钮。

## 构建与验证

`tools/build-assets.ps1` 接受 `-Python`（Python+Pillow）和 `-Kanimal`（已有编译器）参数，先生成源图及 SCML，再编译16项，最后运行校验器；不会下载依赖或修改相邻仓库。脚本里的本机默认工具路径只作开发便利，不打入发行包。

2026-10-16 最终离线校验为 **7087 项断言通过**，覆盖实际 ANIM v5/BILD v10 的帧、符号、矩阵、边界、UV、透明度、全部连接组合、原生动画别名、管端拼缝、泵运动与固定 HP/LP 标记。逐图比较源 PNG 与实际图集：尺寸、alpha 精确相同；比较预乘 RGB 的可见误差不超过 1 个 8 位级别，完全不透明像素仍最多差 1 级。低 alpha 边缘在编译器预乘/还原时会有 RGB 量化差，因此不使用透明边缘的原始 RGB 作为失真依据。解码预览从实际编译 UV 与仿射矩阵重新栅格化。已人工查看独立总览和编译泵预览，并修正总览的行间距和文字重叠。

证据：`.superpowers/pressure-flow/art-red.log` 是原图不存在时的预期失败，`art-build.log` 为 14 项编译结果，`art-green.log` 为最终字节解码校验结果，`art-native-clips.log` 为本机 IL 字符串证据。以上不能证明 Unity 的材质、网格对齐、状态切换或实际游戏显示；这些仍需游戏内验收。

## 0.1.1 类型轮廓修订

用户选择“优先贴近原版气管、液管各自的轮廓”。核对了 Klei 论坛的[原版气管画面（2024）](https://forums.kleientertainment.com/forums/topic/157949-game-update-dlc-beta-618940-618871/)和[液管画面（早期版本，2017）](https://forums.kleientertainment.com/forums/topic/75046-confused-about-plumbing/)。这些只用于观察气道、圆管及接箍的形态语言，不用于判定当前游戏规则，也没有复制截图像素进入资源。

液管为细圆管、曲管肩、环箍；气管为宽分节风道、折板缝、方扣条。桥阀与转接头的配套接口同步区分。泵与排口保留已有各自机构和格栅。

新增编译后 32px 轮廓区分检查（直管、竖管、弯管和三通的 alpha 交并比），并核对两类全部 16 个实际编译连接形态的 64px 像素连通性。新检查在旧同轮廓图上先失败。保留 UV、拼缝、固定 HP/LP、方向动画和边界检查。

`docs/art-preview.png` 只列 14 个建筑；`docs/pipe-connections-preview.png` 另列独立管格、直线、弯角、三向、四向，以及 32px 小图，并注明它们是同一个管道建筑的自动状态。没有增加三通/四通建筑或模拟。

图集总像素面积与 0.1.0 相同：气管从 512×256 增到 512×512，气体转接头从 512×512 降到 512×256，互相抵消。没有新增运行时组件或更新回调；最终游戏渲染效果与资源开销仍需实机检查。
