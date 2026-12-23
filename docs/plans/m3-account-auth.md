# M3 账户认证 · 开发计划

| 项目 | 内容 |
| --- | --- |
| 状态 | 已完成（2026-12-23） |
| 对应路线图 | M3 账户认证（见 [ARCHITECTURE.md](../ARCHITECTURE.md#后续模块规划)） |
| 涉及工程 | `UFookLauncher.Core`、`UFookLauncher`、`UFookLauncher.Tests` |
| 前置依赖 | M1 版本清单、M2 下载与校验已完成 |
| 建议分支 | `feat/account-auth` |

## 1. 背景与目标

M2 已能在游戏目录准备版本文件，但启动器尚无法识别玩家身份：M5 启动游戏需要账户名与 UUID，
在线服务器加入与皮肤加载还需要 Minecraft 访问令牌。本计划对应路线图“M3 账户认证”：
提供离线账户与 Microsoft 账户登录，持久化当前账户，并对令牌做最小权限的安全存储。

目标：

1. 核心层提供账户模型、离线用户名校验与 Java 兼容的离线 UUID 派生、会话 JSON 协议、
   Microsoft 设备码登录编排（请求设备码、轮询令牌、刷新令牌、Xbox Live → XSTS →
   Minecraft 登录 → 获取档案），全部可脱离真实网络与文件系统测试。
2. 应用层提供本地账户存储（原子写入、Unix 仅本人可读）与 Microsoft 认证 HTTP 传输实现；
   主窗口显示当前账户，支持离线登录、微软登录（展示验证网址与用户码、可取消）与退出账户，
   启动时自动恢复上次登录账户。
3. 任何网络、超时、OAuth 拒绝、响应格式、存储读写错误均给出明确中文提示，应用不崩溃且可重试。

## 2. 范围

### 2.1 包含

- 账户模型：`AccountKind`（Offline / Microsoft）、`PlayerProfile`（规范化 dashed 小写 UUID 与名称）、
  `AccountSession`（类型、档案、可选的 Microsoft 刷新令牌与 Minecraft 访问令牌及其过期时间）。
- 离线账户：用户名规则校验（3–16 位 ASCII 字母、数字或下划线）、离线 UUID 派生
  （与 Java `UUID.nameUUIDFromBytes("OfflinePlayer:" + name)` 一致：UTF-8 + MD5，
  设置版本 3 与 RFC 4122 变体位）。
- 会话持久化协议：带版本号的 JSON（`AccountSessionJson`），严格字段校验与源生成序列化。
- 账户存储抽象 `IAccountStore` 与应用层 `JsonAccountStore`：
  - 默认路径 `<ApplicationData>/UFookLauncher/account.json`；
  - 先写 `*.tmp` 再原子替换；Unix 上权限设为 `0600`；Windows 依赖用户配置目录 ACL；
  - 文件缺失或内容损坏时视为未登录（返回 `null`），不阻塞启动。
- Microsoft 认证：
  - `MicrosoftAuthOptions`（客户端 ID、默认 scope `XboxLive.signin offline_access`）；
  - `MicrosoftAuthEndpoints`（消费者租户设备码 / 令牌端点、Xbox Live、XSTS、Minecraft 登录与档案）；
  - `IMicrosoftAuthTransport`（按语义拆分的 7 个传输步骤）与 `MicrosoftAuthFlow`（轮询与后处理编排）；
  - `HttpMicrosoftAuthTransport`：表单 / JSON 请求构造、严格响应校验、OAuth 错误码与 XSTS `XErr` 映射；
  - 刷新流程：使用已保存的刷新令牌重新获取令牌并重走 Xbox Live → XSTS → Minecraft 登录 → 档案。
- 应用组合根：读取环境变量 `UFOOKLAUNCHER_MS_CLIENT_ID` 作为 Microsoft 登录客户端 ID；
  未配置时禁用配置来源并在界面给出明确提示；新增独立约 30 秒超时的认证 `HttpClient`。
- 主界面账户区域：当前账户信息、离线用户名输入与登录、微软登录与取消、设备码提示、退出账户；
  启动时加载已保存账户。
- 对应单元测试与 README / ARCHITECTURE / CHANGELOG 同步。

### 2.2 不包含（非目标）

- 不内置 Microsoft OAuth 客户端 ID，也不实现浏览器回调或内嵌 WebView 登录：采用设备码流程，
  客户端 ID 由运行环境提供；未配置时界面明确提示而不是崩溃。
- 不实现令牌自动续期调度与启动前刷新，属于 M5 调用 `MicrosoftAuthFlow.RefreshAsync` 的职责。
- 不做游戏启动、令牌注入、玩家皮肤 / 披风展示或头像获取。
- 不做多账户管理与账户切换列表：同一时间仅保存一个当前账户，重新登录即覆盖。
- 不做操作系统凭据库（DPAPI / Keychain / libsecret）集成：当前以用户目录 ACL 与 `0600`
  作为基础保护，后续可替换 `IAccountStore` 实现。
- 不做正版授权校验（entitlements）、Xbox 档案或家长控制完整错误映射（仅映射常见 `XErr`）。
- 不修改游戏目录设置与下载逻辑。

## 3. 现状基线

| 位置 | 现状 |
| --- | --- |
| `src/UFookLauncher.Core` | 版本清单与详情解析、规则求值、下载计划、SHA-1、路径推导；无账户相关类型，不访问网络与文件 |
| `src/UFookLauncher` | 版本清单加载、版本下载校验与进度取消；`App.axaml.cs` 管理清单 / 下载两个 `HttpClient`；主窗口无账户区域 |
| `tests/UFookLauncher.Tests` | 117 项通过，覆盖解析器、规则、下载服务、SHA-1、视图模型与 HTTP 数据源；使用伪处理器与临时目录 |
| 构建与规范 | CPM、`Directory.Build.props`、`.editorconfig`；CI 在 ubuntu 与 windows 执行 restore → build → test |

## 4. 总体方案

```text
离线登录
OfflineUsername ─▶ OfflineAccount.CreateProfile（校验 + 离线 UUID）
                        │
                        ▼
                 AccountSession.Offline ─▶ JsonAccountStore（account.json）─▶ CurrentAccount / 界面

Microsoft 登录（设备码）
MainViewModel ─▶ MicrosoftAuthFlow.SignInAsync(challenge 回调)
      1. transport.RequestDeviceCodeAsync ─▶ 设备码、用户码、验证网址、间隔、有效期
      2. onChallenge 更新界面提示（用户码 / 网址 / 消息）
      3. 轮询 transport.PollTokenAsync：Pending 等待；SlowDown 间隔 +5s；Success 拿到 MS 令牌
      4. transport.AuthenticateXboxLiveAsync（RpsTicket = "d=" + MS access_token）
      5. transport.AuthorizeXboxXstsAsync（RelyingParty = rp://api.minecraftservices.com/）
      6. transport.LoginMinecraftAsync（identityToken = "XBL3.0 x=<uhs>;<xsts>"）
      7. transport.GetMinecraftProfileAsync（Bearer Minecraft 访问令牌）
                        │
                        ▼
                 AccountSession.Microsoft（档案、刷新令牌、Minecraft 令牌与过期时间）
                        │
                        ▼
                 JsonAccountStore ─▶ CurrentAccount / 界面

刷新令牌
AccountSession.Microsoft.RefreshToken ─▶ flow.RefreshAsync
      ─▶ transport.RefreshTokenAsync ─▶ 第 4–7 步（Xbox Live / XSTS / Minecraft 登录 / 档案）
      ─▶ 更新后的 AccountSession（未返回新刷新令牌时沿用旧值）
```

## 5. 核心层设计（`UFookLauncher.Core.Accounts`）

| 类型 | 职责 |
| --- | --- |
| `AccountKind` | 枚举 `Offline`、`Microsoft` |
| `PlayerProfile` | `Id`（规范化 dashed 小写 UUID）与 `Name`（非空） |
| `OfflineAccount` | `IsValidUsername`、`ComputeOfflineUuid`、`CreateProfile`（校验并派生 UUID） |
| `AccountSession` | 会话记录：`Kind`、`Profile`、`RefreshToken`、`MinecraftAccessToken`、`MinecraftAccessTokenExpiresAt` |
| `AccountSessionJson` | 带版本号 JSON 的 `Serialize` / `Parse`，严格校验与源生成上下文 |
| `IAccountStore` | 加载 / 保存 / 清除当前会话 |
| `MicrosoftAuthOptions` | 客户端 ID（必填非空）、`Scope`（默认 `XboxLive.signin offline_access`） |
| `MicrosoftAuthEndpoints` | 各步骤端点地址与固定量（沙盒 `RETAIL`、Minecraft 依赖方） |
| `DeviceCodeChallenge` | 设备码挑战：`DeviceCode`、`UserCode`、`VerificationUri`、`ExpiresIn`、`Interval`、`Message`；`ToString` 不输出设备码 |
| `MicrosoftTokenPollResult` / `MicrosoftTokenPollStatus` | 令牌端点单次轮询结果：`Success` / `Pending` / `SlowDown` 及令牌 |
| `XboxLiveToken`、`XboxXstsToken`、`MinecraftAccessToken` | 各步骤令牌模型（`Token` / `UserHash` / `ExpiresAt`） |
| `MicrosoftAuthException` | 携带 OAuth 错误码或 `XErr` 的认证失败异常 |
| `IMicrosoftAuthTransport` | 7 个语义化传输方法（请求设备码、轮询令牌、刷新令牌、XBL、XSTS、MC 登录、档案） |
| `MicrosoftAuthFlow` | 登录 / 刷新编排与设备码轮询（可注入延迟函数便于测试） |

关键规则：

- 离线用户名必须为 3–16 位 ASCII 字母、数字或下划线，否则不生成 UUID。
- 离线 UUID 测试向量：`Steve` → `5627dd98-e6be-3c21-b8a8-e92344183641`；
  `Notch` → `b50ad385-829d-3141-a216-7e7d7539ba7f`。
- `AccountSession` 不变量：离线会话不得携带令牌；Microsoft 会话必须携带非空刷新令牌；
  Minecraft 访问令牌与过期时间必须同时存在或同时缺失。
- 会话 JSON 采用 `{ "version": 1, "kind": "offline|microsoft", "profile": { "id", "name" },
  "refreshToken", "minecraftAccessToken", "minecraftAccessTokenExpiresAt" }`；
  未知版本、未知类型、缺失字段、非法 UUID / 时间、违反不变量均抛出 `FormatException`。
- 轮询规则：结果 `Pending` 按当前间隔等待后重试；`SlowDown` 将间隔增加 5 秒后重试；
  `Success` 进入后处理；`expired_token`、`authorization_declined` 等错误由传输层抛出
  `MicrosoftAuthException`。
- 传输接口在核心层抽象、HTTP 实现位于应用层，与 M1 / M2 的 `IVersionManifestSource` /
  `IVersionInstaller` 保持一致；核心层仍不访问网络与文件系统。
- 令牌仅保存在 `DeviceCodeChallenge.DeviceCode` 与 `AccountSession` 中，不写入日志、不展示在界面，
  `DeviceCodeChallenge.ToString` 不输出设备码。

## 6. 应用层设计

### 6.1 `JsonAccountStore`（实现 `IAccountStore`）

- 默认路径：`Environment.SpecialFolder.ApplicationData` 下的 `UFookLauncher/account.json`。
- `LoadAsync`：文件不存在返回 `null`；读取后交 `AccountSessionJson.Parse`，`FormatException` 视为损坏并返回 `null`。
- `SaveAsync`：确保目录存在；写入 `account.json.tmp` 后 `File.Move(..., overwrite: true)` 原子替换；
  Unix 上设置 `UserRead | UserWrite`（`0600`）；失败时清理临时文件并继续抛出原异常。
- `ClearAsync`：存在则删除，文件已消失不视为错误。

### 6.2 `HttpMicrosoftAuthTransport`（实现 `IMicrosoftAuthTransport`）

- 构造注入 `HttpClient` 与可选 `TimeProvider`（默认系统时钟，用于计算 Minecraft 令牌过期时间）。
- 请求格式：

  | 步骤 | 请求 |
  | --- | --- |
  | 设备码 | `POST devicecode` 表单：`client_id`、`scope` |
  | 轮询令牌 | `POST token` 表单：`grant_type=urn:ietf:params:oauth:grant-type:device_code`、`client_id`、`device_code` |
  | 刷新令牌 | `POST token` 表单：`grant_type=refresh_token`、`client_id`、`refresh_token`、`scope` |
  | Xbox Live | `POST authenticate` JSON：`AuthMethod=RPS`、`SiteName=user.auth.xboxlive.com`、`RpsTicket="d=<MS access_token>"`、`RelyingParty=http://auth.xboxlive.com`、`TokenType=JWT` |
  | XSTS | `POST authorize` JSON：`SandboxId=RETAIL`、`UserTokens=[xblToken]`、`RelyingParty=rp://api.minecraftservices.com/`、`TokenType=JWT` |
  | Minecraft 登录 | `POST login_with_xbox` JSON：`identityToken="XBL3.0 x=<uhs>;<xsts>"` |
  | 档案 | `GET profile` `Authorization: Bearer <MC access_token>` |

- 令牌端点按响应体中的 `error` / `error_description` 区分：`authorization_pending` → `Pending`，
  `slow_down` → `SlowDown`，其他错误码抛出 `MicrosoftAuthException(code, description)`；
  刷新步骤不接受 `Pending` / `SlowDown`，一律视为错误。
- XSTS 非成功响应解析 `XErr`（含 `2148916233` 无 Xbox 账户、`2148916238` 未成年等常见码）并抛出
  `MicrosoftAuthException("XErr {code}", ...)`。
- 缺失字段、类型错误、非法 URL、无效 `expires_in`（≤0）或 `interval`（<0）抛出带字段路径的 `FormatException`；
  不可解析的非成功响应抛出带状态码的 `HttpRequestException`。

### 6.3 组合根与视图

- `App.axaml.cs` 新增约 30 秒超时的认证 `HttpClient`（带 `User-Agent`），退出时释放；
  创建 `JsonAccountStore.CreateDefault()`；
  仅当环境变量 `UFOOKLAUNCHER_MS_CLIENT_ID` 非空时创建 `MicrosoftAuthOptions`、
  `HttpMicrosoftAuthTransport` 与 `MicrosoftAuthFlow`，否则向视图模型传 `null`。
- `MainViewModel` 新增：
  - 状态：`OfflineUsername`、`CurrentAccount`、`AccountKindText`、`AccountDisplayName`、
    `AccountIdText`、`HasAccount`、`IsAuthenticating`、`IsMicrosoftSignInPending`、`MicrosoftSignInPrompt`。
  - 命令：`LoadAccountCommand`、`SignInOfflineCommand`、`SignInMicrosoftCommand`
    （含 `SignInMicrosoftCancelCommand`）、`SignOutCommand`。
  - 启动恢复：`MainWindow.OnOpened` 触发 `LoadAccountCommand`。
  - 错误映射：用户名不合法、未配置客户端 ID、超时、网络失败、`MicrosoftAuthException`
    （含错误码）、响应格式错误、存储写入失败、读取 / 退出存储失败，均有中文提示。
- `MainWindow.axaml` 左侧增加账户区域：当前账户（未登录 / 类型 / 名称 / UUID）、离线用户名输入与
  “离线登录”、 “微软登录”、“取消微软登录”、设备码提示文本、“退出账户”；认证进行中禁用相关按钮，
  下载与认证互不阻塞界面其余操作。

## 7. 分步实施

- [x] 步骤 1：核心层 `Accounts` 模型、离线 UUID、会话 JSON、存储接口与 Microsoft 认证流程
- [x] 步骤 2：应用层 `JsonAccountStore`、`HttpMicrosoftAuthTransport`、组合根接线与存储 / 传输测试
- [x] 步骤 3：`MainViewModel` 账户命令与状态、`MainWindow` 账户区域及视图模型测试
- [x] 步骤 4：格式 / 构建 / 测试校验、启动冒烟与 README / ARCHITECTURE / CHANGELOG 同步
- [x] 步骤 5：按逻辑提交并推送

## 8. 测试计划

| 测试 | 覆盖点 |
| --- | --- |
| `Accounts/OfflineAccountTests` | 合法与非法用户名（长度、空白、非 ASCII、连字符）、离线 UUID 测试向量与确定性、`CreateProfile` 非法输入抛异常 |
| `Accounts/AccountSessionJsonTests` | 离线 / Microsoft 会话往返、UUID 规范化、版本不符、类型不符、字段缺失、非法 UUID / 时间、离线携带令牌、Microsoft 缺少刷新令牌、令牌与过期时间不成对 |
| `Accounts/MicrosoftAuthFlowTests` | 设备码回调、`Pending` 等待与 `SlowDown` 间隔 +5 秒、成功后调用顺序与字段、刷新沿用旧刷新令牌、离线 / 缺少刷新令牌拒绝刷新、错误传播与取消 |
| `Services/JsonAccountStoreTests` | 缺失返回 `null`、保存后加载往返、覆盖保存、损坏 JSON 返回 `null`、清除、Unix `0600`、无残留临时文件 |
| `Services/HttpMicrosoftAuthTransportTests` | 各步骤请求地址 / 方法 / 请求体 / 认证头断言、成功响应解析与过期时间计算、`authorization_pending` / `slow_down` / 错误码映射、XSTS `XErr`、字段缺失格式错误、非成功状态码、档案 UUID 规范化 |
| `ViewModels/MainViewModelTests` | 启动加载账户、离线登录成功 / 非法用户名 / 存储失败、退出账户、未配置客户端 ID 提示、微软登录成功与失败映射、微软登录取消、认证中命令禁用 |

## 9. 风险与缓解

| 风险 | 缓解 |
| --- | --- |
| 未内置 OAuth 客户端 ID，真实微软登录无法开箱即用 | 客户端 ID 通过 `UFOOKLAUNCHER_MS_CLIENT_ID` 配置；未配置时界面明确提示；README 记录 Azure 应用注册要求（个人 Microsoft 账户、公共客户端、`XboxLive.signin offline_access`） |
| 真实端点协议无法在本地用真实账户验证 | 按公开 OAuth 2.0 设备码与 Xbox / Minecraft 认证流程实现；请求格式、错误码与响应解析由伪 HTTP 处理器逐项测试；真实账户联调作为人工后续验证项 |
| 令牌本地存储保护有限 | 仅保存刷新令牌与 Minecraft 访问令牌；Unix `0600`、原子写入；Windows 依赖用户目录 ACL；文档标注可替换为操作系统凭据库 |
| 设备码轮询时间较长或网络抖动 | 轮询间隔遵循服务端 `interval`，`slow_down` 自动退避；全程可取消；令牌端点错误与超时映射为中文提示 |
| 令牌泄露到界面或日志 | 界面只展示名称 / UUID / 类型；`DeviceCodeChallenge.ToString` 不包含设备码；异常消息不携带令牌 |
| 会话文件被手工修改或损坏 | JSON 严格校验并带版本号；损坏视为未登录；不覆盖原文件直到下一次成功保存 |
| 账户认证与版本下载并发操作 | 认证中禁用账户按钮；视图模型分别维护下载与认证状态并各自捕获异常 |

## 10. 验收标准

1. 给定合法离线用户名可登录并得到与 Java 一致的离线 UUID；非法用户名被拒绝并提示原因。
2. 配置 `UFOOKLAUNCHER_MS_CLIENT_ID` 并具备可用网络时，设备码登录可展示用户码与验证网址、
   支持取消，成功后保存并显示档案；刷新令牌流程可重新获得 Minecraft 访问令牌。
3. 会话文件保存 / 重启加载 / 退出清除行为正确；Unix 上文件权限为 `0600`；损坏文件不会导致崩溃。
4. 上述测试全部通过，Release 构建 0 警告，`dotnet format --verify-no-changes` 通过，应用启动冒烟无异常。
5. README、ARCHITECTURE、CHANGELOG 与 M3 计划状态同步，提交记录按核心 / 应用与界面 / 文档拆分。

## 11. 实施结果

- 核心层：新增 `Accounts/` 账户模型、离线 UUID、版本化会话 JSON、Microsoft 设备码流程编排与传输抽象；测试覆盖用户名规则、离线 UUID 测试向量、会话往返与非法输入、轮询退避、刷新令牌沿用 / 轮换与异常响应。
- 应用层与界面：`JsonAccountStore` 原子写入、Unix `0600` 与损坏文件容错；`HttpMicrosoftAuthTransport` 各步骤请求断言与 OAuth / `XErr` 错误映射；组合根新增 30 秒认证 `HttpClient` 与 `UFOOKLAUNCHER_MS_CLIENT_ID` 配置；主窗口账户区域、设备码提示与取消、退出账户及启动恢复。
- 验证：Release 构建 0 警告；`dotnet test UFookLauncher.slnx -c Release` 共 214 项全部通过；`dotnet format --verify-no-changes` 通过；应用启动冒烟 10 秒无异常、未写入账户文件。
- 未验证项：仓库不内置 OAuth 客户端 ID 与真实 Microsoft 账户，真实设备码登录与刷新仅通过伪 HTTP 处理器与伪传输测试，未对微软端点做真实联调；操作系统凭据库集成与多账户切换为后续可选增强。
