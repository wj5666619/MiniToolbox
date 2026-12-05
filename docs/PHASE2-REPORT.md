# Phase 2 报告：媒体任务接入 JobEngine 与可取消执行

日期：2026-12-05

## 本轮目标

Phase 1 已经打通媒体工程、探测、无损剪切和 Whisper SRT，但媒体工作台仍用原始 `Thread` + `busy` 锁，任务不进入 JobEngine，也没有真正的取消能力。Phase 2 只做一件事：把媒体任务接入统一任务引擎，并把取消一路传到 FFmpeg / Whisper 进程。

## 已实现

### 1. JobEngine 接入媒体工作台

`Src\MediaStudioForm.cs` 删除 `RunBusy`，新增 `RunJob`：

- 导入、探测、无损剪切、Whisper 转写全部通过 `JobEngine.Start("engine.media", ...)` 启动。
- 探测、移除、无损剪切、Whisper 转写支持源列表多选；批量任务在一个 JobEngine 任务里逐条执行，逐条报进度、逐条检查取消。
- 单条失败会立即停止批量并回传「文件 + 原因」，不静默跳过。
- 任务状态、进度、错误写入 `jobs\jobs.jsonl`，同时进入现有 `TaskHub` 展示。
- `System.Windows.Forms.Timer` 每 600 ms 轮询 JobEngine，把「排队 / 进行中 / 完成 / 失败 / 已取消」写回底部状态栏。
- 新增「取消任务」按钮；任务运行中关闭窗口会被拦截。
- `/mediastudio` 启动分支补上 `TaskHub.Init(baseDir)`，避免 JobEngine 的 TaskHub 适配器未初始化。

### 2. 取消链路

取消不是只改 UI 状态，而是逐层传到子进程：

- `Src\VideoProCore.cs`：新增 `Run(..., Func<bool> cancelled)` 重载；轮询期间检测取消并 `Kill` FFmpeg。
- `Src\VideoCutCore.cs`：`Cut` 新增取消参数；取消后删除写了一半的输出文件。
- `Src\EnhanceRuntime.cs`：`Run` 新增取消参数；Whisper 进程可被终止。
- `Src\Engines\Media\MediaEngine.cs`：`Cut` / `Transcribe` 新增取消重载，旧签名保留。
- `Src\Engines\Media\MediaEngine.cs` 的 `WhisperAdapter.TranscribeToSrt` 新增取消检查；取消后清理临时 WAV / SRT。

### 3. 自测补齐

`Src\Engines\Media\MediaSelfTest.cs` 新增三项 JobEngine 断言：

- `JobCut`：通过 JobEngine 跑一次无损剪切，等待最终状态。
- `JobBatch`：通过 JobEngine 跑两个媒体源的批量剪切，等待最终状态。
- `JobCancel`：通过 JobEngine 启动 Whisper，立即取消，等待最终状态为「已取消」。

`MediaSelfTest` 同时修正了测试程序放在 `验收\` 子目录时示例素材路径重复拼接的问题。

## 实测结果

从项目根运行 `小工具箱.exe /mediatest`：

```text
Probe=OK duration=3.000
ProjectRoundTrip=OK
Cut=OK duration=1.000
JobCut=完成
JobBatch=完成
Whisper=OK
JobCancel=已取消
Result=PASS
```

`/coretest` 仍为：

```text
ProjectStore=OK
JobEngine=OK (完成)
Modules=12
ProjectRoot=D:\myq\A1\projects
Result=PASS
```

媒体工作台 UI 冒烟通过，截图：

- `assets/media-studio-v20.png`

## 构建

- 测试构建：`验收\v20_phase2_test.exe`
- 大小：4,385,280 字节
- SHA256：`85912b9cfa1ca07f0ebb5aaec8c37e89910b6f05c02c1730e6e594fee34dcd43`
- 未签名，仅用于验收；生产版仍恢复为已签名 v19.46.1。

## 本轮没有做

- 没有做任务排队；同一时间只允许一个媒体任务，后续任务会被 UI 提示忽略。
- 没有做字幕时间轴编辑、转码压缩预设、工程导出。
- 没有做 4K/H.265、多字幕轨、长路径、Win10 实机、125%/150% DPI 回归。
- 没有改版本号，没有发 Release。

## 产品决策：功能冻结

从本轮起，栖岚匣/MiniToolbox 停止继续引入新媒体功能，后续只做：

1. Bug 修复与稳定性回归；
2. 与上游开源项目、组件的行为同步；
3. 兼容性、体积、签名、更新链路、官网与仓库维护。

批量剪切 / 批量转写是本轮最后一个新增能力。字幕编辑、转码预设等不再进入开发队列，除非出现明确缺陷或上游行为变化。

## 收尾建议

1. 对批量剪切 / 批量转写补一次真实 UI 多选回归（2 个不同时长素材）。
2. 对 4K/H.265、多字幕轨、中文长路径、Win10、125%/150% DPI 做兼容性回归。
3. 只修回归中出现的问题，不再新增功能。
