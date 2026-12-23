# 打包与发布指南

本文档说明 UFook Launcher 的版本约定、本地打包、产物校验与 GitHub Release 发布流程。

## 版本与文件约定

| 项目 | 约定 |
| --- | --- |
| 版本号 | [语义化版本](https://semver.org/lang/zh-CN/)；唯一来源为根目录 `Directory.Build.props` 的 `VersionPrefix`（当前 `0.1.0`） |
| 标签 | `v{Major}.{Minor}.{Patch}`，例如 `v0.1.0`；标签必须指向已通过 CI 的 `main` 提交 |
| 发布说明 | `docs/releases/{tag}.md`，例如 [`docs/releases/v0.1.0.md`](releases/v0.1.0.md)；Release 工作流优先使用该文件 |
| 变更日志 | 发布前把 `CHANGELOG.md` 的 `[Unreleased]` 合并到 `[0.1.0] - YYYY-MM-DD`，并保留 `[Unreleased]` 标题 |
| 打包与发布文档 | 本文件（`docs/RELEASING.md`）；架构说明见 [`ARCHITECTURE.md`](ARCHITECTURE.md) |

## 发布产物

Release 工作流为以下三个目标平台构建自包含单文件程序，并分别归档：

| 平台 | 架构 | 归档文件 | 可执行文件 |
| --- | --- | --- | --- |
| Windows | x64 | `ufook-launcher-v0.1.0-win-x64.zip` | `UFookLauncher.exe` |
| Linux | x64 | `ufook-launcher-v0.1.0-linux-x64.tar.gz` | `UFookLauncher` |
| macOS | Apple Silicon (arm64) | `ufook-launcher-v0.1.0-osx-arm64.tar.gz` | `UFookLauncher` |

同一 Release 还附带 `SHA256SUMS.txt`，包含三个归档文件的 SHA-256 校验值。

## 本地打包

### 环境要求

- [.NET SDK 11.0](https://dotnet.microsoft.com/download/dotnet/11.0)（`dotnet --version` 为 `11.0.x`）
- 建议磁盘至少预留 1 GB 临时空间（首次打包需要还原对应 RID 的运行时包）

### 发布命令

在仓库根目录执行（以 `win-x64` 为例；其他 RID 为 `linux-x64`、`osx-arm64`）：

```bash
dotnet publish src/UFookLauncher/UFookLauncher.csproj \
  -c Release -r win-x64 --self-contained true \
  -p:PublishSingleFile=true \
  -p:IncludeNativeLibrariesForSelfExtract=true \
  -p:EnableCompressionInSingleFile=true \
  -p:DebugType=none \
  -o publish
```

Windows PowerShell 中把续行符 `\` 替换为 `` ` ``。各参数作用：

| 参数 | 作用 |
| --- | --- |
| `-c Release` | Release 配置；应用项目会在该配置下剔除调试符号 |
| `-r <rid> --self-contained true` | 指定目标平台并打包 .NET 11 运行时，用户无需安装 .NET |
| `-p:PublishSingleFile=true` | 将托管程序集与运行时合并为单个可执行文件 |
| `-p:IncludeNativeLibrariesForSelfExtract=true` | 将 Avalonia / SkiaSharp / HarfBuzz 等原生库一并打入可执行文件，首次运行时解压到临时目录 |
| `-p:EnableCompressionInSingleFile=true` | 压缩单文件内容，降低分发包体积（启动时解压，略增首次启动耗时） |
| `-p:DebugType=none` | 不生成托管调试符号；`UFookLauncher.csproj` 的 `RemoveSymbolsFromReleasePublish` 目标同时移除原生 PDB |
| `-o publish` | 输出目录（已加入 `.gitignore`） |

Release 发布时输出目录仅包含单个可执行文件；在 Windows 上本机验证的体积约为：

| RID | 可执行文件 | 归档文件（本机验证） |
| --- | --- | --- |
| `win-x64` | `UFookLauncher.exe`，53,137,542 字节（约 50.7 MiB） | `ufook-launcher-v0.1.0-win-x64.zip`，47,039,059 字节 |
| `linux-x64` | `UFookLauncher`，50,630,701 字节（约 48.3 MiB） | `ufook-launcher-v0.1.0-linux-x64.tar.gz`，44,536,101 字节 |
| `osx-arm64` | `UFookLauncher`，51,353,870 字节（约 49.0 MiB） | `ufook-launcher-v0.1.0-osx-arm64.tar.gz`，44,950,091 字节 |

不同 SDK 修订版与原生库版本会产生少量体积差异。在 Windows 上交叉发布 Linux / macOS 时，可执行文件不会带有 Unix 执行权限位；正式产物由 Release 工作流在 `ubuntu-latest` 上交叉发布 `linux-x64` 与 `osx-arm64`，并在归档前显式 `chmod +x`，权限正确。本地交叉产物的 tar 包用户需先执行 `chmod +x UFookLauncher`。

### 归档与校验（本地模拟）

```bash
# 归档（Linux / macOS）
tar -czf "ufook-launcher-v0.1.0-linux-x64.tar.gz" -C publish .

# 归档（Windows PowerShell）
Compress-Archive -Path publish/* -DestinationPath "ufook-launcher-v0.1.0-win-x64.zip"

# 生成并校验 SHA-256（Git Bash / Linux / macOS）
sha256sum ufook-launcher-* > SHA256SUMS.txt
sha256sum -c SHA256SUMS.txt

# Windows PowerShell 单独计算
Get-FileHash .\ufook-launcher-v0.1.0-win-x64.zip -Algorithm SHA256
```

## 发布前检查清单

1. `main` 与 `origin/main` 同步，工作区干净，CI 最近一次 `Build & Test`（Ubuntu、Windows）通过。
2. 本地执行以下命令并确认全部通过：

   ```bash
   dotnet build UFookLauncher.slnx -c Release
   dotnet test UFookLauncher.slnx -c Release --no-build
   dotnet format UFookLauncher.slnx --verify-no-changes --no-restore
   ```

3. 至少对 `win-x64` 发布产物执行一次启动冒烟（其余平台由 CI 交叉发布，本地交叉产物无法直接运行）。
4. `Directory.Build.props` 的 `VersionPrefix`、`CHANGELOG.md` 的版本日期、`docs/releases/{tag}.md` 与标签名一致。
5. 发布说明已列出下载产物、校验方式、快速开始与已知限制。

## 标签与发布流程

1. 提交并推送发布准备变更，确认 `main` 上为最终代码。
2. 创建并推送标签（示例为 `v0.1.0`）：

   ```bash
   git tag -a v0.1.0 -m "UFook Launcher v0.1.0"
   git push origin v0.1.0
   ```

3. 标签推送触发 `.github/workflows/release.yml`：
   - `publish` 矩阵在 `windows-latest`（`win-x64`）与 `ubuntu-latest`（`linux-x64`，以及交叉发布的 `osx-arm64`）上执行发布命令并归档为版本化文件名；Unix 归档前显式 `chmod +x UFookLauncher` 保证执行权限；
   - `release` 作业汇总三个归档、生成 `SHA256SUMS.txt`，以 `docs/releases/v0.1.0.md` 作为发布说明创建 Release（若该文件缺失则回退 `--generate-notes`），并上传全部文件；
   - 若 Release 已存在（例如工作流重跑），会先更新标题与发布说明，再覆盖上传产物（`--clobber`）。
4. 在 GitHub Actions 中确认 `Release` 工作流全部成功，并到 Releases 页面核对：
   - 标题为 `UFook Launcher v0.1.0`，发布说明与 `docs/releases/v0.1.0.md` 一致；
   - 资产包含三个平台归档与 `SHA256SUMS.txt` 共 4 个文件，文件名与标签版本一致。
5. 发布后在 `docs/ARCHITECTURE.md` 的路线图中勾选对应条目，并更新开发计划状态与项目日志。

### 重跑与回滚

- **重跑工作流**：在 GitHub Actions 页面选择失败的 `Release` 运行并 Re-run failed jobs；`release` 作业会更新已有 Release 并覆盖上传产物，无需重新打标签。若 macOS 产物发布作业因托管运行器容量不足失败（`The job was not acquired by Runner of type hosted`），当前 `osx-arm64` 已在 `ubuntu-latest` 上交叉发布以规避该问题；仍失败时重跑整个运行即可。
- **撤回发布**：优先在 Release 页面标记为预发布或删除 Release；如需删除远端标签，先确认没有用户依赖该版本，再执行 `git push origin :refs/tags/v0.1.0`。已发布的标签尽量不要移动或复用，修复版本应递增补丁号（如 `v0.1.1`）。
- **说明变更**：修改 `docs/releases/{tag}.md` 后，可直接编辑 GitHub Release 说明，或在 Actions 中重跑对应标签的 `release` 作业。

## 平台与签名说明

- 当前三个产物均**未做代码签名 / 公证**：Windows 可能触发 SmartScreen 提示；macOS Gatekeeper 可能阻止首次运行，需在“系统设置 → 隐私与安全性”中允许，或执行 `xattr -dr com.apple.quarantine <解压目录>`。
- macOS 仅提供 Apple Silicon（arm64）构建且未打包为 `.app`，需在终端运行；Linux 仅提供 x64，未提供 `.deb` / `.rpm` / AppImage 安装包。
- Microsoft 登录所需的客户端 ID 不随包分发，需通过环境变量 `UFOOKLAUNCHER_MS_CLIENT_ID` 配置；发布说明中已向用户说明。

## 当前版本待办（v0.1.0）

- [x] 打包配置、发布工作流、发布说明与发布指南
- [x] 打 `v0.1.0` 标签触发 Release 工作流并核对四个发布资产（`osx-arm64` 已改为在 `ubuntu-latest` 交叉发布）
