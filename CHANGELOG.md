# 更新日志

本文件记录 UFook Launcher 的所有重要变更。

格式遵循 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，
版本号遵循 [语义化版本](https://semver.org/lang/zh-CN/)。

## [Unreleased]

### 新增

#### 版本列表体验

- 核心层 `VersionTypeSelection`、`VersionListFilter`（按版本号关键词与类型筛选清单条目并保持原始顺序，关键词不区分大小写，推导类型中文标签）与 `IInstalledVersionScanner` 抽象
- 应用层 `InstalledVersionScanner`：扫描 `<游戏目录>/versions/{id}` 下同时存在 `{id}.json` 与 `{id}.jar` 的版本号，不可读目录与非法名称安全跳过
- 主窗口版本列表：默认仅显示正式版并选中最新正式版，支持正式版 / 快照 / 旧版 Beta / 旧版 Alpha / 全部类型切换与版本号即时搜索；列表项显示类型标签、UTC 发布日期（`yyyy-MM-dd`）与“已安装”标记；加载清单、安装完成与切换 / 保存 / 恢复游戏目录后刷新标记；筛选保持可见选中项与 Java 匹配状态，无结果时显示空提示并禁用依赖版本的操作
- 视图模型新增 `VersionListItem`、`VersionTypeOption`、`VersionSearchText`、`SelectedVersionType`、`VersionTypeOptions`、`IsVersionListEmpty`、`VersionListEmptyText`；`Versions` 与 `SelectedVersion` 改为 `VersionListItem`，构造注入可选 `IInstalledVersionScanner`（`null` 时不标记已安装）

#### 启动设置

- 核心层 `ArgumentLineSplitter`（按空白拆分参数文本、单 / 双引号分组、反斜杠字面处理、未闭合引号抛出 `FormatException`）与 `GameLaunchSettings`（JVM 最小 / 最大内存 64–1048576 MB、最小不大于最大、自定义参数换行 / 空字符与引号校验、`TryParse` 文本解析）
- `GameLaunchPlanBuilder` 新增可选 `GameLaunchSettings` 参数：在版本 JVM 参数之后追加 `-Xms` / `-Xmx` 与自定义 JVM 参数、在版本游戏参数之后追加自定义游戏参数，自定义参数支持版本占位符；未传入时行为不变
- `LauncherConfig` 新增启动设置；`LauncherConfigJson` 协议升级至版本 2（`minimumMemoryMegabytes` / `maximumMemoryMegabytes` / `extraJvmArguments` / `extraGameArguments`，未设置字段省略），并兼容读取版本 1（仅游戏目录、启动设置取默认值）
- 主窗口左侧新增“启动设置”区域：最小 / 最大内存、自定义 JVM / 游戏参数输入与“保存启动设置”按钮及生效摘要；`MainViewModel` 新增 `MinimumMemoryText` / `MaximumMemoryText` / `ExtraJvmArgumentsText` / `ExtraGameArgumentsText`、`SaveLaunchSettingsCommand`、`LaunchSettingsSummary` 与 `IsLaunchSettingsEditingEnabled`，保存时校验并规范化输入、保留游戏目录，保存 / 恢复游戏目录时保留启动设置，启动游戏时仅应用已保存设置

#### 一键启动自动准备

- “启动游戏”不再要求预先匹配 Java：只要已选择版本并登录账户即可启动；启动前自动调用版本安装器校验并补全版本文件（版本详情、客户端、资源索引、日志配置、库文件、资源对象与旧版映射，完整文件复用，仅重新下载缺失或损坏项），并刷新已安装标记
- 启动前按版本详情要求自动检测并匹配 Java 运行时；本机缺少匹配主版本时自动下载并安装托管 Temurin JRE，随后更新需求说明、匹配结论与检测列表
- 新增 `MainViewModel.IsPreparingGame` 与 `IsInstallProgressVisible`：启动准备阶段与手动下载共用右侧进度条 / 进度文本（文件校验补全显示“启动前校验并补全（x/y）：路径”，Java 自动下载显示阶段与百分比），手动下载的“取消”按钮保持仅下载时可见；准备阶段可通过“停止游戏”取消并给出“已取消版本 {id} 的启动准备。”，游戏启动后的取消仍提示已停止运行
- 补充启动前自动准备错误映射：哈希校验失败、Java 运行时不可用 / 校验失败、归档无效与平台不支持等均中止启动并保留中文错误提示，可修正后重试；既有的元数据、网络、格式、IO 与启动器错误提示保持兼容

### 测试

- 新增 `VersionListFilterTests`、`InstalledVersionScannerTests`、`ArgumentLineSplitterTests`、`GameLaunchSettingsTests`，扩展 `LauncherConfigTests`、`LauncherConfigJsonTests`、`GameLaunchPlanBuilderTests` 与 `MainViewModelTests`；测试总数 654 项（v0.1.0 为 525 项）

## [0.1.0] - 2026-12-24

首个正式版本。

### 新增

#### 启动器基础与配置

- 基于 Avalonia 12.2 与 .NET 11 的跨平台桌面应用 `UFookLauncher`、核心库 `UFookLauncher.Core` 与 xUnit 测试工程 `UFookLauncher.Tests`
- 主窗口骨架（Avalonia + MVVM / CommunityToolkit.Mvvm、Fluent2 主题、Inter 字体、应用图标）与平台默认游戏目录解析 `GameDirectoryResolver`（Windows / macOS / Linux）
- Minecraft 正式版版本号解析与比较 `GameVersion`
- 游戏目录设置与配置持久化：`GameDirectoryPath`、`LauncherConfig`、`LauncherConfigJson`（源生成、严格校验）、`IConfigStore` 与 `JsonConfigStore`（用户应用数据目录 `UFookLauncher/config.json` 原子写入，缺失或损坏时回退默认目录）；主窗口支持绝对路径输入、“浏览…”系统目录选择、“保存目录”与“恢复默认”，下载或游戏运行期间禁用编辑

#### 版本清单与文件下载

- 版本清单：`VersionManifest`、`VersionManifestLatest`、`VersionEntry`、`VersionManifestParser`（源生成解析、严格字段校验、未知字段忽略、未知版本类型保留）与 `IVersionManifestSource`；应用层 `HttpVersionManifestSource` 获取清单，界面提供加载、正式版选择（默认最新正式版）与中文错误提示
- 版本详情：`VersionMetadata`、`DownloadInfo`、`AssetIndexInfo`、`JavaVersionInfo`、`Library`、`LibraryDownloads`、`LibraryRule`、`RuleAction`、`OsCondition`、`VersionArguments` / `VersionArgument`、`VersionLogging` / `LoggingClientConfig` / `LoggingConfigFile` 与严格解析器 `VersionMetadataParser`（兼容旧版 `disallow`，解析 `arguments` / `minecraftArguments` / `logging`）
- 平台规则求值 `PlatformInfo` / `RuleEvaluator`、路径推导与安全校验 `VersionPaths`、下载计划构建 `DownloadPlanBuilder`（版本详情、客户端、资源索引、日志配置、库文件与旧版 `natives` 分类器）
- SHA-1 工具 `Sha1Hash`、`HashMismatchException`、安装抽象 `IVersionInstaller` 与进度 / 结果模型；应用层 `VersionInstallService` 复用已校验文件、并发下载（默认 4 并发）、流式 SHA-1 校验、`.part` 临时文件校验通过后原子替换、进度回报与取消；界面提供“下载并校验版本”、取消、进度条与中文错误提示，下载期间禁用版本切换与清单刷新
- 资源对象：`AssetObject`、`AssetIndex`、`AssetIndexParser`（`objects`、`virtual`、`map_to_resources`，资源名安全路径与哈希 / 大小严格校验、哈希归一化为小写）、`VersionPaths.AssetObject` / `ValidateAssetHash`、`DownloadKind.AssetObject`、`AssetDownloadPlanBuilder`（按哈希去重、`assets/objects/{前两位}/{hash}` 与官方资源地址）及 `LegacyAssetCopy` / `AssetLayoutPlanner`；`VersionInstallService` 在下载版本时一并校验并解析资源索引、下载去重后的资源对象，并通过 `LegacyAssetMapper` 生成旧版 `assets/virtual/{索引标识}/...` 与 `resources/...` 副本（目标内容一致时跳过，否则原子替换）

#### 账户与会话

- 账户模型 `AccountKind`、`PlayerProfile`、`AccountSession`、`OfflineAccount`：离线用户名校验（3–16 位字母、数字或下划线）与与 Java 一致的离线 UUID（MD5 版本 3 / RFC 4122 变体位）
- 版本化会话 JSON `AccountSessionJson`（源生成、严格校验）与 `IAccountStore`；应用层 `JsonAccountStore`（用户应用数据目录 `UFookLauncher/account.json`、原子替换、Unix `0600`、损坏文件视为未登录）
- Microsoft 设备码认证：`MicrosoftAuthOptions`、`MicrosoftAuthEndpoints`、设备码与令牌模型、`IMicrosoftAuthTransport`、`MicrosoftAuthFlow`（轮询退避、令牌刷新、Xbox Live → XSTS → Minecraft 登录 → 档案）与 `MicrosoftAuthException`；应用层 `HttpMicrosoftAuthTransport` 与组合根配置（客户端 ID 取自环境变量 `UFOOKLAUNCHER_MS_CLIENT_ID`）
- 主窗口账户区域：当前账户、离线登录、Microsoft 设备码登录 / 取消与提示、退出账户，启动时恢复已保存会话

#### Java 运行时

- `JavaVersion` 与 `JavaVersionOutputParser`（现代与旧版 `1.8.0_392` 解析、比较）、`JavaRuntimeInfo`、`JavaRuntimeSource`、`JavaRuntimeCandidate`、`JavaRuntimeSelector`（按版本 `javaVersion` 选择，缺省回退 Java 8，精确主版本、高版本优先、托管优先）与 `JavaRuntimeLayout`（`runtime/java-{major}`）
- Adoptium 查询与安装模型：`AdoptiumEndpoints` / `AdoptiumPlatform`、`AdoptiumJavaRuntimeParser`、`JavaRuntimeRelease` / `JavaArchiveKind`、`IJavaRuntimeSource` / `IJavaRuntimeProbe` / `IJavaRuntimeDetector` / `IJavaRuntimeInstaller`、安装阶段进度及 `JavaRuntimeUnavailableException` / `JavaRuntimeChecksumException`、`IVersionMetadataSource`
- 应用层 `HttpVersionMetadataSource`、`SystemJavaRuntimeCandidateProvider`（托管运行时、`JAVA_HOME`、`PATH`、平台常见目录）、`ProcessJavaRuntimeProbe`（`java -version`、5 秒超时、取消终止进程）、`SystemJavaRuntimeDetector`、`HttpAdoptiumJavaRuntimeSource` 与 `JavaRuntimeInstallService`（复用有效托管运行时或流式下载并校验 SHA-256、安全解压 ZIP / tar.gz、顶层目录归一化、原子替换 `runtime/java-{major}`、探测校验主版本并清理临时文件）
- 主窗口“Java 运行时”区域：检测并匹配、下载运行时、取消、进度条与阶段文本、需求说明、匹配结论与检测列表

#### 启动游戏

- 核心层 `UFookLauncher.Core.Launch`：`NativeArchive`、`GameLaunchPlan`、`GameLaunchResult`、`IGameLauncher` 与纯函数 `GameLaunchPlanBuilder`（规则筛选类路径并去重、客户端 JAR 置末、旧版原生库归档与排除前缀、占位符替换、日志配置参数、现代 `arguments` 与旧版 `minecraftArguments`、缺失时自动补齐 `-Djava.library.path` / `-cp`）
- 应用层 `NativeLibraryExtractor`（清空重建 `versions/{id}/natives`、排除前缀、拒绝绝对路径 / 盘符 / `..` 穿越条目、缺失归档报错）与 `GameLaunchService`（校验必需文件、提取原生库、`ArgumentList` 无窗口启动 Java 进程、按行串行转发 stdout / stderr、返回退出码、取消时终止整个进程树）
- 主窗口启用“启动游戏”并在运行中显示“停止游戏”与启动提示，左侧新增“游戏日志”只读区域（最多保留 500 行）；视图模型缓存版本详情，Microsoft 访问令牌缺失或 5 分钟内过期时启动前自动刷新并保存会话，覆盖缺失文件、网络、超时、格式、认证、进程与读写失败的中文错误映射，运行期间禁用重复启动、版本下载 / 切换、Java 操作与目录编辑

#### 打包与发布

- 应用项目 Release 发布时剔除调试符号（含 SkiaSharp / HarfBuzzSharp 原生 PDB）；打包采用自包含单文件，内置 .NET 运行时与原生库并启用压缩
- Release 工作流：推送 `v*.*.*` 标签后在 Windows 与 Linux 运行器构建 `win-x64`、`linux-x64` 并交叉发布 `osx-arm64`（归档前显式赋予可执行权限），产物按版本命名（`ufook-launcher-{tag}-{rid}`），自动生成 `SHA256SUMS.txt`；创建或更新 GitHub Release 时优先使用 `docs/releases/{tag}.md` 作为发布说明，缺失时回退自动生成
- 新增 `docs/releases/v0.1.0.md` 发布说明与 `docs/RELEASING.md` 打包与发布指南；`README.md` 与 `docs/ARCHITECTURE.md` 同步发布流程、产物与已知限制
- 质量保障：525 项单元测试（覆盖核心模型与解析、规则求值、下载与资源计划、安装服务与旧版映射、账户认证、会话 / 配置存储、Java 探测与运行时安装、启动计划 / 原生库提取 / 游戏进程与日志、视图模型命令与错误映射）；CI 在 Ubuntu 与 Windows 上执行 Release 构建与测试

[Unreleased]: https://github.com/JoncenWu/UFook_Launcher/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/JoncenWu/UFook_Launcher/releases/tag/v0.1.0
