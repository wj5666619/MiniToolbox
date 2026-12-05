# Phase 1 实施报告：D3 媒体底座

> 日期：2026-12-05  
> 范围：v20 Phase 1 第一刀，媒体工程、探测、无损剪切、Whisper SRT，并接第一版媒体工作台 UI  
> 状态：代码完成，编译通过，`/coretest`、`/mediatest`、`/mediastudio` 冒烟通过；未签名发布

---

## 1. 本轮完成

### 1.1 媒体工程模型

新增 `Src\Engines\Media\MediaProject.cs`：

- `MediaProject`：schema、id、name、时间、sources、segments、outputs、settings。
- `MediaSource`：路径、类型、时长、大小、探测时间。
- `MediaSegment`：源、入点/出点、模式、输出、状态。
- `MediaOutput`：路径、类型、大小、SHA256、时间。
- `MediaSettings`：输出目录、命名规则、语言、模型。

工程文件走 `ProjectStore`，保存为 `projects/media/<id>.pmproj`，JSON + 原子写 + `.bak`。

### 1.2 媒体引擎 facade

新增 `Src\Engines\Media\MediaEngine.cs`：

- `NewProject` / `Save` / `Load`：工程生命周期。
- `AddSource` / `Probe`：文件存在性、大小、时长。
- `Cut`：调用 `VideoCutCore` 无损剪切，输出 SHA256，登记 segment/output。
- `Transcribe`：调用 `WhisperAdapter` 生成 SRT，登记 output。
- `OutputDir` / `Sha256` / `KindOf` / `SafeName`：路径与产物公共逻辑。

### 1.3 Whisper 适配器

新增 `WhisperAdapter`：

- 只调用组件目录里的 `whisper-cli.exe` + `ggml-*.bin`。
- 先用 `SpeechCore.ToWav` 统一为 16k 单声道 WAV。
- 输出 `-osrt`，复制到工程字幕目录，清理临时文件。
- 不引入 Python、不加载 DLL。

### 1.4 无损剪切准确度修复

原 `VideoCutCore.Cut` 使用“输入前 `-ss`”，在 3 秒测试视频上切 1.0–2.0 秒，实际输出 2.10 秒。  
改为“输入后 `-ss`”：

```text
-i src -ss 1.000 -t 1.000 -map 0 -c copy
```

同一素材输出精确 1.00 秒。这个修复同时改善现有“无损剪切”页面。

### 1.5 内部自测

新增 `MediaSelfTest` 和隐藏参数 `/mediatest`：

- 工程保存/读取。
- 探测时长。
- 无损剪切 1 秒。
- Whisper 生成 SRT。

### 1.6 第一版媒体工作台

新增 `Src\MediaStudioForm.cs`：

- 工程列表、新建、切换、刷新、打开工程目录。
- 多选导入媒体源，自动探测时长/大小。
- 源探测、移除、在资源管理器定位；移除只出工程，不删原文件。
- 无损剪切：入点/出点，留空出点到结尾。
- Whisper 字幕：`auto / zh / en / ja / ko`，输出 SRT。
- 产物列表、打开产物目录、打开选中产物、复制路径、运行日志。
- 单任务忙碌锁；任务未完成时阻止关闭窗口。

入口：

- 「2027 新工具包」新增「媒体工作台」卡片。
- 全局搜索新增「媒体工作台 / Media studio」。
- 隐藏参数 `/mediastudio` 直接进入，便于验收。

约束：页面只调用 `MediaEngine`，不直接碰 FFmpeg / Whisper。

---

## 2. 验证结果

### 2.1 编译

```text
版本：v19.46.1（Phase 1 测试构建，未改版本号）
产物：D:\myq\A1\小工具箱.exe
大小：4,379,136 字节
SHA256：936ac38ee0e08222786f2a4ddfc56ba0cba9d265c2f0f4dc0d683b6a068e4699
签名：NotSigned（测试构建）
```

### 2.2 核心自测

```text
ProjectStore=OK
JobEngine=OK (完成)
Modules=12
ProjectRoot=D:\myq\A1\projects
Result=PASS
```

### 2.3 媒体自测

测试素材：

- `验收\media_sample.mp4`：3 秒 H.264/AAC，320×240，57,336 字节。
- `验收\media_speech.wav`：TTS 英文语音，307,098 字节。

结果：

```text
Probe=OK duration=3.000
ProjectRoundTrip=OK
Cut=OK duration=1.000
Whisper=OK
Result=PASS
```

生成的 SRT：

```text
1
00:00:00,000 --> 00:00:03,000
 This is a Media Pipeline Test.

2
00:00:03,000 --> 00:00:06,960
 The Quick Brown Fox jumps over the lazy dog.
```

### 2.4 UI 冒烟

主界面：

- 启动参数 `/nosplash`
- 进程标题 `栖岚匣`
- 启动日志：`v20 核心骨架已初始化：12 个模块描述`
- 正常关闭，日志记录“正常退出”。

媒体工作台：

- 启动参数 `/mediastudio`
- 进程标题 `媒体工作台 · 栖岚匣`
- 首次进入自动创建工程，工程信息、源列表、产物列表、日志都正常渲染。
- 截图：`D:\myq\A1\验收\media_studio_final.png`
- 正常关闭。

### 2.5 生产版保护

测试构建单独保留：

```text
D:\myq\A1\验收\v20_phase1_test.exe
大小：4,379,136 字节
SHA256：936ac38ee0e08222786f2a4ddfc56ba0cba9d265c2f0f4dc0d683b6a068e4699
签名：NotSigned
```

生产版已恢复：

```text
D:\myq\A1\小工具箱.exe
大小：4,337,552 字节
SHA256：c8c9e4418f8f068114abd5e7d63f94c049366a71081f3f158edc7b6b9111d589
签名：Valid
```

`发布\update.json` 已恢复为 v19.46.1 线上值。

---

## 3. 明确未做

- 媒体工作台只是第一版单工程工作台，未接 `JobEngine` 队列、批量、取消/重试。
- 未做字幕编辑、帧率转换、转码预设、导出工程。
- 未做 4K/H.265、多字幕轨、长路径、中文路径的黄金用例。
- 未做 Win10 实机、125%/150% DPI 回归。
- 未改版本号，未签名，未发 Release。

---

## 4. 下一阶段

Phase 1 剩余：

1. 把媒体任务接入 `JobEngine`：队列、进度、取消、重试、任务中心可见。
2. 批量导入 / 批量剪切 / 批量转写。
3. 字幕时间轴与 SRT/ASS/VTT 编码工具。
4. 转码/压缩预设，复用 FFmpeg。
5. 5 个黄金用例：H.264、H.265、纯音频、多字幕轨、中文长路径。
6. 现有视频/音频页面逐步切到 `MediaEngine` facade。

