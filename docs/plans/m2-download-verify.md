# M2 下载与校验 · 开发计划

| 项目 | 内容 |
| --- | --- |
| 状态 | 已完成（2026-12-23） |
| 对应路线图 | M2 下载与校验（见 [ARCHITECTURE.md](../ARCHITECTURE.md#后续模块规划)） |
| 涉及工程 | `UFookLauncher.Core`、`UFookLauncher`、`UFookLauncher.Tests` |
| 前置依赖 | M1 版本清单获取已完成 |
| 建议分支 | `feat/download-verify` |

## 1. 背景与目标

M1 已完成版本清单获取与正式版选择：主窗口可列出正式版并记录用户选择，但尚无任何文件落地。
本计划对应路线图“M2 下载与校验”：根据所选版本条目获取版本详情 JSON，解析出需要下载的文件，
并发下载到游戏目录并进行 SHA-1 完整性校验，为 M5 启动游戏准备客户端、库文件与资源索引。

目标：

1. 在核心层提供不依赖网络与文件系统的版本详情模型、解析器、平台规则求值与下载计划构建器，
   全部可离线单元测试。
2. 应用层提供下载校验服务：跳过已校验文件、重新下载损坏文件、临时文件校验通过后原子替换，
   支持并发、进度回报与取消。
3. 主窗口可对所选版本执行“下载并校验”，展示进度并可取消；网络、超时、校验失败、数据格式与
   写入失败均有明确中文提示，应用不崩溃且可重试。

## 2. 范围

### 2.1 包含

- 版本详情 JSON 模型与解析器（`id`、`type`、`mainClass`、`assets`、`assetIndex`、`downloads.client`、
  `javaVersion`、`libraries` 及其 `rules` / `downloads` / `natives` / `extract`）。
- 平台条件（操作系统、架构、版本、feature）规则求值，用于筛选当前平台适用的库文件。
- 下载计划构建：版本详情 JSON、客户端 JAR、资源索引 JSON、当前平台库文件（含旧版 `natives`
  分类器），输出游戏目录内的相对路径。
- SHA-1 计算与校验工具、校验失败异常。
- 应用层 `VersionInstallService`：复用已通过校验的本地文件、并发下载、边下边算哈希、
  校验通过后原子替换、进度回报与取消。
- 主视图模型的下载命令、进度、取消命令与中文错误提示；主窗口的下载按钮、进度条与取消按钮。
- 对应的单元测试与项目文档同步。

### 2.2 不包含（非目标）

- 不下载资源对象文件（`assets/objects`）与日志配置（`logging`）：资源索引 JSON 已下载并校验，
  资源对象补全留待后续资源模块或 M5 启动前准备阶段。
- 不做库文件解压、类路径拼接、JVM / 游戏参数组装与进程启动，属于 M5。
- 不做账户认证、Java 运行时探测或下载，属于 M3 / M4。
- 不做下载限速、断点续传与镜像源切换：失败文件保留已校验的其余文件，重试时仅重新下载缺失或
  损坏项。
- 不做游戏目录设置界面与配置持久化：继续使用 `GameDirectoryResolver` 推导的默认目录。

## 3. 现状基线

| 位置 | 现状 |
| --- | --- |
| `src/UFookLauncher.Core` | `VersionManifest` 模型与 `VersionManifestParser`、`IVersionManifestSource`、`GameVersion`、`GameDirectoryResolver`；无网络与文件访问 |
| `src/UFookLauncher` | `HttpVersionManifestSource`、`MainViewModel`（版本清单加载与选择）、`MainWindow`（版本列表、错误提示、禁用的启动按钮）；`App.axaml.cs` 复用 15 秒超时的 `HttpClient` |
| `tests/UFookLauncher.Tests` | 解析器、路径、版本号与清单 HTTP 数据源测试，共 44 项通过；不访问真实网络与用户目录 |
| 构建与规范 | CPM、`Directory.Build.props`、`.editorconfig`；CI 在 ubuntu 与 windows 上执行 restore → build → test |

## 4. 总体方案

数据流：

```text
VersionEntry（M1 选中项）
        │
        ▼
VersionInstallService（应用层）
  1. 读取本地版本 JSON；缺失或哈希不符则经 HTTP 下载并按 manifest 条目 sha1 校验
  2. VersionMetadataParser（核心层，纯函数）解析版本详情
  3. DownloadPlanBuilder（核心层，纯函数）按平台规则生成下载计划
  4. 并发处理计划项：本地文件 SHA-1 匹配则跳过；否则下载到 *.part 边写边算 SHA-1，
     校验通过后 File.Move 原子替换
        │  进度 / 结果 / 异常
        ▼
MainViewModel（IsDownloading、ProgressPercent、DownloadProgressText、ErrorMessage、状态文本）
        │
        ▼
MainWindow（下载并校验、取消、进度条、进度文本、错误提示）
```

核心层保持纯函数与设备无关：版本详情解析、规则求值、路径推导与哈希计算都不直接访问网络或
文件系统；HTTP 与文件读写集中在应用层 `Services/VersionInstallService`。组合根为下载创建独立的
`HttpClient`（约 10 分钟超时，避免清单获取的 15 秒超时误伤大文件），并在退出时一并释放。

版本详情关注字段（节选）：

```json
{
  "id": "1.21.4",
  "type": "release",
  "mainClass": "net.minecraft.client.main.Main",
  "assets": "19",
  "assetIndex": { "id": "19", "sha1": "...", "size": 123, "totalSize": 456, "url": "https://..." },
  "downloads": {
    "client": { "sha1": "...", "size": 25418261, "url": "https://..." }
  },
  "javaVersion": { "component": "java-runtime-delta", "majorVersion": 21 },
  "libraries": [
    {
      "name": "com.example:demo:1.0",
      "rules": [{ "action": "allow", "os": { "name": "windows" } }],
      "downloads": {
        "artifact": { "path": "com/example/demo/1.0/demo-1.0.jar", "sha1": "...", "size": 10, "url": "https://..." }
      }
    }
  ]
}
```

下载计划中的相对路径（以 `/` 分隔，相对于游戏目录）：

| 类型 | 相对路径 |
| --- | --- |
| 版本详情 | `versions/{id}/{id}.json` |
| 客户端 JAR | `versions/{id}/{id}.jar` |
| 资源索引 | `assets/indexes/{assetIndex.id}.json` |
| 库文件 | `libraries/{artifact.path}` |
| 旧版 natives 分类器 | `libraries/{classifier.path}` |

## 5. 分步任务

### 步骤 1：核心层 —— 版本详情模型、解析器、规则求值与下载计划

| 交付物 | 说明 |
| --- | --- |
| `src/UFookLauncher.Core/Minecraft/VersionMetadata.cs` | `VersionMetadata`、`DownloadInfo`、`AssetIndexInfo`、`JavaVersionInfo`、`Library`、`LibraryDownloads`、`LibraryRule`、`RuleAction`、`OsCondition` |
| `src/UFookLauncher.Core/Minecraft/VersionMetadataParser.cs` | 纯函数 `Parse(string json)`，`System.Text.Json` 源生成 |
| `src/UFookLauncher.Core/Minecraft/RuleEvaluator.cs` | `PlatformInfo` 与规则求值（`os.name`、`os.version` 正则、`os.arch`、`features`） |
| `src/UFookLauncher.Core/Minecraft/VersionPaths.cs` | 版本相关相对路径推导与路径段安全校验 |
| `src/UFookLauncher.Core/Minecraft/DownloadPlan.cs` | `DownloadKind`、`DownloadItem`、`DownloadPlan`、`DownloadPlanBuilder` |
| `src/UFookLauncher.Core/Minecraft/IVersionInstaller.cs` | 安装抽象、`VersionInstallProgress`、`VersionInstallResult` |
| `src/UFookLauncher.Core/Hashing/Sha1Hash.cs` | SHA-1 计算（字节、流、异步流）、忽略大小写比较与格式校验 |
| `src/UFookLauncher.Core/Hashing/HashMismatchException.cs` | 校验失败异常（含相对路径、期望与实际哈希） |
| `tests/UFookLauncher.Tests/Minecraft/VersionMetadataParserTests.cs` | 解析器正常与异常输入测试 |
| `tests/UFookLauncher.Tests/Minecraft/RuleEvaluatorTests.cs` | 规则求值测试 |
| `tests/UFookLauncher.Tests/Minecraft/DownloadPlanBuilderTests.cs` | 下载计划测试 |
| `tests/UFookLauncher.Tests/Hashing/Sha1HashTests.cs` | 哈希工具测试 |

接口草案：

```csharp
public sealed record VersionMetadata(
    string Id,
    string Type,
    string MainClass,
    string Assets,
    AssetIndexInfo AssetIndex,
    DownloadInfo Client,
    JavaVersionInfo? JavaVersion,
    IReadOnlyList<Library> Libraries);

public sealed record DownloadInfo(Uri Url, string Sha1, long Size, string? Path);

public sealed record AssetIndexInfo(string Id, Uri Url, string Sha1, long Size, long? TotalSize);

public sealed record Library(
    string Name,
    IReadOnlyList<LibraryRule> Rules,
    LibraryDownloads Downloads,
    IReadOnlyDictionary<string, string> Natives,
    IReadOnlyList<string> ExtractExclude);

public sealed record PlatformInfo(string OsName, string Arch, string? OsVersion = null)
{
    public static PlatformInfo Current { get; }
}

public sealed record DownloadItem(DownloadKind Kind, string RelativePath, Uri Url, string Sha1, long? Size);

public sealed record DownloadPlan(string VersionId, IReadOnlyList<DownloadItem> Items);

public static class DownloadPlanBuilder
{
    public static DownloadPlan Build(VersionEntry version, VersionMetadata metadata, PlatformInfo platform);
}

public interface IVersionInstaller
{
    Task<VersionInstallResult> InstallAsync(
        VersionEntry version,
        string gameDirectory,
        IProgress<VersionInstallProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

public sealed record VersionInstallProgress(
    int CompletedItems,
    int TotalItems,
    string RelativePath,
    long CompletedBytes,
    long TotalBytes);

public sealed record VersionInstallResult(
    string VersionId,
    int DownloadedFiles,
    int ReusedFiles,
    long DownloadedBytes);
```

实施要点：

- 解析器使用 `System.Text.Json` 源生成上下文；忽略未知字段；缺少必需字段、字段类型不符、URL 非
  HTTP/HTTPS 绝对地址、SHA-1 非 40 位十六进制、尺寸为负、库条目路径为绝对路径或含 `..` /
  反斜杠 / 盘符等穿越风险时抛出 `FormatException`，消息包含字段路径。
- 库条目允许缺少 `downloads`（解析为空下载，构建计划时跳过）；`rules` 缺省表示允许；
  未知 `type` 继续按原样保留；规则动作支持 `allow` / `deny`，旧版版本 JSON 的 `disallow`
  按 `deny` 解析（真实旧版本探测确认）。
- 规则求值遵循 Mojang 语义：无规则默认允许；否则默认不允许，按顺序逐条匹配，最后一条匹配规则决定
  结果。`os.version` 按正则匹配并设置超时；`features` 按缺省全为 `false` 匹配。
- 下载计划按“版本详情 → 客户端 → 资源索引 → 库文件（按清单顺序，先 artifact 后 natives 分类器）”
  排列，按相对路径去重；旧版 `natives` 值中的 `${arch}` 按平台替换为 `32` 或 `64`。
- 路径推导拒绝空、根路径、`.`、`..`、反斜杠与冒号，防止恶意版本 ID 或库路径写出游戏目录。

验收标准：

- 覆盖合法最小 JSON、完整库条目（规则、分类器、natives、extract）、未知字段、各类非法输入。
- 规则求值覆盖操作系统、架构、版本正则、feature 与规则顺序。
- 下载计划覆盖不同平台筛选、旧版 natives、路径去重、版本 ID 不安全与 id 不一致。
- 新增测试全部离线通过；`UFookLauncher.Core` 未新增任何包引用。

### 步骤 2：应用层 —— 下载校验服务与组合根

| 交付物 | 说明 |
| --- | --- |
| `src/UFookLauncher/Services/VersionInstallService.cs` | `IVersionInstaller` 实现：版本 JSON 获取/复用与校验、解析、计划构建、并发下载与校验 |
| `src/UFookLauncher/App.axaml.cs` | 创建独立下载 `HttpClient`（约 10 分钟超时、`User-Agent`），注入 `VersionInstallService`，退出时释放 |
| `tests/UFookLauncher.Tests/Services/VersionInstallServiceTests.cs` | 伪造 `HttpMessageHandler` 与临时目录测试安装流程 |

实施要点：

- 构造函数 `VersionInstallService(HttpClient httpClient, PlatformInfo? platform = null, int maxConcurrency = 4)`；
  `platform` 缺省使用 `PlatformInfo.Current`，便于测试指定平台。
- 版本详情 JSON：本地 `versions/{id}/{id}.json` 哈希与清单条目 `sha1` 一致时直接复用，否则下载、
  校验哈希后以临时文件原子写入；解析前校验 `metadata.Id == version.Id`。
- 计划项处理：本地文件存在且 SHA-1 匹配则跳过并计入复用；否则下载到 `目标路径 + ".part"`，
  流式写入并增量计算 SHA-1，完成后与期望值比较：
  - 匹配：`File.Move(temp, target, overwrite: true)` 原子替换；
  - 不匹配：删除临时文件并抛出 `HashMismatchException`；
  - 任何异常或取消均尽量清理临时文件。
- 使用 `Parallel.ForEachAsync` 与 `MaxDegreeOfParallelism = maxConcurrency` 控制并发；
  HTTP 使用 `HttpCompletionOption.ResponseHeadersRead` 流式读取，非 2xx 由
  `EnsureSuccessStatusCode` 抛出 `HttpRequestException`。
- 进度：每完成一个计划项（含跳过项）回报一次，`CompletedItems` / `TotalItems` 为文件数，
  `CompletedBytes` / `TotalBytes` 为按声明尺寸累计的字节数（版本 JSON 以实际字节数计）。
  `DownloadedBytes` 仅统计本次实际从网络下载的字节。
- 取消与超时沿用 `OperationCanceledException`：调用方令牌取消与 `HttpClient` 超时由视图模型区分。

验收标准：

- 全新安装按计划落盘并返回正确的下载/复用计数与字节数；
- 重复执行不发起网络请求；损坏文件仅重新下载该项；
- 版本 JSON 或文件内容哈希不符抛出 `HashMismatchException` 且不留下目标文件与 `.part`；
- 非 2xx、取消路径正确；并发度不超过配置上限；
- 全部测试使用临时目录与伪处理器，不访问真实网络与用户目录。

### 步骤 3：视图模型与视图 —— 下载命令、进度与取消

| 交付物 | 说明 |
| --- | --- |
| `src/UFookLauncher/ViewModels/MainViewModel.cs` | 注入 `IVersionInstaller`；新增 `IsDownloading`、`ProgressPercent`、`DownloadProgressText`、`InstallVersionCommand`（可取消）与错误映射 |
| `src/UFookLauncher/Views/MainWindow.axaml` | “下载并校验版本”按钮、取消按钮、进度条与进度文本；下载期间禁用列表与清单加载 |
| `tests/UFookLauncher.Tests/ViewModels/MainViewModelTests.cs` | 伪造数据源与安装器测试命令、状态、错误与取消 |

实施要点：

- 构造函数改为 `MainViewModel(IVersionManifestSource versionManifestSource, IVersionInstaller versionInstaller)`；
  无参构造函数仅用于设计时预览，创建默认服务但不发请求。
- `LoadVersionsCommand` 与 `InstallVersionCommand` 的 `CanExecute` 同时要求未在加载且未在下载；
  `SelectedVersion` 变化时通知`InstallVersionCommand` 可执行状态更新。
- `[RelayCommand(CanExecute = nameof(CanInstallVersion), IncludeCancelCommand = true)]` 生成
  `InstallVersionCommand` 与 `InstallVersionCancelCommand`。
- `InstallVersionAsync`：
  - 开始：清空 `ErrorMessage`，复位进度，`StatusMessage = "正在下载并校验版本 {id}…"`；
  - 使用 `Progress<VersionInstallProgress>` 更新百分比与“正在下载并校验（已完成/总数）：相对路径”，
    仅当 `IsDownloading` 为真时应用，避免收尾后的迟到回调；
  - 成功：`ProgressPercent = 100`，状态提示新增下载与复用文件数；
  - 取消：状态提示“已取消版本 {id} 的下载。”，不视为错误；
  - `OperationCanceledException`（非调用方取消，即超时）、`HttpRequestException`、
    `HashMismatchException`、`FormatException`、`IOException` / `UnauthorizedAccessException`
    分别映射为中文 `ErrorMessage`；
  - `finally` 复位 `IsDownloading` 并清空进度文本。
- 视图：右侧版本区域下方增加“下载并校验版本”按钮（绑定命令，自动按可执行状态禁用）、
  “取消”按钮与进度条/进度文本（`IsVisible="{Binding IsDownloading}"`）；下载期间 `ListBox`
  使用 `IsEnabled="{Binding !IsDownloading}"` 禁止切换版本；“启动游戏”按钮维持禁用。

验收标准：

- 未选择版本或正在加载 / 下载时无法触发下载；
- 下载中显示进度并可取消，结束后进度区域隐藏；
- 成功与各类失败均更新状态或错误提示且 `IsDownloading` 复位，重试入口保持可用。

### 步骤 4：验证、冒烟与文档

- 依赖：不新增 NuGet 包（`HttpClient`、`System.Text.Json`、`System.Security.Cryptography` 均属 BCL）。
- 本地校验命令：

```bash
dotnet format UFookLauncher.slnx --verify-no-changes
dotnet build UFookLauncher.slnx -c Release
dotnet test UFookLauncher.slnx -c Release
dotnet run --project src/UFookLauncher
```

- 手动冒烟场景：
  1. 获取版本清单并选择正式版，点击“下载并校验版本”，观察进度条与进度文本；
  2. 再次点击，全部文件复用，不重复下载；
  3. 下载过程中点击“取消”，状态提示已取消，进度区域隐藏；
  4. 断网或无效代理下触发，显示中文错误提示，应用不崩溃；
  5. 恢复网络后重试，已校验文件复用、缺失文件补齐。
- 真实端点冒烟（已执行）：以历史小版本 `rd-132211` 对官方端点完整安装 12 个文件（版本 JSON、客户端、
  资源索引 `pre-1.6`、10 个库文件含 `natives-windows` 分类器，共约 2.56 MB），确认首次全部下载、
  第二次全部复用且无请求、篡改单个库后仅重下该项；另以最新正式版 `26.4.1` 验证解析与下载计划
  （115 个库筛选为 75 个库文件，共 78 项、路径无重复）。
- 文档同步：
  - `README.md` 功能状态表更新下载与校验状态，并注明资源对象尚未包含；
  - `docs/ARCHITECTURE.md` 补充核心层类型表、应用层服务、组合根与关键决策，勾选路线图对应条目；
  - `CHANGELOG.md` 的 `[Unreleased]` 下新增 `### 新增` 条目；
  - 本计划状态与实施清单。
- 提交建议：按步骤拆分提交，例如
  `docs: 新增 M2 下载与校验开发计划`、`feat(minecraft): 新增版本详情解析、规则求值与下载计划`、
  `feat(ui): 接入版本下载与 SHA-1 完整性校验`、`docs: 更新 M2 功能状态与路线图`。

## 6. 整体验收标准

1. 联网环境下对所选正式版执行下载并校验后，`versions/{id}/{id}.json`、`versions/{id}/{id}.jar`、
   `assets/indexes/{assetIndex.id}.json` 与当前平台库文件全部就位且 SHA-1 与版本详情一致。
2. 重复执行跳过全部已校验文件且不发起下载请求；篡改或损坏的本地文件被重新下载并替换。
3. 下载服务端返回错误内容时触发 SHA-1 校验失败，不覆盖为损坏文件、不残留 `.part`，界面显示中文提示。
4. 并发数不超过配置上限；支持取消与超时；进度百分比单调推进并在成功时为 100%。
5. 新增核心层、服务层与视图模型测试全部离线通过；Release 构建 0 警告；
   `dotnet format --verify-no-changes` 通过。
6. `UFookLauncher.Core` 未引入 Avalonia、CommunityToolkit.Mvvm 或新包引用；README、ARCHITECTURE、
   CHANGELOG 与本计划已同步。
7. CI（ubuntu-latest 与 windows-latest）全部通过。

## 7. 风险与注意事项

| 风险 | 应对 |
| --- | --- |
| 大文件下载被清单用 `HttpClient` 的 15 秒超时打断 | 组合根为下载创建独立 `HttpClient`（约 10 分钟超时），清单获取仍保持 15 秒 |
| 下载中断留下半个文件被误当作已完成 | 仅写 `*.part`，SHA-1 校验通过后才原子移动到目标路径；异常与取消时清理临时文件 |
| 校验失败覆盖原有可用文件 | 校验在临时文件上进行，失败直接删除临时文件，不触碰目标路径 |
| 恶意或不规范的版本 ID / 库路径写出游戏目录 | 路径段与相对路径校验拒绝 `..`、根路径、反斜杠、冒号等；计划构建阶段再校验版本 ID 与资源索引 ID |
| 库条目数量多导致请求拥堵或限流 | 默认 4 并发、`HttpCompletionOption.ResponseHeadersRead` 流式读取、复用已校验文件 |
| 旧版本清单结构差异（`natives` 映射 + `classifiers`、`disallow` 动作） | 解析器同时支持 artifact 与 `natives` / `classifiers`，`disallow` 视为 `deny`；`${arch}` 占位符按平台替换 |
| 规则含未知 `features` 或无效版本正则 | 缺省 feature 视为 `false`；无效正则视为不匹配；未知字段忽略 |
| 进度回调在任务结束后到达导致界面残留 | 视图模型仅在 `IsDownloading` 为真时应用进度；`finally` 清空进度文本并复位标志 |
| 资源对象未下载导致版本不可直接启动 | 在计划、README 与架构文档中明确 M2 边界，资源对象由后续资源模块或 M5 启动前准备阶段补全 |

## 8. 实施清单

- [x] 步骤 1：核心层版本详情模型、解析器、规则求值、下载计划、哈希工具与安装接口
- [x] 步骤 2：`VersionInstallService` 下载校验服务、组合根独立下载客户端与服务测试
- [x] 步骤 3：`MainViewModel` 下载命令/进度/取消/错误映射与 `MainWindow` 视图接入及测试
- [x] 步骤 4：格式/构建/测试校验、启动冒烟、真实端点冒烟与 README/ARCHITECTURE/CHANGELOG 同步
