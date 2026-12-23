# M1 版本清单获取 · 开发计划

| 项目 | 内容 |
| --- | --- |
| 状态 | 已完成（2026-12-23） |
| 对应路线图 | M1 版本清单（见 [ARCHITECTURE.md](../ARCHITECTURE.md#后续模块规划)） |
| 涉及工程 | `UFookLauncher.Core`、`UFookLauncher`、`UFookLauncher.Tests` |
| 前置依赖 | 无（项目骨架已具备） |
| 建议分支 | `feat/version-manifest` |

## 1. 背景与目标

当前项目处于骨架阶段：主窗口只展示启动器名称、版本号与默认游戏目录，“启动游戏”按钮保持禁用。
本计划对应路线图第一项“版本清单获取”：从 Mojang 获取版本清单（`version_manifest_v2.json`），
解析后在界面列出可选版本并记录用户选择，为 M2 下载与校验阶段提供输入。

目标：

1. 在核心层提供不依赖网络的版本清单模型与纯函数解析器，可离线单元测试。
2. 用户可在主窗口主动拉取版本清单，看到正式版版本列表并选择其中一个版本。
3. 网络异常、超时与格式错误有明确的中文提示，应用不崩溃且支持重试。

## 2. 范围

### 2.1 包含

- 版本清单模型（`latest` 信息与版本条目列表）、JSON 解析器、数据源接口（核心层）。
- 基于 `HttpClient` 的数据源实现（应用层 `Services`）。
- 主视图模型的加载命令、版本列表、选中项、加载与错误状态。
- 主窗口的版本列表区域、获取按钮与加载/错误提示。
- 对应的单元测试与项目文档同步。

### 2.2 不包含（非目标）

- 不解析各版本独立的版本 JSON（客户端下载信息、库列表），属于 M2。
- 不做资源下载、完整性校验、账户登录、Java 探测与游戏启动；“启动游戏”按钮维持禁用。
- 不引入页面导航基础设施：第一个列表直接放在主窗口，`ViewLocator` 继续预留。
- 不做本地缓存与配置持久化：所选版本仅保存在内存，重启后重置。

## 3. 现状基线

| 位置 | 现状 |
| --- | --- |
| `src/UFookLauncher.Core` | `LauncherInfo`、`Minecraft/GameVersion`、`Paths/GameDirectoryResolver`；无任何 UI 包引用 |
| `src/UFookLauncher` | `Program.cs`、`App.axaml(.cs)`、`ViewLocator`、`Views/MainWindow.axaml(.cs)`、`ViewModels/MainViewModel.cs`；尚无 `Services` 目录 |
| `tests/UFookLauncher.Tests` | `Minecraft/`、`Paths/` 镜像测试；xUnit，当前 21 项通过；仅引用 Core |
| 构建与规范 | CPM（`Directory.Packages.props`）、`Directory.Build.props`、`.editorconfig`；CI 在 ubuntu 与 windows 上执行 restore → build → test |

## 4. 总体方案

数据流：`HttpVersionManifestSource`（应用层，HTTP 获取）→ `VersionManifestParser`（核心层，纯函数解析）→
`MainViewModel`（命令与可绑定状态）→ `MainWindow.axaml`（列表与提示）。

核心层只定义模型、解析器与 `IVersionManifestSource` 接口，不发起真实网络请求；HTTP 实现放在应用层的
`Services` 目录，使视图模型只依赖核心层抽象，并便于在测试或预览中替换。

清单地址：`https://piston-meta.mojang.com/mc/game/version_manifest_v2.json`，关注字段：

```json
{
  "latest": { "release": "1.21.4", "snapshot": "25w02a" },
  "versions": [
    {
      "id": "1.21.4",
      "type": "release",
      "url": "https://piston-meta.mojang.com/v1/packages/.../1.21.4.json",
      "time": "...",
      "releaseTime": "...",
      "sha1": "...",
      "complianceLevel": 1
    }
  ]
}
```

## 5. 分步任务

### 步骤 1：核心层 —— 清单模型、解析器与数据源抽象

| 交付物 | 说明 |
| --- | --- |
| `src/UFookLauncher.Core/Minecraft/VersionManifest.cs` | `VersionManifest`、`VersionManifestLatest`、`VersionEntry` 记录类型 |
| `src/UFookLauncher.Core/Minecraft/VersionManifestParser.cs` | 纯函数 `Parse(string json)` |
| `src/UFookLauncher.Core/Minecraft/IVersionManifestSource.cs` | 数据源抽象接口 |
| `tests/UFookLauncher.Tests/Minecraft/VersionManifestParserTests.cs` | 解析器单元测试（正常与异常输入） |

建议接口草案：

```csharp
public sealed record VersionManifest(VersionManifestLatest Latest, IReadOnlyList<VersionEntry> Versions);

public sealed record VersionManifestLatest(string Release, string Snapshot);

public sealed record VersionEntry(
    string Id,
    string Type,
    Uri Url,
    DateTimeOffset ReleaseTime,
    DateTimeOffset Time,
    string Sha1);

public static class VersionManifestParser
{
    public static VersionManifest Parse(string json);
}

public interface IVersionManifestSource
{
    Task<VersionManifest> FetchAsync(CancellationToken cancellationToken = default);
}
```

实施要点：

- 使用 BCL 内置的 `System.Text.Json`，并配合源生成上下文（`JsonSerializerContext`）注册模型类型，
  属性以 `[JsonPropertyName]` 映射 camelCase 字段；不新增第三方包。
- 解析规则：忽略未知字段；未知 `type` 保留原始字符串，不视为错误（向前兼容）；
  `latest` 或 `versions` 缺失、字段类型不符、非 JSON 输入时抛出 `FormatException`，消息需指明原因。
- `Parse` 不访问网络、文件或环境变量，保证测试可离线、可重复。
- 版本列表沿用清单原始顺序（Mojang 按发布时间倒序提供）；正式版筛选（`Type == "release"`）在视图模型完成，
  避免在核心层固化展示规则。

验收标准：

- 覆盖合法最小 JSON、含未知字段的 JSON、缺少 `latest`/`versions`、字段类型错误、空字符串、非 JSON 六类输入。
- 新增测试全部离线通过；`UFookLauncher.Core` 未新增任何包引用。

### 步骤 2：视图模型 —— 加载命令与状态编排

| 交付物 | 说明 |
| --- | --- |
| `src/UFookLauncher/Services/HttpVersionManifestSource.cs` | 使用 `HttpClient` 拉取清单文本并调用解析器 |
| `src/UFookLauncher/ViewModels/MainViewModel.cs` | 版本列表、选中项、加载/错误状态与异步加载命令 |

实施要点：

- `HttpVersionManifestSource(HttpClient httpClient)` 接收外部注入的 `HttpClient`；实例由组合根
  （`App.axaml.cs`）创建并复用，设置合理超时（约 15 秒）与 `User-Agent`。
- `MainViewModel` 新增可绑定状态：
  - `Versions`：正式版版本条目列表（`IReadOnlyList<VersionEntry>` 或 `ObservableCollection`）；
  - `SelectedVersion`：当前选中的 `VersionEntry?`；
  - `IsLoading`：是否正在加载；
  - `ErrorMessage`：错误提示文本（为空表示无错误），可派生 `HasError` 供视图控制可见性；
  - `[RelayCommand]` 异步方法 `LoadVersionsAsync(CancellationToken)`，源生成 `LoadVersionsCommand`。
- 加载成功：过滤 `Type == "release"`，默认选中 `Latest.Release` 对应条目，更新 `StatusMessage`
  （例如“已加载 N 个正式版，当前选择 1.21.4”）。
- 加载失败：分别捕获 `HttpRequestException`（网络/非 2xx）、`TaskCanceledException`（超时或取消）、
  `FormatException`（解析失败），转换为清晰的中文 `ErrorMessage`；保留原有列表，应用不崩溃；
  无论成功失败都复位 `IsLoading`。
- 构造注入：`MainViewModel(IVersionManifestSource source)`；保留无参构造函数供 XAML 设计时预览使用。
  构造函数只做纯赋值，任何网络请求只能由命令触发。`App.axaml.cs` 中改为
  `new MainViewModel(new HttpVersionManifestSource(httpClient))`。
- 异步命令回到 UI 线程后再更新集合与属性，视图模型中不使用 `ConfigureAwait(false)`。

验收标准：

- 冒烟验证成功与失败两条路径；加载期间再次触发不会发起重复请求（命令可执行状态或取消机制约束）。
- 设计时预览（`Design.DataContext`）可正常渲染，不产生任何网络请求。

### 步骤 3：视图 —— 主窗口接入版本列表

| 交付物 | 说明 |
| --- | --- |
| `src/UFookLauncher/Views/MainWindow.axaml` | 版本列表、获取按钮、加载与错误提示 |

实施要点：

- 在现有 `Grid`（`RowDefinitions="Auto,*,Auto"`）中部新增版本区域：
  - 获取按钮：`Command="{Binding LoadVersionsCommand}"`，加载中禁用（`IsEnabled="{Binding !IsLoading}"`）；
  - 版本列表：`ListBox` 绑定 `ItemsSource="{Binding Versions}"` 与 `SelectedItem="{Binding SelectedVersion}"`，
    `ItemTemplate` 主显示 `Id`，可附带 `Type` 或 `ReleaseTime` 作为次要信息；
  - 加载提示绑定 `IsLoading`，错误提示绑定 `ErrorMessage`（`HasError` 控制可见性）。
- 保持 `x:DataType="vm:MainViewModel"` 编译绑定，新增绑定全部经过编译期校验；不向 code-behind 添加逻辑。
- “启动游戏”按钮维持禁用。
- 若后续出现第二个独立页面，再将本区域拆分为 `Views/VersionListView.axaml` 与
  `ViewModels/VersionListViewModel.cs`，由 `ContentControl Content="{Binding CurrentPage}"` 承载
  （`ViewLocator` 可自动映射）；M1 不预先实施。

验收标准：

- 窗口缩放正常，版本列表可滚动，选择条目后选中状态与视图模型同步。
- 加载中与错误状态下界面反馈清晰，错误恢复后可重新获取。

### 步骤 4：配置、验证与文档

- 依赖：不新增 NuGet 包（`HttpClient` 与 `System.Text.Json` 均属 BCL）；如后续确需引入，
  仅登记到 `Directory.Packages.props`，`.csproj` 中不写版本号。`Directory.Build.props` 无需改动。
- 本地校验命令：

```bash
dotnet format UFookLauncher.slnx --verify-no-changes
dotnet build UFookLauncher.slnx -c Release
dotnet test UFookLauncher.slnx -c Release
dotnet run --project src/UFookLauncher
```

- 手动冒烟场景：
  1. 正常网络下点击“获取版本清单”，列表出现正式版；
  2. 选择某个版本，状态文本同步更新；
  3. 断网或无效代理下触发，显示中文错误提示，应用不崩溃；
  4. 恢复网络后重试成功。
- 文档同步：
  - `README.md` 功能状态表更新“版本清单获取”状态；
  - `docs/ARCHITECTURE.md` 核心层类型表补充新增类型，并勾选路线图对应条目；
  - `CHANGELOG.md` 的 `[Unreleased]` 下新增 `### 新增` 条目。
- 提交建议：在 `feat/version-manifest` 分支上按步骤拆分提交，例如
  `feat(minecraft): 新增版本清单模型与解析器`、`feat(ui): 主窗口接入版本清单获取与展示`、
  `docs: 更新 M1 功能状态与路线图`；PR 按 [CONTRIBUTING.md](../../CONTRIBUTING.md) 流程提交。

## 6. 整体验收标准

1. 联网环境下点击“获取版本清单”后，界面列出正式版版本 ID，并默认选中最新正式版。
2. 用户可切换选中版本，界面明确显示当前所选版本。
3. 断网、超时、HTTP 非 2xx 或非法 JSON 时显示中文错误提示，应用不崩溃且可重试；加载期间不重复触发。
4. 设计时预览与构造函数不产生网络请求。
5. 新增解析器测试覆盖正常与异常输入且全部离线通过；Release 构建 0 警告；
   `dotnet format --verify-no-changes` 通过。
6. `UFookLauncher.Core` 未引入 Avalonia 或 CommunityToolkit.Mvvm 引用；README、ARCHITECTURE、CHANGELOG 已同步。
7. CI（ubuntu-latest 与 windows-latest）全部通过。

## 7. 风险与注意事项

| 风险 | 应对 |
| --- | --- |
| Mojang 端点不可达、限流或超时 | 明确超时时间、中文错误提示与重试入口；设置 `User-Agent`；不在构造函数自动请求 |
| 清单结构演进（新增字段、新 `type` 取值） | 忽略未知字段；`type` 保留原始字符串，不因未知值抛异常 |
| 反射序列化在裁剪或 NativeAOT 下失效 | 使用 `System.Text.Json` 源生成上下文 |
| 设计时预览触发网络 | 构造函数只做纯赋值，预览使用无参构造；请求仅由命令触发 |
| 跨线程更新 UI 绑定 | 异步命令在 UI 上下文恢复后再更新集合与属性，不使用 `ConfigureAwait(false)` |
| 依赖清单现有顺序展示 | 如后续要求稳定排序，在核心层增加显式排序并提供对应测试 |

## 8. 实施清单

- [x] 步骤 1：核心层模型、解析器、数据源接口与解析器测试
- [x] 步骤 2：`HttpVersionManifestSource` 与 `MainViewModel` 状态、命令、组合根接入
- [x] 步骤 3：主窗口版本列表、获取按钮、加载与错误提示
- [x] 步骤 4：格式/构建/测试校验、手动冒烟、README/ARCHITECTURE/CHANGELOG 同步
