# 架构说明

本文档描述 UFook Launcher 的分层结构、依赖规则以及后续功能的规划方向。

## 设计目标

1. **跨平台一致**：Windows、macOS、Linux 共用同一套代码，平台差异被隔离在少数适配点。
2. **核心与界面解耦**：所有与启动器业务相关的逻辑位于 `UFookLauncher.Core`，不依赖任何 UI 框架，可独立测试。
3. **可测试性**：涉及平台环境（操作系统、目录、文件系统）的逻辑以参数形式注入，测试不依赖真实用户环境。
4. **可演进**：当前处于早期开发阶段，后续模块按清晰边界逐步接入，不预先编写无用的抽象。

## 模块划分

```text
┌─────────────────────────────────────────────────┐
│  src/UFookLauncher（Avalonia 桌面应用）           │
│  Views（AXAML）  ←绑定→  ViewModels  ──▶ Services │
└──────────────────────────┬──────────────────────┘
                           │ 项目引用
┌──────────────────────────▼──────────────────────┐
│  src/UFookLauncher.Core（核心库，无 UI 依赖）     │
│  LauncherInfo · Minecraft/ · Paths/ · Hashing/  │
│  Accounts/ · Configuration/ · Java/ · Launch/   │
└─────────────────────────────────────────────────┘
                           ▲
                           │ 项目引用
┌──────────────────────────┴──────────────────────┐
│  tests/UFookLauncher.Tests（xUnit 单元测试）       │
└─────────────────────────────────────────────────┘
```

### `src/UFookLauncher`（表现层）

- 入口：`Program.cs` 配置 Avalonia 应用构建器（平台探测、Inter 字体、开发者工具）。
- 组合根：`App.axaml.cs` 创建三个复用的 `HttpClient`（清单获取约 15 秒、文件下载约 10 分钟、
  账户认证约 30 秒超时），注入 `HttpVersionManifestSource`、`HttpVersionMetadataSource`、
  `VersionInstallService`、`SystemJavaRuntimeDetector`、`JavaRuntimeInstallService`、`GameLaunchService`、
  `JsonAccountStore`、`JsonConfigStore`、可选的 `MicrosoftAuthFlow`（客户端 ID 取自环境变量
  `UFOOKLAUNCHER_MS_CLIENT_ID`，未配置时为 `null`）与 `MainViewModel` 后创建主窗口，退出时一并释放。
  版本详情与 Adoptium 查询复用 15 秒清单客户端，Java 运行时归档下载复用 10 分钟下载客户端。
- 视图：`Views/` 下的 AXAML，启用编译绑定（`x:DataType`），不包含业务逻辑；主窗口左侧提供账户区域
  （当前账户、离线用户名输入与登录、微软登录 / 取消及设备码提示、退出账户）、游戏目录设置
  （绝对路径输入、浏览 / 保存目录 / 恢复默认按钮及当前生效目录文本）、启动设置
  （最小 / 最大内存、自定义 JVM / 游戏参数输入、保存按钮及当前生效摘要）、Java 运行时区域
  （检测并匹配 / 下载 / 取消按钮、进度条与进度文本、需求说明、匹配结论与检测列表）与“游戏日志”只读区域
  （自动换行、垂直滚动），右侧提供版本清单加载、类型筛选与版本号搜索、版本选择与已安装标记、下载并校验按钮、进度条、取消按钮、状态 / 错误提示，
  以及底部的启动提示、“启动游戏”与运行中（含启动准备阶段）可见的“停止游戏”按钮；右侧进度条与进度文本同时用于手动下载和启动前自动准备；
  窗口打开时触发已保存配置与账户恢复。
  “浏览…”按钮事件由代码隐藏调用 Avalonia `StorageProvider` 的目录选择器并把路径交给视图模型。
- 视图模型：`ViewModels/` 基于 `CommunityToolkit.Mvvm`（`ObservableObject`、`[ObservableProperty]`、`[RelayCommand]`）；
  `VersionListItem` 封装清单条目并暴露类型标签、UTC 发布日期与可观察的“已安装”标记，`VersionTypeOption`
  提供类型筛选下拉选项，`MainViewModel` 负责搜索 / 筛选、与扫描结果同步已安装标记并维持选中项与 Java 匹配状态；
  `MainViewModel` 同时维护启动设置输入缓冲（`MinimumMemoryText` / `MaximumMemoryText` / `ExtraJvmArgumentsText` /
  `ExtraGameArgumentsText`）、`SaveLaunchSettingsCommand` 与 `LaunchSettingsSummary`，仅已保存设置进入启动计划。
  “启动游戏”仅要求已选版本与已登录：`LaunchGameAsync` 在启动前自动调用 `IVersionInstaller` 校验并补全版本文件，
  通过 `IJavaRuntimeDetector` 匹配、缺失时由 `IJavaRuntimeInstaller` 自动下载 Java 运行时，准备阶段以 `IsPreparingGame`
  驱动统一进度区域并允许取消，随后刷新 Microsoft 令牌、组装启动计划并运行游戏。
- 服务：`Services/HttpVersionManifestSource` 通过 `HttpClient` 获取 Mojang 版本清单并交由核心层解析；
  `Services/VersionInstallService` 实现版本文件安装：复用已校验文件、并发下载并流式计算 SHA-1、
  临时文件校验通过后原子替换，支持进度回报与取消；同时先校验并解析资源索引（`AssetIndexParser`），
  把按哈希去重后的资源对象纳入同一并发队列，下载完成后对旧版索引调用 `Services/LegacyAssetMapper`
  生成 `assets/virtual/{id}/` 或 `resources/` 副本（目标已存在且 SHA-1 一致时跳过）；
  `Services/JsonAccountStore` 将当前账户会话以版本化 JSON 存入用户应用数据目录（临时文件原子替换、
  Unix `0600`、损坏文件视为未登录）；`Services/JsonConfigStore` 将启动器配置保存到同一目录的
  `config.json`（临时文件原子替换、缺失或损坏时回退默认游戏目录；当前写入版本 2，保存游戏目录与启动设置，
  兼容读取版本 1）；
  `Services/HttpMicrosoftAuthTransport` 实现设备码、令牌轮询 /
  刷新、Xbox Live、XSTS、Minecraft 登录与档案获取各步骤的 HTTP 请求与严格响应解析；
  `Services/HttpVersionMetadataSource` 获取并解析版本详情 JSON（校验 `id` 一致）；
  `Services/SystemJavaRuntimeCandidateProvider` 按托管运行时、`JAVA_HOME`、`PATH`、平台常见目录收集
  候选，`Services/ProcessJavaRuntimeProbe` 执行 `java -version`（5 秒超时、取消时终止进程），
  `Services/SystemJavaRuntimeDetector` 探测并汇总带来源的可用运行时；
  `Services/HttpAdoptiumJavaRuntimeSource` 查询 Adoptium 最新 JRE 资产并筛出主版本匹配项；
  `Services/JavaRuntimeInstallService` 复用有效托管运行时或流式下载归档并校验 SHA-256、安全解压
  ZIP / tar.gz、归一化顶层目录、原子替换 `<游戏目录>/runtime/java-{major}` 并探测校验主版本；
  `Services/NativeLibraryExtractor` 清空并重建 `versions/{id}/natives` 后按排除前缀安全解压旧版原生库归档
  （拒绝绝对路径、盘符与 `..` 穿越条目）；`Services/GameLaunchService` 实现 `IGameLauncher`：校验 Java、
  类路径、资源索引、日志配置与原生库归档存在，提取原生库，以 `ArgumentList` 无窗口启动 Java 进程并重定向
  stdout / stderr，按行串行转发日志，等待退出返回退出码，取消时终止整个进程树；
  `Services/InstalledVersionScanner` 扫描 `<游戏目录>/versions/{id}` 下同时存在 `{id}.json` 与 `{id}.jar`
  的版本号（不可读目录与非法名称安全跳过），供界面标记“已安装”。
- `ViewLocator`：按命名约定将 `XxxViewModel` 映射到 `XxxView`（供后续页面导航使用）。

### `src/UFookLauncher.Core`（核心库）

当前包含：

| 命名空间 | 类型 | 职责 |
| --- | --- | --- |
| `UFookLauncher.Core` | `LauncherInfo` | 产品名称与版本号（来自程序集版本） |
| `UFookLauncher.Core.Minecraft` | `GameVersion` | Minecraft 正式版版本号解析与比较 |
| `UFookLauncher.Core.Minecraft` | `VersionManifest`、`VersionManifestLatest`、`VersionEntry` | 版本清单模型（`latest` 信息与版本条目） |
| `UFookLauncher.Core.Minecraft` | `VersionManifestParser` | 版本清单 JSON 解析（`System.Text.Json` 源生成，纯函数） |
| `UFookLauncher.Core.Minecraft` | `IVersionManifestSource`、`IVersionMetadataSource` | 版本清单与版本详情数据源抽象（HTTP 实现位于应用层） |
| `UFookLauncher.Core.Minecraft` | `VersionMetadata`、`DownloadInfo`、`AssetIndexInfo`、`JavaVersionInfo`、`Library`、`LibraryDownloads`、`LibraryRule`、`RuleAction`、`OsCondition` | 版本详情模型（下载信息、库条目、平台规则与 `natives` 映射） |
| `UFookLauncher.Core.Minecraft` | `VersionArguments`、`VersionArgument`、`VersionLogging`、`LoggingClientConfig`、`LoggingConfigFile` | 现代 `arguments.jvm` / `arguments.game`（规则 + 参数值列表）、旧版 `minecraftArguments` 与 `logging.client` 日志配置模型 |
| `UFookLauncher.Core.Minecraft` | `VersionMetadataParser` | 版本详情 JSON 解析（源生成、字段与路径校验，兼容旧版 `disallow`，解析 `arguments` / `minecraftArguments` / `logging`） |
| `UFookLauncher.Core.Minecraft` | `PlatformInfo`、`RuleEvaluator` | 运行平台信息与库规则求值（操作系统、架构、版本正则、feature） |
| `UFookLauncher.Core.Minecraft` | `VersionPaths` | 版本相关相对路径推导与路径段 / 相对路径安全校验（含资源对象 `assets/objects/{前两位}/{hash}` 与 SHA-1 哈希校验） |
| `UFookLauncher.Core.Minecraft` | `VersionTypeSelection`、`VersionListFilter`、`IInstalledVersionScanner` | 版本列表类型筛选范围、按版本号关键词与类型筛选条目并推导类型中文标签的纯函数、已安装版本号扫描抽象 |
| `UFookLauncher.Core.Minecraft` | `AssetObject`、`AssetIndex`、`AssetIndexParser` | 资源索引模型（资源名 → 哈希 / 大小、`virtual`、`map_to_resources`）与严格解析（源生成、资源名安全路径校验、哈希归一化小写） |
| `UFookLauncher.Core.Minecraft` | `AssetDownloadPlanBuilder`、`LegacyAssetCopy`、`AssetLayoutPlanner` | 按哈希去重的资源对象下载项（`assets/objects/...` 与官方资源地址）及旧版虚拟资源 / `resources` 目录副本计划 |
| `UFookLauncher.Core.Minecraft` | `DownloadKind`、`DownloadItem`、`DownloadPlan`、`DownloadPlanBuilder` | 下载计划模型与按平台生成下载计划的纯函数（含客户端、库、资源索引、日志配置与旧版原生库） |
| `UFookLauncher.Core.Minecraft` | `IVersionInstaller`、`VersionInstallProgress`、`VersionInstallResult` | 版本文件安装抽象及进度 / 结果模型 |
| `UFookLauncher.Core.Hashing` | `Sha1Hash`、`HashMismatchException` | SHA-1 计算、比较、十六进制校验与校验失败异常 |
| `UFookLauncher.Core.Paths` | `GameDirectoryResolver`、`OperatingSystemKind` | 按平台推导默认游戏目录 |
| `UFookLauncher.Core.Configuration` | `GameDirectoryPath` | 游戏目录绝对路径校验与规范化（空白、非法字符、`..`、末尾分隔符、根路径） |
| `UFookLauncher.Core.Configuration` | `LauncherConfig`、`LauncherConfigJson`、`IConfigStore` | 启动器配置模型（游戏目录与启动设置）、版本化 JSON 协议（源生成、严格校验；写入版本 2 并兼容读取版本 1）与存储抽象 |
| `UFookLauncher.Core.Accounts` | `AccountKind`、`PlayerProfile`、`AccountSession`、`OfflineAccount` | 账户类型、玩家档案、会话模型、离线用户名校验与 Java 兼容离线 UUID |
| `UFookLauncher.Core.Accounts` | `AccountSessionJson`、`IAccountStore` | 带版本号的会话 JSON 协议（严格校验、源生成）与存储抽象 |
| `UFookLauncher.Core.Accounts` | `MicrosoftAuthOptions`、`MicrosoftAuthEndpoints`、`DeviceCodeChallenge`、`MicrosoftTokenPollResult`、`XboxLiveToken`、`XboxXstsToken`、`MinecraftAccessToken`、`MicrosoftAuthException` | Microsoft 设备码认证配置、端点、响应模型与错误类型 |
| `UFookLauncher.Core.Accounts` | `IMicrosoftAuthTransport`、`MicrosoftAuthFlow` | 认证步骤传输抽象与设备码轮询 / 刷新编排（HTTP 实现位于应用层） |
| `UFookLauncher.Core.Launch` | `NativeArchive`、`GameLaunchPlan`、`GameLaunchResult`、`IGameLauncher` | 启动计划（Java 路径、工作目录、原生库目录、必需文件路径、类路径、参数、原生库归档）、退出结果与启动抽象 |
| `UFookLauncher.Core.Launch` | `GameLaunchPlanBuilder` | 纯函数组装启动计划：规则筛选类路径与原生库、占位符替换、日志配置参数、现代 `arguments` 与旧版 `minecraftArguments`、自动补齐 `-Djava.library.path` / `-cp`，并按可选 `GameLaunchSettings` 追加 `-Xms` / `-Xmx` 与自定义 JVM / 游戏参数 |
| `UFookLauncher.Core.Launch` | `ArgumentLineSplitter`、`GameLaunchSettings` | 命令行参数拆分纯函数（空白分隔、单 / 双引号分组、反斜杠字面、未闭合引号报错）与启动设置模型（最小 / 最大内存 64–1048576 MB、参数校验规范化、`TryParse` 文本解析） |
| `UFookLauncher.Core.Java` | `JavaVersion`、`JavaVersionOutputParser` | Java 版本解析与比较、`java -version` 输出解析 |
| `UFookLauncher.Core.Java` | `JavaRuntimeInfo`、`JavaRuntimeSource`、`JavaRuntimeCandidate`、`JavaRuntimeSelector` | 运行时描述与来源、候选模型、按版本要求选择运行时（缺 `javaVersion` 回退 8） |
| `UFookLauncher.Core.Java` | `JavaRuntimeLayout` | 托管运行时目录 `runtime/java-{major}` 与可执行文件相对路径 |
| `UFookLauncher.Core.Java` | `AdoptiumEndpoints`、`AdoptiumPlatform`、`AdoptiumJavaRuntimeParser`、`JavaRuntimeRelease`、`JavaArchiveKind` | Adoptium API 端点与平台参数映射、最新资产 JSON 解析（源生成、严格校验）与发行版模型 |
| `UFookLauncher.Core.Java` | `IJavaRuntimeSource`、`IJavaRuntimeProbe`、`IJavaRuntimeDetector`、`IJavaRuntimeInstaller`、`JavaRuntimeInstallProgress`、`JavaRuntimeInstallStage` | 运行时查询、探测、检测与安装抽象，阶段进度模型 |
| `UFookLauncher.Core.Java` | `JavaRuntimeUnavailableException`、`JavaRuntimeChecksumException` | 无可用发行版与 SHA-256 校验失败异常 |

依赖规则：

- **不得**引用 Avalonia、CommunityToolkit.Mvvm 或其他 UI 相关包。
- 核心层仅使用 BCL（`System.Text.Json`、`System.Security.Cryptography`、`System.Runtime.InteropServices` 等），
  不直接访问网络或文件系统；平台相关的输入（`homeDirectory`、`appDataDirectory`、`PlatformInfo`）通过
  方法参数传入，仅在最外层提供 `ResolveForCurrentUser()` / `PlatformInfo.Current` 之类的便捷入口读取真实环境。

### `tests/UFookLauncher.Tests`（测试）

- 目录结构与源码保持镜像：核心层对应 `Minecraft/`、`Paths/`、`Hashing/`、`Accounts/`、`Configuration/`、`Java/`、`Launch/`，应用层对应 `Services/`、`ViewModels/`。
- 使用 xUnit，通过 `[Theory]` + `[InlineData]` / `[MemberData]` 覆盖边界条件。
- 除引用 `UFookLauncher.Core` 外，同时引用 `UFookLauncher` 以覆盖应用层服务与视图模型；
  HTTP 相关测试通过自定义 `HttpMessageHandler` 伪造响应，安装测试使用临时目录，认证流程使用内存伪传输，
  不访问真实网络与用户环境。

## 关键决策

| 决策 | 选型 | 理由 |
| --- | --- | --- |
| UI 框架 | Avalonia 12 | 成熟的跨平台 XAML 框架，支持 Windows/macOS/Linux，桌面端体验接近原生 |
| 目标框架 | .NET 11（`net11.0`） | 与当前 SDK 及运行时一致，可使用最新语言与运行时特性 |
| MVVM 实现 | CommunityToolkit.Mvvm | 源生成器驱动的属性与命令，减少样板代码，社区广泛使用 |
| 包版本管理 | NuGet 中央包版本管理 | 多项目共享版本，升级只需修改一处 |
| 解决方案格式 | `.slnx` | 简洁的 XML 解决方案格式，兼容 `dotnet` CLI 与现代 IDE |
| 版本清单解析 | `System.Text.Json` 源生成 | BCL 内置无需新包；源生成上下文对裁剪与 NativeAOT 友好 |
| 下载完整性校验 | SHA-1 流式校验 + `*.part` 临时文件校验通过后原子替换 | 与 Mojang 元数据一致；校验失败不覆盖已有文件、不留下半成品 |
| 并发下载 | `Parallel.ForEachAsync`（默认 4 并发） | 库文件较多时缩短总耗时，并发上限可控且支持取消 |
| 下载客户端 | 组合根独立 `HttpClient`（约 10 分钟超时） | 清单获取的 15 秒超时不误伤客户端等大文件，两者共用一个实例复用连接 |
| 已存在文件 | SHA-1 匹配即复用，缺失或损坏项按需下载 | 支持失败重试与增量补齐，避免重复下载 |
| 离线账户 UUID | `MD5("OfflinePlayer:" + 用户名)`，写入版本 3 与 RFC 4122 变体位 | 与 Java `UUID.nameUUIDFromBytes` 完全一致，离线服务器可识别同一玩家 |
| Microsoft 登录方式 | OAuth 2.0 设备码流程，客户端 ID 由环境变量 `UFOOKLAUNCHER_MS_CLIENT_ID` 提供 | 无需内嵌 WebView 或本地回调端口，跨平台实现简单；客户端 ID 不随仓库分发 |
| 认证层职责划分 | 核心层纯逻辑编排 + 应用层 HTTP 传输 | 与 M1 / M2 的“核心纯逻辑 + 应用层 I/O”保持一致，流程可离线测试 |
| 会话存储 | 版本化 JSON + 临时文件原子替换 + Unix `0600` / Windows 用户目录 ACL | 不引入平台凭据库依赖；损坏文件视为未登录；后续可替换 `IAccountStore` 实现 |
| 配置持久化 | 版本化 JSON + 临时文件原子替换 + 绝对路径校验；`GameDirectory` 生效值与输入缓冲分离 | 与账户存储模式一致；配置不含敏感信息故不额外收紧 Unix 权限；损坏文件回退默认目录；浏览 / 输入仅在保存后生效 |
| Java 版本要求与运行时选择 | 读取版本详情 `javaVersion.majorVersion`（缺失回退 8），精确匹配主版本、高版本优先、托管优先 | 与官方启动器行为一致；纯函数选择便于脱机测试；不同主版本互不替代避免不兼容 |
| Java 运行时来源与安装 | Adoptium API v3 最新 Temurin JRE；托管目录 `runtime/java-{major}`；流式 SHA-256 校验后 staging 解压并原子替换 | 跨平台免费官方构建；写入游戏目录托管区域无需管理员权限；校验失败与取消清理临时文件且不破坏已有运行时 |
| Java 探测方式 | 收集候选（托管、`JAVA_HOME`、`PATH`、常见目录）后运行 `java -version`（5 秒超时、取消终止进程） | 以真实输出确认版本与可用性，避免仅凭路径估计；超时与启动失败视为不可用 |
| 启动参数组装 | 核心层纯函数 `GameLaunchPlanBuilder`：规则筛选库与参数、占位符表统一替换、现代 `arguments` 优先并兼容旧版 `minecraftArguments`，缺失时补齐 `-Djava.library.path` 与 `-cp` | 与 Mojang 版本 JSON 结构一致；不访问网络 / 文件系统 / 进程，便于对真实 1.21.4 / 26.4.1 / 1.8.9 元数据逐一验证 |
| 旧版原生库提取 | 每次启动前清空重建 `versions/{id}/natives`，逐条目校验目标位于目录内并跳过排除前缀 | 避免残留旧 DLL 影响加载；阻止恶意或损坏归档路径穿越 |
| 游戏进程与日志 | `ProcessStartInfo.ArgumentList` 逐参传参、无窗口重定向 stdout / stderr 并按行串行转发；取消时 `Kill(entireProcessTree: true)` | 正确处理含空格 / 特殊字符的参数；异步读取防止管道阻塞；取消不残留子进程 |
| 启动前账户会话 | 离线直接启动；Microsoft 账户在访问令牌缺失或 5 分钟内过期时先刷新并保存会话，失败则中止启动 | 避免带过期令牌启动被服务器拒绝；保存失败不继续以免刷新令牌丢失 |
| 日志显示上限 | 视图模型保留最近 500 行并拼接为 `GameLogText` | 控制长日志的内存与界面渲染开销，同时保留最新诊断信息 |
| 启动设置 | 内存（MB，`-Xms` / `-Xmx`）与单行自定义 JVM / 游戏参数保存在 `config.json`；配置协议升级为版本 2 并兼容读取版本 1；参数按空白拆分，单 / 双引号分组且反斜杠按字面处理；自定义参数支持版本占位符并追加在版本参数之后 | 用户内存可覆盖版本自带参数（后出现的同名 JVM 选项生效）；配置带版本号且旧配置无损迁移；引号分组覆盖含空格路径并保留 Windows 反斜杠；位置符合 Java 启动语法 |
| 版本列表筛选与已安装标记 | 核心层 `VersionListFilter` 纯函数按关键词与类型筛选；界面保留全部清单条目、默认仅显示正式版；`InstalledVersionScanner` 以 `{id}.json` + `{id}.jar` 同时存在判定已安装 | 覆盖正式版 / 快照 / 远古版且默认行为与既有版本一致；筛选复用仍可见的列表项实例以保持选中状态与 Java 匹配；已安装判断只读元数据、开销低且不误报半成品 |
| 资源对象下载 | 解析资源索引后按哈希去重，与版本文件共用同一并发下载与 SHA-1 校验流程；URL 由哈希推导为 `resources.download.minecraft.net/{前两位}/{hash}` | 旧版索引常出现多个名称共享同一对象（如 1.8 索引 734 个名称对应 722 个对象），去重避免重复下载；不信任索引中的额外地址字段 |
| 旧版资源映射 | 下载完成后按索引标志复制对象到 `assets/virtual/{id}/{资源名}`（`virtual`）或 `resources/{资源名}`（`map_to_resources`）；目标 SHA-1 一致则跳过，否则 `.part` 原子替换 | 兼容旧版客户端读取虚拟资源 / 资源目录的方式；重复安装无需重新复制，副本损坏时可自动修复 |
| 发布形态 | 自包含单文件 + 内置原生库（首次运行解压）+ 单文件压缩 + Release 剔除 PDB | 用户无需安装 .NET 或处理散落依赖；三个 RID 各产出一个约 50 MB 的可执行文件，归档约 43–45 MB |
| 发布触发与产物 | 推送 `v*.*.*` 标签 → 原生 Windows / Linux / macOS 矩阵构建 → 版本化归档与 `SHA256SUMS.txt` → GitHub Release | 原生构建保留 Linux 执行权限并确保平台二进制正确；版本化文件名便于归档与核对；校验和便于验证完整性 |
| 发布说明 | 优先使用仓库内 `docs/releases/{tag}.md`，缺失时创建回退 `--generate-notes`；重复运行更新标题与说明并覆盖上传 | 发布说明随仓库评审与版本化；工作流重跑幂等，已发布标签不移动，修复递增补丁版本 |
| 一键启动自动准备 | “启动游戏”仅要求已选版本与已登录；启动前始终调用 `IVersionInstaller.InstallAsync` 校验并补全版本文件（本地 SHA-1 复用有效项），再检测匹配 Java，缺失时自动调用 `IJavaRuntimeInstaller.EnsureInstalledAsync`；准备阶段 `IsPreparingGame` 与手动下载共用进度区域，取消语义按是否已调用 `LaunchAsync` 区分 | 将“下载校验 → 匹配 / 下载 Java → 启动”合并为一次操作，减少漏步与运行期缺文件失败；自动补全只在本地校验失败时下载，已完整文件不重复传输；手动步骤与已保存启动设置保持可用 |

## 打包与发布

- **版本号**：根目录 `Directory.Build.props` 的 `VersionPrefix`（当前 `0.1.0`）统一提供程序集版本与
  `LauncherInfo.Version`；发布以 `v{VersionPrefix}` 标签触发，标签与 `CHANGELOG.md` 版本日期、
  `docs/releases/{tag}.md` 保持一致。
- **发布配置**：`dotnet publish src/UFookLauncher/UFookLauncher.csproj -c Release -r <rid> --self-contained true`
  配合 `PublishSingleFile=true`、`IncludeNativeLibrariesForSelfExtract=true`、`EnableCompressionInSingleFile=true`、
  `DebugType=none`，将 .NET 11 运行时、托管程序集与 Avalonia / SkiaSharp / HarfBuzz / ANGLE 原生库打入单个可执行文件
  （首次运行时解压原生库到临时目录）；`UFookLauncher.csproj` 的 `RemoveSymbolsFromReleasePublish` 目标在 Release
  发布时移除所有 `.pdb`（含原生 PDB）。
- **发布工作流**（`.github/workflows/release.yml`）：推送 `v*.*.*` 标签后在 `windows-latest` 构建 `win-x64`，
  在 `ubuntu-latest` 构建 `linux-x64` 并交叉发布 `osx-arm64`（避免 macOS arm64 托管运行器的排队容量问题），
  Unix 归档前显式 `chmod +x` 保留执行权限；归档为 `ufook-launcher-{tag}-{rid}.zip`（Windows）
  或 `.tar.gz`（Linux / macOS）；`release` 作业汇总产物、生成 `SHA256SUMS.txt`，优先使用 `docs/releases/{tag}.md`
  作为发布说明（缺失时创建回退自动生成），创建或更新 GitHub Release 并覆盖上传全部产物。
- **本地打包与文档**：打包命令、归档校验、发布前检查清单、标签发布、工作流重跑与撤回步骤见
  [RELEASING.md](RELEASING.md)；发布说明位于 `docs/releases/`（当前 [`v0.1.0.md`](releases/v0.1.0.md)）。
  平台产物当前未签名 / 未公证，macOS 仅提供 Apple Silicon 构建且需终端运行。

## 后续模块规划

| 阶段 | 模块 | 说明 |
| --- | --- | --- |
| M1 | 版本清单 | 获取并解析 Mojang 版本清单（`version_manifest`），列出可选版本 |
| M2 | 下载与校验 | 解析版本详情并按平台规则生成下载计划，并发下载客户端、资源索引与库文件并进行 SHA-1 校验（资源对象文件后续补全） |
| M3 | 账户认证 | 离线用户名与 Microsoft OAuth 流程；令牌安全存储 |
| M4 | Java 运行时 | 探测本机 Java，支持按版本要求选择或下载合适的运行时 |
| M5 | 启动游戏 | 组装类路径、JVM 参数与游戏参数，启动进程并转发日志 |
| M6 | 资源对象 | 下载并校验资源索引引用的资源对象，兼容旧版 `virtual` / `map_to_resources` 目录映射 |
| M7 | 版本列表筛选 | 正式版 / 快照 / 旧版 Beta / 旧版 Alpha 类型筛选、版本号搜索与“已安装”标记 |
| M8 | 启动设置 | 配置 JVM 内存与自定义 JVM / 游戏参数，随配置持久化并追加到启动计划 |
| M9 | 一键启动 | 启动前自动校验并补全版本文件、自动检测 / 下载 Java 运行时，准备阶段统一进度显示并支持取消 |

## 路线图

- [x] 项目骨架、核心库、测试与 CI
- [x] 游戏目录设置界面与配置持久化
- [x] 版本清单获取与版本选择
- [x] 下载器与完整性校验（客户端、库文件与资源索引）
- [x] 离线 / 微软账户登录
- [x] Java 运行时检测与下载
- [x] 启动 Minecraft 并显示游戏日志
- [x] 资源对象下载与旧版资源映射
- [x] 版本列表搜索、类型筛选与已安装标记
- [x] 启动设置（JVM 内存与自定义 JVM / 游戏参数）
- [x] 一键启动（启动前自动校验补全版本文件与自动准备 Java 运行时）
- [x] 首次正式版本发布（v0.1.0）
  - [x] 打包配置、发布工作流、发布说明与发布指南
  - [x] 打 `v0.1.0` 标签触发 Release 工作流并核对产物
