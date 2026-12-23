# 更新日志

本文件记录 UFook Launcher 的所有重要变更。

格式遵循 [Keep a Changelog](https://keepachangelog.com/zh-CN/1.1.0/)，
版本号遵循 [语义化版本](https://semver.org/lang/zh-CN/)。

## [Unreleased]

### 新增

- 版本清单核心模型：`VersionManifest`、`VersionManifestLatest`、`VersionEntry`，以及纯函数解析器 `VersionManifestParser`（`System.Text.Json` 源生成，严格字段校验，未知字段忽略、未知版本类型保留）
- 版本清单数据源抽象 `IVersionManifestSource` 与应用层 HTTP 实现 `HttpVersionManifestSource`（15 秒超时、`User-Agent`、`HttpClient` 复用）
- 主窗口版本清单功能：“获取版本清单”按钮、正式版列表与选择、默认选中最新正式版，以及加载中、超时、网络失败与数据格式错误的中文提示；所选版本仅保存在内存
- 版本清单解析器单元测试（21 个用例）
- `HttpVersionManifestSource` 单元测试：非 2xx 状态码与请求超时路径（伪 `HttpMessageHandler`，不访问真实网络）
- 版本详情核心模型 `VersionMetadata`、`DownloadInfo`、`AssetIndexInfo`、`JavaVersionInfo`、`Library`、`LibraryDownloads`、`LibraryRule`、`RuleAction`、`OsCondition`，以及纯函数解析器 `VersionMetadataParser`（`System.Text.Json` 源生成、字段与路径校验、忽略未知字段、兼容旧版 `disallow` 动作）
- 平台规则求值 `PlatformInfo` / `RuleEvaluator`（操作系统、架构、版本正则、feature 与规则顺序）、路径推导与安全校验 `VersionPaths`、下载计划构建 `DownloadPlanBuilder`（版本详情 JSON、客户端、资源索引、库文件与旧版 `natives` 分类器）
- SHA-1 计算与比较工具 `Sha1Hash`、校验失败异常 `HashMismatchException`，以及安装抽象 `IVersionInstaller` 与进度 / 结果模型
- 应用层 `VersionInstallService`：复用已通过校验的本地文件、缺失或损坏文件并发下载（默认 4 并发）、流式 SHA-1 校验、`*.part` 临时文件校验通过后原子替换、进度回报与取消；组合根新增独立下载 `HttpClient`（约 10 分钟超时、`User-Agent`）
- 主窗口下载校验功能：“下载并校验版本”按钮、取消按钮、进度条与进度文本；下载期间禁用版本切换与清单刷新，并针对超时、网络失败、完整性校验失败、数据格式错误与写入失败提供中文提示
- 版本详情解析器、规则求值、下载计划、SHA-1、`VersionInstallService`（哈希不符、非 2xx、取消、复用、损坏重下、并发上限）与 `MainViewModel` 命令测试（总计 117 项单元测试）
- 账户核心模型 `AccountKind`、`PlayerProfile`、`AccountSession`、`OfflineAccount`：离线用户名规则（3–16 位字母、数字或下划线）与与 Java 一致的离线 UUID 派生（MD5 + 版本 3 / RFC 4122 变体位）
- 版本化会话 JSON 协议 `AccountSessionJson` 与存储抽象 `IAccountStore`（严格字段与不变量校验、`System.Text.Json` 源生成）
- Microsoft 设备码认证：`MicrosoftAuthOptions`、`MicrosoftAuthEndpoints`、设备码与令牌模型、`IMicrosoftAuthTransport`、`MicrosoftAuthFlow`（轮询退避、刷新令牌、Xbox Live → XSTS → Minecraft 登录 → 档案）与 `MicrosoftAuthException`（OAuth / `XErr` 错误码）
- 应用层 `JsonAccountStore`（临时文件原子替换、Unix `0600`、损坏文件视为未登录）与 `HttpMicrosoftAuthTransport`（各步骤请求构造、响应校验、OAuth 错误与 `XErr` 映射）
- 组合根新增约 30 秒超时的认证 `HttpClient` 与 `UFOOKLAUNCHER_MS_CLIENT_ID` 客户端 ID 配置；主窗口账户区域（当前账户、离线登录、微软设备码登录 / 取消与提示、退出账户）及启动时账户恢复
- 离线账户、会话 JSON、Microsoft 认证流程、账户存储、HTTP 传输与视图模型账户命令测试（总计 214 项单元测试）
- 启动器配置核心类型 `GameDirectoryPath`、`LauncherConfig`、`LauncherConfigJson` 与 `IConfigStore`：绝对路径校验与规范化（去除空白与末尾分隔符、保留根路径）、版本化 JSON 协议（`System.Text.Json` 源生成、严格字段校验）
- 应用层 `JsonConfigStore`：配置保存到用户应用数据目录 `UFookLauncher/config.json`（临时文件原子替换、缺失或损坏回退默认目录）
- 主窗口游戏目录设置：绝对路径输入、“浏览…”系统目录选择、“保存目录”与“恢复默认”；启动加载配置、保存后立即用于后续版本下载、下载期间禁用目录编辑与命令，以及校验 / 读写失败中文提示
- 配置路径规范化、配置模型、JSON 协议、配置存储与视图模型目录命令测试（总计 260 项单元测试）
- Java 运行时核心层：`JavaVersion`（现代与旧版 `1.8.0_392` 解析、比较）、`JavaVersionOutputParser`（`java -version` 输出）、`JavaRuntimeInfo` / `JavaRuntimeSource` / `JavaRuntimeCandidate`、`JavaRuntimeSelector`（按版本详情 `javaVersion` 选择，缺省回退 Java 8，精确主版本、高版本优先、托管优先）、`JavaRuntimeLayout`（`runtime/java-{major}` 与可执行文件相对路径）
- Java 下载核心层：`AdoptiumEndpoints` / `AdoptiumPlatform`（平台到 Adoptium API 参数映射）、`AdoptiumJavaRuntimeParser`（最新资产 JSON 解析与严格校验）、`JavaRuntimeRelease` / `JavaArchiveKind`、`IJavaRuntimeSource` / `IJavaRuntimeProbe` / `IJavaRuntimeDetector` / `IJavaRuntimeInstaller`、安装阶段进度模型与 `JavaRuntimeUnavailableException` / `JavaRuntimeChecksumException`，以及 `IVersionMetadataSource` 版本详情数据源抽象
- 应用层 Java 运行时服务：`HttpVersionMetadataSource`、`SystemJavaRuntimeCandidateProvider`（托管运行时、`JAVA_HOME`、`PATH`、平台常见目录与去重）、`ProcessJavaRuntimeProbe`（`java -version`、5 秒超时、取消终止进程）、`SystemJavaRuntimeDetector`、`HttpAdoptiumJavaRuntimeSource`、`JavaRuntimeInstallService`（复用有效托管运行时、流式下载并校验 SHA-256、安全解压 ZIP / tar.gz、顶层目录归一化、原子替换 `runtime/java-{major}`、安装后探测校验主版本与临时文件清理）
- 主窗口新增“Java 运行时”区域：“检测并匹配 Java”与“下载 Java 运行时”按钮、取消下载、进度条与阶段文本、所需主版本说明、匹配结论与检测列表；组合根注入上述服务并复用清单与下载 `HttpClient`
- Java 版本解析与选择、Adoptium 解析与 HTTP 来源、候选发现与进程探测、运行时安装服务（ZIP / tar.gz、复用、版本不符重装、校验失败、归档无效、取消与清理）及视图模型 Java 命令测试（总计 394 项单元测试）
- 版本详情解析扩展：`arguments.jvm` / `arguments.game`（字符串、带规则对象、字符串或字符串数组值）、旧版 `minecraftArguments` 与 `logging.client` 日志配置（`VersionArguments`、`VersionArgument`、`VersionLogging`、`LoggingClientConfig`、`LoggingConfigFile`）；`VersionPaths.LogConfig` 与下载计划新增日志配置项 `DownloadKind.LogConfig`
- 核心层 `UFookLauncher.Core.Launch`：启动计划模型 `NativeArchive`、`GameLaunchPlan`、`GameLaunchResult`、`IGameLauncher` 与纯函数 `GameLaunchPlanBuilder`（按规则构建类路径并去重、客户端 JAR 置末、旧版原生库归档与排除前缀、占位符替换、日志配置参数、现代参数求值与旧版 `minecraftArguments`、缺少 `-Djava.library.path` / `-cp` 时自动补齐）
- 应用层 `NativeLibraryExtractor`（清空重建 `versions/{id}/natives`、排除前缀、拒绝绝对路径 / 盘符 / `..` 穿越条目、缺失归档报错）与 `GameLaunchService`（校验必需文件、提取原生库、`ArgumentList` 无窗口启动 Java 进程、按行转发 stdout / stderr、返回退出码、取消时终止整个进程树）
- 主窗口启用“启动游戏”并在运行中显示“停止游戏”与启动提示，左侧新增“游戏日志”只读区域（最近 500 行）；视图模型缓存版本详情，Microsoft 账户访问令牌缺失或 5 分钟内过期时启动前自动刷新并保存会话，覆盖缺失文件、网络、超时、格式、认证、进程与读写失败的中文错误映射，运行期间禁用重复启动、版本下载 / 切换、Java 操作与目录编辑
- 启动相关单元测试：参数与日志解析、日志配置下载项、`GameLaunchPlanBuilder`、`NativeLibraryExtractor`、`GameLaunchService`（真实子进程、退出码、取消）与 `MainViewModel` 启动 / 停止 / 令牌刷新 / 错误映射（总计 452 项单元测试）
- 资源索引核心类型：`AssetObject`、`AssetIndex`、`AssetIndexParser`（`objects`、`virtual`、`map_to_resources`，资源名安全路径与哈希 / 大小严格校验、哈希归一化小写）、`VersionPaths.AssetObject` / `ValidateAssetHash`、`AssetDownloadPlanBuilder`（按哈希去重的 `assets/objects/{前两位}/{hash}` 下载项与官方资源地址）、`LegacyAssetCopy` 与 `AssetLayoutPlanner`（`assets/virtual/{id}/...` 与 `resources/...` 副本计划）
- `VersionInstallService` 集成资源对象：“下载并校验版本”先校验并解析资源索引，再把去重后的资源对象纳入同一并发下载队列（SHA-1 校验、已有文件复用、`.part` 原子替换、进度与取消），进度与结果统计包含资源索引与资源对象；新增 `LegacyAssetMapper` 为旧版索引生成虚拟资源 / `resources` 副本（SHA-1 一致跳过，否则原子替换）
- 视图模型安装格式错误提示调整为“版本数据格式错误”，覆盖版本详情与资源索引解析错误
- 资源索引解析、资源对象下载计划、旧版映射计划、`VersionInstallService`（含资源对象、虚拟 / resources 映射、复用、损坏修复、索引与对象校验失败）及 `LegacyAssetMapper` 单元测试（总计 525 项单元测试）

## [0.1.0] - 2026-12-19

### 新增

- 初始化基于 Avalonia 12 与 .NET 11 的解决方案结构：桌面应用 `UFookLauncher`、核心库 `UFookLauncher.Core`、测试工程 `UFookLauncher.Tests`
- 主窗口骨架：展示启动器名称、版本号与当前用户的默认游戏目录
- `GameDirectoryResolver`：解析 Windows、macOS、Linux 下官方启动器的默认游戏目录
- `GameVersion`：解析与比较 Minecraft 正式版版本号（如 `1.21.4`）
- xUnit 单元测试（覆盖版本号解析与路径解析）
- 中央包版本管理（`Directory.Packages.props`）、`Directory.Build.props` 与 `.editorconfig`
- GitHub 工作流：CI（构建与测试）、Release（标签触发多平台发布），以及 Issue/PR 模板与 Dependabot 配置
- 社区文档：README、CONTRIBUTING、CODE_OF_CONDUCT、SECURITY、架构说明

[Unreleased]: https://github.com/JoncenWu/UFook_Launcher/compare/v0.1.0...HEAD
[0.1.0]: https://github.com/JoncenWu/UFook_Launcher/releases/tag/v0.1.0
