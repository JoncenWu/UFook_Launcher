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
│  LauncherInfo · Minecraft/ · Paths/ · （规划模块）│
└─────────────────────────────────────────────────┘
                           ▲
                           │ 项目引用
┌──────────────────────────┴──────────────────────┐
│  tests/UFookLauncher.Tests（xUnit 单元测试）       │
└─────────────────────────────────────────────────┘
```

### `src/UFookLauncher`（表现层）

- 入口：`Program.cs` 配置 Avalonia 应用构建器（平台探测、Inter 字体、开发者工具）。
- 组合根：`App.axaml.cs` 在 `OnFrameworkInitializationCompleted` 中创建并复用 `HttpClient`，
  注入 `HttpVersionManifestSource` 与 `MainViewModel` 后创建主窗口。
- 视图：`Views/` 下的 AXAML，启用编译绑定（`x:DataType`），不包含业务逻辑。
- 视图模型：`ViewModels/` 基于 `CommunityToolkit.Mvvm`（`ObservableObject`、`[ObservableProperty]`、`[RelayCommand]`）。
- 服务：`Services/` 下的 `HttpVersionManifestSource` 通过 `HttpClient` 获取 Mojang 版本清单并交由核心层解析。
- `ViewLocator`：按命名约定将 `XxxViewModel` 映射到 `XxxView`（供后续页面导航使用）。

### `src/UFookLauncher.Core`（核心库）

当前包含：

| 命名空间 | 类型 | 职责 |
| --- | --- | --- |
| `UFookLauncher.Core` | `LauncherInfo` | 产品名称与版本号（来自程序集版本） |
| `UFookLauncher.Core.Minecraft` | `GameVersion` | Minecraft 正式版版本号解析与比较 |
| `UFookLauncher.Core.Minecraft` | `VersionManifest`、`VersionManifestLatest`、`VersionEntry` | 版本清单模型（`latest` 信息与版本条目） |
| `UFookLauncher.Core.Minecraft` | `VersionManifestParser` | 版本清单 JSON 解析（`System.Text.Json` 源生成，纯函数） |
| `UFookLauncher.Core.Minecraft` | `IVersionManifestSource` | 版本清单数据源抽象（HTTP 实现位于应用层） |
| `UFookLauncher.Core.Paths` | `GameDirectoryResolver`、`OperatingSystemKind` | 按平台推导默认游戏目录 |

依赖规则：

- **不得**引用 Avalonia、CommunityToolkit.Mvvm 或其他 UI 相关包。
- 平台相关的输入（`homeDirectory`、`appDataDirectory`）通过方法参数传入；
  仅在最外层提供 `ResolveForCurrentUser()` 之类的便捷入口读取真实环境。

### `tests/UFookLauncher.Tests`（测试）

- 目录结构与源码保持镜像：核心层对应 `Minecraft/`、`Paths/`，应用层服务对应 `Services/`。
- 使用 xUnit，通过 `[Theory]` + `[InlineData]` 覆盖边界条件。
- 除引用 `UFookLauncher.Core` 外，同时引用 `UFookLauncher` 以覆盖应用层服务；
  HTTP 相关测试通过自定义 `HttpMessageHandler` 伪造响应，不访问真实网络与用户环境。

## 关键决策

| 决策 | 选型 | 理由 |
| --- | --- | --- |
| UI 框架 | Avalonia 12 | 成熟的跨平台 XAML 框架，支持 Windows/macOS/Linux，桌面端体验接近原生 |
| 目标框架 | .NET 11（`net11.0`） | 与当前 SDK 及运行时一致，可使用最新语言与运行时特性 |
| MVVM 实现 | CommunityToolkit.Mvvm | 源生成器驱动的属性与命令，减少样板代码，社区广泛使用 |
| 包版本管理 | NuGet 中央包版本管理 | 多项目共享版本，升级只需修改一处 |
| 解决方案格式 | `.slnx` | 简洁的 XML 解决方案格式，兼容 `dotnet` CLI 与现代 IDE |
| 版本清单解析 | `System.Text.Json` 源生成 | BCL 内置无需新包；源生成上下文对裁剪与 NativeAOT 友好 |

## 后续模块规划

| 阶段 | 模块 | 说明 |
| --- | --- | --- |
| M1 | 版本清单 | 获取并解析 Mojang 版本清单（`version_manifest`），列出可选版本 |
| M2 | 下载与校验 | 按版本 JSON 下载客户端、资源索引与库文件，支持 SHA-1 校验与并发下载 |
| M3 | 账户认证 | 离线用户名与 Microsoft OAuth 流程；令牌安全存储 |
| M4 | Java 运行时 | 探测本机 Java，支持按版本要求选择或下载合适的运行时 |
| M5 | 启动游戏 | 组装类路径、JVM 参数与游戏参数，启动进程并转发日志 |

## 路线图

- [x] 项目骨架、核心库、测试与 CI
- [ ] 游戏目录设置界面与配置持久化
- [x] 版本清单获取与版本选择
- [ ] 下载器与完整性校验
- [ ] 离线 / 微软账户登录
- [ ] Java 运行时检测与下载
- [ ] 启动 Minecraft 并显示游戏日志
- [ ] 首次正式版本发布（v0.1.0）
