# 0.2.1 启动加载错误修复

证据保存在本地忽略目录 `.superpowers/startup-mono-fix/`，未修改游戏安装文件。

## 直接观察

用户报告启动加载模组时卡死。采集时游戏进程已经退出。保留的 Player.log 记录本 Mod OnLoad 首先失败：

`InvalidProgramException: AirConditioner.UpdateStateCb_Patch1 (int,object): IL_000f: ldfld`。

调用链为 Harmony.UpdateWrapper → PressureDeviceGuards.Patch → Apply → PressureMod.OnLoad。随后同轮日志记录16个本 Mod 建筑动画缺失/注册失败，之后游戏到达主菜单并退出；这份日志证明加载错误，不证明仍有一个活着的死锁进程。动画错误出现在 OnLoad 失败之后，先按级联症状处理，实机重启结果另记。

## 原因和修正

安装游戏的 `AirConditioner.UpdateStateCb(int,object)` 是静态环境采样函数，实例从 data 参数取出。旧 prefix 将 `isLiquidConditioner/cooledAirOutputCell/consumer` 作为实例字段注入静态原方法，没有合法的 this，Mono 编译生成的 wrapper 时拒绝无效 IL。

`AirConditioner.UpdateState(float)` 是实例方法，包含实际 ConduitFlow.AddElement 输出，并由 Sim200ms 与 OnOperationalChanged 调用。因此把同一规格保护移到这里，移除不适用的 bool __result 注入；高压错接跳过输运并 SetActive(false)，普通管沿用原生路径。静态环境采样保持原样。

## 回归边界

- 新契约扫描实际已注册 prefix 的字段注入，拒绝静态原方法使用非静态字段；确认保护位于实例输运方法、环境回调未被补丁。
- 对气/液两种介质，分别检查普通管、入口高压、出口高压；普通通过，高压错接被拒绝。
- 原实现11通过/1失败；恢复修正后12项建筑契约通过，加10项规则和28项原生输运，共50项。
- 原来的 .NET 主机只安装 wrapper，没有覆盖 Mono 对这个静态回调的即时编译，遗漏了此错误。现在明确检查静态/实例契约。
- 新实例方法含 Unity Time 内部调用，CoreCLR 在 Harmony 固定原方法时不能 JIT。两套托管测试在临时目录生成只改这5次 Time 读取为常数0的程序集副本，其余方法/字段和输运指令保留；在加载游戏类型之前载入。此替代不进入生产 DLL 或安装包，不修改 Steam 文件，也不是 Unity/Mono 实机证明。

## 更新安装

封装0.2.1共57条目逐文件哈希核对，安装前备份原0.2.0文件并核对。只重启用 `staticID=Baiye.PressureFlow` 且 local id 为 BaiyePressureFlow 的条目，并清理该项 crash_count；其他模组条目按解析后的完整结构比较保持一致。未打开或保存殖民地。

真实启动检查和剩余限制见 verification.md。
