# 上游开源同步台账

栖岚匣主程序使用 MIT 许可。下表的“同步”只包含三类动作：升级可直接分发的宽松许可组件、按上游公开算法重写本项目的原生实现、以及仅做行为对标的 GPL 项目。**GPL / AGPL 项目的代码不复制进 MIT 主程序**，避免许可污染。

| 功能模块 | GitHub 上游 | 许可 | 本轮状态 | 说明 |
| --- | --- | --- | --- | --- |
| 文件加密 `.mtbx` | [age](https://github.com/FiloSottile/age) / [Picocrypt](https://github.com/Picocrypt/Picocrypt) | BSD-3-Clause / GPL-3.0 | 已对齐 | MTBX2 采用版本化文件头、PBKDF2-HMAC-SHA256、AES-256-CBC、HMAC-SHA256 与原子换入；age 为行为参考，未复制代码 |
| 重复文件清理 | [jdupes](https://github.com/jbruchon/jdupes) / [rmlint](https://github.com/sahib/rmlint) | MIT / GPL-3.0 | 已同步 | 沿用“大小 → 首段哈希 → 全文哈希”分层；新增卷序列号 + 文件索引识别，硬链接不再计为可释放重复 |
| 端口与进程 | Windows `IPGlobalProperties` / `GetProcessById` | 系统 API | 已加固 | 异步读取、真实超时、结束进程后验证；不引入第三方托管库 |
| 图片批量压缩 | [ImageMagick](https://github.com/ImageMagick/ImageMagick) / [Caesium](https://github.com/Lymphatus/caesium-image-compressor) | ImageMagick 许可 / GPL-3.0 | 已同步 | 解码后应用 EXIF Orientation 再缩放，修正手机竖拍照片被压成横图；Caesium 仅做行为参考 |
| 二维码与 WiFi 卡 | [ZXing](https://github.com/zxing/zxing) / [ZXing.Net](https://github.com/micjahn/ZXing.Net) | Apache-2.0 | 行为对标 | 当前生成逻辑保持轻量，不引入约 1 MB 的 ZXing 依赖 |
| 密码本 / TOTP | [KeePassXC](https://github.com/KeePassXC/KeePassXC) / [Bitwarden](https://github.com/bitwarden/clients) | GPL / 多许可 | 行为对标 | 保持本地加密存储；不复制 GPL 代码 |
| 剪贴板历史 | [CopyQ](https://github.com/hluk/CopyQ) / [Ditto](https://github.com/sabrogden/Ditto) | GPL-3.0 | 行为对标 | 本地历史、搜索、固定项、敏感掩码已具备；不引入 GPL 代码 |
| 便签 / 笔记 | [Joplin](https://github.com/laurent22/joplin) | AGPL 系 | 不引入 | 本项目便签是轻量本地实现，避免引入大型同步数据库 |
| 壁纸 / 动态桌面 | [Lively](https://github.com/lively-community/lively) | GPL-3.0 | 行为对标 | 保留系统壁纸与静态/动态切换，不复制 GPL 播放器 |
| 保险箱 | [Bitwarden](https://github.com/bitwarden/clients) | 多许可 | 行为对标 | 保持本地文件保险箱，不引入账户体系 |
| ADB / 手机互传 | [scrcpy](https://github.com/Genymobile/scrcpy) / [LocalSend](https://github.com/localsend/localsend) | Apache-2.0 | 行为对标 | ADB 仍依赖用户本机 adb；局域网传输走自有 HTTP 分片 |
| 热键 / 宏 | [AutoHotkey](https://github.com/AutoHotkey/AutoHotkey) | GPL-2.0 | 行为对标 | 使用 RegisterHotKey + SendInput 原生实现，不复制 GPL 代码 |
| 桌面整理 / 窗口管理 | [PowerToys](https://github.com/microsoft/PowerToys) | MIT | 行为对标 | FancyZones / PowerToys Run 的分区与窗口吸附思路可继续借鉴 |
| 桌面工具集合 | [Tools3000](https://github.com/yuan278501381/Tools3000) | GPL-3.0 | 部分落地 | v19.47.0 已独立实现桌面贴图与滚动长截图；v19.48.0 新增文本扩展、CapsLock 方向层、右键鼠标手势，钩子默认关闭；v20.0.0 同步上游 v1.6.29 的 WPS / Excel 单元格剪贴板修复；截图二维码识别、原生虚拟桌面手势未纳入；C++20/Rust 微内核代码不复制 |
| 截图标注 | [ShareX](https://github.com/ShareX/ShareX) / [Flameshot](https://github.com/flameshot-org/flameshot) | GPL-3.0 | 行为对标 | 标注画布与快捷键为原生实现；不引入 GPL 代码 |
| 拼音面板 | [pinyin](https://github.com/hotoo/pinyin) | MIT | 已对齐 | 拼音首字母、模糊匹配与 `cpl` 等指令别名已通过断言 |
| 系统悬浮窗 / 硬件 | [TrafficMonitor](https://github.com/zhongyang219/TrafficMonitor) / [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) | 多许可 / MPL-2.0 | 行为对标 | 使用系统性能计数器，避免内核驱动依赖 |
| 视频下载 / 合并 | [yt-dlp](https://github.com/yt-dlp/yt-dlp) / [FFmpeg](https://github.com/FFmpeg/FFmpeg) | Unlicense / LGPL 系 | 行为对标 | 解析与合并按站点公开接口实现；FFmpeg 由用户按需部署 |
| 音频 / 录屏 / GIF | [FFmpeg](https://github.com/FFmpeg/FFmpeg) / [OBS Studio](https://github.com/obsproject/obs-studio) | LGPL 系 / GPL-2.0 | 行为对标 | 录屏走 FFmpeg gdigrab；不复制 OBS 代码 |
| 代理 / 网络 | [mihomo](https://github.com/MetaCubeX/mihomo) / [sing-box](https://github.com/SagerNet/sing-box) | MIT / 多许可 | 行为对标 | 仅作为代理配置与连通性参考，不内置内核 |
| 更新中心 | [Velopack](https://github.com/velopack/velopack) | MIT | 行为对标 | 现有 SHA-256 + Authenticode + 静默更新链路已覆盖核心能力 |
| Steam 工具 | [SteamTools](https://github.com/BeyondDimension/SteamTools) / [ArchiSteamFarm](https://github.com/JustArchiNET/ArchiSteamFarm) | GPL-3.0 / Apache-2.0 | 行为对标 | 库清单、愿望单、节点测速为公开接口实现 |
| UPnP / 端口映射 | [miniupnp](https://github.com/miniupnp/miniupnp) | BSD-3-Clause | 行为对标 | 使用 Windows 原生 UPnP 发现 |
| 哈希 / 校验 | [RHash](https://github.com/rhash/RHash) | 0BSD | 行为对标 | 支持 MD5 / SHA-1 / SHA-256 文本校验 |
| 7z 打包 | [7-Zip](https://github.com/ip7z/7zip) | Public Domain / LGPL | 已同步 | 构建工具升级到 26.06；仅用于打包，不打包进主程序 |
| 离线工具站公式 | [KaTeX](https://github.com/KaTeX/KaTeX) | MIT | 已同步 | 0.16.22 → 0.19.1；公式 DOM、字体与静态引用均已回归 |
| 离线工具站 Markdown | [markdown-it](https://github.com/markdown-it/markdown-it) | MIT | 保持 | 当前页面逻辑稳定，未做无收益替换 |
| HEIC / TIFF 解码 | [heic2any](https://github.com/alexcorvi/heic2any) / [UTIF.js](https://github.com/photopea/UTIF.js) | MIT | 已最新 | 0.0.4 / 3.1.0，均为上游当前版本 |
| ISO 制作 | [Rufus](https://github.com/pbatard/rufus) | GPL-3.0 | 不引入 | 现有 ISO 页面只做轻量写入，不复制 Rufus 代码 |

## 同步规则

1. **宽松许可可直接分发**：MIT / BSD / Apache-2.0 / 0BSD / Unlicense / MPL-2.0 的组件，保留 LICENSE 与来源说明后可升级或引用。
2. **GPL / AGPL 只做行为对标**：不复制源码、不静态链接、不把其二进制并入主程序；需要时由用户自行安装或按需下载独立组件。
3. **每次发版前核对上游最新 Release**：至少检查 7-Zip、KaTeX、heic2any、UTIF.js、FFmpeg 组件与 yt-dlp 的版本；版本变化写入 `来源.txt` 与本台账。
4. **第三方组件必须有回退路径**：离线工具站保留旧包兜底；FFmpeg / adb 缺失时给出明确部署入口，不把外部依赖伪装成内置能力。

## v20.0.0 对照（2026-12-06，已发版）

本轮只做已有能力的稳定性、视觉与文案收口，不新增工具，也不把“下载一堆上游软件再聚合”作为方案。完整报告见 [`docs/PREVIEW-v20.0.md`](docs/PREVIEW-v20.0.md)。

上游最新 Release 为 `v1.6.29`（2026-12-06）。已同步 `#92` 同类的 WPS / Excel 单元格剪贴板问题：检测到 HTML / CSV / XML Spreadsheet 且文本非空时优先保存纯文本，纯图表仍按图片记录。`#93` 截图实时二维码识别与 `#91` 原生虚拟桌面手势属于新增能力，按“停止新增功能”边界不纳入；二维码识别还需新增离线解码依赖，会破坏单文件体积。

| 上游 | 对照能力 | 本项目落点 | 本轮结论 |
| --- | --- | --- | --- |
| [PowerToys](https://github.com/microsoft/PowerToys) | 窗口置顶/布局、命令面板、取色、标尺、OCR、文件占用、预览、保持唤醒 | 窗口增强、命令面板、取色/标尺、OCR、文件占用、文件预览、保持唤醒 | 已有近似能力；不复制代码，不拆成 30 个独立模块 |
| [DevToys](https://github.com/DevToys-app/DevToys) | JSON/CSV/XML 格式化、哈希、Base64、文本对比、编码转换 | 开发工具页的离线同类工具 | 已有；继续走单文件、离线 |
| [UniGetUI](https://github.com/marticliment/UniGetUI) | Winget / Scoop / Chocolatey 包管理器聚合 | 组件中心 + Winget 入口 | 已有；不内置多个包管理器运行时 |
| [LosslessCut](https://github.com/mifi/lossless-cut) | 无损剪切、拼接、remux、轨道提取、Smart Cut | `VideoCutCore` 的 `-map 0 -c copy`、关键帧提示、批量剪切 | **部分对齐**；Smart Cut 未实现，不声称支持 |
| [HandBrake](https://github.com/HandBrake/HandBrake) | 转码、预设、批量队列、字幕/章节 | 视频压缩、媒体工作台批量队列 | 基础能力已有；高级滤镜与章节编辑未纳入 |
| [ShareX](https://github.com/ShareX/ShareX) | 截图、滚动捕获、OCR、上传目的地 | 截图 / 标注 / OCR | 截图与 OCR 已有；滚动捕获、上传目的地未核验，本轮不纳入 |
| [Stirling-PDF](https://github.com/Stirling-Tools/Stirling-PDF) | 合并、拆分、旋转、压缩、页面管理、裁剪 | `PdfPagesCore` 缩略图、页序、删页、旋转、拆分、压缩 | 页面管理已有；裁剪未做，本轮不纳入 |

结论：Smart Cut、截图二维码识别、虚拟桌面手势、上传目的地、PDF 裁剪列后续单独立项；本轮不冒充完成，也不把 GPL / AGPL 代码并入 MIT 主程序。
