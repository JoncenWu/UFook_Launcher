# 贡献指南

感谢你愿意为 UFook Launcher 贡献力量！本文档说明本地开发流程、提交规范与审阅标准。

## 行为准则

参与本项目即表示你同意遵守 [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md)。请保持尊重与建设性的沟通。

## 开始之前

- 提交较大改动（新模块、架构调整、依赖替换）前，请先开 Issue 讨论方案，避免无效工作。
- 小修复（拼写、文档、单点缺陷）可直接提交 Pull Request。
- 安全问题**不要**公开提交 Issue，请按 [SECURITY.md](SECURITY.md) 私下报告。

## 本地开发

### 环境要求

- [.NET SDK 11.0](https://dotnet.microsoft.com/download) 或更高版本

### 常用命令

```bash
# 还原依赖
dotnet restore UFookLauncher.slnx

# 构建
dotnet build UFookLauncher.slnx -c Release

# 运行桌面应用
dotnet run --project src/UFookLauncher

# 运行全部测试
dotnet test UFookLauncher.slnx -c Release

# 代码格式检查
dotnet format UFookLauncher.slnx --verify-no-changes
```

## 分支与提交规范

### 分支命名

从 `main` 拉取分支，推荐使用如下前缀：

| 前缀 | 用途 | 示例 |
| --- | --- | --- |
| `feat/` | 新功能 | `feat/version-manifest` |
| `fix/` | 缺陷修复 | `fix/game-dir-fallback` |
| `refactor/` | 重构（不改变行为） | `refactor/launcher-core` |
| `docs/` | 文档更新 | `docs/contributing` |
| `chore/` | 构建、依赖、工具链 | `chore/bump-avalonia` |

### 提交信息

提交信息遵循 [Conventional Commits](https://www.conventionalcommits.org/zh-hans/v1.0.0/)：

```text
<type>(<scope>): <简短描述>

[可选的正文，说明动机与实现要点]

[可选的脚注，如 BREAKING CHANGE: ... / Closes #123]
```

常用 `type`：`feat`、`fix`、`docs`、`style`、`refactor`、`test`、`chore`、`ci`、`build`。
`scope` 建议取模块名，如 `core`、`ui`、`minecraft`、`paths`。

示例：

```text
feat(minecraft): 支持解析快照版本号

Closes #42
```

## 代码规范

- 遵循仓库根目录的 [`.editorconfig`](.editorconfig)；代码风格统一由 `dotnet format` 保证。
- 所有公开成员应提供 XML 文档注释，说明意图与约束。
- **核心逻辑与 UI 解耦**：领域逻辑放入 `UFookLauncher.Core`，不得引用任何 Avalonia 类型；
  视图模型位于 `src/UFookLauncher/ViewModels`，只做状态编排与展示。
- 依赖包统一通过 `Directory.Packages.props` 的中央包版本管理引入，不要在 `.csproj` 中直接写版本号。
- 不为一次性需求引入新依赖；确需引入时请在 PR 描述中说明理由与替代方案。

## 测试要求

- 新增或修改 `UFookLauncher.Core` 中的逻辑时，必须补充对应的单元测试。
- 测试使用 xUnit，放在 `tests/UFookLauncher.Tests` 下，目录结构与源码保持镜像。
- 测试应可重复、不依赖网络、不依赖本机用户目录的真实状态（通过参数注入平台与路径）。
- 提交 PR 前确保 `dotnet test` 全部通过且没有新增编译警告。

## Pull Request 流程

1. Fork 仓库（或拥有写权限时直接创建分支）。
2. 按上文规范创建分支并提交改动。
3. 确认本地通过 `dotnet format --verify-no-changes`、`dotnet build` 与 `dotnet test`。
4. 按 [PR 模板](.github/PULL_REQUEST_TEMPLATE.md) 填写变更说明，关联相关 Issue。
5. 确保 CI 全部通过；至少一位维护者审阅通过后合并（默认使用 Squash Merge）。

## 报告问题

提交 Bug 请使用 [Bug 报告模板](https://github.com/JoncenWu/UFook_Launcher/issues/new?template=bug_report.yml)，
功能建议请使用 [功能请求模板](https://github.com/JoncenWu/UFook_Launcher/issues/new?template=feature_request.yml)，
并尽量附上操作系统、启动器版本、复现步骤与日志。
