# 栖岚匣 v20.0 架构设计

> 状态：架构草案（Draft），基于 v19.46.1 现状整理  
> 方向：D3 媒体流水线 + D1 系统治理，双引擎、单应用、单仓库  
> 原则：不推倒重写，采用渐进式改造；先立底座，再迁模块，最后收口 UI

---

## 1. 结论

v20.0 不再按“工具箱继续加卡片”的方式扩展，而是把现有能力收进一个旗舰级单应用：

- **一个 UI Shell**：工作台、媒体、系统、资源、工具箱、设置，共用一个主窗和任务中心。
- **两个核心引擎**：D3 媒体流水线、D1 系统治理。
- **一套核心服务**：模块注册、任务引擎、工程文件、权限门、审计、快照/回滚、组件运行时、更新服务。
- **一个发布通道**：单 exe、单安装包、签名、SHA256、SBOM、稳定版/测试版。

“大项目”的判断标准不是功能数量，而是：

1. 有稳定的核心数据模型和任务模型；
2. 模块之间有清晰边界，UI 不直接操作系统；
3. 关键动作可审计、可取消、可恢复、可回滚；
4. 有可重复的构建、测试、发布和文档体系；
5. 上游开源项目只做行为参考或可选单文件，不做“软件启动器”。

---

## 2. 现状与问题

### 2.1 当前规模

- 主程序 v19.46.1：约 4.34 MB，单 exe，WinForms，.NET Framework 4.x 编译。
- `Src` 下 200+ 个顶层 `.cs` 文件。
- 30+ 主工具、88 个离线工具页、5 个资源中枢页签、4 个组件中心条目。
- 主要体量集中在：
  - `MainForm.cs` 约 732 KB
  - `MainForm.Ui.cs` 约 292 KB
  - `Lang.cs` 约 202 KB
  - `UpdateForm.cs` 约 166 KB
  - `MainForm.ToolPages.cs` 约 161 KB
  - `MainForm.Steam.cs` 约 112 KB

### 2.2 结构性问题

1. **UI 与业务耦合**：大量页面直接调注册表、进程、文件系统、网络，改一个功能容易影响别的页面。
2. **任务模型不统一**：`TaskHub` 只做展示，不负责执行；各功能自己起线程、自己处理取消和失败。
3. **数据模型不统一**：配置用 txt/json，任务记录用 txt，媒体队列用 txt，缺少统一工程文件。
4. **系统动作缺少回滚**：清理、优化、启动项、服务等动作没有“计划 → 快照 → 执行 → 验证 → 回滚”的闭环。
5. **媒体链路是功能拼接**：下载、转录、字幕、剪切、压缩各自成页，没有统一的工程、队列和产物管理。
6. **组件中心是聚合器**：下载上游 exe 再启动，长期看会变成“软件启动器”，不是旗舰项目。
7. **构建仍是平铺编译**：`build.ps1` 只编译 `Src\*.cs`，不支持子目录；模块化前必须先改构建。

### 2.3 不能做什么

- 不能直接把 200+ 文件一次性重排到新目录；编译和回归风险不可控。
- 不能把 WinForms 换成 Electron/.NET 8 自包含；体积和兼容性会失控。
- 不能把所有上游项目都做成“内置原版程序”；这会重新变成聚合器。
- 不能默认全局管理员运行；D1 必须按动作提权。

---

## 3. 目标与非目标

### 3.1 v20.0 目标

- 一个主窗承载两条产品线，不再出现两套导航、两套设置。
- D3 跑通一条完整媒体流水线：导入 → 探测 → 转录 → 字幕 → 剪切 → 压缩 → 导出。
- D1 跑通一条完整治理闭环：探测 → 变更计划 → 快照 → 执行 → 验证 → 审计 → 回滚。
- 现有工具逐步收进模块，保留旧页面作为过渡宿主，不中断现有用户。
- 主 exe 目标 ≤ 8 MB；完整安装包 ≤ 40 MB；单个可选组件 ≤ 25 MB。
- Windows 10 1809+ / Windows 11，100% / 125% / 150% DPI，黑色琉璃 / 白色琉璃两套主题。

### 3.2 v20.0 非目标

- 不做驱动级硬件监控、防火墙、杀毒、系统镜像备份。
- 不做第三方插件市场、不加载第三方 DLL。
- 不做 500 项“一键优化”；D1 第一版只做低风险、可回滚的四类动作。
- 不做云服务、账号体系、在线同步；保持本地优先。
- 不做跨平台；v20.0 仍是 Windows 桌面应用。

---

## 4. 总体架构

```text
┌──────────────────────────────────────────────────────────────┐
│ UI Shell（WinForms）                                          │
│ 工作台 │ 媒体 │ 系统 │ 资源 │ 工具箱 │ 设置                   │
│ 全局任务中心 │ 对话框 │ 设计系统 │ 旧页面宿主                 │
└───────────────────────────┬──────────────────────────────────┘
                            │ ModuleContext / Services
┌───────────────────────────▼──────────────────────────────────┐
│ Core Services                                                │
│ ModuleRegistry │ JobEngine │ ProjectStore │ PolicyGate       │
│ AuditTrail │ SnapshotService │ UpdateService │ Runtime        │
│ Diagnostics │ CrashRecovery │ PermissionGate                  │
└───────────────┬──────────────────────────────┬───────────────┘
                │                              │
┌───────────────▼──────────────┐  ┌────────────▼───────────────┐
│ D3 Media Engine              │  │ D1 System Engine           │
│ Ingest / Probe               │  │ Probe / ChangePlan         │
│ Transcribe / Subtitle        │  │ Snapshot / Execute         │
│ Cut / Transcode / Export     │  │ Verify / Rollback / Audit  │
└───────────────┬──────────────┘  └────────────┬───────────────┘
                │                              │
┌───────────────▼──────────────┐  ┌────────────▼───────────────┐
│ Adapters                     │  │ OS Providers               │
│ FFmpeg / Whisper / qpdf      │  │ Registry / Service / Task  │
│ GitHub / HTTP / Clipboard    │  │ Startup / Privacy / Update │
└──────────────────────────────┘  └────────────────────────────┘
```

调用规则：

1. UI 只能调 Core Services 和 Engine 的公开接口，不能直接调注册表、WMI、`Process.Start`、PowerShell。
2. Engine 不能引用 `MainForm`，不能弹窗；需要提示时通过 `DialogService` 或返回 `Result`。
3. Adapter 只做外部程序/协议适配，不承载业务规则。
4. 模块之间不直接访问对方的私有文件；共享数据走 `ProjectStore` / `JobEngine`。
5. 旧代码通过 `LegacyPageHost` 过渡，逐步替换，不一次性删除。

---

## 5. Core Services

### 5.1 ModuleRegistry

- 模块在编译期注册，不加载第三方 DLL。
- 每个模块有稳定 ID、名称、顺序、依赖、权限声明。
- 支持 feature flag 和策略禁用：沿用 `Policy.Disabled`，扩展为 `module.id` 级别。
- 启动时只初始化启用的模块；模块初始化失败不阻塞主窗，转入“降级模式”。

建议 ID：

```text
core.shell
core.runtime
engine.media
engine.system
module.data
module.desktop
module.steam
module.hub
module.mobile
module.ai
module.beginner
legacy.tools
```

### 5.2 JobEngine

替代“TaskHub 只展示、各功能自己起线程”的现状。

- 任务状态：`Queued → Running → Cancelling → Cancelled / Failed / Succeeded`
- 每个任务有：`Id`、`ModuleId`、`Type`、`Title`、`Risk`、`Progress`、`CorrelationId`。
- 支持：取消、重试、断点续跑、产物列表、失败原因、日志关联。
- 进度仍写入 `TaskHub`，保持控制中心兼容；`TaskHub` 退化为 `JobEngine` 的展示适配器。
- 崩溃恢复：启动时把上次 `Running` 的任务标记为“中断”，不自动重跑高风险任务。

### 5.3 ProjectStore

统一工程文件，不再用多个 txt 拼状态。

- 媒体工程：`.pmproj`，JSON，带 `schema` 版本。
- 系统变更计划：`.pmplan`，JSON，带 `schema` 版本。
- 写入方式：临时文件 → 刷盘 → 原子替换 → 保留 `.bak`。
- 读取失败时回退 `.bak`，并在 UI 显示“已恢复上一份工程”。

### 5.4 PolicyGate

在现有 `Policy` 基础上扩展：

- 禁用在线更新、禁用诊断导出、强制详细日志。
- 按模块禁用：`engine.system`、`module.ai` 等。
- 按能力禁用：网络、管理员、USB 写入。
- 只收紧不放宽；机器级策略覆盖用户级策略。

### 5.5 AuditTrail

现有 `Audit` 继续保留人类可读日志，新增结构化审计：

- `audit.jsonl`：时间、用户、模块、动作、目标、结果、计划 ID、快照 ID。
- 敏感动作必须写审计：系统变更、提权、USB 写入、删除、覆盖、上传。
- 日志轮转与脱敏；不记录密码、令牌、完整路径中的用户隐私片段。

### 5.6 SnapshotService

D1 的核心。快照不是系统镜像，而是“本次变更涉及的最小状态”：

- 注册表指定键的导出；
- 服务启动类型/状态；
- 启动项、计划任务 XML；
- 隐私/更新相关设置；
- 变更前文件备份（仅限被修改的配置文件）。

快照目录：`%LOCALAPPDATA%\PerchMist\Snapshots\<plan-id>\`。  
每个快照带 `manifest.json`、校验和、创建时间、回滚命令白名单。

### 5.7 PermissionGate / ElevationBroker

能力枚举：

```text
ReadUserFiles
WriteUserFiles
Network
ExternalProcess
RegistryUser
RegistryMachine
ServiceControl
TaskScheduler
UsbWrite
```

规则：

- 默认标准权限运行。
- 机器级动作只允许通过 `ElevationBroker` 启动一个受控助手进程，携带 `plan-id`，不执行任意命令行。
- 每次提权必须说明“为什么、改什么、如何回滚”，用户确认后执行。
- 高风险动作（USB 写入、服务禁用、注册表机器级写入）需要二次确认。

### 5.8 Runtime / ComponentRuntime

把现有 `EnhanceRuntime` 扩展为统一组件运行时：

- `components.json` 清单：ID、版本、URL、SHA256、大小、许可证、入口、参数、能力。
- 下载后校验 SHA256；不自动执行；不加载 DLL；只调用白名单 exe。
- 组件目录：`%LOCALAPPDATA%\PerchMist\Components`。
- 组件失败不影响主程序；缺组件时给明确安装提示。
- 首批组件：FFmpeg、Whisper CLI、qpdf；均为可选，不随主包分发。

### 5.9 UpdateService

- `update.json` 升级到 schema 2：`channel`、`version`、`minVersion`、`size`、`sha256`、`signature`、`url`、`notes`、`rollback`。
- 稳定版 / 测试版双通道；测试版不默认开启。
- 下载后校验 SHA256 + Authenticode；保留上一版 exe；退出后两阶段替换。
- 失败自动回滚；不引入常驻更新服务。
- 继续支持离线更新包和手动检查。

### 5.10 Diagnostics / CrashRecovery

- 现有 `Diag` 继续写本地日志；新增 crash 指纹和“上次异常退出”标记。
- 崩溃报告默认不上传；用户手动导出诊断包。
- 任务中断后给出“继续/丢弃/查看日志”三个选项。
- 高风险任务执行前写 `intent` 记录，异常退出后可判断是否需要回滚。

---

## 6. D3 媒体引擎

### 6.1 目标

把“下载、转录、字幕、剪切、压缩”从五个独立页面变成一个媒体工程流水线。

### 6.2 数据模型

`MediaProject` 主要字段：

```text
schema
id
name
createdAt
updatedAt
sources[]        // 本地文件、下载任务、剪贴板
timeline[]       // 片段、入点/出点、字幕轨
settings         // 输出目录、命名规则、硬件编码、语言
outputs[]        // 产物、状态、校验和
```

### 6.3 流水线阶段

1. **Ingest**：导入本地文件/文件夹/下载任务；去重、探测媒体信息。
2. **Probe**：调用 FFmpeg/ffprobe 读取流、时长、帧率、编码、字幕轨。
3. **Transcribe**：调用 Whisper CLI，产出带时间码的文本；支持语言、模型、GPU/CPU。
4. **Subtitle**：SRT/ASS/VTT 编辑、偏移、帧率转换、编码转换、合并/拆分。
5. **Cut**：关键帧探测；优先 `-c copy` 无损剪切；非关键帧明确提示“边缘会重编码”。
6. **Transcode**：H.264/H.265/AV1、分辨率、码率、硬件编码；预设可保存。
7. **Export**：输出命名、目录、校验和、失败重试；保留原文件。

### 6.4 适配器

- `FfmpegAdapter`：统一封装 ffprobe/ffmpeg，输出 JSON 解析，超时和取消。
- `WhisperAdapter`：统一封装 whisper-cli，模型路径、语言、线程、输出格式。
- `QpdfAdapter`：PDF 页管理继续复用，不进入媒体核心。
- `DownloadAdapter`：下载任务只作为媒体来源，不再单独成为一条产品线。

### 6.5 验收基线

- 同一素材对比 FFmpeg CLI：时长、流数量、编码、分辨率、音频采样率一致。
- 无损剪切对比 LosslessCut：入点/出点、关键帧、输出可播放性。
- 字幕对比 Subtitle Edit：行数、时间码、编码、播放器加载结果。
- 转录对比 Whisper CLI：文本内容、时间码、语言识别；不要求 UI 像素一致。
- 4K/H.265、纯音频、多字幕轨、长文件名、中文路径、断点续跑。

---

## 7. D1 系统治理引擎

### 7.1 目标

不是“500 项一键优化”，而是“每次改动都有计划、有快照、有审计、能回滚”。

### 7.2 变更计划模型

`ChangePlan` 主要字段：

```text
schema
id
title
risk            // low / medium / high
requiresAdmin
providers[]     // startup / service / privacy / update
steps[]         // provider, action, target, before, after, verify
snapshotId
status          // draft / approved / applied / verified / rolledBack / failed
```

### 7.3 执行闭环

```text
Probe → Plan → Preview → Approve → Snapshot → Apply → Verify → Audit
                                                  └→ Rollback
```

- **Probe**：只读探测当前状态，不修改。
- **Plan**：生成变更计划，展示“改什么、为什么、风险、回滚方式”。
- **Preview**：dry-run，显示将写入的键/服务/任务。
- **Approve**：用户确认；高风险二次确认；机器级动作提权。
- **Snapshot**：保存最小状态。
- **Apply**：按 step 执行，每步单独记录结果。
- **Verify**：读回状态，确认生效。
- **Rollback**：任一步失败或用户撤销，按快照逆序恢复。

### 7.4 第一版 Provider

只做四类低风险、可回滚的动作：

1. **Startup**：启动项启用/禁用、启动文件夹快捷方式。
2. **Service**：服务启动类型调整（禁用前必须确认依赖）。
3. **Privacy**：遥测、广告 ID、活动历史等用户级开关。
4. **Update**：Windows Update 暂停/恢复、驱动更新策略（不碰 WSUS）。

暂不做：驱动安装/卸载、防火墙规则、计划任务删除、系统组件移除、注册表全局清理。

### 7.5 验收基线

- 在 Windows 10/11 虚拟机快照中执行，记录注册表/服务/启动项差异。
- 每个计划执行后能完整回滚，回滚后状态与执行前一致。
- 取消、断电、异常退出后，下次启动能识别未完成计划并提示回滚。
- 不默认管理员；提权助手只执行计划内白名单动作。
- 与 Winhance 同类动作对比“结果状态”，不复制其代码和 UI。

---

## 8. UI Shell

### 8.1 导航

一级导航建议：

```text
工作台
媒体
系统
资源
工具箱
设置
```

- **工作台**：最近任务、常用工具、系统状态、媒体工程。
- **媒体**：D3 工程列表、导入、队列、产物。
- **系统**：D1 探测、变更计划、快照、回滚、审计。
- **资源**：现有 Release/Radar/Link/Parse；组件中心降为“可选组件”入口。
- **工具箱**：现有 30+ 工具和 88 个离线工具，按模块分组，不再平铺。
- **设置**：主题、DPI、更新通道、权限、日志、诊断。

### 8.2 全局任务中心

- 右侧抽屉或底栏，显示所有 `JobEngine` 任务。
- 支持取消、重试、查看日志、打开产物。
- 高风险任务显示红色标记和“可回滚”标识。
- 关闭主窗时提示“仍有任务运行”，可选择最小化到托盘或取消。

### 8.3 旧页面过渡

- `LegacyPageHost` 承载尚未迁移的页面。
- 旧页面保留原行为，但外层加统一标题、返回、任务中心入口。
- 每迁移一个模块，旧入口改为跳转新页面；全部迁移后删除旧宿主。

---

## 9. 模块契约

### 9.1 基本接口

```csharp
internal interface IModule
{
    string Id { get; }
    string Name { get; }
    int Order { get; }
    void Init(ModuleContext ctx);
    void Shutdown();
}

internal interface IToolProvider
{
    IEnumerable<ToolDescriptor> Tools { get; }
}

internal interface IJobHandler
{
    string JobType { get; }
    JobResult Run(JobContext ctx);
}
```

### 9.2 模块声明

每个模块声明：

- `Id` / `Name` / `Order`
- 依赖模块
- 需要的权限
- 提供的工具/任务/页面
- 数据目录
- 是否可被策略禁用

### 9.3 边界规则

- 模块不得直接 `new MainForm()` 或访问 `MainForm` 字段。
- 模块不得直接写注册表；D1 通过 `ChangePlan`。
- 模块不得自己下载组件；统一走 `ComponentRuntime`。
- 模块不得自己写任务记录；统一走 `JobEngine`。
- 模块之间通过 `ModuleContext` 获取服务，不通过静态全局变量。

---

## 10. 数据与目录

```text
%LOCALAPPDATA%\PerchMist\
├─ config\
│  ├─ settings.json
│  ├─ policy.json
│  └─ hotkeys.json
├─ projects\
│  ├─ media\
│  └─ system\
├─ jobs\
│  ├─ jobs.jsonl
│  └─ artifacts\
├─ snapshots\
│  └─ <plan-id>\
├─ components\
│  ├─ ffmpeg\
│  ├─ whisper\
│  └─ qpdf\
├─ logs\
│  ├─ app.log
│  ├─ audit.jsonl
│  └─ crash\
└─ updates\
   ├─ download\
   └─ previous\
```

兼容策略：

- 继续读取现有 `配置.json`、`皮肤.txt`、`任务记录.txt`、`审计.log`。
- 首次启动 v20 时迁移到新目录，保留旧文件只读备份。
- 迁移失败时继续用旧配置，不阻塞启动。

---

## 11. 线程、取消与错误

- UI 线程只做界面；所有长任务在 `JobEngine` 工作线程运行。
- 每个任务有 `CancellationToken`；适配器必须支持超时和进程 kill。
- 进度更新节流，避免高频刷新 UI。
- 统一 `Result<T>`：`Ok`、`ErrorCode`、`Message`、`Detail`、`Retryable`。
- 用户提示只显示可行动信息；技术细节进日志。
- 失败不吞异常；`Diag.Swallow` 只用于非关键清理路径。

---

## 12. 兼容性、体积与性能预算

### 12.1 兼容性

- Windows 10 1809+、Windows 11 23H2+。
- .NET Framework 4.x，继续 WinForms；不迁移 .NET 8 自包含。
- 100% / 125% / 150% DPI；黑色琉璃 / 白色琉璃。
- 高对比度模式、键盘导航、屏幕阅读器基础支持。

### 12.2 体积

- 主 exe ≤ 8 MB。
- 完整安装包 ≤ 40 MB（不含可选组件）。
- 单个可选组件 ≤ 25 MB；组件按需下载。
- 不新增 Python/Java/Node 运行时；不加载第三方 DLL。
- CI 增加体积检查，超过预算直接失败。

### 12.3 性能

- 冷启动不慢于 v19.46.1 的 120%。
- 空闲内存不高于 v19.46.1 的 130%。
- 主窗切换页面不掉帧；长任务不阻塞 UI。
- 任务中心 100 条记录内滚动流畅。

---

## 13. 构建、发布与更新

### 13.1 构建

- `build.ps1` 改为递归编译 `Src\**\*.cs`，支持子目录。
- 保持 `csc /target:winexe /optimize+` 单 exe 输出。
- 资源嵌入保持现状：图标、启动图、WebView2 程序集。
- 增加 `-NoSign` / `-NoPack` / `-Channel beta` 参数。
- 构建后自动跑冒烟测试和体积检查。

### 13.2 CI

GitHub Actions（windows-latest）：

1. 编译 `-NoSign -NoPack`。
2. 运行测试脚本。
3. 检查 exe 体积、版本一致性、文件编码。
4. Release 时签名、打包、生成 SBOM、SHA256SUMS。
5. 上传 Release 资产和 `update.json`。

### 13.3 发布

- 版本号：`20.0.0` 起步；模块小版本不单独发仓库。
- 资产：`MiniToolbox.exe`、`MiniToolbox_v20.0.0.7z`、`ToolSite.zip`、`update.json`、`sbom.cdx.json`、`SHA256SUMS.txt`。
- 稳定版与测试版分开清单；测试版需手动开启。
- 发布说明必须写：新增、变更、修复、已知问题、回滚方式。

### 13.4 更新

- 校验 SHA256 + Authenticode。
- 保留上一版 exe；两阶段替换；失败回滚。
- 不常驻、不后台下载、不静默安装。
- 更新失败给出离线包下载入口。

---

## 14. 测试策略

### 14.1 单元/契约测试

- `ModuleRegistry`：模块注册、依赖、禁用、降级。
- `JobEngine`：状态机、取消、重试、崩溃恢复。
- `ProjectStore`：原子写、`.bak` 回退、schema 兼容。
- `PermissionGate`：能力拒绝、提权计划白名单。
- `UpdateService`：哈希、签名、回滚。

### 14.2 媒体黄金用例

准备小样本：

- H.264 1080p + AAC；
- H.265 4K + 多字幕轨；
- 纯音频 FLAC；
- 中文长路径；
- 损坏/截断文件。

对比：ffprobe JSON、输出时长、流数量、字幕时间码、SHA256。

### 14.3 系统回滚用例

Windows 10/11 虚拟机：

- 启动项启用/禁用 → 回滚；
- 服务启动类型修改 → 回滚；
- 隐私开关修改 → 回滚；
- 更新暂停/恢复 → 回滚；
- 执行中取消、断电、异常退出 → 下次启动识别未完成计划。

### 14.4 UI 回归

- 100/125/150% DPI 截图对比。
- 黑色/白色琉璃主题。
- 主窗、任务中心、媒体工程页、系统计划页、设置页。
- 键盘操作、焦点顺序、错误提示。

### 14.5 发布前检查

- 版本一致性：`UiKit.VER` / `AssemblyFileVersion` / `update.json`。
- 签名 Valid；SHA256 一致。
- 体积预算。
- 更新链：旧版 → 新版 → 回滚。
- SBOM 和第三方许可声明。

---

## 15. 许可与合规

- 主仓库保持 MIT。
- MIT/BSD/Apache 代码可引用，保留版权和许可声明。
- GPL/AGPL 上游只做行为参考或独立 exe 调用，不复制代码进主程序。
- PolyForm 等限制性许可不 fork、不改名再分发。
- 可选组件单独列出许可证，用户下载前可见。
- 发布包附 `THIRD-PARTY-NOTICES.md`、`sbom.cdx.json`。

---

## 16. 路线图

### Phase 0：底座（1–2 周）

- 写架构文档、模块映射、验收清单。
- `build.ps1` 支持递归编译。
- 新增 `ModuleRegistry`、`JobEngine`、`ProjectStore` 骨架。
- `TaskHub` 适配 `JobEngine`，旧功能不改行为。
- 冒烟测试脚本、体积检查。

### Phase 1：D3 MVP（4–6 周）

- 媒体工程 `.pmproj`。
- 导入/探测/转录/字幕/无损剪切/压缩导出。
- 全局任务中心。
- FFmpeg/Whisper 适配器。
- 5 个黄金用例通过。

### Phase 2：D1 MVP（4–6 周）

- 系统探测、变更计划 `.pmplan`。
- 启动项/服务/隐私/更新四类 Provider。
- 快照、执行、验证、回滚、审计。
- 提权助手和权限门。
- Win10/11 虚拟机回滚测试。

### Phase 3：旗舰化（6–8 周）

- 主窗 Shell 重构，旧页面迁入 `LegacyPageHost`。
- 现有工具按模块迁移。
- 稳定版/测试版更新通道。
- 官网、文档、CI、崩溃恢复、性能优化。
- v20.0.0 发布。

### Phase 4：持续扩展

- 数据工具、桌面工具、Steam、移动桥接逐步模块化。
- 评估 SQLite、全文索引、更多系统 Provider。
- 社区贡献流程、Issue/PR 模板、路线图投票。

---

## 17. 风险与对策

| 风险 | 影响 | 对策 |
|---|---|---|
| 大重构导致现有功能回归 | 高 | Strangler 模式，旧页面保留；一次只迁一个模块；每步可回退 |
| D1 系统动作损坏机器 | 高 | 虚拟机测试、dry-run、最小快照、白名单、二次确认、回滚 |
| 提权助手被滥用 | 高 | 只接受 plan-id + 白名单动作；不执行任意命令；审计 |
| 媒体组件许可/体积失控 | 中 | 可选组件、外部 exe、SHA256、许可证清单、体积预算 |
| UI 继续膨胀 | 中 | 统一 Shell、页面宿主、设计系统、禁止新开独立窗口 |
| 更新失败 | 中 | 双阶段替换、上一版备份、哈希/签名校验、离线包 |
| 范围蔓延 | 高 | 一个核心一期；非目标明确；需求进路线图再排期 |

---

## 18. 待定决策

1. 仓库/品牌是否从 `MiniToolbox` 迁移到 `PerchMist` 新仓库，还是保留现有仓库做 v20。
2. 数据层 v20.0 继续 JSON/JSONL，还是引入嵌入式 SQLite；建议先用 JSON，Phase 3 再评估。
3. 组件中心是否保留为“可选组件”二级入口；建议保留，但不再作为主产品线。
4. 旧 88 个离线工具页是否全部迁入模块，还是保留 `ToolsSite` 作为独立工具站；建议先保留，逐步收编。
5. 测试版通道是否首发；建议 Phase 3 再开。
6. 是否支持 Windows 10 1809 以下；建议不支持，明确最低版本。

---

## 19. 验收标准

v20.0 架构落地的最低标准：

- [ ] `build.ps1` 能递归编译子目录，输出单 exe。
- [ ] 所有新模块通过 `ModuleRegistry` 注册，UI 不直接操作系统。
- [ ] `JobEngine` 支持取消、重试、崩溃恢复；任务中心可见。
- [ ] `.pmproj` / `.pmplan` 原子写入和 `.bak` 回退通过测试。
- [ ] D3 至少 5 个媒体黄金用例与上游输出一致。
- [ ] D1 四类 Provider 在 Win10/11 虚拟机完成执行 + 回滚。
- [ ] 提权助手只执行白名单计划，审计完整。
- [ ] 主 exe ≤ 8 MB，安装包 ≤ 40 MB，无新增运行时。
- [ ] 更新链旧版 → 新版 → 回滚通过。
- [ ] 签名、SHA256、SBOM、第三方许可声明齐全。
- [ ] 官网/README/CHANGELOG/架构文档同步。

---

## 20. 一句话总结

v20.0 的核心不是“再加多少工具”，而是把栖岚匣变成一个 **有任务模型、有工程文件、有权限与回滚、有双引擎的 Windows 本地工作台**。D3 负责媒体生产，D1 负责系统治理，其他工具作为模块逐步收编；所有上游开源项目只作为行为参考或可选单文件，不再把主程序做成软件启动器。
