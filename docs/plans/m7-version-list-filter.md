# M7 版本列表搜索、筛选与已安装标记 · 开发计划

| 项目 | 内容 |
| --- | --- |
| 状态 | 已完成（2026-12-24） |
| 对应路线图 | v0.1.0 之后的首个体验增强（见 [ARCHITECTURE.md](../ARCHITECTURE.md#路线图)） |
| 涉及工程 | `UFookLauncher.Core`、`UFookLauncher`、`UFookLauncher.Tests` |
| 前置依赖 | M1 版本清单、M2 下载与校验、M6 资源对象、v0.1.0 发布已完成 |
| 建议分支 | `feat/version-list-filter` |

## 1. 背景与目标

版本清单包含全部正式版、快照与远古版本（Beta / Alpha），但当前
`MainViewModel.LoadVersionsAsync` 只保留 `release` 类型，界面仅以纯文本列出约 900 个正式版，
用户既无法快速定位某个版本（如 `1.20` 或 `25w02a`），也看不到版本类型、发布日期以及该版本是否
已存在于当前游戏目录。本阶段对应 v0.1.0 后优先级最高的体验增强：

1. 核心层新增纯函数的版本筛选与类型标签推导 `VersionListFilter`（关键词 + 类型选择），可脱离界面测试。
2. 视图模型保留清单中的全部版本，提供搜索文本与类型筛选（默认正式版，保持既有行为），
   以可观察的列表项模型 `VersionListItem` 展示版本号、类型标签、发布日期与“已安装”标记。
3. 新增抽象 `IInstalledVersionScanner` 与应用层实现 `InstalledVersionScanner`：
   当游戏目录下 `versions/{id}/{id}.json` 与 `versions/{id}/{id}.jar` 同时存在时视为已安装；
   在加载清单、安装完成、切换 / 保存 / 恢复游戏目录后即时刷新标记。
4. 界面右侧区域增加搜索框、类型下拉筛选与空结果提示；列表项显示类型、发布日期与“已安装”标记。
5. 核心层、扫描服务与视图模型单元测试，以及 README / ARCHITECTURE / CHANGELOG 同步。

## 2. 范围

### 2.1 包含

- 核心层 `UFookLauncher.Core.Minecraft`：
  - `VersionTypeSelection`：`Release`、`Snapshot`、`OldBeta`、`OldAlpha`、`All`。
  - `VersionListFilter`：
    - `Filter(entries, searchText, selection)`：保持清单原始顺序；类型匹配不区分大小写；
      `searchText` 去除首尾空白后为空表示不过滤，否则要求 `Id` 包含关键词（`OrdinalIgnoreCase`）；
    - `MatchesType(entry, selection)`：按 `Type` 原文精确匹配（忽略大小写），`All` 匹配全部；
    - `GetTypeLabel(type)`：`release` → 正式版、`snapshot` → 快照、`old_beta` → 旧版 Beta、
      `old_alpha` → 旧版 Alpha，空值 → 未知类型，其余未知取值按原文展示。
  - `IInstalledVersionScanner`：抽象 `FindInstalledVersionIds(gameDirectory)`，返回版本号集合。
- 应用层：
  - `Services/InstalledVersionScanner`：扫描 `{gameDirectory}/versions` 下的直接子目录，目录名作为版本号，
    经 `VersionPaths.VersionJson` / `VersionPaths.ClientJar` 校验路径段后，
    要求 `{id}.json` 与 `{id}.jar` 同时存在才计入；目录不存在、枚举失败或单个名称非法时安全降级为空集 /
    跳过该目录，不抛出异常。
- 视图模型与界面：
  - `VersionListItem : ObservableObject`：暴露 `Entry`、`Id`、`TypeLabel`、`ReleaseDateText`
    （`yyyy-MM-dd`，UTC）、`IsInstalled`（可观察）。
  - `VersionTypeOption(Selection, Label)`：下拉选项（正式版、快照、旧版 Beta、旧版 Alpha、全部）。
  - `MainViewModel`：
    - `Versions` 改为 `ObservableCollection<VersionListItem>`，`SelectedVersion` 改为 `VersionListItem?`；
      新增 `VersionSearchText`、`SelectedVersionType`（默认正式版）、`VersionTypeOptions`、
      `IsVersionListEmpty` 与 `VersionListEmptyText`。
    - 搜索文本或类型筛选变化时重新筛选：仍可见的选中版本复用同一列表项实例，不重置 Java 匹配状态；
      选中版本被筛掉时自动选中结果第一项并重置 Java 匹配状态；无结果时 `SelectedVersion` 为 `null`。
    - 加载清单后默认显示正式版并选中 `latest.release`；刷新已安装标记不重建列表、不覆盖状态消息。
    - 安装完成后刷新已安装标记；保存 / 恢复游戏目录与读取配置后按新目录刷新标记。
    - 状态文案中的类型名随筛选变化（如“已加载 2 个正式版”；全部时为“版本”）。
  - 界面：版本列表上方增加搜索框与类型 `ComboBox`（随 `IsVersionSelectionEnabled` 禁用），
    列表项展示版本号、`{类型} · {发布日期}` 与“已安装”标记，列表为空时居中显示提示文本。
- 核心层、扫描服务与视图模型单元测试，以及 README / ARCHITECTURE / CHANGELOG 同步。

### 2.2 不包含（非目标）

- 不做版本列表分页、虚拟化之外的性能优化或按发布日期排序（保持清单顺序）。
- 不解析版本详情 JSON 判断安装完整性，也不校验已安装文件的哈希；“已安装”仅表示版本详情与客户端 JAR
  同时存在，缺失的库或资源对象仍由“下载并校验版本”补齐。
- 不提供删除版本、版本隔离目录或按版本记忆 Java 运行时。
- 不改变下载、校验、启动与账户流程的既有语义。

## 3. 现状基线

| 位置 | 现状 |
| --- | --- |
| `src/UFookLauncher.Core/Minecraft` | 无版本筛选、类型标签或已安装扫描抽象；`VersionEntry` 仅含清单原始字段 |
| `src/UFookLauncher/ViewModels/MainViewModel.cs` | `LoadVersionsAsync` 仅保留 `release` 条目，`Versions` 为 `ObservableCollection<VersionEntry>` |
| `src/UFookLauncher/Views/MainWindow.axaml` | 右侧版本列表只有“获取版本清单”按钮与纯版本号文本项 |
| `tests/UFookLauncher.Tests` | 525 项通过；`MainViewModelTests` 夹具清单含 2 个正式版与 1 个快照 `25w02a` |

## 4. 总体方案

```text
LoadVersionsAsync
  └─ 保留全部清单条目 _allVersions
       ├─ InstalledVersionScanner.FindInstalledVersionIds(GameDirectory) → _installedVersionIds
       └─ ApplyVersionFilter(preferredId: latest.release)
            ├─ VersionListFilter.Filter(_allVersions, VersionSearchText, SelectedVersionType.Selection)
            ├─ 复用仍可见的 VersionListItem 实例并刷新 IsInstalled → 同步 Versions
            ├─ 选中版本优先保持原 Id，其次 preferredId，否则第一项；Id 变化时重置 Java 匹配状态
            └─ 更新 IsVersionListEmpty / VersionListEmptyText

搜索框 / 类型下拉 → OnVersionSearchTextChanged / OnSelectedVersionTypeChanged → ApplyVersionFilter
安装完成 / 游戏目录变更 → RefreshInstalledVersions → 重新扫描 + ApplyVersionFilter（不覆盖状态消息）
```

## 5. 核心层设计

| 类型 | 职责 |
| --- | --- |
| `VersionTypeSelection` | 版本类型筛选选择 |
| `VersionListFilter` | 纯函数：按关键词与类型筛选清单条目、推导类型中文标签 |
| `IInstalledVersionScanner` | 扫描本地游戏目录中已安装版本号的抽象 |

关键规则：

- 筛选结果严格保持输入顺序，不排序、不去重；输入为 `null` 以外的列表均视为合法。
- 关键词先 `Trim`，空串视为无关键词；匹配只针对 `Id`，使用 `IndexOf(..., OrdinalIgnoreCase) >= 0`。
- 类型匹配使用 `OrdinalIgnoreCase` 等值比较，未知类型仅在 `All` 下出现。
- `GetTypeLabel` 对未知类型返回原文（空值返回“未知类型”），界面无需额外映射。

## 6. 应用层与界面设计

### 6.1 已安装版本扫描

- `InstalledVersionScanner` 只读取目录与文件元数据，不解析 JSON、不计算哈希：
  - `gameDirectory` 为空白或 `versions` 目录不存在 → 空集；
  - `Directory.GetDirectories` 抛 `IOException` / `UnauthorizedAccessException` → 空集；
  - 每个子目录名经 `VersionPaths.VersionJson(id)` / `VersionPaths.ClientJar(id)` 校验，非法名称跳过；
  - 两个相对路径对应的文件都存在则加入结果集（`Ordinal` 序）。

### 6.2 视图模型

- `MainViewModel` 构造函数末尾新增可选参数 `IInstalledVersionScanner? installedVersionScanner = null`，
  为 `null` 时不标记任何版本已安装；`App.axaml.cs` 注入 `InstalledVersionScanner`。
- `ApplyVersionFilter(bool updateStatus = false, string? preferredId = null)`：
  - 结果序列与当前 `Versions` 引用序列一致时不重建集合（仅刷新 `IsInstalled`），避免选择抖动；
  - 需要重建时在 `_isApplyingVersionFilter` 保护下清空并填充集合、恢复选中项，
    `OnSelectedVersionChanged` 在保护期内不重复重置状态；
  - 前后选中 `Id` 不同或选中项变为 `null` 时调用 `ResetVersionDependentState()`（清零所需 Java 版本、
    清空匹配文本与 `SelectedJavaRuntime`）。
- `RefreshInstalledVersions()` 捕获扫描器的 `IOException` / `UnauthorizedAccessException` 并降级为空集，
  再调用不更新状态消息的 `ApplyVersionFilter()`，因此安装完成提示、目录保存提示不会被覆盖。
- 状态文案：`BuildLoadedStatusMessage()` 使用当前筛选标签，`Release` 时为“已加载 {N} 个正式版”以兼容既有测试；
  `All` 时使用“版本”。
- 安装完成后在成功分支调用 `RefreshInstalledVersions()` 使“已安装”标记即时出现。

### 6.3 界面

- 右侧面板行改为：标题行、筛选行（搜索 `TextBox` + 类型 `ComboBox`）、列表区（`ListBox` 与空提示 `TextBlock` 叠加）、
  状态 / 错误文本、安装按钮与进度。
- 列表项模板：第一行版本号 + “已安装”标记（`IsVisible="{Binding IsInstalled}"`），
  第二行 `{TypeLabel} · {ReleaseDateText}`。搜索框与下拉框随 `IsVersionSelectionEnabled` 禁用。

## 7. 分步实施

- [x] 步骤 1：核心层 `VersionTypeSelection`、`VersionListFilter`、`IInstalledVersionScanner` 与核心测试
- [x] 步骤 2：应用层 `InstalledVersionScanner` 与扫描服务测试
- [x] 步骤 3：视图模型 `VersionListItem`、`VersionTypeOption`、筛选 / 已安装刷新改造与视图模型测试
- [x] 步骤 4：主窗口搜索框、类型下拉、列表项与空提示界面调整
- [x] 步骤 5：构建 / 测试 / 格式 / 启动冒烟验证，README / ARCHITECTURE / CHANGELOG 与计划状态同步，按逻辑提交

## 8. 测试计划

| 测试 | 覆盖点 |
| --- | --- |
| `Minecraft/VersionListFilterTests` | 各类型筛选、`All`、大小写不敏感关键词、空白关键词、无匹配、保持顺序、未知类型、类型标签映射 |
| `Services/InstalledVersionScannerTests` | 同时存在 JSON 与 JAR 才计入、仅 JSON 或仅 JAR 不计入、缺少 `versions` 目录、空白目录、文件与非法目录名跳过 |
| `ViewModels/MainViewModelTests`（扩展） | 默认只显示正式版并选中最新正式版、切换快照 / 全部、搜索过滤与清空恢复、筛掉选中项自动改选并重置 Java 状态、已安装标记与安装后刷新、切换游戏目录刷新标记、空结果提示与禁用状态 |

## 9. 风险与缓解

| 风险 | 缓解 |
| --- | --- |
| 列表项模型替换 `VersionEntry` 影响既有命令与测试 | `VersionListItem` 暴露 `Id` / `Entry`，使用处仅取 `Entry` 传入安装、元数据与启动计划；既有断言 `SelectedVersion?.Id` 保持不变 |
| 重建集合导致选中项抖动并重置 Java 匹配 | 仍可见的列表项复用同一实例；仅刷新标记且序列不变时跳过重建；保护期内忽略重复重置 |
| 刷新已安装标记覆盖安装完成状态消息 | `RefreshInstalledVersions` 调用不更新状态消息的筛选路径 |
| 游戏目录不可读或非法目录名导致启动器异常 | 扫描器对 IO / 权限异常降级为空集，非法名称跳过；视图模型再兜底捕获 |
| 快速输入触发频繁重建 | 仅在条目序列变化时重建集合，标记刷新为集合内属性更新 |

## 10. 验收标准

1. 点击“获取版本清单”后默认仅显示正式版并选中最新正式版；切换“快照”“旧版 Beta”“旧版 Alpha”“全部”显示对应条目。
2. 在搜索框输入版本号片段（不区分大小写）即时过滤，清空恢复；无匹配时显示空提示且“下载并校验版本”“检测并匹配 Java”“启动游戏”不可用。
3. 当前选中版本被筛掉时自动选中结果第一项并重置 Java 匹配；仍可见时保持选中与 Java 匹配状态。
4. 游戏目录中已存在 `versions/{id}/{id}.json` 与 `versions/{id}/{id}.jar` 的版本显示“已安装”；安装完成后即时出现；切换 / 保存 / 恢复游戏目录后标记按新目录刷新。
5. 新增测试全部通过，Release 构建 0 警告，`dotnet format --verify-no-changes` 通过，启动冒烟无异常；README、ARCHITECTURE、CHANGELOG 与计划状态同步，提交按逻辑拆分。

## 11. 实施结果

已完成（2026-12-24）。

- 核心层：新增 `VersionTypeSelection`、`VersionListFilter`（`Filter`、`MatchesType`、`GetTypeLabel`）与 `IInstalledVersionScanner`。
- 应用层与视图模型：
  - `Services/InstalledVersionScanner` 按 `versions/{id}/{id}.json` 与 `versions/{id}/{id}.jar` 同时存在扫描已安装版本，目录不存在 / 不可读返回空集，非法目录名跳过。
  - `ViewModels/VersionListItem`（可观察 `IsInstalled`，`TypeLabel` / `ReleaseDateText` / `SummaryText`）与 `VersionTypeOption`（正式版 / 快照 / 旧版 Beta / 旧版 Alpha / 全部）。
  - `MainViewModel` 保留完整清单条目，新增 `VersionSearchText`、`SelectedVersionType`（默认正式版）、`VersionTypeOptions`、`IsVersionListEmpty`、`VersionListEmptyText`；`ApplyVersionFilter` 复用仍可见的列表项实例、序列不变时跳过重建，选中版本被筛掉时自动改选结果第一项并重置 Java 匹配状态，刷新已安装标记与切换目录均不覆盖状态消息；构造注入可选 `IInstalledVersionScanner`，组合根传入真实实现。
  - 主窗口右侧新增搜索框与类型下拉框（随 `IsVersionSelectionEnabled` 禁用）、列表项类型 / 日期副标题与“已安装”标记、空列表提示文本。
- 验证结果：
  - `dotnet test UFookLauncher.slnx -c Release`：564 项全部通过（新增 39 项：`VersionListFilterTests`、`InstalledVersionScannerTests` 与 7 项视图模型测试）。
  - `dotnet build UFookLauncher.slnx -c Release --no-restore`：成功，0 警告 0 错误。
  - `dotnet format UFookLauncher.slnx --verify-no-changes --no-restore`：通过。
  - 启动冒烟：Release 应用启动运行 8 秒保持存活，终止后无残留进程。
- 说明：界面交互（搜索框输入、下拉切换、标记显示）由视图模型测试与启动冒烟覆盖，未进行人工逐项点击验证；XAML 布局沿用既有 Fluent2 主题，仅新增静态文本与列表项模板。
