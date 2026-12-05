# Phase 0 实施报告：核心骨架

> 日期：2026-12-05  
> 范围：v20 Phase 0，只做底座，不迁移 UI、不改现有功能  
> 状态：代码完成，编译通过，自测通过；未签名发布

---

## 1. 本轮完成

### 1.1 构建支持递归编译

`build.ps1` 原来只编译 `Src\*.cs`，现在改为：

```powershell
$srcFiles = @(Get-ChildItem -LiteralPath (Join-Path $root 'Src') -Filter '*.cs' -Recurse -File |
              ForEach-Object { $_.FullName })
$cscArgs += $srcFiles
```

这样 `Src\Core\...`、`Src\Engines\...`、`Src\Modules\...` 等子目录都能进同一个单 exe。

### 1.2 新增核心骨架

```text
Src\Core\Bootstrap\CoreBootstrap.cs
Src\Core\Bootstrap\CoreSelfTest.cs
Src\Core\Jobs\JobEngine.cs
Src\Core\Jobs\JobContext.cs
Src\Core\Jobs\JobResult.cs
Src\Core\Modules\ModuleRegistry.cs
Src\Core\Projects\ProjectStore.cs
```

职责：

- `ModuleRegistry`：12 个模块描述，编译期注册，支持策略禁用；不加载第三方 DLL。
- `JobEngine`：任务状态机、后台线程、取消、进度、`jobs.jsonl`；`TaskHub` 继续作为控制中心展示适配器。
- `ProjectStore`：JSON 工程文件，原子写 + `.bak` 回退，路径越界保护。
- `CoreBootstrap`：启动时初始化，退出时收尾。
- `CoreSelfTest`：无 UI 自测，验证工程读写和任务状态机。

### 1.3 启动接入

- `MainForm.cs` 在 `TaskHub.Init` 之后调用 `CoreBootstrap.Init(BASE_DIR)`。
- `Program.cs` 在 `ApplicationExit` 中调用 `CoreBootstrap.Shutdown()`。
- 新增隐藏参数 `/coretest`，只跑核心自测，不启动 UI。

---

## 2. 验证结果

### 2.1 编译

```text
版本：v19.46.1（Phase 0 测试构建，未改版本号）
产物：D:\myq\A1\小工具箱.exe
大小：4,350,464 字节
SHA256：b13bec0dc158cbf4ba4e5f3e870b0897d0c10aa0f06bdf511209b0ad222fd758
签名：NotSigned（测试构建）
```

### 2.2 核心自测

执行：

```powershell
D:\myq\A1\小工具箱.exe /coretest
```

`_coretest.txt` 结果：

```text
ProjectStore=OK
JobEngine=OK (完成)
Modules=12
ProjectRoot=D:\myq\A1\projects
Result=PASS
```

### 2.3 UI 冒烟

- 启动参数：`/nosplash`
- 进程标题：`栖岚匣`
- 启动日志：`v20 核心骨架已初始化：12 个模块描述，工程目录 <APP>\projects`
- 正常关闭，日志记录“正常退出”。

### 2.4 生产版保护

Phase 0 是测试构建，未覆盖线上版本。验证后已恢复：

```text
D:\myq\A1\小工具箱.exe
大小：4,337,552 字节
SHA256：c8c9e4418f8f068114abd5e7d63f94c049366a71081f3f158edc7b6b9111d589
签名：Valid
```

测试构建单独保留：

```text
D:\myq\A1\验收\v20_phase0_test.exe
大小：4,350,464 字节
SHA256：b13bec0dc158cbf4ba4e5f3e870b0897d0c10aa0f06bdf511209b0ad222fd758
```

`发布\update.json` 已恢复为 v19.46.1 的线上值，未被测试构建覆盖。

---

## 3. 明确未做

- 未迁移任何现有页面；UI 仍是原样。
- 未实现 D3 媒体工程、D1 变更计划。
- 未改版本号，未签名，未发 Release。
- 未把现有功能改成 `JobEngine`；只是提供骨架和 `/coretest`。
- 未做 Win10 实机、125%/150% DPI 回归；本轮只做 Windows 11 100% 冒烟。

---

## 4. 下一阶段

Phase 1 D3 MVP：

1. `MediaProject` / `.pmproj` 数据模型。
2. `MediaEngine` facade，先包住现有视频/音频/转录页面。
3. FFmpeg/Whisper 适配器。
4. 全局任务中心接入 `JobEngine`。
5. 5 个媒体黄金用例。

Phase 1 开始前，先把 `JobEngine` 的取消/重试/断点续跑和 `ProjectStore` 的 schema 版本补齐。
