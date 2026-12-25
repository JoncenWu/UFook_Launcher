# M8 启动设置（JVM 内存与自定义参数）· 开发计划

| 项目 | 内容 |
| --- | --- |
| 状态 | 已完成（2026-12-25） |
| 对应路线图 | v0.1.0 后的日常启动体验增强（见 [ARCHITECTURE.md](../ARCHITECTURE.md#路线图)） |
| 涉及工程 | `UFookLauncher.Core`、`UFookLauncher`、`UFookLauncher.Tests` |
| 前置依赖 | M2 下载与校验、M5 启动游戏、M7 版本列表筛选已完成 |
| 建议分支 | `feat/launch-settings` |

## 1. 背景与目标

启动器已能按版本详情组装 JVM / 游戏参数并启动游戏，但参数完全固定：无法按机器配置调整堆内存，
也无法追加 `-XX:+UseG1GC`、`--width` 等常用参数。用户每次手动传参需要绕过启动器，且重启后无法保留。
本阶段补齐启动器最基本的启动配置能力：

1. 核心层新增参数文本拆分纯函数 `ArgumentLineSplitter` 与启动设置模型 `GameLaunchSettings`
   （JVM 最小 / 最大堆内存、自定义 JVM 参数、自定义游戏参数），含文本解析 `TryParse` 与完整校验。
2. `GameLaunchPlanBuilder` 接受可选的 `GameLaunchSettings`：在版本 JVM / 游戏参数之后追加内存参数
   与自定义参数，自定义参数支持与版本参数相同的占位符。
3. 配置协议升级：`LauncherConfig` 保存启动设置；`LauncherConfigJson` 写入版本 2 并兼容读取版本 1。
4. 视图模型与主窗口新增“启动设置”区域：输入缓冲、保存命令、校验错误提示、生效摘要与运行期间禁用；
   保存 / 恢复游戏目录时保留启动设置，启动游戏时仅应用已保存设置。
5. 核心层、配置、启动计划与视图模型测试，以及 README / ARCHITECTURE / CHANGELOG 同步。

## 2. 范围

### 2.1 包含

- 核心层 `UFookLauncher.Core.Launch`：
  - `ArgumentLineSplitter.Split(string? commandLine)`：按空白拆分参数；成对单引号或双引号内的空白
    保留在同一参数内，引号本身不进入结果，反斜杠始终按字面处理（兼容 Windows 路径），相邻引号片段
    与普通文本拼接为同一参数，空引号 `""` 保留空参数；引号未闭合抛出 `FormatException`。
  - `GameLaunchSettings`（record）：
    - `MinimumMemoryMegabytes` / `MaximumMemoryMegabytes`（`int?`）：允许范围 64–1,048,576 MB，
      两者同时存在时要求最小不大于最大；
    - `ExtraJvmArguments` / `ExtraGameArguments`：去除首尾空白，空白视为未设置；禁止换行符、回车与空字符，
      校验引号闭合；
    - `IsDefault`、静态 `Default` 与文本解析 `TryParse(minText, maxText, jvmArgs, gameArgs, out settings, out error)`，
      返回中文校验错误说明。
  - `GameLaunchPlanBuilder.Build(..., GameLaunchSettings? launchSettings = null)`：可选参数保持既有调用兼容；
    在版本 JVM 参数（含日志配置参数、自动补齐的 `-Djava.library.path` / `-cp`）之后追加 `-Xms{n}M`、
    `-Xmx{n}M` 与自定义 JVM 参数；在版本游戏参数之后追加自定义游戏参数；自定义参数支持版本占位符替换。
- 配置层：
  - `LauncherConfig` 新增 `LaunchSettings`（未提供时取 `GameLaunchSettings.Default`），新增带设置的构造重载；
  - `LauncherConfigJson`：`CurrentVersion = 2`、`LegacyVersion = 1`；序列化写入
    `minimumMemoryMegabytes` / `maximumMemoryMegabytes` / `extraJvmArguments` / `extraGameArguments`
    （未设置字段省略）；解析版本 1 时仅读取游戏目录并忽略启动设置字段（含未知字段），解析版本 2
    时校验启动设置并将 `ArgumentException` 包装为带字段语义的 `FormatException`。
- 应用层与界面：
  - `MainViewModel` 新增 `MinimumMemoryText`、`MaximumMemoryText`、`ExtraJvmArgumentsText`、
    `ExtraGameArgumentsText`、`SaveLaunchSettingsCommand`、`LaunchSettingsSummary`、
    `IsLaunchSettingsEditingEnabled`；加载配置时恢复输入缓冲与摘要；保存前解析校验，失败不落盘且
    保留输入，成功后规范化输入并持久化（保留当前游戏目录）；保存 / 恢复游戏目录时保留已保存启动设置；
    `LaunchGameAsync` 仅将已保存设置传入 `GameLaunchPlanBuilder`。
  - 主窗口左侧新增“启动设置”区域（最小 / 最大内存、自定义 JVM / 游戏参数输入、保存按钮与生效摘要），
    下载或游戏运行期间禁用编辑与保存。
- 核心层、配置、启动计划与视图模型单元测试，以及 README / ARCHITECTURE / CHANGELOG 同步。

### 2.2 不包含（非目标）

- 不提供按版本记忆的独立启动配置档案、配置预设、自动内存推荐或 JVM 参数合法性预检（如参数名拼写）。
- 不支持引号内的反斜杠转义序列（如 `\"`），反斜杠始终按字面处理。
- 不修改账户、下载、Java 运行时或资源安装流程；不改变版本详情参数本身的规则求值语义。
- 不提供启动设置的“恢复默认”按钮（清空输入并保存即可恢复默认）或界面实时预览最终命令行。

## 3. 现状基线

| 位置 | 现状 |
| --- | --- |
| `src/UFookLauncher.Core/Launch/GameLaunchPlanBuilder.cs` | 仅按版本详情、账户、Java 与平台组装参数，无用户覆盖入口 |
| `src/UFookLauncher.Core/Configuration` | `LauncherConfig` 仅含游戏目录；`LauncherConfigJson` 版本 1 仅序列化 `version` 与 `gameDirectory` |
| `src/UFookLauncher/ViewModels/MainViewModel.cs` | 保存游戏目录时重建 `LauncherConfig`，会覆盖其他配置字段；启动计划未传入用户设置 |
| `src/UFookLauncher/Views/MainWindow.axaml` | 左侧仅有账户、游戏目录、Java 运行时与游戏日志区域 |
| `tests/UFookLauncher.Tests` | 564 项通过；配置 JSON 测试断言版本 1 并拒绝版本 2 |

## 4. 总体方案

```text
主窗口“启动设置”输入（最小 / 最大内存、自定义 JVM / 游戏参数）
  └─ SaveLaunchSettingsCommand
       ├─ GameLaunchSettings.TryParse → 失败：ErrorMessage + “启动设置未保存：输入无效。”
       └─ 成功：new LauncherConfig(GameDirectory, settings) → IConfigStore.SaveAsync
            └─ ApplyLaunchSettings → _savedLaunchSettings + 规范化输入 + LaunchSettingsSummary

LoadConfigAsync → config.LaunchSettings → ApplyLaunchSettings
SaveGameDirectoryAsync / ResetGameDirectoryAsync → 携带 _savedLaunchSettings 保存

LaunchGameAsync
  └─ GameLaunchPlanBuilder.Build(..., _savedLaunchSettings)
       ├─ JVM 参数：版本参数 → -Xms / -Xmx → 自定义 JVM 参数（占位符替换）
       └─ 游戏参数：版本参数 → 自定义游戏参数（占位符替换）

LauncherConfigJson：写入版本 2；解析版本 1（默认设置）与版本 2（完整校验）
```

## 5. 核心层设计

| 类型 | 职责 |
| --- | --- |
| `ArgumentLineSplitter` | 纯函数：按空白拆分参数文本，单 / 双引号分组，反斜杠按字面处理，未闭合引号报错 |
| `GameLaunchSettings` | 启动设置 record：内存范围与大小关系校验、自定义参数规范化与格式校验、`TryParse` 文本解析 |
| `GameLaunchPlanBuilder`（扩展） | 可选启动设置接入既有 JVM / 游戏参数顺序，自动占位符替换 |

关键规则：

- 内存值超出 64–1,048,576 MB 时错误信息包含“最小内存 / 最大内存必须为 64–1048576 之间的整数（MB）”，
  最小大于最大时为“最小内存不能大于最大内存。”。
- 自定义参数去除首尾空白后参与校验与保存；包含 `\r`、`\n`、`\0` 时报错；引号未闭合时报错
  “自定义 JVM 参数 / 自定义游戏参数中的引号未闭合。”。
- `TryParse` 使用 `NumberStyles.None` 解析非负整数，拒绝符号、小数、空白分隔的数字与非数字文本。
- 构建启动计划时用户内存与自定义 JVM 参数位于版本 JVM 参数与自动补齐的 `-Djava.library.path` / `-cp`
  之后、主类之前，因此同名 JVM 选项（如版本自带的 `-Xmx`）以后出现的用户设置生效；
  自定义游戏参数位于全部版本游戏参数之后（如可覆盖窗口尺寸）。

## 6. 应用层与界面设计

### 6.1 配置持久化

- `LauncherConfigJson.CurrentVersion` 升级为 2，新增 `LegacyVersion = 1`；序列化使用源生成且
  `DefaultIgnoreCondition = WhenWritingNull`，未设置的内存与空参数不落盘。
- 解析版本 1 时忽略启动设置字段并返回默认设置，保证已有 `config.json` 无损迁移；其余非 1 / 2 版本
  返回“不支持的启动器配置版本：{version}（支持 1 和 2）”。版本 2 的启动设置无效（越界、最小大于最大、
  参数含换行或引号未闭合）统一报“启动设置无效：…”。

### 6.2 视图模型

- 字段 `_savedLaunchSettings` 保存当前生效设置（默认 `GameLaunchSettings.Default`）；输入属性为编辑缓冲，
  未保存的修改不影响启动计划与 `LaunchSettingsSummary`。
- `ApplyLaunchSettings(settings)` 同步 `_savedLaunchSettings`、四个输入缓冲（数值以不变文化格式输出，
  空值输出空串）并通知 `LaunchSettingsSummary`。
- `SaveLaunchSettingsAsync` 使用 `CanEditLaunchSettings`（`!IsDownloading && !IsGameRunning`）控制可执行性；
  `IsDownloading` / `IsGameRunning` 变化时通知命令与 `IsLaunchSettingsEditingEnabled`、`LaunchSettingsSummary`
  仅在保存或加载成功后变化。
- 保存游戏目录与恢复默认目录时构造 `new LauncherConfig(directory, _savedLaunchSettings)`，避免覆盖已保存设置。
- `LaunchSettingsSummary` 形如“当前生效：最小内存 512 MB，最大内存 4096 MB；自定义 JVM 参数：-XX:+UseG1GC；
  未设置自定义游戏参数。”，保存成功状态消息复用同一摘要文本。

### 6.3 界面

- 左侧“游戏目录”与“Java 运行时”之间新增“启动设置”区域：两列最小 / 最大内存输入（占位文本“留空为默认”）、
  自定义 JVM 参数与自定义游戏参数输入、“保存启动设置”按钮与生效摘要文本。
- 四个输入框与“保存启动设置”按钮在下载或游戏运行期间禁用。

## 7. 分步实施

- [x] 步骤 1：核心层 `ArgumentLineSplitter`、`GameLaunchSettings`、`GameLaunchPlanBuilder` 扩展与配置模型 / JSON 协议升级
- [x] 步骤 2：核心层与配置测试（参数拆分、启动设置校验 / 解析、配置兼容、启动计划追加与占位符）
- [x] 步骤 3：视图模型启动设置输入、保存 / 加载 / 摘要 / 禁用与启动计划接入
- [x] 步骤 4：主窗口“启动设置”区域
- [x] 步骤 5：视图模型测试、构建 / 测试 / 格式 / 启动冒烟验证，README / ARCHITECTURE / CHANGELOG 与计划状态同步，按逻辑提交

## 8. 测试计划

| 测试 | 覆盖点 |
| --- | --- |
| `Launch/ArgumentLineSplitterTests` | 空白 / null、多空白分隔、单 / 双引号分组、相邻片段拼接、反斜杠字面、空引号参数、未闭合引号报错 |
| `Launch/GameLaunchSettingsTests` | 默认值、参数去空白、内存边界、越界 / 最小大于最大、换行与空字符、未闭合引号、记录相等性、`TryParse` 成功与各失败分支 |
| `Configuration/LauncherConfigTests` | 默认设置、保留传入设置、记录相等性包含设置 |
| `Configuration/LauncherConfigJsonTests` | 版本 2 序列化与字段省略、设置往返、版本 1 兼容与忽略设置字段、部分设置默认值、未知字段忽略、无效版本 / 设置 / 类型报错 |
| `Launch/GameLaunchPlanBuilderTests` | 追加顺序与 `-Xms` / `-Xmx`、自定义 JVM / 游戏参数与占位符引用、引号参数、默认设置不追加、仅最大内存与仅游戏参数、未知占位符报错 |
| `ViewModels/MainViewModelTests`（扩展） | 加载恢复与摘要、保存规范化与持久化、清空恢复默认、无效内存 / 未闭合引号不落盘、保存失败保留输入与已生效设置、保存 / 恢复目录保留设置、下载与运行期间禁用、启动计划使用已保存设置且忽略未保存修改 |

## 9. 风险与缓解

| 风险 | 缓解 |
| --- | --- |
| 配置协议升级导致旧版配置无法读取 | 解析同时接受版本 1 与 2，版本 1 自动使用默认启动设置；序列化始终写版本 2 |
| 保存游戏目录 / 恢复默认目录覆盖已保存启动设置 | 两处保存均携带 `_savedLaunchSettings` 重建配置，并新增回归测试 |
| 未保存的输入误用于启动 | 启动计划只读取 `_savedLaunchSettings`，摘要也只反映已生效设置，并由测试验证 |
| 自定义参数含空格或 Windows 路径被错误拆分 | 引号分组、反斜杠按字面处理，测试覆盖 `C:\Program Files\...` 路径与带空格标题 |
| 用户设置被版本自带参数覆盖或反之 | 用户内存与自定义 JVM 参数放在版本 JVM 参数之后、主类之前，明确以后出现者生效 |
| 无效输入导致启动阶段才失败 | 保存时完成范围、大小关系、控制字符与引号闭合校验，失败不落盘并给出中文原因 |

## 10. 验收标准

1. 在“启动设置”填写最小 / 最大内存（64–1048576 MB 的整数）与自定义 JVM / 游戏参数，点击“保存启动设置”后提示成功且摘要更新；重启应用加载配置后输入框与摘要保持。
2. 输入非法内存、最小大于最大或未闭合引号时显示具体中文错误、不保存且不改变当前生效摘要。
3. 保存游戏目录或恢复默认目录后启动设置仍保留；启动游戏时计划包含 `-Xms` / `-Xmx`、自定义 JVM 参数（主类前）与自定义游戏参数（末尾），`${...}` 占位符正确替换；未保存的修改不进入计划。
4. 旧版仅含游戏目录的 `config.json`（版本 1）仍能读取，升级保存后写入版本 2；版本 2 含无效设置时被严格拒绝。
5. 新增测试全部通过，Release 构建 0 警告，`dotnet format --verify-no-changes` 通过，启动冒烟无异常；README、ARCHITECTURE、CHANGELOG 与计划状态同步，提交按逻辑拆分。

## 11. 实施结果

已完成（2026-12-25）。

- 核心层：
  - 新增 `ArgumentLineSplitter`（空白拆分、单 / 双引号分组、反斜杠字面、空引号参数、未闭合引号抛 `FormatException`）。
  - 新增 `GameLaunchSettings`（内存 64–1048576 MB、最小不大于最大、自定义参数去空白 / 拒绝换行与空字符 / 校验引号闭合、`Default`、`IsDefault`、`TryParse`）。
  - `GameLaunchPlanBuilder.Build` 新增可选 `GameLaunchSettings? launchSettings = null`：版本 JVM 参数之后追加 `-Xms` / `-Xmx` 与自定义 JVM 参数，版本游戏参数之后追加自定义游戏参数，自定义参数执行占位符替换；为 `null` 时行为不变。
  - `LauncherConfig` 新增 `LaunchSettings`（可选构造参数，默认 `GameLaunchSettings.Default`）；`LauncherConfigJson` 升级至版本 2（`CurrentVersion = 2`、`LegacyVersion = 1`，未设置字段省略），兼容读取版本 1 并忽略启动设置字段，版本 2 严格校验并包装错误。
- 应用层与界面：
  - `MainViewModel` 新增四个输入缓冲、`SaveLaunchSettingsCommand`、`LaunchSettingsSummary`、`IsLaunchSettingsEditingEnabled`；`LoadConfigAsync` 恢复输入与摘要；保存校验失败保留输入与已生效设置，成功规范化输入并携带当前游戏目录持久化；保存 / 恢复游戏目录保留启动设置；`LaunchGameAsync` 传入已保存设置；下载与游戏运行期间禁用保存与编辑。
  - `MainWindow.axaml` 左侧在游戏目录与 Java 运行时之间新增“启动设置”区域（最小 / 最大内存、自定义 JVM / 游戏参数、保存按钮与摘要）。
- 验证结果：
  - `dotnet test UFookLauncher.slnx -c Release`：646 项全部通过（新增 82 项：`ArgumentLineSplitterTests` 13 项、`GameLaunchSettingsTests` 36 项、配置与启动计划扩展 20 项、视图模型测试 13 项）。
  - `dotnet build UFookLauncher.slnx -c Release`：成功，0 警告 0 错误。
  - `dotnet format UFookLauncher.slnx --verify-no-changes --no-restore`：通过。
  - 启动冒烟：Release 应用启动运行 8 秒保持存活，终止后无残留进程。
- 说明：界面交互（输入、保存、摘要显示、禁用状态）由视图模型测试与启动冒烟覆盖，未进行人工逐项点击验证；未在真实游戏中验证 `-Xmx` 实际生效与内存占用。
