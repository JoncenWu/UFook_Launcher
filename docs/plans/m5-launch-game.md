# M5 启动游戏 · 开发计划

| 项目 | 内容 |
| --- | --- |
| 状态 | 已完成（2026-12-23） |
| 对应路线图 | M5 启动游戏（见 [ARCHITECTURE.md](../ARCHITECTURE.md#后续模块规划)） |
| 涉及工程 | `UFookLauncher.Core`、`UFookLauncher`、`UFookLauncher.Tests` |
| 前置依赖 | M1 版本清单、M2 下载与校验、M3 账户认证、M4 Java 运行时已完成 |
| 建议分支 | `feat/launch-game` |

## 1. 背景与目标

M1–M4 已能选择版本、下载并校验客户端 / 库文件 / 资源索引、登录离线或 Microsoft 账户、
按版本要求检测并安装 Java 运行时，但主窗口“启动游戏”按钮仍为禁用，版本详情中的
`arguments`、`minecraftArguments` 与 `logging` 字段也尚未解析。本阶段对应路线图“M5 启动游戏”：
按版本 JSON 组装类路径、JVM 参数与游戏参数，提取旧版原生库，启动 Java 游戏进程并把日志转发到界面。

目标：

1. 核心层扩展 `VersionMetadata` 与解析器：解析现代 `arguments.jvm` / `arguments.game`（字符串或带规则的
   对象、值可为字符串或数组）、旧版 `minecraftArguments` 与可选 `logging.client` 日志配置；下载计划加入
   日志配置文件；新增 `UFookLauncher.Core.Launch`：启动计划模型、占位符替换、类路径 / JVM / 游戏参数组装、
   旧版原生库解压清单与 `IGameLauncher` 抽象，全部可脱离网络、进程与文件系统测试。
2. 应用层实现 `NativeLibraryExtractor`（安全解压原生库 JAR，排除指定前缀并清理旧目录）与
   `GameLaunchService`（校验必需文件、准备原生库、启动 Java 进程、重定向 stdout / stderr 并转发日志行、
   取消时终止进程树、返回退出码）。
3. 主窗口启用“启动游戏”与运行中的“停止游戏”，展示启动准备提示与游戏日志；视图模型按所选版本缓存版本详情，
   Microsoft 账户令牌缺失或即将过期时在启动前刷新并保存会话，对缺失文件、网络、超时、格式、认证与进程失败
   给出中文提示；运行期间禁用重复启动、版本下载、Java 检测 / 下载与目录编辑。

## 2. 范围

### 2.1 包含

- 核心层 `UFookLauncher.Core.Minecraft`：
  - `VersionMetadata` 新增 `Arguments`（`VersionArguments`：`Jvm` / `Game` 两个 `VersionArgument` 列表，
    每项含 `Rules` 与 `Values`）、`MinecraftArguments`（旧版参数模板）与 `Logging`（`VersionLogging` /
    `LoggingClientConfig` / `LoggingConfigFile`）。
  - `VersionMetadataParser` 解析 `arguments`（字符串、对象 `{ rules, value }`，值支持字符串或字符串数组；
    复用 `RuleDto` 规则解析并带字段路径报错）、`minecraftArguments` 与 `logging.client`；
    `VersionPaths.LogConfig` 推导 `assets/log_configs/{id}`。
  - `DownloadKind.LogConfig` 与 `DownloadPlanBuilder` 在存在日志配置时加入下载项。
  - 将 `DownloadPlanBuilder.TryResolveNative` 调整为内部共享方法供启动计划复用。
- 核心层 `UFookLauncher.Core.Launch`：
  - `NativeArchive`、`GameLaunchPlan`、`GameLaunchResult`、`IGameLauncher`。
  - `GameLaunchPlanBuilder.Build(metadata, account, javaRuntime, gameDirectory, platform)`：
    - 按平台规则筛选库文件构建类路径（库构件保持顺序并去重，客户端 JAR 置末）；
    - 收集旧版原生库归档与排除前缀；
    - 计算游戏目录、资源目录、资源索引路径、日志配置文件路径与 `versions/{id}/natives`；
    - 替换占位符：`auth_player_name`、`auth_uuid`（无连字符）、`auth_access_token`（离线为 `0`）、
      `user_type`（离线 `legacy` / Microsoft `msa`）、`auth_xuid`、`clientid`、`user_properties`、
      `version_name`、`version_type`、`game_directory`、`assets_root`、`assets_index_name`、
      `launcher_name`、`launcher_version`、`library_directory`、`natives_directory`、`classpath`、
      `classpath_separator`、`path`；未知占位符抛出 `FormatException`；
    - 现代版本按规则求值 `arguments.jvm` / `arguments.game`；日志配置 `argument` 替换 `${path}` 后加入 JVM 参数；
      缺少 `-Djava.library.path=` 或类路径参数时自动补齐；旧版无 `arguments` 时使用默认
      `-Djava.library.path=… -cp <classpath>` 并解析 `minecraftArguments`（空白分隔）作为游戏参数；
    - Microsoft 账户缺少访问令牌时抛出 `InvalidOperationException`。
- 应用层：
  - `Services/NativeLibraryExtractor`：重建原生库目录；逐个读取 ZIP，跳过目录与排除前缀，拒绝绝对路径、
    盘符与 `..` 穿越条目，安全写入并覆盖同名文件；缺失归档抛出 `FileNotFoundException`。
  - `Services/GameLaunchService`（实现 `IGameLauncher`）：校验 Java 可执行文件、类路径文件、原生库归档、
    资源索引与日志配置存在；创建工作目录并提取原生库；以 `UseShellExecute=false`、重定向 stdout / stderr、
    无窗口方式启动 Java 进程并通过 `ArgumentList` 传递参数；按行转发日志；等待退出并返回退出码；
    调用方取消时终止整个进程树并继续抛出 `OperationCanceledException`；进程启动失败包装为
    `InvalidOperationException`。
  - 组合根 `App.axaml.cs` 注入 `GameLaunchService`。
- 视图模型与界面：
  - `MainViewModel` 缓存版本详情（供 Java 要求解析与启动共用），新增 `GameLogLines` / `GameLogText`（最多保留
    500 行）、`IsGameRunning`、`LaunchHintText`、`LaunchGameCommand`（含取消命令 `LaunchGameCancelCommand`）。
  - 启动前对 Microsoft 会话按过期时间提前 5 分钟判断并调用 `MicrosoftAuthFlow.RefreshAsync`，更新
    `CurrentAccount` 并保存；未配置认证流程或刷新失败给出提示；刷新保存失败不启动游戏。
  - 启动命令仅在已选版本、已登录账户、已匹配 Java 且没有下载 / 检测 / 安装任务时可用；运行期间禁用
    重复启动、版本清单加载与切换、版本下载、Java 检测 / 下载、游戏目录保存与恢复默认。
  - 错误映射：缺少游戏文件 / Java 可执行文件、网络失败、超时、参数或版本格式错误、认证失败与保存失败、
    进程启动 / 文件读写失败均有中文提示；非零退出码显示异常退出提示；取消显示已停止且不视为错误。
  - `MainWindow.axaml`：底部“启动游戏”启用并绑定命令、运行中显示“停止游戏”与启动提示；左侧新增
    “游戏日志”只读文本框（只读、自动换行、垂直滚动）；运行期间按视图模型属性禁用目录编辑与版本切换。
- 核心层、应用层与视图模型单元测试，以及 README / ARCHITECTURE / CHANGELOG 同步。

### 2.2 不包含（非目标）

- 不下载 `assets/objects` 资源对象与旧版 `virtual` 资源映射（仍归后续资源模块；缺失时声音等资源可能不可用，
  但客户端、库文件、资源索引与日志配置齐全即可启动）。
- 不解析或应用自定义 JVM 参数、内存设置、窗口分辨率 / quickPlay 等 feature 参数与 `arguments.default-user-jvm`；
  仅按默认 feature（全部关闭）求值规则并使用 JVM 默认值。
- 不做皮肤 / 披风、Realms、自动更新、崩溃分析、启动器自更新与多实例管理；不实现运行中账户刷新调度。
- 不实现 Java 版本要求不符时的二次校验（由 M4 匹配结果与 `GameLaunchPlanBuilder` 使用所选运行时）；
  不重新校验游戏文件哈希（仅检查存在性，完整性由 M2 下载校验负责）。
- 不支持处理进程标准输入（stdin），不向游戏注入额外参数；不实现日志文件落盘。

## 3. 现状基线

| 位置 | 现状 |
| --- | --- |
| `src/UFookLauncher.Core` | 版本清单 / 详情解析缺少 `arguments` / `minecraftArguments` / `logging`；已有规则求值、下载计划、Java 运行时选择与账户模型 |
| `src/UFookLauncher` | `VersionInstallService` 下载客户端、资源索引、库与旧版原生库；`ProcessJavaRuntimeProbe` 提供进程探测模式；无启动参数组装与游戏进程服务 |
| 视图模型与界面 | 主窗口“启动游戏”按钮禁用；有状态栏、版本下载、Java 运行时区域、账户与游戏目录设置；无游戏日志区域 |
| `tests/UFookLauncher.Tests` | 394 项通过；使用伪 HTTP、临时目录、伪安装器与伪检测器测试 |

## 4. 总体方案

```text
点击“启动游戏”
MainViewModel
  ├─ 取缓存或 IVersionMetadataSource.FetchAsync(selectedVersion)
  ├─ Microsoft 账户且令牌缺失 / 5 分钟内过期 → MicrosoftAuthFlow.RefreshAsync → 保存会话
  ├─ GameLaunchPlanBuilder.Build(metadata, account, SelectedJavaRuntime, GameDirectory, platform)
  │    ├─ 规则求值库文件 → 类路径（库 + 客户端 JAR）
  │    ├─ 旧版 natives 映射 → NativeArchive 列表与排除前缀
  │    ├─ 参数模板 + 占位符替换 + 日志配置参数 → Arguments（JVM 参数 + 主类 + 游戏参数）
  │    └─ GameLaunchPlan（Java 路径、工作目录、natives 目录、必需文件路径）
  └─ IGameLauncher.LaunchAsync(plan, Progress<string>, ct)
       GameLaunchService
         ├─ 校验 Java、类路径、原生库、资源索引、日志配置存在
         ├─ NativeLibraryExtractor：清空并重建 versions/{id}/natives，安全解压原生库
         ├─ Process.Start(java, ArgumentList)：重定向 stdout / stderr，无窗口
         ├─ 按行转发日志 → GameLogLines / GameLogText（上限 500 行）
         └─ 等待退出返回退出码；取消 → Kill(entireProcessTree) → OperationCanceledException
```

## 5. 核心层设计

| 类型 | 职责 |
| --- | --- |
| `VersionArguments`、`VersionArgument` | 现代版本 `arguments.jvm` / `arguments.game`（规则 + 参数值列表） |
| `VersionLogging`、`LoggingClientConfig`、`LoggingConfigFile` | 版本 JSON `logging.client` 日志配置参数与文件信息 |
| `VersionMetadata`（扩展） | 新增 `Arguments`、`MinecraftArguments`、`Logging` |
| `VersionMetadataParser`（扩展） | 解析 `arguments` / `minecraftArguments` / `logging`，保持严格校验与字段路径错误信息 |
| `VersionPaths.LogConfig`（新增） | 日志配置文件相对路径 `assets/log_configs/{id}` |
| `NativeArchive`、`GameLaunchPlan`、`GameLaunchResult`、`IGameLauncher` | 启动计划、原生库归档、退出结果与启动抽象 |
| `GameLaunchPlanBuilder` | 纯函数组装类路径、JVM / 游戏参数、占位符与必需路径 |

关键规则：

- `arguments` 条目值必须为非空字符串或非空字符串数组；对象条目标题缺失 `value`、`value` 类型错误或规则非法时
  抛出带 `arguments.{jvm|game}[i]` 路径的 `FormatException`。
- 规则求值时 feature 全部视为关闭；旧版 `minecraftArguments` 以空白分隔为参数列表后逐个替换占位符。
- 类路径分隔符按目标平台确定：`windows` 为 `;`，其余为 `:`；相对路径统一使用 `/` 并基于游戏目录绝对路径拼接。
- 占位符 `auth_uuid` 使用无连字符的 32 位十六进制 UUID；离线账户访问令牌为 `0`、`user_type` 为 `legacy`；
  Microsoft 账户访问令牌取自会话、`user_type` 为 `msa`。
- 启动计划不访问网络与文件系统；必需文件是否存在由应用层启动服务检查。

## 6. 应用层设计

### 6.1 原生库提取

- `NativeLibraryExtractor.Extract(nativesDirectory, archives)`：校验路径非空；若目录已存在先递归删除后重新创建；
  对每个归档检查存在并用 `ZipFile.OpenRead` 遍历条目：
  - 跳过目录条目与匹配任一排除前缀（按 `/` 规范化）的条目；
  - 条目路径为绝对路径、包含盘符或 `.` / `..` 片段时抛出 `InvalidDataException`；
  - 目标路径必须位于原生库目录内，创建父目录并覆盖写入。
- 缺失归档抛出 `FileNotFoundException`，提示先下载并校验版本。

### 6.2 游戏进程启动

- `GameLaunchService.LaunchAsync(plan, logProgress, cancellationToken)`：
  - 取消令牌已取消时立即抛出 `OperationCanceledException`；
  - 校验 Java 可执行文件与计划必需文件（类路径项、原生库归档、资源索引、日志配置）存在；
  - 创建工作目录并提取原生库；
  - 以 `ProcessStartInfo`（`UseShellExecute=false`、`CreateNoWindow=true`、重定向 stdout / stderr、UTF-8 解码、
    `ArgumentList` 逐个传入参数）启动 Java 进程；启动异常包装为 `InvalidOperationException`；
  - 两个异步读取任务按行回报日志；等待进程退出并等待读取完成；返回退出码；
  - 取消时调用 `Kill(entireProcessTree: true)`，等待退出（最长约 5 秒）后继续抛出取消异常。
- `App.axaml.cs` 创建 `GameLaunchService` 并注入 `MainViewModel`。

### 6.3 视图模型与界面

- `MainViewModel`：
  - 版本详情缓存 `_versionMetadataCache`（按版本 id），`ResolveRequiredJavaMajorAsync` 与启动共用；
  - `IsGameRunning` 贯穿启动准备与进程运行，`LaunchGameCommand`（含取消命令）配合
    `LaunchHintText` 展示当前可启动状态或缺失步骤；
  - 启动日志 `GameLogLines` 与 `GameLogText` 最多保留 500 行；启动时清空并写入启动器提示行；
  - `EnsureLaunchAccountAsync`：离线账户直接使用；Microsoft 账户在无访问令牌、无过期时间或过期时间
    在 5 分钟内时刷新并保存；未配置认证流程或刷新后保存失败时抛出带中文说明的异常；
  - 错误映射如 2.1 所述；取消运行显示“已停止 … 的运行。”；非零退出码显示“游戏进程异常退出（退出码 n）。”
- `MainWindow.axaml`：左侧新增只读日志文本框；底部启用“启动游戏”、运行中显示“停止游戏”和提示；
  `IsGameDirectoryEditingEnabled` / `IsVersionSelectionEnabled` 控制目录输入 / 浏览与版本列表可用性；
  运行期间命令禁用状态由 `CanExecute` 驱动。

## 7. 分步实施

- [x] 步骤 1：核心层版本详情扩展（arguments / minecraftArguments / logging）、日志配置下载项、启动计划模型与构建器及核心测试
- [x] 步骤 2：应用层原生库提取、进程启动服务与测试
- [x] 步骤 3：视图模型启动 / 停止命令、令牌刷新、日志与错误映射，主窗口日志与按钮区域及视图模型测试
- [x] 步骤 4：格式 / 构建 / 测试校验、启动冒烟、真实版本元数据启动参数探测与真实 Java 进程启动探测
- [x] 步骤 5：README / ARCHITECTURE / CHANGELOG 与计划状态同步，按逻辑提交并推送

## 8. 测试计划

| 测试 | 覆盖点 |
| --- | --- |
| `Minecraft/VersionMetadataParserTests`（扩展） | `arguments` 字符串 / 对象 / 数组值 / 规则、空或非法条目、`minecraftArguments`、`logging.client` 与非法文件 / 地址 / 大小 |
| `Minecraft/DownloadPlanBuilderTests`（扩展） | 日志配置下载项、路径与 SHA-1，无日志时行为不变 |
| `Launch/GameLaunchPlanBuilderTests` | 现代参数与占位符、日志配置参数、规则与 feature 过滤、类路径顺序 / 去重 / 平台分隔符、旧版 `minecraftArguments` 与原生库清单、未知占位符、缺失启动参数、账户与输入校验 |
| `Services/NativeLibraryExtractorTests` | 解压文件、排除前缀、清理旧目录、缺失归档、路径穿越拒绝 |
| `Services/GameLaunchServiceTests` | 缺失 Java / 游戏文件、真实子进程（stdout / stderr / 退出码）、取消终止进程、启动失败包装 |
| `ViewModels/MainViewModelTests`（扩展） | 启动命令启用条件与提示、成功启动日志 / 退出码 0、非零退出、取消、Microsoft 令牌刷新与保存、未配置认证流程、缺少令牌、元数据 / 网络 / 超时 / 格式 / 文件 / 进程错误映射、日志行上限、运行期间其他命令禁用 |

## 9. 风险与缓解

| 风险 | 缓解 |
| --- | --- |
| 现代 / 旧版本参数格式差异 | 同时支持 `arguments`（含规则与 feature 关闭）与 `minecraftArguments`；真实 1.21.4 / 26.4.1 / 1.8.9 结构探测验证；单测覆盖两种格式 |
| 参数或路径含空格 / 特殊字符 | 使用 `ProcessStartInfo.ArgumentList` 逐个传参，类路径和路径均以绝对路径构造，不手工拼接命令行 |
| 旧版原生库解压越界或残留旧 DLL | 逐条目校验目标位于原生库目录内；提取前清空目录；排除前缀跳过；非法条目抛错且不执行 |
| 游戏日志量大或阻塞管道 | stdout / stderr 异步按行读取并转发，同时等待两者结束避免管道缓冲死锁；界面日志保留上限 500 行 |
| 取消启动后残留进程 | 取消时 `Kill(entireProcessTree: true)` 并等待退出；取消异常不视为错误 |
| Microsoft 访问令牌过期 | 启动前按 5 分钟余量检查并刷新后保存；未配置流程或刷新失败给出明确提示并中止启动 |
| 游戏文件缺失或目录变更 | 启动前检查 Java、类路径、原生库、资源索引与日志配置存在，提示先下载并校验版本 |
| 资源对象缺失 | 在范围与文档中说明本阶段不下载 `assets/objects`，声音等资源可能缺失，后续资源模块补齐 |

## 10. 验收标准

1. 选择版本、登录账户、检测并匹配 Java 后“启动游戏”可用；现代与旧版版本的类路径、JVM 参数与游戏参数按规则与占位符正确组装。
2. 启动前缺失文件、Java 不可用或令牌过期均给出明确中文提示；Microsoft 令牌过期时可自动刷新并持久化新会话后启动。
3. 游戏进程启动后 stdout / stderr 日志按行显示在“游戏日志”区域，进程退出后显示退出码；取消运行时进程树被终止并显示已停止。
4. 运行期间重复启动、版本下载、Java 操作与目录编辑被禁用；失败或取消后可再次操作。
5. 新增测试全部通过，Release 构建 0 警告，`dotnet format --verify-no-changes` 通过，启动冒烟无异常；真实元数据探测确认 1.21.4 / 26.4.1 / 1.8.9 参数组装，真实 Java 进程探测确认日志转发与退出码。
6. README、ARCHITECTURE、CHANGELOG 与计划状态同步，提交记录按核心 / 应用与界面 / 文档拆分。

## 11. 实施结果

已完成（2026-12-23）。

- 核心层：`VersionMetadata` 扩展 `Arguments` / `MinecraftArguments` / `Logging` 与对应模型；`VersionMetadataParser` 新增 `arguments`（字符串、规则对象、字符串或字符串数组值）、`minecraftArguments` 与 `logging.client` 解析并保持带字段路径的严格校验；`VersionPaths.LogConfig` 与 `DownloadKind.LogConfig` 纳入下载计划；新增 `UFookLauncher.Core.Launch`（`NativeArchive`、`GameLaunchPlan`、`GameLaunchResult`、`IGameLauncher`、`GameLaunchPlanBuilder`），完成类路径去重与客户端 JAR 置末、原生库归档收集、占位符替换、日志配置参数、现代规则参数与旧版 `minecraftArguments` 组装。
- 应用层：新增 `NativeLibraryExtractor`（清空重建目录、排除前缀、拒绝绝对路径 / 盘符 / `..` 穿越条目、缺失归档报错）与 `GameLaunchService`（校验必需文件、提取原生库、`ArgumentList` 无窗口启动、stdout / stderr 按行转发、退出码返回、取消终止进程树）；`App.axaml.cs` 注入 `GameLaunchService`。
- 视图模型与界面：`MainViewModel` 新增版本详情缓存、`LaunchGameCommand` / `LaunchGameCancelCommand`、`IsGameRunning`、`LaunchHintText`、游戏日志（上限 500 行）、Microsoft 令牌启动前 5 分钟余量刷新与保存及完整错误映射；主窗口新增“游戏日志”只读区域、启用“启动游戏”并在运行时显示“停止游戏”，运行期间禁用重复启动、版本下载 / 切换、Java 操作与目录编辑。
- 验证结果：
  - `dotnet build UFookLauncher.slnx -c Release`：成功，0 警告 0 错误。
  - `dotnet test UFookLauncher.slnx -c Release --no-build`：452 项全部通过（本阶段新增 58 项）。
  - `dotnet format UFookLauncher.slnx --verify-no-changes --no-restore`：通过。
  - 启动冒烟：Release 构建应用运行 10 秒无错误输出，退出后无残留进程。
  - 真实版本元数据探测（Windows x64 平台、离线与 Microsoft 账户）：
    - 1.21.4：33 个参数、85 个类路径项、0 个原生库归档，日志配置 `client-1.21.2.xml`；占位符全部替换，离线 `userType=legacy` / 访问令牌 `0`，Microsoft `userType=msa` / 访问令牌取自会话。
    - 26.4.1：35 个参数、76 个类路径项、0 个原生库归档，日志配置 `client-1.21.2.xml`；该版本 `arguments.game` 已不再包含 `userType` / `userProperties`，其余占位符替换正确。
    - 1.8.9：23 个参数、32 个类路径项、4 个原生库归档，日志配置 `client-1.7.xml`；使用 `minecraftArguments` 模板并解析出 `--userProperties {}`、`--userType legacy` 等参数。
  - 真实 Java 进程探测（本机 Microsoft OpenJDK 25.0.4）：`GameLaunchService` 以单文件源码程序验证退出码 0 与 7 均正确返回，stdout / stderr 行完整转发；运行中取消约 1 秒内抛出 `OperationCanceledException` 且无残留 `java` 进程。
  - 临时探测工程与日志位于 `.workbuddy/tmp/`，验证后已清理。
