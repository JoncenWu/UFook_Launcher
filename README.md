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

> **当前状态：早期开发阶段。** 仓库已包含 Avalonia + MVVM 应用骨架、核心领域逻辑与测试基础设施，
> 以及版本清单获取、版本选择与客户端 / 库文件 / 资源索引的下载校验；资源对象文件、账户认证、
> Java 运行时与游戏进程启动等尚未实现，详见[功能状态](#功能状态)与[路线图](docs/ARCHITECTURE.md#路线图)。

## 功能状态

| 模块 | 状态 |
| --- | --- |
| 启动器界面骨架（Avalonia + MVVM） | ✅ 已完成（基础） |
| 各平台默认游戏目录解析 | ✅ 已完成 |
| Minecraft 正式版版本号解析与比较 | ✅ 已完成 |
| 版本清单获取与解析 | ✅ 已完成 |
| 版本依赖下载与完整性校验（版本详情、客户端、库文件、资源索引） | ✅ 已完成（SHA-1 校验、并发下载、进度与取消） |
| 资源对象文件下载（`assets/objects`） | 🚧 规划中 |
| 微软 / 离线账户认证 | 🚧 规划中 |
| Java 运行时探测与管理 | 🚧 规划中 |
| 游戏进程启动与日志转发 | 🚧 规划中 |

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
│   └── plans/                   # 迭代开发计划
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

- [.NET SDK 11.0](https://dotnet.microsoft.com/download) 或更高版本

### 克隆与运行

```bash
git clone https://github.com/JoncenWu/UFook_Launcher.git
cd ufook-launcher
dotnet restore
dotnet run --project src/UFookLauncher
```

### 运行测试

```bash
dotnet test UFookLauncher.slnx -c Release
```

### 发布自包含单文件

```bash
# 以 Windows x64 为例；其他 RID：linux-x64、osx-arm64
dotnet publish src/UFookLauncher/UFookLauncher.csproj ^
  -c Release -r win-x64 --self-contained true ^
  -p:PublishSingleFile=true -o publish
```

推送形如 `v0.1.0` 的标签会触发发布工作流，自动构建 `win-x64`、`linux-x64`、`osx-arm64` 三个平台的产物并创建 GitHub Release。

## 参与贡献

欢迎提交 Issue 与 Pull Request。开始之前请阅读 [CONTRIBUTING.md](CONTRIBUTING.md)；
参与本项目即表示你同意遵守[行为准则](CODE_OF_CONDUCT.md)。安全问题请按 [SECURITY.md](SECURITY.md) 私下报告。

## 许可证

本项目基于 [MIT License](LICENSE) 开源。

## 免责声明

UFook Launcher 与 Mojang Studios、Microsoft 及其关联公司无任何隶属或授权关系。
Minecraft 是 Mojang Studios 的商标；本项目不包含任何 Mojang 的专有代码或资源。
