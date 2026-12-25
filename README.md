<div align="center">

# UFook Launcher

**UFook Launcher — Your BEST choice**

基于 Avalonia 与 .NET 的跨平台 Minecraft 启动器（开发中）

[![CI](https://github.com/JoncenWu/UFook_Launcher/actions/workflows/ci.yml/badge.svg)](https://github.com/JoncenWu/UFook_Launcher/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/License-MIT-yellow.svg)](LICENSE)
[![.NET](https://img.shields.io/badge/.NET-11.0-512BD4.svg)](https://dotnet.microsoft.com/)
[![Avalonia](https://img.shields.io/badge/Avalonia-12.2-8B44AC.svg)](https://avaloniaui.net/)

</div>

## 项目简介

UFook Launcher 是一个面向 Minecraft 的跨平台启动器，桌面端基于 Avalonia 与 .NET 构建，目标是在 Windows、macOS 与 Linux 上提供一致的游戏管理体验。

> **当前状态：v0.1.0 已发布。** 已实现版本清单获取、搜索筛选与已安装标记、版本选择、客户端 / 库文件 / 资源索引 / 资源对象及旧版资源映射的下载校验、
> 离线 / Microsoft 账户登录、游戏目录设置、启动设置（内存与自定义参数）、Java 运行时检测 / 下载与游戏进程启动（含日志转发与停止）；
> 点击“启动游戏”会自动校验并补全版本文件、匹配或下载 Java 运行时后启动。
> v0.1.0 的打包产物、运行方式与已知限制见 [v0.1.0 发布说明](docs/releases/v0.1.0.md)，打包与发布流程见 [RELEASING.md](docs/RELEASING.md)。
> 功能状态详见[功能状态](#功能状态)与[路线图](docs/ARCHITECTURE.md#路线图)。

## 功能状态

| 模块 | 状态 |
| --- | --- |
| 启动器界面骨架（Avalonia + MVVM） | ✅ 已完成（基础） |
| 各平台默认游戏目录解析 | ✅ 已完成 |
| 游戏目录设置与配置持久化（`config.json`） | ✅ 已完成（绝对路径校验、目录选择、保存与恢复默认） |
| 启动设置（JVM 内存与自定义参数） | ✅ 已完成（最小 / 最大堆内存 64–1048576 MB、自定义 JVM / 游戏参数、保存校验与生效摘要；配置协议版本 2 兼容读取版本 1） |
| Minecraft 正式版版本号解析与比较 | ✅ 已完成 |
| 版本清单获取与解析 | ✅ 已完成 |
| 版本列表搜索、类型筛选与已安装标记 | ✅ 已完成（默认正式版，可切换快照 / 旧版 Beta / 旧版 Alpha / 全部；版本号即时搜索；类型标签、发布日期与“已安装”标记） |
| 版本依赖下载与完整性校验（版本详情、客户端、库文件、资源索引、日志配置） | ✅ 已完成（SHA-1 校验、并发下载、进度与取消） |
| 资源对象下载与旧版资源映射（`assets/objects`、`assets/virtual`、`resources`） | ✅ 已完成（按哈希去重下载、SHA-1 校验；旧版 `virtual` / `map_to_resources` 副本） |
| 离线账户（用户名校验、离线 UUID 与本地会话） | ✅ 已完成 |
| Microsoft 账户（设备码 OAuth、令牌刷新与本地会话存储） | ✅ 已完成（需配置客户端 ID） |
| Java 运行时探测与管理 | ✅ 已完成（按版本要求检测匹配本机 Java，缺失时从 Adoptium 下载 Temurin JRE 至游戏目录托管区域） |
| 游戏进程启动与日志转发 | ✅ 已完成（按版本参数组装类路径与 JVM / 游戏参数、解压旧版原生库、启动 Java 进程、转发 stdout / stderr 并支持停止） |
| 一键启动自动准备 | ✅ 已完成（启动前自动校验并补全版本文件、自动匹配或下载 Java 运行时，统一进度显示并可在准备阶段取消） |
| 跨平台打包与发布 | ✅ 已发布 v0.1.0（win-x64 / linux-x64 / osx-arm64 自包含单文件、`SHA256SUMS.txt`、发布说明与打包发布指南） |

## 技术栈

- **运行时**：.NET 11（`net11.0`）
- **界面框架**：Avalonia 12.2（Fluent2 主题、Inter 字体）
- **MVVM**：CommunityToolkit.Mvvm 8.4（源生成器）
- **测试**：xUnit 2.9 + Microsoft.NET.Test.Sdk
- **依赖管理**：NuGet 中央包版本管理（`Directory.Packages.props`）
- **持续集成**：GitHub Actions（CI 与标签触发的发布工作流）

## 目录结构

```text
.
├── .github/
│   ├── ISSUE_TEMPLATE/          # Issue 表单
│   ├── workflows/               # CI 与 Release 工作流
│   └── dependabot.yml           # 依赖自动更新
├── docs/
│   ├── ARCHITECTURE.md          # 架构说明与路线图
│   ├── RELEASING.md             # 打包与发布指南
│   ├── plans/                   # 迭代开发计划
│   └── releases/                # 版本发布说明
├── src/
│   ├── UFookLauncher/           # Avalonia 桌面应用（视图 + 视图模型 + 服务）
│   └── UFookLauncher.Core/      # 与 UI 无关的核心领域逻辑
├── tests/
│   └── UFookLauncher.Tests/     # 单元测试
├── Directory.Build.props        # 全仓库共享的 MSBuild 属性
├── Directory.Packages.props     # 中央包版本管理
├── UFookLauncher.slnx           # 解决方案文件
└── ...
```

## 快速开始

### 环境要求

- [.NET SDK 11.0](https://dotnet.microsoft.com/download) 或更高版本（仅从源码运行 / 打包需要；使用发布包无需安装 .NET）

### 使用发布包（v0.1.0）

发布包为自包含单文件（已内置 .NET 11 运行时与原生库）：

- **Windows x64**：解压 `ufook-launcher-v0.1.0-win-x64.zip` 后双击 `UFookLauncher.exe`。
- **Linux x64 / macOS Apple Silicon（arm64）**：解压对应 `.tar.gz` 后执行 `chmod +x UFookLauncher && ./UFookLauncher`。

产物命名、SHA-256 校验（`SHA256SUMS.txt`）与系统限制见 [v0.1.0 发布说明](docs/releases/v0.1.0.md)，
发布就绪后可从 [GitHub Releases](https://github.com/JoncenWu/UFook_Launcher/releases) 下载。

### 克隆与运行

```bash
git clone https://github.com/JoncenWu/UFook_Launcher.git
cd ufook-launcher
dotnet restore
dotnet run --project src/UFookLauncher
```

### 启用 Microsoft 登录（可选）

Microsoft 账户登录采用 OAuth 2.0 设备码流程，需要自备 Azure 应用注册的公共客户端 ID
（支持个人 Microsoft 账户并启用公共客户端流，作用域 `XboxLive.signin offline_access`），
通过环境变量 `UFOOKLAUNCHER_MS_CLIENT_ID` 提供；未配置时界面仍可使用离线账户。

```powershell
# Windows PowerShell
$env:UFOOKLAUNCHER_MS_CLIENT_ID = "你的客户端 ID"
dotnet run --project src/UFookLauncher
```

```bash
# Linux / macOS
UFOOKLAUNCHER_MS_CLIENT_ID="你的客户端 ID" dotnet run --project src/UFookLauncher
```

当前账户会保存在用户应用数据目录的 `UFookLauncher/account.json`（Unix 权限 `0600`），
其中仅保存当前账户档案与登录令牌；启动时自动恢复，退出账户时删除。

### 配置游戏目录

游戏目录默认取各平台官方启动器使用的 `.minecraft` 路径。可在主窗口左侧直接输入绝对路径，或点击
“浏览…”选择本地目录，点击“保存目录”后生效并保存到用户应用数据目录的 `UFookLauncher/config.json`；
“恢复默认”会回到当前平台默认目录。版本下载使用当前生效目录；配置文件缺失或损坏时自动回退默认目录。

### 配置启动设置

主窗口左侧“启动设置”区域可填写 JVM 最小 / 最大堆内存（MB，留空表示不覆盖默认值）以及自定义 JVM 参数
（如 `-XX:+UseG1GC`）与自定义游戏参数（如 `--width 1280 --height 720`），点击“保存启动设置”后生效并随游戏目录
一起保存到 `config.json`。参数文本按空白拆分，可用单引号或双引号保留含空格的参数（反斜杠按字面处理），
并支持与版本参数相同的 `${...}` 占位符；保存后下次启动生效，下载或游戏运行期间不可编辑，清空输入再保存可恢复默认。
仅已保存的设置会用于启动计划，未保存的输入修改不会生效。

### 配置 Java 运行时

在版本清单中选择版本后，点击“检测并匹配 Java”会读取版本详情 JSON 的 `javaVersion.majorVersion`
（旧版本缺失时默认 Java 8），并扫描当前生效游戏目录下的托管运行时（`runtime/`）、`JAVA_HOME`、
`PATH` 及各平台常见安装目录；匹配规则为精确匹配所需主版本，同主版本优先较高版本、其次启动器托管运行时。
本机缺少所需主版本时，点击“下载 Java 运行时”将从 Adoptium 下载官方 Temurin JRE，
经 SHA-256 校验后解压到 `<游戏目录>/runtime/java-{major}` 并探测校验主版本；下载期间显示进度并可取消，
失败或取消会清理临时文件且不破坏已有有效运行时。也可跳过手动匹配直接点击“启动游戏”，由启动流程自动检测并按需下载。

### 下载并校验版本与资源对象

选择版本后点击“下载并校验版本”，启动器会下载并校验版本详情 JSON、客户端 JAR、资源索引、日志配置、
当前平台适用的库文件与旧版原生库归档，并解析资源索引下载全部去重后的资源对象
（`assets/objects/{hash 前两位}/{hash}`，SHA-1 校验，已存在且校验通过的文件复用）。对于旧版资源索引：
`virtual` 为真时在 `assets/virtual/{索引标识}/` 下生成资源副本，`map_to_resources` 为真时在游戏目录
`resources/` 下生成副本；目标已存在且与源对象内容一致时跳过，否则通过临时文件原子替换。下载期间显示
已完成文件数与当前路径，可随时取消且不残留 `.part` 临时文件。该操作可随时手动执行；点击“启动游戏”时也会自动
校验并补全缺失或损坏的版本文件，完整文件直接复用、不会重复下载。

### 启动游戏

选择版本并登录账户后，“启动游戏”按钮即可使用，无需预先点击“下载并校验版本”或“检测并匹配 Java”。启动器会先
自动校验并补全版本文件（版本详情、客户端、资源索引、日志配置、库文件、资源对象与旧版映射，仅重新下载缺失或
损坏项），再按版本详情要求检测并匹配 Java 运行时；本机没有匹配版本时会自动从 Adoptium 下载并安装托管 Temurin JRE。
准备阶段在版本区域显示进度（校验补全文件与自动下载 Java 的当前阶段 / 百分比），可通过底部的“停止游戏”按钮取消；
准备失败会中止启动并显示中文错误，已补齐的文件与已安装的 Java 会保留供重试复用。

准备完成后，启动器读取版本详情 JSON（现代 `arguments.jvm` / `arguments.game` 或旧版 `minecraftArguments` 与
`logging.client`），按平台规则组装类路径（库构件去重、客户端 JAR 置末）、JVM 参数（含日志配置参数与缺失时自动补齐的
`-Djava.library.path` / `-cp`）与游戏参数，替换离线或 Microsoft 会话对应的占位符，并在启动前检查
Java、库、资源索引与日志配置是否存在。旧版版本的原生库归档会先安全解压至 `versions/{id}/natives`；
Microsoft 账户访问令牌缺失或 5 分钟内过期时会在启动前自动刷新并保存会话。

游戏运行期间，“游戏日志”区域实时显示启动器提示与游戏 stdout / stderr（最多保留 500 行），底部按钮
切换为“停止游戏”可终止整个进程树；游戏退出后状态栏显示退出码，非零退出码给出异常退出提示。
已保存的启动设置会在启动时把 `-Xms` / `-Xmx` 与自定义 JVM / 游戏参数追加到版本参数之后；
下载镜像源与快速启动模式（跳过完整性校验）等功能留待后续模块。

### 运行测试

```bash
dotnet test UFookLauncher.slnx -c Release
```

### 打包与发布自包含单文件

```bash
# 以 Windows x64 为例；其他 RID：linux-x64、osx-arm64
dotnet publish src/UFookLauncher/UFookLauncher.csproj \
  -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:DebugType=none \
  -o publish
```

Release 构建产出单个自包含可执行文件（约 50 MB，已内置运行时与 Avalonia 原生库，首次运行时解压到临时目录），
并自动剔除调试符号（含原生 PDB）。Windows PowerShell 中把续行符 `\` 替换为反引号。

推送形如 `v0.1.0` 的标签会触发 Release 工作流，在 `windows-latest` 与 `ubuntu-latest` 运行器构建
`ufook-launcher-{tag}-win-x64.zip`、`ufook-launcher-{tag}-linux-x64.tar.gz`、`ufook-launcher-{tag}-osx-arm64.tar.gz`
（`osx-arm64` 在 Linux 上交叉发布，归档前显式写入执行权限），
生成 `SHA256SUMS.txt`，并创建或更新 GitHub Release（优先以 `docs/releases/{tag}.md` 作为发布说明）。
完整打包步骤、本地归档校验、发布前检查清单与发布 / 回滚流程见 [RELEASING.md](docs/RELEASING.md)。

## 参与贡献

欢迎提交 Issue 与 Pull Request。开始之前请阅读 [CONTRIBUTING.md](CONTRIBUTING.md)；
参与本项目即表示你同意遵守[行为准则](CODE_OF_CONDUCT.md)。安全问题请按 [SECURITY.md](SECURITY.md) 私下报告。

## 许可证

本项目基于 [MIT License](LICENSE) 开源。

## 免责声明

UFook Launcher 与 Mojang Studios、Microsoft 及其关联公司无任何隶属或授权关系。
Minecraft 是 Mojang Studios 的商标；本项目不包含任何 Mojang 的专有代码或资源。
