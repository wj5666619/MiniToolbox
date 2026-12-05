# 栖岚匣 v20.0 模块拆分与迁移映射

> 配套文档：`docs/ARCHITECTURE-v20.md`  
> 目的：把现有 200+ 个顶层 `.cs` 文件映射到 v20 的模块边界，给出迁移顺序，避免一次性大搬迁导致编译和回归失控。

---

## 1. 拆分原则

1. **先逻辑分模块，后物理搬文件**：Phase 0 只加 `ModuleRegistry` 和模块描述，不移动现有文件。
2. **先改构建，再搬目录**：`build.ps1` 必须先支持 `Src\**\*.cs` 递归编译，否则子目录文件不会被编译。
3. **保持命名空间不变**：v20.0 继续使用 `ShutdownTool`，避免全量改名；命名空间拆分放到 Phase 3 之后。
4. **一次只迁一个模块**：旧页面保留在 `LegacyPageHost`，新模块通过 facade 接管入口。
5. **不加载第三方 DLL**：模块是编译期注册，不做运行时插件市场。
6. **D1/D3 优先**：媒体和系统两条产品线先拿资源，其余模块只做边界整理。

---

## 2. 目标目录

```text
Src\
├─ Core\
│  ├─ App\              // Program, 单实例, 命令行, 启动流程
│  ├─ Modules\          // ModuleRegistry, ModuleContext, 模块描述
│  ├─ Jobs\             // JobEngine, JobContext, JobResult
│  ├─ Projects\         // ProjectStore, 原子写, schema
│  ├─ Policy\           // PolicyGate, 权限
│  ├─ Audit\            // AuditTrail, 结构化审计
│  ├─ Snapshots\        // SnapshotService, Rollback
│  ├─ Runtime\          // ComponentRuntime, 组件清单
│  ├─ Updates\          // UpdateService, 通道
│  └─ Diagnostics\      // Diag, CrashRecovery
├─ Engines\
│  ├─ Media\            // D3 媒体引擎
│  └─ System\           // D1 系统引擎
├─ Modules\
│  ├─ Data\             // 文件/文档/PDF/备份/加密
│  ├─ Desktop\          // 窗口/壁纸/便签/提醒/剪贴板/宏
│  ├─ Steam\            // Steam 价值/成就/愿望单
│  ├─ Hub\              // Release/Radar/Link/Parse/组件
│  ├─ Mobile\           // ADB/手机投屏/局域网互传
│  ├─ Ai\               // 本地 AI/语音意图
│  └─ Beginner\         // 新手体检/首次引导/每日包
├─ Ui\
│  ├─ Shell\            // 主窗, 导航, 任务中心
│  ├─ Design\           // UiKit, 主题, DPI
│  └─ Pages\            // 新页面
├─ Adapters\
│  ├─ Ffmpeg\
│  ├─ Whisper\
│  ├─ Qpdf\
│  └─ GitHub\
└─ Legacy\
   └─ ToolsSite\        // 88 个离线工具页过渡宿主
```

> Phase 0 不实际创建全部目录，只创建 `Core` 骨架；物理搬迁按模块逐步进行。

---

## 3. 模块清单

| 模块 ID | 名称 | 职责 | 优先级 |
|---|---|---|---|
| `core.shell` | 主窗与导航 | 启动、主窗、导航、设置、对话框、旧页面宿主 | P0 |
| `core.runtime` | 组件运行时 | 可选组件清单、下载、校验、调用 | P0 |
| `engine.media` | D3 媒体流水线 | 导入、探测、转录、字幕、剪切、压缩、导出 | P0 |
| `engine.system` | D1 系统治理 | 探测、变更计划、快照、执行、验证、回滚、审计 | P0 |
| `module.data` | 数据工具 | 文件、文档、PDF、备份、加密、哈希、去重 | P1 |
| `module.desktop` | 桌面工具 | 窗口、壁纸、便签、提醒、剪贴板、宏、截图 | P1 |
| `module.steam` | Steam 工具 | 价值、成就、愿望单、价格 | P2 |
| `module.hub` | 资源中枢 | Release、Radar、Link、Parse、组件入口 | P2 |
| `module.mobile` | 移动桥接 | ADB、手机投屏、局域网互传 | P2 |
| `module.ai` | 本地 AI | 意图、语音、记忆、本地模型 | P2 |
| `module.beginner` | 新手引导 | 体检、首次引导、每日包 | P2 |
| `legacy.tools` | 旧工具站 | 88 个离线工具页过渡 | P3 |

---

## 4. 现有文件映射

> 说明：一个文件只归一个主模块；“备注”里写它当前承担的跨模块职责，迁移时再拆。

### 4.1 Core

| 现有文件 | 目标模块 | 阶段 | 备注 |
|---|---|---|---|
| `Program.cs` | `core.shell` | P0 | 启动、单实例、命令行、异常捕获 |
| `MainForm.cs` | `core.shell` | P0 | 主窗骨架；Phase 0 不拆分 |
| `MainForm.Ui.cs` | `core.shell` | P0 | UI 绘制、页面布局；后续拆到 `Ui/Shell` |
| `Lang.cs` | `core.shell` | P3 | 文案；后续按模块拆资源 |
| `Cfg.cs`、`Config.cs`、`ChainCfg.cs` | `core.shell` | P0 | 配置迁移到 `settings.json` |
| `Policy.cs` | `core.shell` | P0 | 扩展为 `PolicyGate`，支持模块级禁用 |
| `Audit.cs` | `core.shell` | P0 | 扩展为 `AuditTrail`，保留旧日志 |
| `Diag.cs` | `core.shell` | P0 | 日志、诊断包 |
| `TaskCfg.cs`、`TaskHub.cs` | `core.shell` | P0 | `TaskHub` 退化为 `JobEngine` 展示适配器 |
| `UiKit.cs`、`Ui2.cs`、`UiType.cs`、`DesignTokens.cs`、`ThemeProfile.cs`、`DarkControls.cs`、`DarkMenuRenderer.cs`、`DarkScrollBar.cs`、`RoundCheck.cs`、`RoundRadio.cs`、`NumSpin.cs`、`HdrPanel.cs`、`BgPanel.cs` | `core.shell` | P3 | 设计系统；Phase 0 不动 |
| `Sfx.cs` | `core.shell` | P3 | 音效；后续可独立 `core.audio` |
| `Sign.cs`、`UsageStats.cs` | `core.shell` | P2 | 签名/使用统计 |
| `CrashForm.cs`、`FormAudit.cs`、`ConfirmForm.cs`、`CompProgressForm.cs` | `core.shell` | P1 | 统一对话框/进度 |
| `AutoUpdateCfg.cs`、`AutoUpdateForm.cs`、`UpdateForm.cs` | `core.shell` | P1 | 更新服务 UI；逻辑抽到 `Updates` |
| `EnhanceRuntime.cs` | `core.runtime` | P0 | 组件目录/下载/调用；扩展为 `ComponentRuntime` |
| `PluginCfg.cs`、`PluginStore.cs` | `module.hub` | P3 | 旧插件仓库；不进入核心 |
| `ToolsSite.cs` | `legacy.tools` | P3 | 88 个离线工具页宿主 |
| `MainForm.ToolsSite.cs` | `legacy.tools` | P3 | 工具站入口 |
| `FirstRunForm.cs`、`FirstRunSkinCard.cs` | `module.beginner` | P2 | 首次引导 |
| `安装程序.cs` | 发布工具 | P3 | 独立安装器，不参与主程序编译 |
| `定时关机.cs`（根目录） | `engine.system` | P1 | 关机/重启/休眠，纳入系统计划 |

### 4.2 D3 媒体

| 现有文件 | 目标模块 | 阶段 | 备注 |
|---|---|---|---|
| `BilibiliCore.cs` | `engine.media` | P1 | B 站解析；作为媒体来源适配器 |
| `VideoProCore.cs`、`VideoProForm.cs` | `engine.media` | P1 | 视频下载/转码；拆为下载源 + 转码 |
| `VideoCmp.cs` | `engine.media` | P1 | 视频压缩 |
| `VideoCutCore.cs`、`VideoCutForm.cs` | `engine.media` | P1 | 无损剪切；接 FFmpeg 适配器 |
| `EnhanceTranscode.cs` | `engine.media` | P1 | 转码增强；并入 TranscodeJob |
| `AudioCore.cs`、`AudioToolForm.cs` | `engine.media` | P1 | 音频提取/转换 |
| `MediaCore.cs` | `engine.media` | P1 | 媒体公共逻辑 |
| `RecorderCore.cs` | `engine.media` | P1 | 录音 |
| `ScreenRecCore.cs`、`ScreenRecForm.cs` | `engine.media` | P1 | 录屏；产物进入媒体工程 |
| `EnhanceSpeech.cs` | `engine.media` | P1 | Whisper 语音识别；接 WhisperAdapter |
| `TingForm.cs` | `engine.media` | P2 | 音频/听写相关页面，迁移时再确认 |
| `MainForm.ToolPages.cs` 中视频/音频页 | `engine.media` | P1 | 从 161 KB 的 partial 中抽离 |
| `MainForm.cs` 中视频/音频入口 | `engine.media` | P1 | 只保留跳转，不保留业务 |

### 4.3 D1 系统

| 现有文件 | 目标模块 | 阶段 | 备注 |
|---|---|---|---|
| `AwakeForm.cs` | `engine.system` | P1 | 防休眠；低风险 |
| `BoostCore.cs` | `engine.system` | P1 | 性能/加速；需计划化 |
| `EnhanceClean.cs`、`CleanHistory.cs` | `engine.system` | P1 | 清理；删除动作必须计划 + 审计 |
| `PrivacyCore.cs`、`PrivacyForm.cs`、`PrivItem.cs` | `engine.system` | P1 | 隐私开关；第一批 Provider |
| `StartupEntry.cs`、`StartupTaskCore.cs`、`StartupTaskForm.cs` | `engine.system` | P1 | 启动项；第一批 Provider |
| `DriverBackupForm.cs` | `engine.system` | P2 | 驱动备份；不安装驱动 |
| `HardwareCheckForm.cs`、`LibHealthCore.cs`、`LibHealthForm.cs` | `engine.system` | P2 | 硬件静态检测；不做驱动级监控 |
| `EventLogForm.cs` | `engine.system` | P2 | 事件日志只读 |
| `WifiCore.cs`、`WifiForm.cs` | `engine.system` | P2 | Wi-Fi 诊断 |
| `NetCore.cs`、`NetToolForm.cs` | `engine.system` | P2 | 网络诊断 |
| `LatencyCore.cs`、`LatencyForm.cs` | `engine.system` | P2 | 延迟测试 |
| `PortCore.cs`、`PortForm.cs` | `engine.system` | P2 | 端口查看/测试 |
| `UpnpCore.cs`、`UpnpForm.cs` | `engine.system` | P2 | UPnP 映射；高风险，需确认 |
| `ProxyCore.cs`、`ProxyForm.cs` | `engine.system` | P2 | 代理设置；用户级 |
| `WinCore.cs` | `engine.system` | P2 | Windows 状态/设置 |
| `WingetForm.cs` | `engine.system` | P3 | 包管理器；先保留旧页 |
| `IsoForm.cs`、`IsoMountForm.cs` | `engine.system` | P2 | ISO 挂载/制作 |
| `CompatForm.cs`、`SystemCompat.cs` | `engine.system` | P2 | 兼容性检查 |
| `SafetyForm.cs` | `engine.system` | P1 | 安全确认/风险提示 |
| `UninstallResidueForm.cs` | `engine.system` | P2 | 卸载残留；删除动作需审计 |
| `DisplayAudioForm.cs` | `engine.system` | P2 | 显示/音频设备 |
| `SysHudForm.cs` | `engine.system` | P1 | 系统悬浮窗；可先做只读 |
| `EnhanceDisk.cs` | `engine.system` | P1 | 磁盘空间/清理；树状图可复用 |
| `MainForm.ToolPages.cs` 中系统页 | `engine.system` | P1 | 逐步抽离 |

### 4.4 Data

| 现有文件 | 目标模块 | 阶段 | 备注 |
|---|---|---|---|
| `ArchiveForm.cs` | `module.data` | P2 | 压缩包管理；Mirbox/7z 入口后续收编 |
| `BackupCore.cs`、`FolderBackupForm.cs` | `module.data` | P2 | 备份；后续接 restic 可选组件 |
| `BatchToolForm.cs` | `module.data` | P2 | 批量处理 |
| `DataToolCore.cs`、`DataToolForm.cs` | `module.data` | P2 | 数据工具公共 |
| `DupCore.cs` | `module.data` | P2 | 重复文件 |
| `ExifCleanForm.cs` | `module.data` | P2 | 图片元数据清理 |
| `FileCryptoCore.cs` | `module.data` | P2 | 文件加密 |
| `FileIndex.cs` | `module.data` | P2 | 文件索引 |
| `FileLockCore.cs`、`FileLockForm.cs` | `module.data` | P2 | 文件占用 |
| `FilePreviewForm.cs` | `module.data` | P2 | 文件预览 |
| `HashBaselineForm.cs`、`HashToolForm.cs` | `module.data` | P2 | 哈希/基线 |
| `LargeFileForm.cs` | `module.data` | P2 | 大文件扫描 |
| `OfficeMetaCore.cs`、`OfficeMetaForm.cs` | `module.data` | P2 | Office 元数据 |
| `PdfPagesCore.cs`、`PdfPagesForm.cs` | `module.data` | P1 | PDF 页管理；qpdf 适配器 |
| `SplitJoinForm.cs` | `module.data` | P2 | 拆分/合并 |
| `VaultStore.cs` | `module.data` | P2 | 保险箱 |
| `RecycleHelper.cs` | `module.data` | P2 | 回收站 |
| `PwdBookCore.cs`、`PwdBookForm.cs`、`PwdEditForm.cs`、`PwdEntry.cs` | `module.data` | P2 | 密码本；加密存储 |
| `EnhancePdf.cs` | `module.data` | P1 | PDF 增强；并入 PDF 模块 |
| `EnhanceSearch.cs` | `module.data` | P2 | 全文搜索 |
| `EnhanceOcr.cs` | `module.data` | P2 | OCR；Windows OCR 优先 |
| `StampCore.cs`、`StampForm.cs` | `module.data` | P2 | 图片/文档盖章 |

### 4.5 Desktop

| 现有文件 | 目标模块 | 阶段 | 备注 |
|---|---|---|---|
| `AppearanceForm.cs` | `module.desktop` | P2 | 外观设置 |
| `BgForm.cs` | `module.desktop` | P2 | 背景/壁纸 |
| `WpCore.cs` | `module.desktop` | P2 | 壁纸核心 |
| `MainForm.Wallpaper.cs` | `module.desktop` | P2 | 壁纸 partial |
| `ControlCenterForm.cs` | `module.desktop` | P1 | 控制中心；后续并入 Shell |
| `DeskBoard.cs` | `module.desktop` | P2 | 桌面看板 |
| `ContextMenuForm.cs` | `module.desktop` | P2 | 右键菜单 |
| `StickyCore.cs`、`StickyForm.cs`、`StickyNoteForm.cs` | `module.desktop` | P2 | 便签 |
| `ReminderStore.cs`、`ReminderForm.cs`、`ReminderEditForm.cs`、`ReminderItem.cs`、`ReminderPopup.cs` | `module.desktop` | P2 | 提醒 |
| `ClipHistStore.cs`、`ClipKind.cs`、`ClipMask.cs` | `module.desktop` | P2 | 剪贴板历史 |
| `MacroCore.cs`、`MacroEvent.cs`、`MacroForm.cs` | `module.desktop` | P2 | 宏 |
| `HotkeyManager.cs`、`HotkeyCaptureForm.cs` | `module.desktop` | P2 | 热键 |
| `WinMgrForm.cs` | `module.desktop` | P2 | 窗口管理 |
| `PaletteForm.cs`、`PaletteItem.cs`、`PalList.cs` | `module.desktop` | P2 | 命令面板 |
| `PomodoroForm.cs` | `module.desktop` | P2 | 番茄钟 |
| `QuickCalcForm.cs` | `module.desktop` | P2 | 快速计算 |
| `ShotAnn.cs`、`ShotCanvas.cs`、`ShotEditForm.cs` | `module.desktop` | P2 | 截图/标注 |
| `ImgQrCore.cs`、`ImgQrForm.cs`、`QrCore.cs` | `module.desktop` | P2 | 图片/二维码 |
| `DeskSortCore.cs` | `module.desktop` | P2 | 桌面整理 |
| `EnhanceColor.cs` | `module.desktop` | P2 | 取色/颜色 |
| `EnhanceWindow.cs` | `module.desktop` | P2 | 窗口增强 |

### 4.6 Steam / Hub / Mobile / AI / Beginner

| 现有文件 | 目标模块 | 阶段 | 备注 |
|---|---|---|---|
| `SteamDirect.cs`、`SteamProCore.cs`、`SteamProForm.cs`、`SteamWishCore.cs`、`WishForm.cs` | `module.steam` | P2 | Steam 价值/成就/愿望单 |
| `MainForm.Steam.cs`、`MainForm.HomeValue.cs` | `module.steam` | P2 | Steam partial；后续抽离 |
| `MainForm.Hub.cs`、`MainForm.HubData.cs`、`MainForm.Parse.cs`、`MainForm.Sync.cs` | `module.hub` | P1 | 资源中枢；组件中心降为二级入口 |
| `EnhanceHub.cs` | `module.hub` | P1 | 中枢增强 |
| `AdbCore.cs`、`AdbForm.cs` | `module.mobile` | P2 | ADB |
| `PhoneRemoteServer.cs` | `module.mobile` | P2 | 手机遥控 |
| `LanXferServer.cs`、`EnhanceLan.cs` | `module.mobile` | P2 | 局域网互传 |
| `AiIntent.cs`、`AiLocal.cs`、`AiMemory.cs`、`AiPhrase.cs`、`AiVoice.cs` | `module.ai` | P2 | 本地 AI/语音 |
| `DictationCore.cs`、`DictationForm.cs` | `module.ai` | P2 | 听写；与媒体转录共享 WhisperAdapter |
| `BeginnerHealth.cs`、`BeginnerHealthForm.cs`、`BeginnerProfile.cs` | `module.beginner` | P2 | 新手体检 |
| `DailyPackForm.cs` | `module.beginner` | P2 | 每日包 |

### 4.7 旧工具站

| 现有文件 | 目标模块 | 阶段 | 备注 |
|---|---|---|---|
| `ToolsSite.cs` | `legacy.tools` | P3 | 88 个离线工具页；先保留，不强行拆 |
| `MainForm.ToolsSite.cs` | `legacy.tools` | P3 | 入口 |
| `MainForm.ToolPages.cs` | `legacy.tools` | P3 | 旧页面集合；迁移一个删一个 |
| `MainForm.cs` 中未迁移页面 | `legacy.tools` | P3 | 逐步收口 |

---

## 5. `MainForm` partial 拆分顺序

`MainForm` 是当前最大耦合点，不能一次拆完。建议顺序：

1. `MainForm.Steam.cs` / `MainForm.HomeValue.cs` → `module.steam` facade。
2. `MainForm.Hub.cs` / `HubData.cs` / `Parse.cs` / `Sync.cs` → `module.hub` facade。
3. `MainForm.Wallpaper.cs` → `module.desktop` facade。
4. `MainForm.ToolPages.cs` 中视频/音频页 → `engine.media`。
5. `MainForm.ToolPages.cs` 中系统页 → `engine.system`。
6. 剩余页面 → `legacy.tools`，等新 Shell 稳定后再迁。
7. `MainForm.cs` 只保留：窗口、导航、托盘、单实例、全局异常、任务中心入口。
8. `MainForm.Ui.cs` 只保留：布局、绘制、DPI、主题；业务绘制下沉到页面组件。

拆分时遵循：

- 先加 facade，页面仍调旧代码；facade 内部转调，行为不变。
- 再把页面入口切到 facade；旧代码保留一个版本周期。
- 最后删除旧入口，不改用户可见路径。
- 每步单独构建、单独截图、单独回滚。

---

## 6. 迁移阶段

### Phase 0：只加骨架（不搬文件）

- 新增 `Core/Modules/ModuleRegistry.cs`、`ModuleContext.cs`。
- 新增 `Core/Jobs/JobEngine.cs`、`JobContext.cs`、`JobResult.cs`。
- 新增 `Core/Projects/ProjectStore.cs`。
- 把 `TaskHub` 包装成 `JobEngine` 的展示适配器，旧 API 不变。
- `build.ps1` 改为递归编译。
- 无 UI 变化，现有功能全部回归。

### Phase 1：D3 + Hub

- 抽 `engine.media` facade，先包住现有视频/音频/转录页面。
- 新增 `.pmproj` 和媒体工程页。
- 把 `MainForm.Hub*` 收进 `module.hub`。
- 任务中心接入 `JobEngine`。

### Phase 2：D1 + Data/Desktop

- 抽 `engine.system` facade，先包住清理/隐私/启动项/硬件页面。
- 新增 `.pmplan`、快照、回滚、审计。
- `module.data`、`module.desktop` 按表迁移。
- 旧页面保留在 `LegacyPageHost`。

### Phase 3：Shell 收口

- 主窗导航改为：工作台 / 媒体 / 系统 / 资源 / 工具箱 / 设置。
- 旧页面全部挂到 `LegacyPageHost` 或新页面。
- 删除重复入口和死代码。
- 更新官网、README、CHANGELOG、架构文档。

---

## 7. 模块声明示例

```json
{
  "id": "engine.media",
  "name": "媒体流水线",
  "version": 1,
  "requires": ["core.shell", "core.runtime"],
  "capabilities": ["ReadUserFiles", "WriteUserFiles", "Network", "ExternalProcess"],
  "tools": [
    "media.import",
    "media.probe",
    "media.transcribe",
    "media.subtitle",
    "media.cut",
    "media.transcode",
    "media.export"
  ],
  "dataDir": "projects/media"
}
```

```json
{
  "id": "engine.system",
  "name": "系统治理",
  "version": 1,
  "requires": ["core.shell", "core.snapshots", "core.audit"],
  "capabilities": ["RegistryUser", "RegistryMachine", "ServiceControl", "TaskScheduler"],
  "providers": ["startup", "service", "privacy", "update"],
  "dataDir": "projects/system"
}
```

---

## 8. 依赖规则

允许：

```text
Ui → Core Services → Engines → Adapters → OS
Ui → Module Facade → Core Services
```

禁止：

```text
Ui → Registry / WMI / Process.Start / PowerShell
Engine → MainForm
Module → 另一个 Module 的私有字段
Adapter → 弹窗 / UI
Module → 自己下载组件
```

检查方式：

- Code review 清单。
- 简单静态扫描：`MainForm` 引用、`Process.Start` 直接调用、`Registry` 直接写入。
- 新代码必须通过 `ModuleContext` 获取服务。

---

## 9. 每模块测试

| 模块 | 最小测试 |
|---|---|
| `core.shell` | 启动/退出、单实例、托盘、页面切换、DPI、主题 |
| `core.runtime` | 组件清单解析、SHA256 校验、缺失组件提示、调用超时 |
| `engine.media` | 5 个黄金素材、剪切/转码/字幕/转录对比、取消/续跑 |
| `engine.system` | 4 类 Provider 执行 + 回滚、VM 快照、异常退出恢复 |
| `module.data` | 原文件不丢、输出可打开、哈希一致、长路径/中文路径 |
| `module.desktop` | 热键冲突、窗口遮挡、剪贴板隐私、提醒持久化 |
| `module.steam` | 无登录态降级、价格缓存、成就页空态 |
| `module.hub` | Release 解析、镜像回退、哈希校验、断网缓存 |
| `module.mobile` | 局域网发现、传输中断、ADB 缺失提示 |
| `module.ai` | 模型缺失、麦克风缺失、隐私提示、离线降级 |
| `module.beginner` | 首次引导可跳过、体检不误报、设置可恢复 |

---

## 10. 验收口径

- 每个模块有唯一 ID、负责人、数据目录、权限声明。
- 每个模块能单独禁用，主窗仍能启动。
- 每个模块的失败有明确错误码，不吞异常。
- 每个模块的长任务可取消、可重试、可在任务中心看到。
- 每个模块的迁移都有“迁前/迁后”截图和回归记录。
- 每个模块不在 UI 里直接写系统；D1 只通过 `ChangePlan`。
- 每个模块不新增运行时；可选组件走 `ComponentRuntime`。
- 每个模块的文档进入 `docs/modules/<id>.md`，Phase 3 补齐。
