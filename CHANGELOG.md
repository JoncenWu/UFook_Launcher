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
