# M6 资源对象下载 · 开发计划

| 项目 | 内容 |
| --- | --- |
| 状态 | 已完成（2026-12-23） |
| 对应路线图 | 资源对象文件下载（`assets/objects`，见 [ARCHITECTURE.md](../ARCHITECTURE.md#后续模块规划)） |
| 涉及工程 | `UFookLauncher.Core`、`UFookLauncher`、`UFookLauncher.Tests` |
| 前置依赖 | M1 版本清单、M2 下载与校验、M3 账户认证、M4 Java 运行时、M5 启动游戏已完成 |
| 建议分支 | `feat/asset-objects` |

## 1. 背景与目标

M2 已下载并校验版本详情、客户端 JAR、资源索引 JSON、库文件、旧版原生库归档与日志配置，
M5 已能把游戏进程拉起并转发日志，但版本 JSON 指向的 `assets/indexes/{id}.json` 中列出的资源对象
（`assets/objects/{hash 前两位}/{hash}`）尚未下载，游戏启动后缺少声音、语言、图标等资源，
也不会生成旧版版本所需的 `assets/virtual/{indexId}/...` 或 `resources/...` 副本。
本阶段对应路线图“资源对象文件下载”：

1. 核心层新增资源索引模型与严格解析器 `AssetIndexParser`（`objects`、`virtual`、`map_to_resources`），
   资源对象路径推导 `VersionPaths.AssetObject`，去重资源对象下载计划 `AssetDownloadPlanBuilder`，
   以及旧版资源映射计划 `AssetLayoutPlanner`；全部为纯函数，可脱离网络与文件系统测试。
2. 应用层把资源对象纳入“下载并校验版本”的同一安装流程：先确保资源索引已下载 / 校验 / 解析，
   再把按哈希去重后的资源对象加入并发下载队列（复用 SHA-1 校验、已存在文件复用、`.part` 原子替换、
   进度与取消）；全部下载完成后由 `LegacyAssetMapper` 按索引标志生成旧版虚拟资源与资源目录副本。
3. 视图模型与界面沿用“下载并校验版本”按钮与进度条，无需新增操作；进度与结果统计包含资源对象，
   格式错误提示覆盖资源索引解析错误。

## 2. 范围

### 2.1 包含

- 核心层 `UFookLauncher.Core.Minecraft`：
  - `AssetObject(Hash, Size)`、`AssetIndex(Objects, Virtual, MapToResources)`：资源索引模型。
  - `AssetIndexParser.Parse(json)`：`System.Text.Json` 源生成解析；`objects` 必填且非空项校验；
    资源名必须是安全的相对路径（拒绝绝对路径、反斜杠、冒号、`.` / `..` 与空路径段）；`hash` 必须为
    40 位十六进制并归一化为小写；`size` 必须为非负整数；`virtual` / `map_to_resources` 缺省为 `false`；
    非法条目抛出带 `objects['资源名'].字段` 路径的 `FormatException`。
  - `VersionPaths.AssetObject(hash)`：推导 `assets/objects/{hash 前两位}/{hash}` 并校验哈希格式。
  - `DownloadKind.AssetObject`；`AssetDownloadPlanBuilder.Build(index)`：按对象顺序遍历并按哈希去重，
    生成相对路径、`https://resources.download.minecraft.net/{前两位}/{hash}` 下载地址、SHA-1 与大小。
  - `LegacyAssetCopy(SourceHash, TargetRelativePath)` 与 `AssetLayoutPlanner.Build(index, assetIndexId)`：
    `virtual` 为真时生成 `assets/virtual/{indexId}/{资源名}`，`map_to_resources` 为真时生成
    `resources/{资源名}`；索引标识经路径段安全校验。
- 应用层：
  - `Services/VersionInstallService`：
    - 下载版本详情后先确保资源索引文件存在且 SHA-1 校验通过（复用已有文件或下载并原子写入），
      再用 `AssetIndexParser` 解析；资源索引损坏、哈希不符或格式非法时中止安装且不残留 `.part`；
    - 将资源对象（`DownloadKind.AssetObject`）与原计划中其余工作项一起并发下载，进度总数与总字节数
      包含资源索引与去重后的资源对象，安装结果的文件计数包含资源对象；
    - 全部下载完成后，若资源索引带 `virtual` 或 `map_to_resources`，调用 `LegacyAssetMapper` 生成副本。
  - `Services/LegacyAssetMapper`：按 `AssetLayoutPlanner` 的计划把 `assets/objects/{hh}/{hash}` 复制到
    目标相对路径；目标已存在且 SHA-1 与源对象一致时跳过，否则通过 `.part` 临时文件原子替换；
    自动创建父目录，失败时清理临时文件；目标路径必须位于游戏目录内。
- 视图模型与界面：
  - “下载并校验版本”一次完成客户端、库、资源索引、日志配置与资源对象；进度文本显示当前完成的
    相对路径（含 `assets/objects/...`），取消可中断队列，完成提示中的文件总数包含资源对象；
  - 安装格式错误提示统一为“版本数据格式错误：…”，同时覆盖版本详情与资源索引解析错误。
- 核心层、安装服务、旧版映射与视图模型单元测试，以及 README / ARCHITECTURE / CHANGELOG 同步。

### 2.2 不包含（非目标）

- 不清理未被当前资源索引引用的历史资源对象，也不校验 / 补全旧版 `assets/virtual` 或 `resources`
  中已废弃的多余文件。
- 不支持自定义资源下载服务器或镜像地址（固定使用 Mojang 官方 `resources.download.minecraft.net`）。
- 不改动 M5 的启动计划与启动前文件检查（启动前仍只检查资源索引存在，资源对象由下载流程保证）；
  不实现资源文件按需懒加载、后台补全或资源压缩包格式。
- 不改变 M2 并发模型（仍为 `Parallel.ForEachAsync` 与同一并发上限），不对资源对象做批量合并请求。

## 3. 现状基线

| 位置 | 现状 |
| --- | --- |
| `src/UFookLauncher.Core/Minecraft` | `DownloadPlanBuilder` 只生成版本详情、客户端、资源索引、日志配置、库与原生库；无资源索引内容解析与资源对象计划 |
| `src/UFookLauncher/Services` | `VersionInstallService` 下载并校验计划项（已有文件复用、SHA-1、`.part` 原子替换、进度、取消）；资源索引仅作为单个 JSON 文件处理，不下载其中的资源对象 |
| 视图模型与界面 | “下载并校验版本”按计划项数 / 字节数显示进度；安装格式错误提示为“版本详情数据格式错误” |
| `tests/UFookLauncher.Tests` | 452 项通过；`VersionInstallServiceTests` 使用 `{"objects":{}}` 的空资源索引夹具 |

## 4. 总体方案

```text
点击“下载并校验版本”
MainViewModel → IVersionInstaller.InstallAsync(version, gameDirectory, progress, ct)
VersionInstallService
  ├─ 读取或下载版本详情 JSON（SHA-1 校验）→ VersionMetadataParser.Parse
  ├─ DownloadPlanBuilder.Build → 基础计划（版本 JSON、客户端、资源索引、日志配置、库、原生库）
  ├─ 确保资源索引 assets/indexes/{id}.json 存在且校验通过 → AssetIndexParser.Parse
  ├─ AssetDownloadPlanBuilder.Build(index) → 去重资源对象项（assets/objects/{hh}/{hash}）
  ├─ Parallel.ForEachAsync：基础工作项 + 资源对象项
  │    ├─ 已存在且 SHA-1 匹配 → 复用
  │    └─ 否则流式下载 → .part 校验 → 原子替换；进度累计 CompletedItems / Bytes
  └─ 若 virtual / map_to_resources → LegacyAssetMapper（AssetLayoutPlanner 计划）
       └─ assets/objects/{hh}/{hash} → assets/virtual/{indexId}/{资源名} 或 resources/{资源名}
            （目标缺失或 SHA-1 不一致时经 .part 原子复制，一致则跳过）
```

## 5. 核心层设计

| 类型 | 职责 |
| --- | --- |
| `AssetObject`、`AssetIndex` | 资源对象（哈希小写、字节数）、资源索引（资源名 → 对象、`Virtual`、`MapToResources`） |
| `AssetIndexParser` | 资源索引 JSON 严格解析（源生成、字段路径报错、哈希归一化） |
| `VersionPaths.AssetObject` | 资源对象相对路径 `assets/objects/{前两位}/{hash}` 与哈希格式校验 |
| `DownloadKind.AssetObject` | 下载计划项类型扩展 |
| `AssetDownloadPlanBuilder` | 按索引生成去重的资源对象下载项（保持首次出现顺序） |
| `LegacyAssetCopy`、`AssetLayoutPlanner` | 旧版虚拟资源与 `resources` 目录的复制计划 |

关键规则：

- 资源索引中的对象键（资源名）按 `VersionPaths.ValidateRelativePath` 校验，但不允许包含 `\`、`:`
  或 `..` / `.` / 空段；键为空白或对象信息缺失、哈希非 40 位十六进制、大小为负或非整数时抛出
  `FormatException`，消息包含 `objects['资源名']` 字段路径。
- 同一哈希被多个资源名引用时只下载一次；多个资源名共享同一对象是旧版索引的常见情况
  （如 1.8 索引 734 个名称对应 722 个唯一对象）。
- 资源对象 URL 由哈希推导：`https://resources.download.minecraft.net/{hash[..2]}/{hash}`，
  不信任索引中的任何额外地址字段。
- 旧版映射计划不访问文件系统：`virtual` 为真时目标为 `assets/virtual/{indexId}/{资源名}`，
  `map_to_resources` 为真时目标为 `resources/{资源名}`；两者可同时生成。

## 6. 应用层设计

### 6.1 版本安装服务集成

- `VersionInstallService.InstallAsync`：
  - 版本详情读取 / 下载、解析与基础下载计划保持现状；
  - 资源索引从基础计划中单独取出，先确保文件存在并校验（已有文件流式 SHA-1 校验通过则复用，
    否则下载字节、校验 SHA-1 后原子写入），解析为 `AssetIndex`；解析失败抛 `FormatException`
    （消息以“资源索引”开头），不继续下载其余文件；
  - 工作项 = 基础计划中除版本详情与资源索引外的项 + 资源对象项；总项数、总字节数与完成计数
    同时计入版本详情、资源索引、其余基础项与资源对象；
  - 下载结束后按索引标志调用 `LegacyAssetMapper.MapAsync(root, assetIndexId, index, ct)`；
  - 进度快照顺序覆盖版本详情、资源索引、并发工作项；取消与哈希不符时的清理语义不变。

### 6.2 旧版资源映射

- `LegacyAssetMapper.MapAsync(gameDirectory, assetIndexId, assetIndex, cancellationToken)`：
  - 计划为空（无 `virtual` 且无 `map_to_resources`）时直接返回；
  - 源路径 `assets/objects/{hash[..2]}/{hash}`；目标路径经 `Path.GetFullPath` 与游戏目录前缀校验；
  - 目标已存在时计算 SHA-1，与对象哈希一致则跳过；否则创建父目录，将源对象复制为
    `{目标}.part` 后原子移动覆盖目标，失败时删除临时文件并重新抛出异常；
  - 按顺序处理，支持取消令牌。

### 6.3 视图模型与界面

- `MainViewModel` 无需新增命令：安装进度与结果统计自动包含资源对象；`OnInstallProgress` 的路径文本
  直接显示 `assets/objects/...` 相对路径；格式错误提示改为“版本数据格式错误：{ex.Message}”。
- 主窗口与 README 说明“下载并校验版本”现在同时下载资源对象与旧版资源副本。

## 7. 分步实施

- [x] 步骤 1：核心层资源索引模型与解析器、`VersionPaths.AssetObject`、`DownloadKind.AssetObject`、资源对象下载计划与旧版映射计划及核心测试
- [x] 步骤 2：应用层 `VersionInstallService` 集成资源索引 / 资源对象下载与 `LegacyAssetMapper` 旧版映射及服务测试
- [x] 步骤 3：视图模型错误提示与安装进度文案调整、视图模型测试更新
- [x] 步骤 4：格式 / 构建 / 测试校验、启动冒烟、真实资源索引探测与旧版本真实安装探测
- [x] 步骤 5：README / ARCHITECTURE / CHANGELOG 与计划状态同步，按逻辑提交并推送

## 8. 测试计划

| 测试 | 覆盖点 |
| --- | --- |
| `Minecraft/AssetIndexParserTests` | 正常对象 / `virtual` / `map_to_resources` / 缺省标志、哈希大写归一化、未知字段忽略、空文本与非法 JSON、缺失 `objects`、对象项为 null、非法资源名、非法哈希、缺失 / 负数 / 非整数大小及字段路径 |
| `Minecraft/AssetDownloadPlanBuilderTests` | 去重与顺序、相对路径、URL、SHA-1 与大小、空索引、非法哈希与路径校验 |
| `Minecraft/AssetLayoutPlannerTests` | 无标志为空、`virtual`、`map_to_resources`、同时启用、非法索引标识 |
| `Services/VersionInstallServiceTests`（扩展） | 含资源对象索引的完整下载与统计、对象文件写入与去重、虚拟资源副本、第二次运行全部复用零请求、损坏对象仅重下该对象并修复旧版副本、非法索引 JSON、索引哈希不符、对象哈希不符、取消清理 |
| `Services/LegacyAssetMapperTests` | 无映射直接返回、复制到目标、共享哈希多名称、目标已一致跳过、目标损坏时原子修复、无 `.part` 残留、取消 |
| `ViewModels/MainViewModelTests`（调整） | 安装格式错误提示改为“版本数据格式错误”，其余安装进度 / 取消 / 结果统计测试继续通过 |

## 9. 风险与缓解

| 风险 | 缓解 |
| --- | --- |
| 资源对象数量多（数千项）导致进度刷新频繁 | 仅对去重哈希计数并回报；进度文本显示相对路径；沿用异步流式下载与并发上限 |
| 旧版索引资源名差异或危险路径 | 解析时逐键校验安全相对路径；映射目标再次校验位于游戏目录内 |
| 旧版虚拟资源 / `resources` 副本残留错误内容 | 目标已存在时比较 SHA-1，不一致时通过 `.part` 原子替换；共享哈希对象只复制到各自名称目标 |
| 资源索引文件存在但内容损坏或过期 | 每次安装先按版本详情中的 SHA-1 校验索引文件，失败则重新下载并解析；格式非法立即报错 |
| 安装中断留下半成品资源对象 | 所有资源对象沿用 `.part` 临时文件 + 校验通过后原子替换，异常与取消时清理临时文件 |
| 旧版映射耗时叠加在下载之后 | 目标已存在且哈希一致时跳过；映射顺序执行，异常与取消语义与下载一致 |

## 10. 验收标准

1. “下载并校验版本”完成后，`assets/objects/{hh}/{hash}` 包含资源索引引用的全部唯一对象且通过 SHA-1 校验；旧版索引按 `virtual` / `map_to_resources` 生成对应副本。
2. 第二次安装复用全部文件且不发起任何网络请求；损坏单个资源对象时仅重新下载该对象并修复对应旧版副本；取消或失败不残留 `.part` 文件。
3. 资源索引格式错误、哈希不符或网络失败给出明确中文错误提示，不继续下载其余文件。
4. 新增测试全部通过，Release 构建 0 警告，`dotnet format --verify-no-changes` 通过，启动冒烟无异常；真实探测确认 1.6.4 `legacy`（`virtual`）、`pre-1.6`（`map_to_resources`）、1.8.9（`1.8`）、1.21.4 与 26.4.1 资源索引解析与计划计数，并以旧版本完成真实下载 / 复用 / 旧版映射探测。
5. README、ARCHITECTURE、CHANGELOG 与计划状态同步，提交记录按核心 / 应用与界面 / 文档拆分。

## 11. 实施结果

已完成（2026-12-23）。

- 核心层：新增 `AssetObject`、`AssetIndex`、`AssetIndexParser`（源生成解析，资源名安全路径与哈希、大小严格校验，哈希归一化为小写）、`VersionPaths.AssetObject` / `ValidateAssetHash`、`DownloadKind.AssetObject`、`AssetDownloadPlanBuilder`（按哈希去重、`assets/objects/{前两位}/{hash}` 相对路径与 `https://resources.download.minecraft.net/{前两位}/{hash}` 地址）与 `LegacyAssetCopy` / `AssetLayoutPlanner`（`virtual` → `assets/virtual/{id}/{资源名}`，`map_to_resources` → `resources/{资源名}`）。
- 应用层：`VersionInstallService` 将资源索引单独校验并解析，把去重后的资源对象与原工作项一并并发下载，进度与文件 / 字节统计包含资源索引与资源对象，下载完成后对旧版索引调用 `LegacyAssetMapper`（目标已存在且 SHA-1 一致则跳过，否则经 `.part` 原子复制；自动创建父目录）。`MainViewModel` 安装格式错误提示调整为“版本数据格式错误”，其余进度、取消与统计逻辑不变。
- 验证结果：
  - `dotnet build UFookLauncher.slnx -c Release`：成功，0 警告 0 错误。
  - `dotnet test UFookLauncher.slnx -c Release --no-build`：525 项全部通过（本阶段新增 73 项）。
  - `dotnet format UFookLauncher.slnx --verify-no-changes --no-restore`：通过。
  - 启动冒烟：Release 构建应用运行 10 秒无错误输出，退出后无残留进程。
  - 真实资源索引探测（Mojang 官方版本与资源索引）：
    - 1.21.4（`19`）：4041 个资源名 / 4041 个唯一对象，合计 425,726,680 字节，无旧版标志。
    - 26.4.1（`36`）：5404 个资源名 / 5404 个唯一对象，合计 485,393,412 字节，无旧版标志。
    - 1.8.9（`1.8`）：734 个资源名 / 722 个唯一对象，合计 114,708,537 字节，无旧版标志。
    - 1.6.4（`legacy`）：1120 个资源名 / 596 个唯一对象，合计 111,220,701 字节，`virtual=true`，生成 1120 个 `assets/virtual/legacy/...` 副本计划（示例 `assets/virtual/legacy/READ_ME_I_AM_VERY_IMPORTANT.txt`）。
    - rd-132211（`pre-1.6`）：749 个资源名 / 468 个唯一对象，合计 46,146,024 字节，`map_to_resources=true`，生成 749 个 `resources/...` 副本计划（示例 `resources/READ_ME_I_AM_VERY_IMPORTANT`）。
  - 真实安装探测（rd-132211，临时游戏目录）：首次安装下载 480 个文件（12 个基础文件 + 468 个资源对象，48,707,421 字节，480 次请求，480 次进度回报），全部资源对象文件存在且大小正确，`resources/` 下 749 个映射副本齐全；第二次运行 0 次下载、480 个文件复用、0 次网络请求；破坏一个资源对象并删除其映射副本后第三次运行仅发起 1 次请求（该对象 URL），下载 1 个、复用 479 个，对象文件与映射副本均恢复；全程无 `.part` 残留。临时探测工程与下载目录已清理。
