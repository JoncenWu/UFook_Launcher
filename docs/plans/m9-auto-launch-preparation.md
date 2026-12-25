# M9 一键启动（启动前自动补全与 Java 自动准备）· 开发计划

| 项目 | 内容 |
| --- | --- |
| 状态 | 已完成（2026-12-25） |
| 对应路线图 | v0.1.0 后的日常启动体验增强（见 [ARCHITECTURE.md](../ARCHITECTURE.md#路线图)） |
| 涉及工程 | `UFookLauncher`、`UFookLauncher.Tests`（核心层无需改动） |
| 前置依赖 | M2 下载与校验、M4 Java 运行时、M5 启动游戏、M8 启动设置已完成 |
| 建议分支 | `feat/auto-launch-preparation` |

## 1. 背景与目标

当前启动游戏需要依次完成“下载并校验版本”→“检测并匹配 Java”（缺失时再“下载 Java 运行时”）→登录账户→“启动游戏”，
任一步遗漏都会阻止启动或导致运行期缺文件失败；下载校验成功后再点启动也不会重新检查文件完整性。
本阶段把启动前的准备动作合并进“启动游戏”一次操作：

1. 只要已选择版本并登录账户，“启动游戏”即可执行；不再要求预先匹配 Java 运行时（仍保留手动检测 / 下载按钮）。
2. 启动前自动调用版本安装器校验全部版本文件（版本详情、客户端、资源索引、日志配置、库、资源对象与旧版映射），
   复用已校验文件，仅补全缺失或损坏的文件。
3. 启动前自动读取版本详情确定 Java 主版本，检测并匹配本机运行时；未找到匹配版本时自动下载并安装托管 Temurin JRE。
4. 准备阶段复用右侧进度区域显示阶段进度（校验补全文件、下载 Java），可通过“停止游戏”按钮取消；
   准备完成后继续刷新 Microsoft 令牌、组装启动计划并运行游戏。
5. 保持手动“下载并校验版本”“检测并匹配 Java”“下载 Java 运行时”流程、已保存启动设置与错误提示语义不受影响。

## 2. 范围

### 2.1 包含

- 视图模型 `MainViewModel`：
  - `CanLaunchGame` 移除 `SelectedJavaRuntime is not null` 约束，仅要求未运行、未下载、未检测 / 安装 Java、已选版本且已登录。
  - 新增 `IsPreparingGame` 与 `IsInstallProgressVisible => IsDownloading || IsPreparingGame`；下载 / 启动准备共用
    `ProgressPercent` 与 `DownloadProgressText`，右侧进度条与进度文本在两者任一为真时显示，手动下载的“取消”按钮仅在 `IsDownloading` 时显示。
  - `LaunchGameAsync` 流程：元数据缓存 → `PrepareLaunchFilesAsync` → `EnsureLaunchAccountAsync` → `GameLaunchPlanBuilder.Build` →
    `IGameLauncher.LaunchAsync`；准备阶段取消给出“已取消版本 {id} 的启动准备。”，游戏启动后取消仍给出“已停止版本 {id} 的运行。”。
  - `PrepareLaunchFilesAsync`：调用 `IVersionInstaller.InstallAsync` 校验并补全文件（进度经 `OnInstallProgress` 输出为
    “启动前校验并补全（x/y）：路径”），成功后刷新已安装标记；按 `JavaRuntimeSelector.GetRequiredMajorVersion` 得到所需主版本，
    检测并 `JavaRuntimeSelector.Select`；无匹配时调用 `IJavaRuntimeInstaller.EnsureInstalledAsync`（进度经
    `OnAutoLaunchJavaProgress` 统一显示），并在重新检测列表中补充托管运行时；最后调用 `ApplyJavaDetectionResult` 更新界面状态。
  - 启动前准备与 Java 自动下载补充错误映射：哈希不匹配（`HashMismatchException`）、Java 运行时不可用 / 校验失败、
    归档无效、平台不支持等，统一中止启动并保留 `LaunchGameCommand` 可重试。
  - `LaunchHintText` 新增准备阶段提示；未匹配 Java 时提示“点击‘启动游戏’将自动校验并补全版本…并自动准备 Java 运行时”；
    已匹配时提示启动会自动校验并补全版本文件。
- 界面 `MainWindow.axaml`：右侧进度条与进度文本改为绑定 `IsInstallProgressVisible`，手动下载取消按钮仍绑定 `IsDownloading`。
- 视图模型测试：更新启动命令条件测试；新增无已匹配 Java 时自动下载并启动、启动前先校验补全文件后启动、
  准备阶段取消、版本文件准备失败映射、Java 自动下载进度显示、Java 自动下载失败等测试。
- 同步 README、ARCHITECTURE、CHANGELOG 与本计划状态。

### 2.2 不包含（非目标）

- 不引入下载镜像源、断点续传、并发数设置或启动前“快速模式”（跳过哈希校验）。
- 不改变版本安装、Java 下载、启动计划与配置协议的核心实现；不新增配置字段或版本 3 配置。
- 不提供准备阶段的独立取消按钮文案（沿用“停止游戏”按钮取消准备）。
- 不在启动前检查账户登录（仍要求先登录；离线账户直接启动，Microsoft 令牌在启动前刷新）。

## 3. 现状基线

| 位置 | 现状 |
| --- | --- |
| `MainViewModel.CanLaunchGame` / `LaunchHintText` | 要求已选版本、已登录且 `SelectedJavaRuntime` 非空 |
| `MainViewModel.LaunchGameAsync` | 仅读取元数据、刷新令牌、组装计划并启动，不检查版本文件；缺少 Java 时不自动下载 |
| `MainViewModel.InstallVersionAsync` | 仅在手动点击“下载并校验版本”时调用安装器 |
| `MainWindow.axaml` | 进度条 / 进度文本仅在 `IsDownloading` 时可见 |
| `tests/UFookLauncher.Tests/ViewModels/MainViewModelTests.cs` | 646 项通过；启动条件测试断言未匹配 Java 时不可启动 |

## 4. 总体方案

```text
“启动游戏”（仅要求已选版本 + 已登录）
  └─ IsGameRunning = true, IsPreparingGame = true
       ├─ GetVersionMetadataAsync（缓存）
       ├─ PrepareLaunchFilesAsync
       │    ├─ IVersionInstaller.InstallAsync → 校验 / 补全缺失或损坏文件（复用已校验项）
       │    ├─ RefreshInstalledVersions()
       │    ├─ JavaRuntimeSelector.GetRequiredMajorVersion(metadata)
       │    ├─ IJavaRuntimeDetector.DetectAsync → JavaRuntimeSelector.Select
       │    │     └─ 无匹配：IJavaRuntimeInstaller.EnsureInstalledAsync（进度写入统一进度区）
       │    │                → 重新检测并确保包含托管运行时
       │    └─ ApplyJavaDetectionResult → SelectedJavaRuntime / MatchedJavaRuntimeText
       ├─ EnsureLaunchAccountAsync（Microsoft 令牌刷新）
       ├─ GameLaunchPlanBuilder.Build(..., _savedLaunchSettings)
       ├─ IsPreparingGame = false（切换为游戏运行阶段提示）
       └─ IGameLauncher.LaunchAsync → 转发日志、等待退出、返回退出码
```

## 5. 应用层与界面设计

- 进度显示：
  - `IsInstallProgressVisible` 不持久化，仅由 `IsDownloading` / `IsPreparingGame` 计算并通过 `[NotifyPropertyChangedFor]` 通知。
  - 自动准备期间 `OnInstallProgress` 接受回调（`IsDownloading || IsPreparingGame`），前缀按阶段切换为“启动前校验并补全”；
    手动下载阶段保持“正在下载并校验”。
  - Java 自动下载不设置 `IsInstallingJava`（避免在 Java 区域出现手动下载进度与“取消下载”按钮），
    使用 `OnAutoLaunchJavaProgress` 将阶段映射为中文提示与百分比写入统一进度区。
- 状态与取消：
  - `LaunchHintText` 优先判断 `IsPreparingGame`，返回准备阶段提示；`IsGameRunning` 在准备阶段即为 `true`，
    因此“停止游戏”按钮在准备阶段可见并可取消，其它依赖命令按既有规则禁用。
  - 局部变量 `isPreparing` 区分取消发生在准备阶段还是游戏启动后，分别给出取消准备与停止运行的状态消息。
  - `finally` 统一复位 `IsPreparingGame`、`IsGameRunning`、`ProgressPercent` 与 `DownloadProgressText`。
- 错误处理：
  - `HashMismatchException` → “启动前校验文件失败：…”；
  - `JavaRuntimeUnavailableException` → 直接展示异常消息；`JavaRuntimeChecksumException` / `InvalidDataException` /
    `NotSupportedException` → 对应中文错误；
  - 其余 `HttpRequestException`、`FormatException`、`InvalidOperationException`、`ArgumentException` 与 `IOException` 沿用原映射，
    保证既有启动失败测试语义不变。

## 6. 分步实施

- [x] 步骤 1：视图模型新增 `IsPreparingGame` / `IsInstallProgressVisible`，调整启动条件、启动提示与进度回调
- [x] 步骤 2：实现 `PrepareLaunchFilesAsync`、`OnAutoLaunchJavaProgress` 与启动错误映射，改造 `LaunchGameAsync`
- [x] 步骤 3：主窗口进度区域绑定调整为自动准备期间可见
- [x] 步骤 4：更新与新增视图模型测试
- [x] 步骤 5：构建 / 测试 / 格式 / 启动冒烟验证，同步文档并按逻辑提交

## 7. 测试计划

| 测试 | 覆盖点 |
| --- | --- |
| `MainViewModelTests`（更新） | 未匹配 Java 时启动命令可用且提示说明将自动补全与准备 Java；匹配后提示可启动与自动校验 |
| `MainViewModelTests`（新增） | 无已匹配 Java 时自动检测为空 → 自动下载 Java → 选中托管运行时并启动；启动前先校验补全文件（顺序、日志、进度复位）；准备阶段取消不启动且无错误；版本安装哈希 / 网络 / IO 失败映射并中止；Java 自动下载进度写入统一进度区；Java 自动下载失败映射并中止 |
| 既有启动与设置测试 | 取消运行、Microsoft 刷新 / 保存失败、元数据失败、启动器失败、日志上限、启动设置生效等保持通过 |

## 8. 风险与缓解

| 风险 | 缓解 |
| --- | --- |
| 每次启动都校验全部文件带来额外耗时 | 校验仅做本地 SHA-1 比对并复用有效文件，不重复下载；后续可增加快速模式 / 镜像源设置 |
| 自动下载 Java 可能超出用户预期 | 仅在已选版本所需主版本缺失时触发，进度在统一区域显示且“停止游戏”可随时取消 |
| 启动准备与手动下载进度状态互相覆盖 | 手动下载使用 `IsDownloading`，自动准备使用 `IsPreparingGame`，回调仅在对应阶段更新并统一在 `finally` 复位 |
| 准备阶段与游戏启动后的取消语义混淆 | 局部 `isPreparing` 标记在调用 `LaunchAsync` 前清零，分别输出取消准备与停止运行 |
| 现有测试依赖“必须先匹配 Java”或旧错误文案 | 仅替换启动条件测试，其余错误映射与流程顺序保持兼容并全量回归 |

## 9. 验收标准

1. 选择版本并登录账户后，即使未匹配 Java，“启动游戏”也可执行；准备阶段显示统一进度并可通过“停止游戏”取消，取消后不启动游戏。
2. 启动前自动校验并补全版本文件（缺失 / 损坏项被重新下载，完整文件复用），随后自动匹配或下载 Java 运行时，再组装计划并启动。
3. 版本文件校验失败、Java 下载失败或准备超时均中止启动，给出对应中文错误并恢复可重试状态。
4. 手动“下载并校验版本 / 检测并匹配 Java / 下载 Java 运行时”按钮、游戏日志、停止运行与启动设置行为不变。
5. 新增及既有测试全部通过，Release 构建 0 警告，`dotnet format --verify-no-changes` 通过，启动冒烟无异常；README、ARCHITECTURE、CHANGELOG 与计划状态同步，提交按逻辑拆分。

## 10. 实施结果

已完成（2026-12-25）。

- 视图模型 `MainViewModel`：
  - 新增 `IsPreparingGame`、`IsInstallProgressVisible`；`IsDownloading` 同时通知进度可见性；`OnInstallProgress` 在自动准备阶段接受回调并输出“启动前校验并补全（x/y）：路径”。
  - `CanLaunchGame` 不再要求 `SelectedJavaRuntime`；`LaunchHintText` 新增准备阶段提示、未匹配 Java 时的自动准备提示与已匹配时的自动校验提示。
  - `LaunchGameAsync` 在元数据获取后调用新增的 `PrepareLaunchFilesAsync`（自动调用 `IVersionInstaller.InstallAsync` 校验补全并刷新已安装标记；按版本要求检测 / 匹配 Java，缺失时调用 `IJavaRuntimeInstaller.EnsureInstalledAsync` 自动下载并更新检测结果），随后刷新账户令牌、组装启动计划并运行游戏；`OnAutoLaunchJavaProgress` 将 Java 下载进度映射到统一进度区；准备阶段与游戏运行阶段取消分别给出不同状态消息。
  - 新增 `HashMismatchException`、`JavaRuntimeUnavailableException`、`JavaRuntimeChecksumException`、`InvalidDataException`、`NotSupportedException` 错误映射，其余既有错误映射保持不变。
- 界面 `MainWindow.axaml`：右侧进度条与进度文本可见性改为 `IsInstallProgressVisible`，手动下载的“取消”按钮保持仅 `IsDownloading` 可见。
- 测试：
  - 更新 `LaunchGameCommand_RequiresVersionAndAccount_AllowsLaunchWithoutMatchedJava`。
  - 新增 6 个测试方法（含 3 组参数化用例，共 8 个新增测试）：无匹配 Java 自动下载并启动、启动前校验补全顺序与日志、准备阶段取消、版本准备失败映射（3 组）、Java 自动下载进度、Java 自动下载失败。
- 验证结果：
  - `dotnet test UFookLauncher.slnx -c Release`：654 项全部通过（较 M8 净增 8 项）。
  - `dotnet build UFookLauncher.slnx -c Release`：成功，0 警告 0 错误。
  - `dotnet format UFookLauncher.slnx --verify-no-changes --no-restore`：通过。
  - 启动冒烟：Release 应用启动运行 8 秒保持存活，终止后无残留进程。
- 说明：未进行人工逐项点击界面验证，自动准备流程、取消与错误路径由视图模型测试覆盖；未在真实游戏进程中完整验证自动补全与 Java 下载后的启动（沿用既有下载与启动服务测试）。
