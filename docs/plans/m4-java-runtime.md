# M4 Java 运行时 · 开发计划

| 项目 | 内容 |
| --- | --- |
| 状态 | 已完成（2026-12-23） |
| 对应路线图 | M4 Java 运行时（见 [ARCHITECTURE.md](../ARCHITECTURE.md#后续模块规划)） |
| 涉及工程 | `UFookLauncher.Core`、`UFookLauncher`、`UFookLauncher.Tests` |
| 前置依赖 | M1 版本清单、M2 下载与校验、M3 账户认证、配置与游戏目录设置已完成 |
| 建议分支 | `feat/java-runtime` |

## 1. 背景与目标

M2 已能按版本 JSON 下载并校验客户端、库文件与资源索引，但版本 JSON 中的
`javaVersion.majorVersion`（如 Java 8、17、21）尚未被利用，M5 启动游戏也无法确定使用哪个
Java 可执行文件。本计划对应路线图“M4 Java 运行时”：探测本机 Java，按所选版本的 Java 主版本要求
选择运行时，缺失时从 Adoptium 下载并安装官方 Temurin JRE。

目标：

1. 核心层提供 Java 版本解析与比较、`java -version` 输出解析、运行时描述、按版本要求选择运行时、
   托管运行时目录布局、Adoptium 资产清单解析（平台映射、归档类型、SHA-256 摘要校验）、
   版本详情数据源抽象与运行时安装接口 / 进度 / 异常，全部可脱离真实网络、进程与文件系统测试。
2. 应用层实现本机 Java 候选发现（已选游戏目录的托管运行时、`JAVA_HOME`、`PATH`、各平台常见安装目录）、
   进程探测 `java -version`、版本详情 HTTP 获取、Adoptium HTTP 查询与 Java 运行时安装：
   流式下载并校验 SHA-256、安全解压 ZIP / tar.gz、原子替换托管目录、校验运行时主版本。
3. 主窗口新增 Java 运行时区域：按所选版本解析所需主版本、检测并匹配本机 Java、展示检测结果与
   匹配结论、下载缺失运行时（进度与取消）；网络、超时、清单格式、完整性、归档、进程与写入失败均给出
   明确中文提示，应用不崩溃且可重试。

## 2. 范围

### 2.1 包含

- 核心层 `UFookLauncher.Core.Java`：
  - `JavaVersion`：解析主版本 / 次版本 / 安全版本 / 补丁版本（兼容 `1.8.0_392` 旧格式与
    `17.0.9+9`、`17-ea` 等后缀）并实现比较。
  - `JavaVersionOutputParser`：从 `java -version` 输出（stdout / stderr）提取版本。
  - `JavaRuntimeInfo` / `JavaRuntimeSource`（System、Managed）与 `JavaRuntimeCandidate`。
  - `JavaRuntimeSelector`：按版本 JSON 的 `javaVersion.majorVersion` 精确匹配主版本，
    同主版本优先较高版本，同版本优先启动器托管运行时；旧版本缺少 `javaVersion` 时回退 Java 8。
  - `JavaRuntimeLayout`：托管运行时目录 `runtime/java-{major}` 与可执行文件相对路径（`bin/java(.exe)`、
    `Contents/Home/bin/java`）。
  - `AdoptiumPlatform` / `AdoptiumEndpoints`：将 `PlatformInfo` 映射到 Adoptium API 的 `os` / `architecture`
    参数与下载地址；`AdoptiumJavaRuntimeParser` 解析最新资产 JSON 并校验字段（链接、SHA-256、尺寸、文件名、归档类型）。
  - `JavaRuntimeRelease`、`JavaArchiveKind`（Zip、TarGz）、`IJavaRuntimeSource`、
    `IJavaRuntimeProbe`、`IJavaRuntimeDetector`、`IJavaRuntimeInstaller`、`JavaRuntimeInstallProgress`、
    `JavaRuntimeInstallStage`、`JavaRuntimeUnavailableException`、`JavaRuntimeChecksumException`。
  - `IVersionMetadataSource`（`UFookLauncher.Core.Minecraft`）：按版本条目获取并解析版本详情。
- 应用层：
  - `HttpVersionMetadataSource`：复用清单 `HttpClient` 获取版本 JSON 并校验 id 一致。
  - `SystemJavaRuntimeCandidateProvider`：按顺序收集托管运行时（扫描 `<gameDir>/runtime/*`）、
    `JAVA_HOME`、`PATH`（去除引号 / 空白、去重）、平台常见目录（Windows：`Program Files`、
    `Program Files (x86)`、`LOCALAPPDATA\Programs` 下的 Java / Eclipse Adoptium / Microsoft / Zulu /
    BellSoft；macOS：`/Library/Java/JavaVirtualMachines/*/Contents/Home`、`/usr/bin`；
    Linux：`/usr/lib/jvm/*`、`/usr/bin`），仅保留存在的文件。
  - `ProcessJavaRuntimeProbe`：启动 `java -version`（5 秒超时、无窗口、重定向 stdout / stderr），
    取消时终止进程；进程启动失败、超时或输出无法解析返回 `null`，调用方取消时继续抛出取消。
  - `SystemJavaRuntimeDetector`：逐个探测候选并返回带来源的可用运行时列表。
  - `HttpAdoptiumJavaRuntimeSource`：查询 `api.adoptium.net` 最新 JRE 资产并筛选请求的主版本。
  - `JavaRuntimeInstallService`：校验并复用已有托管运行时；流式下载归档（按字节进度）并计算 SHA-256；
    校验失败抛出 `JavaRuntimeChecksumException`；在临时 staging 目录解压 ZIP / tar.gz，定位并归一化
    顶层目录，原子替换 `runtime/java-{major}`；Unix 上补充可执行位；运行探测校验主版本；
    任何失败或取消均清理临时归档与 staging 目录。
  - 组合根注入上述服务：版本清单 / 版本详情 / Adoptium 查询复用 15 秒 `HttpClient`，
    运行时归档下载复用 10 分钟下载 `HttpClient`，认证客户端不变。
- 界面与视图模型：
  - 主窗口左侧新增“Java 运行时”区域：“检测并匹配 Java”、“下载 Java 运行时”按钮、
    下载进度条与进度文本、取消按钮、需求说明、匹配结论与检测列表（版本、来源、可执行路径）。
  - `MainViewModel` 新增 `MatchJavaRuntimeCommand`、`DownloadJavaRuntimeCommand`（含取消命令）、
    版本 Java 主版本要求缓存、检测列表 `DetectedJavaRuntimes`、`SelectedJavaRuntime` 与状态文本。
  - 下载期间禁用重复检测 / 下载并显示进度与取消；错误、取消、超时、无可用平台版本、校验失败、
    归档无效、网络与写入失败均映射为中文提示。
- 对应核心层、应用层与视图模型单元测试，以及 README / ARCHITECTURE / CHANGELOG 同步。

### 2.2 不包含（非目标）

- 不实现 M5 的类路径组装、JVM / 游戏参数拼接与游戏进程启动；本阶段只产出并记录所选运行时的
  可执行文件路径与版本信息，不持久化选择结果（下次进入时重新检测匹配）。
- 不自动修改或要求管理员权限安装到系统目录；下载的运行时只写入 `<gameDir>/runtime/java-{major}`。
- 不支持旧版 Minecraft 的 `launcher_profile.json` / 旧版 Java 版本要求，仅遵循版本 JSON 的
  `javaVersion`（缺失时默认 8）。
- 不管理多版本运行时清理、自动更新或卸载界面；不提供 ARM / RISC-V 之外更多冷门平台映射。
- 不在本阶段补齐 `assets/objects` 资源对象下载。
- 不实现 Java 运行时校验和之外的签名校验（依赖 HTTPS 与 SHA-256 摘要一致性）。

## 3. 现状基线

| 位置 | 现状 |
| --- | --- |
| `src/UFookLauncher.Core` | 版本清单 / 详情解析、规则求值、下载计划、SHA-1、路径推导、账户认证、配置模型；`VersionMetadata.JavaVersion` 已解析但未使用 |
| `src/UFookLauncher` | 三个 `HttpClient`（清单 15 秒 / 下载 10 分钟 / 认证 30 秒）；版本下载、账户登录、配置与游戏目录设置；无 Java 探测与下载 |
| `tests/UFookLauncher.Tests` | 260 项通过；使用伪 HTTP 处理器、伪存储、临时目录与伪进程/探针模式作为测试手段 |
| 构建与规范 | CPM、`Directory.Build.props`、`.editorconfig`；CI 在 ubuntu 与 windows 执行 restore → build → test |

## 4. 总体方案

```text
选择版本
MainViewModel ─▶ IVersionMetadataSource.FetchAsync(version) ─▶ VersionMetadata.JavaVersion?.MajorVersion ?? 8
        │（按版本 id 缓存需求主版本）
        ▼
检测并匹配
IJavaRuntimeDetector.DetectAsync(GameDirectory)
  └─ SystemJavaRuntimeCandidateProvider.GetCandidates
        ├─ <gameDir>/runtime/java-*/bin/java[.exe]（Managed）
        ├─ %JAVA_HOME%/bin/java[.exe]、PATH 各目录（System）
        └─ 平台常见安装目录（System）
  └─ ProcessJavaRuntimeProbe：java -version → JavaVersionOutputParser
        │
        ▼
JavaRuntimeSelector.Select(requiredMajor, runtimes)
  ├─ 命中 → 更新检测列表、匹配结论与 SelectedJavaRuntime
  └─ 未命中 → 提示可下载 Java {requiredMajor}

下载运行时
MainViewModel ─▶ IJavaRuntimeInstaller.EnsureInstalledAsync(major, GameDirectory, progress, ct)
        ├─ 已有 runtime/java-{major} 可运行且主版本匹配 → 复用并返回
        ├─ IJavaRuntimeSource.FindLatestAsync(major, platform)（Adoptium API）
        ├─ 下载归档到 runtime/.java-{major}-{token}.part（流式 SHA-256 + 字节进度）
        ├─ 校验 SHA-256 → 解压 ZIP / tar.gz 到 runtime/.java-{major}-{token}.staging
        ├─ 定位 java 可执行文件 → 归一化顶层目录 → 原子移动到 runtime/java-{major}
        └─ 运行探测校验主版本 → 返回 JavaRuntimeInfo（Managed）
```

## 5. 核心层设计（`UFookLauncher.Core.Java` 与版本详情源）

| 类型 | 职责 |
| --- | --- |
| `JavaVersion` | 版本解析与比较（`Major`、`Minor`、`Security`、`Patch`、`DisplayVersion`） |
| `JavaVersionOutputParser` | 从 `java -version` 输出解析版本（优先 `version "..."`，回退 `openjdk/java <version>`） |
| `JavaRuntimeInfo` / `JavaRuntimeSource` | 运行时描述（可执行路径、版本、来源）与来源枚举 |
| `JavaRuntimeCandidate` | 候选可执行路径与来源 |
| `JavaRuntimeSelector` | 版本要求主版本推导与运行时选择 |
| `JavaRuntimeLayout` | 托管运行时目录布局与可执行文件相对路径 |
| `AdoptiumPlatform` / `AdoptiumEndpoints` | 平台到 Adoptium API 参数的映射与最新资产端点 |
| `JavaRuntimeRelease` / `JavaArchiveKind` | 可下载运行时归档信息（版本、链接、SHA-256、大小、文件名、归档类型） |
| `AdoptiumJavaRuntimeParser` | Adoptium 资产 JSON 解析（源生成、字段与格式校验） |
| `IJavaRuntimeSource` / `IJavaRuntimeProbe` / `IJavaRuntimeDetector` | 运行时查询、进程探测与检测抽象 |
| `IJavaRuntimeInstaller` / `JavaRuntimeInstallProgress` / `JavaRuntimeInstallStage` | 运行时安装抽象、阶段进度与完成结果（`JavaRuntimeInfo`） |
| `JavaRuntimeUnavailableException` / `JavaRuntimeChecksumException` | 无可用发行版与 SHA-256 校验失败异常 |
| `IVersionMetadataSource`（`Minecraft`） | 按 `VersionEntry` 获取并解析 `VersionMetadata` |

关键规则：

- `JavaVersion` 解析：取前导 `数字(.数字)*` 与可选 `_更新号`；`1.x` 旧格式主版本为 `x`，
  第三位与 `_更新号` 归入安全版本；`+build`、`-ea` 等后缀忽略；主版本必须大于 0。
- 版本要求：`metadata.JavaVersion?.MajorVersion`，缺失时为 8；`JavaRuntimeSelector.Select` 仅匹配
  完全相同主版本，先按版本降序，其次托管运行时优先。
- Adoptium 平台映射：`windows → windows`、`osx → mac`、`linux → linux`；`x64 → x64`、
  `x86 → x86`、`arm64 → aarch64`、`arm32 → arm`；其他组合抛出 `NotSupportedException`。
- 资产 JSON 解析：空内容、非数组、字段缺失 / 类型不符、非法链接（须为 HTTP/HTTPS 绝对地址）、
  非法 SHA-256（64 位十六进制）、尺寸 ≤ 0、文件名不安全或扩展名不是 `.zip` / `.tar.gz` 时抛出
  带索引与字段名的 `FormatException`；未知字段忽略。
- 托管运行时目录：`runtime/java-{major}`；可执行文件候选相对路径为 `bin/java(.exe)` 与
  `Contents/Home/bin/java`（macOS 归档布局）。
- 所有解析与选择均为纯函数；核心层不访问网络、进程与文件系统。

## 6. 应用层设计

### 6.1 版本详情与 Adoptium 查询

- `HttpVersionMetadataSource`（实现 `IVersionMetadataSource`）：`GET version.Url`，非 2xx 抛出
  `HttpRequestException`；响应解析为 `VersionMetadata`；`metadata.Id` 与 `version.Id` 不一致时抛出
  `FormatException`。
- `HttpAdoptiumJavaRuntimeSource`（实现 `IJavaRuntimeSource`）：按
  `https://api.adoptium.net/v3/assets/latest/{major}/hotspot?architecture={arch}&heap_size=normal&image_type=jre&os={os}&vendor=eclipse`
  发起请求，非 2xx 抛出 `HttpRequestException`；解析资产并返回第一个主版本匹配的
  `JavaRuntimeRelease`，无匹配返回 `null`。

### 6.2 候选发现、进程探测与检测

- `SystemJavaRuntimeCandidateProvider`（实现 `IJavaRuntimeCandidateProvider`）：按托管运行时、
  `JAVA_HOME`、`PATH`、平台常见目录顺序收集存在文件；按规范化完整路径去重（Windows 忽略大小写）；
  环境变量读取与平台可通过构造函数注入以便测试；常见目录可关闭。
- `ProcessJavaRuntimeProbe`（实现 `IJavaRuntimeProbe`）：执行 `java -version`（默认 5 秒超时），
  合并 stdout / stderr 交 `JavaVersionOutputParser`；启动失败、非零退出或输出不可解析返回 `null`；
  调用方取消时终止进程并抛出 `OperationCanceledException`；内部超时返回 `null`。
- `SystemJavaRuntimeDetector`（实现 `IJavaRuntimeDetector`）：依次探测候选，过滤不可用项，
  返回带来源的 `JavaRuntimeInfo` 列表；尊重取消令牌。

### 6.3 运行时安装

- `JavaRuntimeInstallService`（实现 `IJavaRuntimeInstaller`）：
  - 输入校验：`majorVersion > 0`、`gameDirectory` 非空白；托管目录 `runtime/java-{major}`。
  - 复用：在托管目录按候选相对路径查找可执行文件并探测，主版本匹配则直接返回（上报 100%）。
  - 下载：向 `IJavaRuntimeSource` 查询发行版；为空抛出 `JavaRuntimeUnavailableException`；
    流式下载归档到 `runtime/.java-{major}-{token}.part`，边下载边计算 SHA-256 并按 `ArchiveSize`
    上报 10%–80% 进度；完成后上报 `Verifying` 并比对摘要（不一致抛出 `JavaRuntimeChecksumException`）。
  - 解压：ZIP 使用 `ZipFile.ExtractToDirectory`；tar.gz 使用 `GZipStream` + `TarFile.ExtractToDirectory`；
    在 `runtime/.java-{major}-{token}.staging` 解压；定位 `bin/java(.exe)` 或
    `Contents/Home/bin/java`，找不到时递归查找 `java(.exe)`，仍找不到抛出 `InvalidDataException`。
  - 归一化与替换：若 staging 仅含单个顶层目录则以其为内容根；删除已有托管目录后将内容根
    移动到 `runtime/java-{major}`；Unix 上为可执行文件补充执行位；临时归档与 staging 在 `finally` 清理。
  - 校验：探测最终可执行文件，版本缺失或主版本不符时删除托管目录并抛出 `InvalidDataException`。
  - 进度阶段：`Checking(0)` → `Resolving(5)` → `Downloading(10–80)` → `Verifying(85)` →
    `Extracting(90)` → `Probing(95)` → `Completed(100)`。
- `App.axaml.cs`：复用现有三个 `HttpClient`，创建 `HttpVersionMetadataSource`、
  `HttpAdoptiumJavaRuntimeSource`、`ProcessJavaRuntimeProbe`、`SystemJavaRuntimeCandidateProvider`、
  `SystemJavaRuntimeDetector` 与 `JavaRuntimeInstallService` 并注入 `MainViewModel`。

### 6.4 视图模型与界面

- `MainViewModel` 新增：
  - 状态：`DetectedJavaRuntimes`（`JavaRuntimeItem` 展示项）、`SelectedJavaRuntime`、
    `RequiredJavaMajorVersion`（0 表示未解析）、`JavaRuntimeRequirementText`、
    `MatchedJavaRuntimeText`、`IsDetectingJava`、`IsInstallingJava`、`JavaInstallProgressPercent`、
    `JavaInstallProgressText`、`HasMatchedJavaRuntime`（可选）。
  - 命令：`MatchJavaRuntimeCommand`（解析所选中版本的 Java 要求并检测匹配）、
    `DownloadJavaRuntimeCommand`（含取消命令，先确保要求已解析，再安装并刷新检测结果）。
  - 进度映射：`Downloading` 显示“正在下载 Java 运行时（n%）”并按字节百分比更新；
    `Verifying` / `Extracting` / `Probing` 显示对应中文阶段；完成后继续使用进度 100%。
  - 错误映射：未选择版本禁用命令；无可用发行版、网络失败、超时、清单格式错误、SHA-256 校验失败、
    归档无效、探测失败、写入失败与取消均有中文提示；检测与安装期间按钮禁用并防止并发。
- `MainWindow.axaml`：左侧“游戏目录”下方新增“Java 运行时”区域，包含两个操作按钮、
  取消按钮、进度条、进度文本、需求说明、匹配结论与检测列表（版本、来源、路径）。

## 7. 分步实施

- [x] 步骤 1：核心层 Java 模型、版本与输出解析、选择器、布局、Adoptium 解析、接口异常与核心测试
- [x] 步骤 2：应用层版本详情源、候选发现、进程探测、Adoptium HTTP 来源、安装服务与测试
- [x] 步骤 3：组合根、`MainViewModel` 命令/状态/错误映射、`MainWindow` 区域与视图模型测试
- [x] 步骤 4：格式 / 构建 / 测试校验、启动冒烟、真实本机 Java 探测与真实 Adoptium 下载探测
- [x] 步骤 5：README / ARCHITECTURE / CHANGELOG 与计划状态同步，按逻辑提交并推送

## 8. 测试计划

| 测试 | 覆盖点 |
| --- | --- |
| `Java/JavaVersionTests` | 现代与旧版格式、`+` / `-` 后缀、多段版本、非法输入、主版本必须大于 0、比较与相等 |
| `Java/JavaVersionOutputParserTests` | `version "..."` 提取、旧版 Java 8、无引号回退、空 / 非法输出 |
| `Java/JavaRuntimeSelectorTests` | 精确主版本匹配、最高版本、托管优先、忽略其他主版本、无匹配为 `null`、缺失 `javaVersion` 回退 8 |
| `Java/JavaRuntimeLayoutTests` | 托管目录名、非法主版本、可执行文件名与候选相对路径 |
| `Java/AdoptiumPlatformTests` | 各平台 / 架构映射、未知平台或架构抛出 `NotSupportedException` |
| `Java/AdoptiumJavaRuntimeParserTests` | ZIP / tar.gz 资产解析、多资产、字段缺失 / 类型 / 链接 / 摘要 / 尺寸 / 文件名 / 扩展名错误 |
| `Services/HttpVersionMetadataSourceTests` | 请求地址、成功解析、id 不一致、非 2xx、非法 JSON |
| `Services/HttpAdoptiumJavaRuntimeSourceTests` | 查询参数断言、成功筛选、无匹配返回 `null`、非 2xx、格式错误、未知平台 |
| `Services/SystemJavaRuntimeDetectorTests` | 候选来源与去重、托管 / `JAVA_HOME` / `PATH` 发现、不存在文件过滤、探测过滤与来源保留 |
| `Services/JavaRuntimeInstallServiceTests` | ZIP / tar.gz 安装、嵌套顶层归一化、复用已有运行时、版本不符重装、SHA-256 不符、非 2xx、无可用发行版、归档缺少可执行文件、安装后探测失败、取消、参数校验与临时文件清理 |
| `ViewModels/MainViewModelTests` | 需先选版本、解析并缓存 Java 要求、检测匹配 / 无匹配提示、元数据失败 / 超时映射、下载前自动解析要求、安装成功刷新列表、无发行版 / 校验失败 / 归档无效 / 网络 / 超时 / 写入 / 格式错误映射、取消与进度状态 |

## 9. 风险与缓解

| 风险 | 缓解 |
| --- | --- |
| 本机没有 Java 或版本不匹配 | 检测结果为空时提示可下载；下载默认使用 Adoptium Temurin JRE 并写入游戏目录托管区域，不依赖系统安装 |
| 第三方 API 结构或网络变化 | 使用公开 Adoptium v3 API；解析器严格校验并给出字段错误；集成测试覆盖请求参数与错误分支；真实端点探测作为人工验证项 |
| 下载归档被截断或损坏 | 流式 SHA-256 校验后再解压；失败清理 `.part` 与 staging，不覆盖已有有效托管目录（仅在新归档校验、解压成功后替换） |
| 归档路径穿越或恶意条目 | 使用 BCL `ZipFile` / `TarFile` 内置目标目录校验；归档经 HTTPS 与 SHA-256 校验；仅解压到专用临时 staging |
| 解压后目录层级随归档变化 | 单顶层目录自动归一化；优先检查 `bin/java(.exe)` 与 `Contents/Home/bin/java`，未命中时递归定位 |
| 探测子进程挂起或输出过多 | `java -version` 重定向并设置 5 秒超时，取消时终止进程树；仅读取版本行，避免大量输出 |
| 重复下载或并发检测 / 下载 | 已存在且探测主版本匹配的托管运行时直接复用；检测与安装期间禁用对应按钮；取消令牌贯穿网络与解压前后 |
| 各平台路径与可执行文件差异 | 目录布局、可执行文件名与常见安装目录按操作系统分别处理；测试使用可注入平台 / 环境与临时目录，不依赖真实用户环境 |

## 10. 验收标准

1. 选择任意版本执行“检测并匹配 Java”后，界面显示该版本所需 Java 主版本、检测到的本机运行时列表
   及匹配结论；存在同主版本运行时时优先选择最高版本且托管优先。
2. 本机缺少所需主版本时提示可下载；执行“下载 Java 运行时”后可从 Adoptium 下载、校验、解压并
   探测成功，文件位于 `<游戏目录>/runtime/java-{major}`，后续检测能识别为托管运行时。
3. 下载期间进度条与阶段文本更新、可取消；取消或失败后无残留 `.part` / staging 文件，且不破坏已有
   有效托管运行时。
4. SHA-256 不符、网络失败、超时、清单格式错误、归档无效、探测失败、写入失败与取消均显示明确中文提示，
   应用不崩溃且可重试。
5. 上述测试全部通过，Release 构建 0 警告，`dotnet format --verify-no-changes` 通过，应用启动冒烟无异常。
6. README、ARCHITECTURE、CHANGELOG 与开发计划状态同步，提交记录按核心 / 应用与界面 / 文档拆分。

## 11. 实施结果

- 交付内容：
  - 核心层：`UFookLauncher.Core.Java` 全部类型（版本解析与比较、`java -version` 输出解析、运行时模型与选择器、托管布局、Adoptium 平台映射与资产解析、运行时/探测/检测/安装接口、阶段进度与异常），以及 `UFookLauncher.Core.Minecraft.IVersionMetadataSource`。
  - 应用层：`HttpVersionMetadataSource`、`SystemJavaRuntimeCandidateProvider`、`ProcessJavaRuntimeProbe`、`SystemJavaRuntimeDetector`、`HttpAdoptiumJavaRuntimeSource`、`JavaRuntimeInstallService`；组合根 `App.axaml.cs` 复用清单（15 秒）与下载（10 分钟）客户端注入新服务。
  - 界面与视图模型：`JavaRuntimeItem`、`MainViewModel` 的检测匹配 / 下载 / 取消命令、进度与错误映射、需求主版本缓存、`MainWindow.axaml` 的“Java 运行时”区域。
  - 文档：`README.md`、`docs/ARCHITECTURE.md`、`CHANGELOG.md` 已同步。
- 验证结果：
  - `dotnet build UFookLauncher.slnx -c Release`：0 警告、0 错误。
  - `dotnet test UFookLauncher.slnx -c Release --no-build`：394 项通过、0 失败（较 M3 增加 134 项，含核心 `Java/` 75 项与 `MainViewModelTests` Java 命令用例）。
  - `dotnet format UFookLauncher.slnx --verify-no-changes --no-restore`：通过。
  - 启动冒烟：`dotnet run --project src/UFookLauncher -c Release --no-build` 运行 10 秒无异常输出，无残留进程。
  - 真实本机探测：识别系统 Java `25.0.4`（`C:\Users\14562\AppData\Local\Programs\Microsoft\jdk-25.0.4.7-hotspot\bin\java.exe`，来源 System）。
  - 真实 Adoptium 查询与下载安装：查询到 `jdk-21.0.13.1+2` 的 `OpenJDK21U-jre_x64_windows_hotspot_21.0.13.1_2.zip`（49,108,427 字节）；在临时游戏目录实测下载、校验、解压、探测全流程，阶段进度依次上报 `Checking(0)` → `Downloading(10–80)` → `Verifying(85)` → `Extracting(90)` → `Probing(95)` → `Completed(100)`；安装后运行 `<游戏目录>/runtime/java-21/bin/java.exe -version` 输出 `openjdk version "21.0.13.1"`（Temurin-21.0.13.1+2），托管目录无 `.part` / `.staging` 残留；再次调用直接复用已有托管运行时并上报 `Checking(0)` → `Completed(100)`，检测列表同时包含托管 Java 21.0.13.1 与系统 Java 25.0.4。探测用临时项目与安装产物已清理。
- 限制与后续：本阶段不持久化所选运行时，M5 启动游戏时再基于检测结果选择并组装启动参数；资源对象文件下载仍归后续模块。
