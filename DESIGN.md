---
version: alpha
name: "紧凑高压输运"
description: "缺氧原生操作的石墨与赭黄压力工坊设备。"
colors:
  primary: "#282D35"
  surface: "#E5CE99"
  panel: "#454953"
  accent: "#C69A49"
  warning: "#E47B65"
  muted: "#91A7A7"
typography:
  sans:
    fontFamily: "ONI native LocText/TMP with game locale fallback"
omitted:
  - section: rounded
    reason: "Native Unity sprite controls own rounding."
  - section: spacing
    reason: "Native DetailsScreen layout owns spacing; this mod adds no web surface."
  - section: components
    reason: "Native controls and artwork runtime ownership are described below."
---

# 紧凑高压输运视觉与 UI

## Context
缺氧 PC 游戏建筑与原生侧栏，中文优先、英文回退。用户的核心任务是铺设独立高压输运线、确认接头规格和流向、设置泵目标流量。权威功能设计见 docs/superpowers/specs/2026-10-16-pressure-flow-design.md。

## Direction
压力工坊仪器：错位压紧筋、楔形接箍、短粗机械比例、深描边与两层硬阴影。石墨骨架、赭黄承压夹具、珊瑚红高压端；普通端为灰青且有不同形状。接头与管段像可拆卸的机械组件，避免方形控制箱加长霓虹灯带的通用科幻造型。

2026-10-16 外观修订：用户选择优先贴近原版气管、液管各自轮廓。液管以细圆管、曲管肩和环形接箍识别；气管以宽分节风道、折板接缝和矩形扣条识别。桥阀与转接头延续各自接口语言。主预览仅列 14 个建筑，连接状态另图展示，明确三通和四通不属于额外建筑。

与相邻项目区分：不使用分子筛的白银冰蓝大膜面、不使用保鲜柜的冷白椭圆窗、不使用运载站的象牙白接环。只有必要的机械运动；无常驻光柱、粒子、后处理或动态材质。

## Ownership and controls
游戏 DetailsScreen、SliderSideScreen、LocText、KSlider、KNumberInputField、原生阀侧栏及 PLib Options 为交互拥有者。使用游戏字体和工具提示，不克隆整个游戏主题。泵流量为整数 1～20 倍；即时显示目标流量及设定功率，说明供给不足不降低工作功率。原生复制设置、自动化和禁用按钮保留。

颜色仅用于建筑原创图集与局部状态，不覆盖原版共享 TextStyleSetting/ColorStyleSetting。端口形状、HP/LP 标签和文字与颜色共同表达规格；箭头表达原生图已确定的方向，不伪装实际质量读数。

## Performance and verification
图集集中、尺寸有界；只播放当前工作状态的机械部件。连接帧与箭头在局部拓扑变化时刷新。侧栏仅选中建筑时存在，数据改变才刷新。没有每建筑 Update、网页、网络、独立字体或常驻 HUD。

校验原图、SCML、编译图集的状态与符号；人工查看独立预览。原生 UI 的中文、英文、输入边界、复制设置、状态切换及游戏内 720p/1080p 与常用 UI 缩放列入验收。离线资源预览不称为游戏截图。
