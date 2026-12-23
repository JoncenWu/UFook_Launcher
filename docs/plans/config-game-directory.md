# 配置持久化与游戏目录设置 · 开发计划

| 项目 | 内容 |
| --- | --- |
| 状态 | 已完成（2026-12-23） |
| 对应路线图 | 游戏目录设置界面与配置持久化（见 [ARCHITECTURE.md](../ARCHITECTURE.md#路线图)） |
| 涉及工程 | `UFookLauncher.Core`、`UFookLauncher`、`UFookLauncher.Tests` |
| 前置依赖 | M1 版本清单、M2 下载与校验、M3 账户认证已完成 |
| 建议分支 | `feat/config-game-directory` |

## 1. 背景与目标

M2 的版本文件安装直接使用 `MainViewModel.GameDirectory`，该值每次启动都由
`GameDirectoryResolver.ResolveForCurrentUser()` 重新推导且只能在内存中修改，界面既不支持编辑，
也无法在重启后保留。M4 / M5 的 Java 探测与游戏启动同样依赖统一的游戏目录来源，
因此先补齐启动器配置的持久化与游戏目录设置界面。

目标：

1. 核心层提供启动器配置模型与带版本号的 JSON 协议，以及可复用的游戏目录绝对路径规范化与校验逻辑，
   全部为纯函数、不访问文件系统。
2. 应用层提供原子写入的本地配置存储（`<ApplicationData>/UFookLauncher/config.json`），
   主窗口支持编辑、浏览、保存与恢复默认游戏目录；保存后立即用于后续版本下载，并在下次启动时恢复。
3. 非法路径、存储读写失败、取消与打开目录选择器失败均有明确中文提示，不崩溃、不覆盖当前生效目录。

## 2. 范围

### 2.1 包含

- 核心层 `UFookLauncher.Core.Configuration`：
  - `GameDirectoryPath`：`TryNormalize` / `Normalize`，校验非空、无非法字符、绝对路径，
    规范化空白、`..` 与末尾目录分隔符（保留根路径）。
  - `LauncherConfig`：当前仅包含 `GameDirectory`（构造时校验并规范化），以及 `CreateDefault()`。
  - `LauncherConfigJson`：版本 1 JSON 协议 `{ "version": 1, "gameDirectory": "<绝对路径>" }`，
    `System.Text.Json` 源生成，严格版本与字段校验，未知字段忽略。
  - `IConfigStore`：配置加载 / 保存抽象。
- 应用层：
  - `JsonConfigStore`：默认路径 `<ApplicationData>/UFookLauncher/config.json`；
    文件缺失、目录缺失或内容损坏返回 `null`（回退默认目录）；保存时先写 `*.tmp` 再原子替换，
    失败清理临时文件。
  - 组合根创建 `JsonConfigStore.CreateDefault()` 并注入 `MainViewModel`。
  - `MainViewModel`：启动加载配置；`GameDirectoryInput` 编辑缓冲与 `GameDirectory` 生效目录分离；
    `SaveGameDirectoryCommand`、`ResetGameDirectoryCommand`、`LoadConfigCommand`；
    `ApplyPickedGameDirectory` 接收目录选择结果；下载期间禁用目录编辑、保存、重置与浏览。
  - `MainWindow.axaml`：游戏目录输入框、“浏览…”、“保存目录”、“恢复默认”按钮与当前生效目录说明；
    代码隐藏使用 Avalonia `StorageProvider.OpenFolderPickerAsync` 打开系统目录选择器。
- 对应单元测试与 README / ARCHITECTURE / CHANGELOG 同步。

### 2.2 不包含（非目标）

- 不持久化窗口尺寸、主题、Java 路径、上次选择版本或账户信息（账户仍由 `JsonAccountStore` 单独保存）。
- 不自动创建游戏目录、不校验目录内已有文件、不迁移旧目录中已下载的版本文件；
  目录仅在下一次下载校验时按 SHA-1 复用或增量补齐。
- 不实现多配置档案、配置导入导出或云同步。
- 不修改版本清单、下载安装与账户认证逻辑。

## 3. 现状基线

| 位置 | 现状 |
| --- | --- |
| `src/UFookLauncher.Core` | 版本清单 / 详情解析、规则求值、下载计划、SHA-1、路径推导、账户与 Microsoft 认证；无配置相关类型 |
| `src/UFookLauncher` | `App.axaml.cs` 创建清单 / 下载 / 认证三个 `HttpClient` 并注入服务；`MainViewModel.GameDirectory` 默认为当前用户目录且仅内存可改；主窗口只读展示游戏目录 |
| `tests/UFookLauncher.Tests` | 214 项通过；已有临时目录与伪存储模式可参考（`JsonAccountStoreTests`） |
| 构建与规范 | CPM、`Directory.Build.props`、`.editorconfig`；CI 在 ubuntu 与 windows 执行 restore → build → test |

## 4. 总体方案

```text
启动
MainWindow.OnOpened ─▶ LoadConfigCommand ─▶ IConfigStore.LoadAsync
        │                                    ├─ null / 损坏 → 保持默认目录（ResolveForCurrentUser）
        │                                    └─ 有效配置 → GameDirectory / GameDirectoryInput = 配置值

编辑保存
GameDirectoryInput ─▶ SaveGameDirectoryCommand
        ├─ GameDirectoryPath.TryNormalize 失败 → ErrorMessage（不写入、不改变生效目录）
        └─ 成功 → LauncherConfig ─▶ IConfigStore.SaveAsync（*.tmp → 原子替换）
                        └─ GameDirectory = 规范化路径 ─▶ 后续 InstallVersionCommand 使用

浏览 / 重置
“浏览…” ─▶ StorageProvider.OpenFolderPickerAsync ─▶ ApplyPickedGameDirectory（仅填入输入框）
“恢复默认” ─▶ ResetGameDirectoryCommand ─▶ 默认目录 ─▶ 保存配置并更新生效目录
```

## 5. 核心层设计（`UFookLauncher.Core.Configuration`）

| 类型 | 职责 |
| --- | --- |
| `GameDirectoryPath` | `TryNormalize(string?, out string, out string)` 与 `Normalize(string?)`：空值、非法字符、相对路径校验；`Path.GetFullPath` 规范化并去除末尾分隔符（根路径除外） |
| `LauncherConfig` | 启动器配置记录；构造时校验并规范化 `GameDirectory`；`CreateDefault()` 使用 `GameDirectoryResolver.ResolveForCurrentUser()` |
| `LauncherConfigJson` | 版本 1 JSON 协议的 `Serialize` / `Parse`（`System.Text.Json` 源生成） |
| `IConfigStore` | 配置加载 / 保存抽象（实现位于应用层） |

关键规则：

- 游戏目录必须为当前平台可识别的绝对路径；相对路径、空白与含 `\0` 或平台非法路径字符的输入被拒绝，
  错误消息说明原因。
- 规范化结果去除首尾空白、解析 `..`、去除末尾目录分隔符；根路径（如 `/`、`C:\`）保持原样。
- JSON 格式：`{ "version": 1, "gameDirectory": "<绝对路径>" }`；缺失 `version`、版本不支持、
  缺失或空白 `gameDirectory`、类型不符、非绝对路径均抛出带字段名的 `FormatException`；未知字段忽略。
- 配置解析失败不抛出到界面：`JsonConfigStore.LoadAsync` 将损坏文件视为无配置并回退默认目录。

## 6. 应用层设计

### 6.1 `JsonConfigStore`（实现 `IConfigStore`）

- 默认路径：`Environment.SpecialFolder.ApplicationData` 下的 `UFookLauncher/config.json`。
- `LoadAsync`：文件或目录不存在返回 `null`；读取后交由 `LauncherConfigJson.Parse`，
  `FormatException` 视为损坏并返回 `null`；`IOException` / `UnauthorizedAccessException` 向上抛出。
- `SaveAsync`：确保目录存在；写入 `config.json.tmp` 后 `File.Move(..., overwrite: true)` 原子替换；
  失败时清理临时文件并重新抛出原异常。配置不含敏感信息，不额外收紧 Unix 权限。

### 6.2 `MainViewModel`

- 新增状态：`GameDirectory`（生效目录，构造时初始化为默认目录）、`GameDirectoryInput`（编辑缓冲，默认同生效目录）、
  `GameDirectorySummary`（“当前生效：…”）、`DefaultGameDirectory`（只读，供恢复默认与测试）。
- 命令：
  - `LoadConfigCommand`：读取配置并同步生效目录与输入框；读取失败给出“读取启动器配置失败”提示并保持默认目录。
  - `SaveGameDirectoryCommand`：校验并规范化输入，保存成功后更新生效目录与输入框并提示
    “游戏目录已设置为 …”，保存失败提示“保存启动器配置失败”；非法输入直接提示校验原因且不保存。
  - `ResetGameDirectoryCommand`：写入并应用默认游戏目录，成功提示“已恢复默认游戏目录 …”。
  - 三个命令在下 `IsDownloading` 时不可执行，与版本下载互斥；浏览按钮同样在下载期间禁用。
- 交互方法：`ApplyPickedGameDirectory(string?)` 忽略空白路径，仅更新输入框并提示需点击“保存目录”生效；
  `ReportGameDirectoryPickerError(string)` 映射为“选择游戏目录失败：…”。

### 6.3 组合根与视图

- `App.axaml.cs` 创建 `JsonConfigStore.CreateDefault()` 并注入 `MainViewModel`。
- `MainWindow.axaml` 左侧“游戏目录”区域改为输入框 + 浏览 / 保存 / 恢复默认按钮 + 当前生效目录文本。
- `MainWindow.axaml.cs` 处理“浏览…”点击：通过 `TopLevel.GetTopLevel(this)?.StorageProvider`
  打开单选目录选择器，取本地路径交给视图模型；异常时调用 `ReportGameDirectoryPickerError`。
- `MainWindow.OnOpened` 同时触发 `LoadConfigCommand` 与 `LoadAccountCommand`。

## 7. 分步实施

- [x] 步骤 1：核心层 `Configuration` 模型、路径校验、JSON 协议与核心测试
- [x] 步骤 2：应用层 `JsonConfigStore`、组合根接线、`MainViewModel` 命令与 `MainWindow` 界面及测试
- [x] 步骤 3：格式 / 构建 / 测试校验、启动冒烟与 README / ARCHITECTURE / CHANGELOG 同步
- [x] 步骤 4：按逻辑提交并推送

## 8. 测试计划

| 测试 | 覆盖点 |
| --- | --- |
| `Configuration/GameDirectoryPathTests` | 绝对路径规范化（空白、末尾分隔符、`..`、根路径）、空值 / 相对路径 / 含 `\0` 拒绝、`Normalize` 抛 `FormatException` |
| `Configuration/LauncherConfigJsonTests` | 往返序列化与字段名、规范化、未知字段忽略、空内容 / 非法 JSON / 缺版本 / 版本不符 / 缺目录 / 空白目录 / 类型不符 / 相对路径拒绝 |
| `Services/JsonConfigStoreTests` | 缺失返回 `null`、保存与加载往返、覆盖保存、自动创建目录、损坏 JSON 返回 `null`、无残留 `*.tmp` |
| `ViewModels/MainViewModelTests` | 加载配置应用 / 无配置保持默认 / 读取失败提示；保存合法输入规范化并持久化；非法输入不保存；保存失败保持原目录；恢复默认并持久化；下载期间保存与重置命令禁用；浏览结果填入输入框且需保存生效；选择器错误提示 |

## 9. 风险与缓解

| 风险 | 缓解 |
| --- | --- |
| 用户输入相对路径或非法字符导致下游路径异常 | 保存前统一经 `GameDirectoryPath` 校验并规范化，非法输入不写入配置也不改变生效目录 |
| 配置文件损坏导致启动失败 | `JsonConfigStore.LoadAsync` 将损坏内容视为无配置，回退当前平台默认目录；不阻塞启动 |
| 写入中断留下半成品配置 | 先写 `*.tmp` 再原子替换，失败清理临时文件 |
| 下载过程中修改目录导致安装目标不一致 | 保存 / 重置 / 浏览与输入框在 `IsDownloading` 期间禁用 |
| 浏览结果未保存却误认为已生效 | 浏览仅填输入框并提示需点击“保存目录”，生效目录与输入框分离展示 |
| 跨平台路径差异导致测试不稳定 | 测试使用 `Path.GetTempPath()` / `Path.GetPathRoot()` 构造平台合法路径，不硬编码 Windows 或 Unix 路径 |

## 10. 验收标准

1. 首次启动无配置文件时使用当前平台默认游戏目录，界面显示默认值；配置有效文件后启动自动恢复。
2. 输入合法绝对路径并保存后提示成功，目录写入 `config.json`，后续下载使用该目录；重启后仍生效。
3. 输入相对路径或空白被拒绝并给出原因，生效目录与配置文件均不改变；存储失败给出中文提示且不崩溃。
4. “浏览…”可选择本地目录填入输入框，“保存目录”后生效；“恢复默认”恢复并持久化当前平台默认目录。
5. 下载期间目录编辑、浏览、保存与重置均不可用。
6. 上述测试全部通过，Release 构建 0 警告，`dotnet format --verify-no-changes` 通过，应用启动冒烟无异常。
7. README、ARCHITECTURE、CHANGELOG 与开发计划状态同步，提交记录按核心 / 应用与界面 / 文档拆分。

## 11. 实施结果

- 核心层：新增 `Configuration/` 的 `GameDirectoryPath`、`LauncherConfig`、`LauncherConfigJson` 与 `IConfigStore`，覆盖空白 / 相对路径 / 非法字符拒绝、末尾分隔符与 `..` 规范化、根路径保留、版本与字段错误及未知字段忽略。
- 应用层与界面：`JsonConfigStore` 原子写入、目录自动创建与损坏文件容错；组合根注入配置存储；`MainViewModel` 新增加载 / 保存 / 恢复默认命令、生效目录与输入缓冲分离、下载期间互斥与中文错误提示；主窗口新增目录输入框、浏览 / 保存 / 恢复默认按钮、当前生效目录文本与系统目录选择器接入。
- 验证：Release 构建 0 警告；`dotnet test UFookLauncher.slnx -c Release` 共 260 项全部通过（新增 46 项）；`dotnet format UFookLauncher.slnx --verify-no-changes` 通过；应用启动冒烟 10 秒无异常日志，未写入配置或账户文件。
- 未验证项：系统目录选择器交互仅通过编译与启动冒烟确认，未在自动化测试中驱动系统对话框；配置与账户分文件保存，目录变更不迁移已下载文件，按下次下载校验的 SHA-1 复用或补齐。
