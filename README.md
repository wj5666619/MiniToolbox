# 栖岚匣 · PerchMist

> 品牌名已由「小工具箱」改为「栖岚匣」，英文副名「PerchMist」。仓库路径、AppData 目录、发行资产名仍保留 `MiniToolbox`，用于旧版更新链兼容。

<div align="center">
  <img src="docs/assets/workbench_v1930.png" alt="栖岚匣工作台总览" width="860">
  <h3>一台电脑的小事，交给它。</h3>
  <p><b>36 项原生工具 · 88 个网页工具 · 单文件 4.22 MB · 免安装 · Windows 10/11 · 三套材质</b></p>
  <p>
    <a href="https://github.com/wj5666619/MiniToolbox/releases/latest/download/MiniToolbox.exe"><b>下载 v20.0.0</b></a>
    ｜ <a href="https://github.com/wj5666619/MiniToolbox/releases">7z / 全部版本</a>
    ｜ <a href="https://wj5666619.github.io/MiniToolbox/">官网</a>
    ｜ <a href="https://wj5666619.github.io/MiniToolbox/#skins">三套材质</a>
    ｜ <a href="https://wj5666619.github.io/MiniToolbox/trust.html">企业信任中心</a>
  </p>
</div>


[![Release](https://img.shields.io/github/v/release/wj5666619/MiniToolbox?color=c8f751)](https://github.com/wj5666619/MiniToolbox/releases/latest)
[![Build](https://github.com/wj5666619/MiniToolbox/actions/workflows/build.yml/badge.svg)](https://github.com/wj5666619/MiniToolbox/actions/workflows/build.yml)
[![Downloads](https://img.shields.io/github/downloads/wj5666619/MiniToolbox/total?color=5ad2ff)](https://github.com/wj5666619/MiniToolbox/releases)
[![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078d4)](#)
[![Size](https://img.shields.io/badge/size-4.22%20MB-2ea043)](#)
[![License](https://img.shields.io/badge/license-MIT-2ea043)](LICENSE)
[![Enterprise](https://img.shields.io/badge/enterprise-policy%20%2B%20audit%20%2B%20deploy-8957e5)](#企业部署)
[![Telegram](https://img.shields.io/badge/Telegram-用户交流群-26A5E4?logo=telegram&logoColor=white)](https://t.me/wj5666619)

**官网 · 下载页**：<https://wj5666619.github.io/MiniToolbox/> ｜ **资料中心**：<https://wj5666619.github.io/MiniToolbox/docs.html> ｜ **三套材质**：<https://wj5666619.github.io/MiniToolbox/#skins> ｜ **企业信任中心**：<https://wj5666619.github.io/MiniToolbox/trust.html> ｜ **最新版**：v20.0.0 ｜ **免安装 · 单文件 · 源码公开 · 企业部署基线可核验**

一台电脑的小事，交给它就行：定时关机、C 盘清理、文件指纹、大文件扫描、Steam 进阶、视频与音乐下载、去水印、局域网剪贴板、录屏、单文件加密，外加 09 资源中枢的 Release 批量下载、五源福利雷达、网卡体检与链接解析……36 项日常工具，再加 88 个网页工具（首次打开按需下载离线包），主程序单文件 4.22 MB，双击就跑，不写注册表、不留后台服务，墨海 / 霜白 / 云母三套材质一键换。v20.0.0 完成全页面视觉重做（墨海 / 霜白 / 云母）、全局文案统一与 WPS / Excel 剪贴板兼容修复；v19.48.0 新增「全局输入增强」：文本扩展、CapsLock 方向层、右键鼠标手势，默认关闭，开启后才挂全局钩子；v19.46.1 新增 09 资源中枢「组件中心」，四套官方原版组件按需下载；v19.45.1 重排左上角品牌区：Logo 右侧改为「品牌名 + 单文件 · 免安装 + 版本胶囊」三行结构，版本号不再被裁切，点版本胶囊直接打开「关于 · 软件更新」。v19.44.0 新增「自动更新」设置：自动检查开关、每次启动 / 每天 / 每 3 天 / 每周频率、正式版 / 测试版通道、上次检查时间与立即检查，设置写入程序目录 `更新设置.txt`，覆盖更新不丢。v19.43.0 新增全局语音听写、无损视频剪切 / 拼接与 PDF 页面管理，增强工具中心扩到 32 项。v19.42.0 完成 Windows 10 / 11 兼容性更新：主程序嵌入 Win10/11 应用清单，系统版本不再被谎报成 6.2；一键体检新增系统兼容项，关于页新增「兼容信息」窗口，可查看 build、manifest、暗色标题与 OCR 语言包。v19.41.0 把 OCR、窗口、批量改名、局域网互传四件套的缺口补齐：OCR 新增框选截图，局域网新增「发送文件到手机」，批量改名的日期模式改读照片 EXIF / 文件修改时间；v19.40.0 Steam 成就页「成就库」选择器保留；v19.39.0 Steam 库价值改为全库逐条核价，不再抽样外推；v19.38.1 视频压缩：HandBrake 式两遍编码、H.264/H.265、CRF 质量、速度/音频可选、限高不放大，并新增目标体积保护；v19.37.0 新增日常效率包：Office 元数据清理、JSON/CSV/XML 工具箱、文件时间戳批量；v19.36.1 的深色事件日志与自绘步进器继续保留。v19.36.0 新增文本/文件夹对比、拆分/合并、哈希基线、元数据清理、事件日志与 ISO 挂载；资源管理器选中文件按空格即可预览，文本 / 图片 / ZIP / Office 容器按类型处理。文件占用急救、新机硬件验收、保持唤醒、清理第二季、磁盘健康与全文搜索继续保留，重组件仍按需下载。

> 仓库已包含完整可编译源码（入口 `定时关机.cs` + `Src/` 223 个 C# 文件、`app.manifest`）、构建脚本、部署脚本、GitHub Actions、官网与社区文档。下载二进制请以 [Releases](https://github.com/wj5666619/MiniToolbox/releases) 为准。

**v20 开发文档**：[架构与 Phase 0–2 报告](docs/V20.md)（开发记录，不代表已发布版本）。

## v20.0.0 更新（2026-12-06）

> 最后一轮全量预更新：全页面视觉重做、文案统一、功能审计与 Bug 修复；发布后仓库归档，后续只读。

- **视觉系统**：三套主题统一为「墨海 / 霜白 / 云母」，玻璃强度从 96 降到 72，圆角收紧，背景光斑降噪；页头、侧栏、按钮、焦点环、输入框全部改用主题语义色。
- **页面结构**：去掉资源中枢、Steam 库价值页内重复标题，改为「下载与组件」「库清单与估值」小节；定时页补「计时与动作」标题，消除空白玻璃带。
- **文案**：首页与侧栏统一为「磁盘清理 / Steam 估值 / Steam 成就 / 缓存与大件 / 库价值与成本」；Steam 成就页「一键全成就」改为「全库直连解锁」，并说明逐款写入的真实行为。
- **兼容性修复**：WPS / Excel 复制单元格时优先保留纯文本，不再把单元格误存为图片或破坏表内粘贴格式；纯图表仍按图片记录。
- **验收**：`/formaudit` 95 窗体 / 1593 控件 0 越界 / 0 裁切 / 0 低对比；`/uiaudit` 100% / 125% / 150% 均 321 控件 0 重叠；`/inputtest` PASS、`/coretest` PASS、`/cliptest` PASS。
- **构建**：主程序 4,424,080 字节；7z 1,709,835 字节；主程序 SHA256 `cb48f7e69d0139ccb3d5dd8359f1ebfd34afea9edd8adfaf7c9b9cdbbb7e3a1c`；Authenticode Valid（项目自签名）。
- **报告**：[docs/PREVIEW-v20.0.md](docs/PREVIEW-v20.0.md)。

## v19.48.0 更新（2026-12-06）

> Tools3000 全局输入能力的第一批落地：文本扩展、CapsLock 方向层、右键鼠标手势。保持 MIT，全部按行为独立实现，不复制 GPL-3.0 源码。

- 新增「全局输入增强」：工具包第 36 项，设置页可分别开启 / 关闭文本扩展、CapsLock 方向层与鼠标手势；默认关闭，开启后才安装 `WH_KEYBOARD_LL` / `WH_MOUSE_LL`，关闭后立即卸载。
- 文本扩展：在任意输入框输入 `;date` / `;time` / `;now` / `;sig` 等触发词，按空格、Tab 或回车后展开；支持 `{date}` `{time}` `{datetime}` `{weekday}` `{user}` `{clip}` 宏，规则可编辑并写入 `配置.json`。
- CapsLock 方向层：按住 CapsLock + I/J/K/L 变成上/左/下/右，U/O 首尾，H 退格，N 删除，空格回车；不改系统键盘布局，关闭即恢复原生 CapsLock。
- 鼠标手势：按住右键拖动，L 后退 / R 前进 / U 下一个标签 / D 上一个标签；暂停 900ms 取消，应用自身窗口不拦截，未识别手势不吞右键菜单。
- 自测：`/inputtest` PASS；`CapsMap(I)=38`、`NormalizeGesture(LLUUD)=LUD`、三个钩子安装 / 卸载无错误；`/formaudit` 95 窗体 / 1593 控件 `ovf=0 clip=0 lowcontrast=0`；`/uiaudit` 321 控件 `overflow=0 clipped=0 overlap=0`。真实物理键盘 / 鼠标手势仍需人工复测。
- 构建：主程序 4,422,544 字节，7z 1,709,392 字节；主程序 SHA256 `527d8b80c32da581544cf78d3311ad6be41fc8fa997600635f66d3b575fc2c00`；Authenticode Valid（`CN=MiniToolbox (wj5666619)`）。
- 构建链：修复仓库 `build.ps1` 只编译 `Src` 顶层的问题，改为递归收集 `Src/Core`、`Src/Engines` 等子目录；GitHub Actions `ci` 已由失败恢复为 success。
- 报告：[docs/PREVIEW-v19.48.md](docs/PREVIEW-v19.48.md)。

## v19.47.0 更新（2026-12-06）

> Tools3000 能力整合的第一批真实落地；保持 MIT，按行为独立实现，不复制 GPL-3.0 源码。

- 新增「桌面贴图」：截图标注器底部新增「贴图」，也可从工具包或命令面板把剪贴板图片贴到桌面；无边框置顶、拖动、滚轮缩放、`Ctrl+滚轮` 调透明度、双击关闭、右键复制 / 另存 PNG / 适应屏幕 / 100%。
- 新增「滚动长截图」：框选网页或文档区域后自动滚轮抓帧，按行灰度签名找重叠并拼接；最多 36 帧、输出高度上限 20,000 px，完成后进入标注器；固定表头、懒加载、横向滚动会明确提示。
- 界面：工具包卡片加入悬停强调描边与 2px 顶部强调线；截图标注器工具栏改为 64px 高、圆角胶囊按钮，新增紫色「贴图」入口，状态文字移到第二行，避免按钮挤压。
- 入口：工具包从 33 项扩到 35 项，新增两张卡；命令面板新增「滚动长截图」「贴剪贴板图片」。
- 自测：`/pintest` PASS（贴图窗可见、422×242、截图落盘）；`/scrolltest` PASS（合成 120px 重叠，检测值 120）；`/editshot` PASS（标注器 836×611，按钮无裁切）。
- 构建：主程序 4,408,208 字节，7z 1,704,483 字节；主程序 SHA256 `188ee7872ef4f0784e85c72b088b35e914f402f6e3b39926a86989b1c4206774`；Authenticode Valid（`CN=MiniToolbox (wj5666619)`）。
- 边界：滚动截图真实浏览器 / 多显示器 / 固定表头场景仍需人工复测；文件对话框跳转、8 语离线 OCR、原位翻译、自动缩放录屏、Picasa 风格看图尚未实现；文本扩展器、CapsLock 方向层、全局鼠标手势已在 v19.48.0 落地。

## 下载

> 第一次来：直接拿 EXE，双击即用。要拷进离线机器：选 7z。批量部署：先看企业信任中心。

| 渠道 | 文件 | 说明 |
| --- | --- | --- |
| 最新版（推荐） | [MiniToolbox.exe](https://github.com/wj5666619/MiniToolbox/releases/latest/download/MiniToolbox.exe) | 单文件主程序，4,424,080 字节；Windows 10 / 11 |
| 压缩包 | [MiniToolbox_v20.0.0.7z](https://github.com/wj5666619/MiniToolbox/releases/latest/download/MiniToolbox_v20.0.0.7z) | 1,709,835 字节，含 exe 与 `皮肤.txt`，主题已内嵌 |
| 工具站离线包 | [ToolSite.zip](https://github.com/wj5666619/MiniToolbox/releases/latest/download/ToolSite.zip) | 23,958,757 字节；可选，放到程序目录可免首次下载 |
| SHA256 清单 | [SHA256SUMS.txt](https://github.com/wj5666619/MiniToolbox/releases/latest/download/SHA256SUMS.txt) | 主程序、7z 包、ToolSite.zip、update.json 与 SBOM 的 SHA256；清单不包含自身 |
| SBOM | [sbom.cdx.json](https://github.com/wj5666619/MiniToolbox/releases/latest/download/sbom.cdx.json) | CycloneDX 1.5；主程序、内嵌 DLL 与可选组件 |
| 全部版本 | [Releases](https://github.com/wj5666619/MiniToolbox/releases) | 全部 tag，可回退旧版 |

校验（v20.0.0）：

```
SHA256  cb48f7e69d0139ccb3d5dd8359f1ebfd34afea9edd8adfaf7c9b9cdbbb7e3a1c
```

批量校验可从 Release 下载 `SHA256SUMS.txt`，在同一目录执行：

```powershell
Get-Content .\SHA256SUMS.txt | ForEach-Object {
  $hash, $file = $_ -split '\s+', 2
  $actual = (Get-FileHash -LiteralPath $file.Trim() -Algorithm SHA256).Hash.ToLower()
  if ($actual -ne $hash.ToLower()) { throw "哈希不符：$file" }
  "OK $file"
}
```

> 程序使用自签名证书，作者本机可信；他人电脑首次运行可能提示「未知发布者」，属正常现象，可对照上面的哈希确认文件未被改动。

## 能做什么

| 分类 | 工具 |
| --- | --- |
| 系统 | 定时关机（可撤销 / 历史记录）、C 盘清理（分类勾选、删进回收站）、文件占用急救（Restart Manager）、新机硬件验收（屏幕 / 键鼠 / 电池）、保持唤醒 |
| 游戏 | Steam 进阶：库清单、价格与愿望单、节点测速 |
| 媒体 | 视频 / 音乐下载（B 站原生解析、多 P / 合集、封面与字幕）、去水印、录屏 / GIF 工坊、图片批量压缩 |
| 文件 | 批量重命名与格式转换、重复文件清理、单文件加密（.mtbx） |
| 效率 | 全局热键中心、局域网剪贴板、剪贴板历史、指令舱（Ctrl+K）、手机互传 |
| 资源 | 09 资源中枢：GitHub Release 扫描 / 分片 / 断点续传 / 三路镜像；Epic、GamerPower、CheapShark、GitHub、Steam 五源福利雷达；活动网卡体检与 HypoMux 检测；PARSE 链接解析、格式选择与顺序下载队列 |
| 工具站 | 88 个开源工具：图像、文档、开发、媒体、办公、生活、设计、安全、数据、硬件、趣味 11 类，带搜索与分类；离线包按需加载 |
| 扩展 | 插件仓库（内置示例 + 远程源 + 离线缓存） |

界面：墨海 / 霜白 / 云母三套材质，外观中心横向三卡预览、可切换、调 95–115% 缩放并跟随系统 DPI；旧主题配置会按名称安全迁移。

![外观中心：墨海 / 霜白 / 云母三卡预览](docs/assets/appearance_v1930.png)

![霜白工作台](docs/assets/workbench_white_v1930.png)

![云母工作台](docs/assets/workbench_mica_v1930.png)

## 设计系统

- **三套材质**：`Src/ThemeProfile.cs` 定义三套完整主题——墨海 / 霜白 / 云母，各自拥有独立背景、侧栏、页头、卡片、输入、描边与强调色；外观中心支持实时预览、方向键切换、95–115% 缩放与系统 DPI 跟随。总览见 [`docs/assets/themes_v1930.jpg`](docs/assets/themes_v1930.jpg)。
<img src="docs/assets/themes_v1930.jpg" alt="三套材质工作台总览" width="860">

![08 星河龙环启动画面](docs/assets/splash08_v1930.png)

- **基础规范**：[`设计系统/MASTER.md`](设计系统/MASTER.md) 与 [`设计系统/tokens.json`](设计系统/tokens.json)：语义色、字号、间距、圆角、5 类页面模板，以及控件状态与可访问性下限；三套材质沿用同一套语义令牌。
- **九页概念页面系统**：[`设计/静谧便当/README.md`](设计/静谧便当/README.md)：栖岚匣与鹤汀的双品牌九页矩阵，18 张 1440×1000 截图、2 张 3×3 总览、3×3 样张 HTML 与 ZIP。官网不再保留 design.html，实机以三套材质外观中心为准。
- **边界**：九页仍是双品牌概念页面系统；其中 09「链接解析」已在 v19.25.1 以资源中枢第 4 个 `PARSE` 页签接入实机，支持解析、格式选择、顺序下载队列与停止，但不接网盘、P2P 与第三方解析接口，也不绕过登录、付费墙或 DRM。

## 快速上手

1. 下载 `MiniToolbox.exe`，放到任意目录（建议非系统盘）。
2. 双击运行，首次启动有三步引导：功能概览 → 选主题 → 音效与托盘说明。
3. 顶部搜索框或 `Ctrl+K` 指令舱，输几个字就能跳到任意功能。

## 源码与社区

| 入口 | 用途 |
| --- | --- |
| [源码目录](Src) | 223 个 C# 文件：主窗口、各功能页、主题、音效、配置、诊断、策略、审计、验签 |
| [build.ps1](build.ps1) | 一键编译、可选签名、计算 SHA256、写 update.json、7z 打包 |
| [官网源码](docs/index.html) | GitHub Pages 静态站，含下载、功能矩阵、三套材质演示、08 启动画面、企业说明、校验与 FAQ |
| [资料中心](https://wj5666619.github.io/MiniToolbox/docs.html) | 站点页面、仓库文档、下载校验与支持渠道的统一索引 |
| [隐私与数据](https://wj5666619.github.io/MiniToolbox/privacy.html) · [安全政策](https://wj5666619.github.io/MiniToolbox/security.html) · [更新日志](https://wj5666619.github.io/MiniToolbox/changelog.html) | 便于阅读的站点摘要；完整字段仍以对应 Markdown 文件为准 |
| [CHANGELOG.md](CHANGELOG.md) | 按版本记录功能、修复与破坏性变更 |
| [CONTRIBUTING.md](CONTRIBUTING.md) | 构建环境、代码风格、提交与 PR 流程 |
| [GOVERNANCE.md](GOVERNANCE.md) | 角色、评审规则、发布权限、紧急绕过与回滚 |
| [ARCHITECTURE.md](ARCHITECTURE.md) | 组件、信任边界、数据流、更新链与威胁模型 |
| [UPSTREAM-SYNC.md](UPSTREAM-SYNC.md) | 全部功能与 GitHub 上游项目的许可、同步状态、已采用算法与不引入边界 |
| [PRIVACY.md](PRIVACY.md) | 本地数据清单、联网场景、保留周期与删除方式 |
| [SUPPORT.md](SUPPORT.md) | 支持渠道、响应目标、版本支持与企业支持边界 |
| [SECURITY.md](SECURITY.md) | 漏洞披露渠道、响应时限、安全基线与安全边界 |
| [企业信任中心](https://wj5666619.github.io/MiniToolbox/trust.html) | 治理、控制面、可核验入口、供应链与采购边界 |
| [LICENSE](LICENSE) | MIT；第三方组件许可见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md) |
| [Issues](https://github.com/wj5666619/MiniToolbox/issues) | Bug 报告与功能建议，附模板与日志要求 |
| [Telegram 用户交流群](https://t.me/wj5666619) | 使用问题、版本动态、更新通知与日常交流；敏感漏洞仍走私密安全公告 |
| QQ 用户群 `1090095824` | 使用问题、版本动态与日常交流；群号直接搜索加入，敏感漏洞不要发群 |
| [Actions](https://github.com/wj5666619/MiniToolbox/actions/workflows/build.yml) | Windows CI：每次 push / tag 编译并留存构建产物；tag 发布若 canonical `MiniToolbox.exe` 已存在则跳过签名与上传，否则必须配置 `CERT_PFX_BASE64`，避免未签名构建覆盖已发布资产 |

> 源码可读、可改、可自行构建；发布版二进制以 Releases 资产为准。构建需要 .NET Framework 4.x 自带的 `csc.exe`，不依赖 Visual Studio 或 NuGet。

## 企业部署

面向公司 / 机房 / 多台机器：策略可下发、敏感动作留痕、更新验签、安装卸载脚本化。个人用户不配置就完全不受影响。

| 文件 | 用途 |
| --- | --- |
| [企业信任中心](https://wj5666619.github.io/MiniToolbox/trust.html) | 部署模型、六个控制面、可核验入口、供应链、采购边界 |
| [ENTERPRISE.md](ENTERPRISE.md) | 采购核对清单、部署/回滚步骤、明确不提供的范围 |
| [企业管理指南.md](企业管理指南.md) | 策略字段、审计动作、验签规则、排障路径 |
| [部署.ps1](部署.ps1) | `-Install` / `-Uninstall` / `-Status` / `-MachinePolicy`，装到 `%LOCALAPPDATA%`，无需管理员 |
| [策略示例.json](策略示例.json) | 可直接改用的策略模板 |
| [GOVERNANCE.md](GOVERNANCE.md) | 角色、评审、发布权限、紧急绕过与回滚 |
| [ARCHITECTURE.md](ARCHITECTURE.md) | 信任边界、数据流、更新链与威胁模型 |
| [PRIVACY.md](PRIVACY.md) | 本地数据清单、联网场景、保留周期 |
| [SUPPORT.md](SUPPORT.md) | 支持渠道、响应目标与版本支持 |

策略读取顺序：`%ProgramData%\MiniToolbox\策略.json`（机器级）→ 程序目录 `策略.json`（程序级）。两者叠加且只收紧；程序级文件不能把机器级限制放宽。

```json
{
  "禁用在线更新": true,
  "禁用诊断导出": false,
  "详细日志": false,
  "禁用功能": ["video", "music"]
}
```

```powershell
.\部署.ps1 -Install -AutoStart   # 装到当前用户并开机自启
.\部署.ps1 -Status               # 版本 / 快捷方式 / 自启 / 卸载项
.\部署.ps1 -MachinePolicy        # 生成机器级策略模板（需管理员）
```

- 审计日志 `日志\审计.log`：启动退出、系统清理、一键重装、安装更新、拒绝更新、导出诊断包，1MB 滚动两份。
- 更新验签：`SHA256` 通过后还要比对证书指纹，和当前程序不是同一张证书直接拒绝。
- 发布供应链：当前 Release 附 `SHA256SUMS.txt`、`sbom.cdx.json` 与 Authenticode 签名；tag 必须与源码 `VER` 一致。
- 诊断包：关于页导出 zip（版本环境 + 最近日志 + 配置），不含聊天记录、密码库、剪贴板内容。
- 明确边界：不声称 ISO 27001 / SOC 2 / 等保认证，不替代企业 EDR、DLP、网络准入或合同 SLA。

## 本版改动（v19.46.1）

- 组件中心下载链路加固：默认直连 GitHub 官方 Release；直连 60 秒无进度自动切系统代理；代理仍无进度自动切 `gh-proxy.com` 加速镜像。三段都失败才提示失败，不再让界面停在「开始下载」。
- 临时文件改为 `资产名.part序号`：下载过程不再产生 0 字节正式缓存；成功后按 GitHub Release 资产的 `digest` 校验 SHA256，一致才改名为正式文件，校验不一致自动删除并换源。
- 并发保护：每次尝试分配 generation，超时、取消、旧回调不会互相覆盖状态；下载中四张卡片按钮统一禁用；退出/恢复时清理临时文件。
- 镜像只代理官方 GitHub 资产 URL，不引入第三方下载站；组件仍不随主程序分发，Winhance / MyDouyin / Mirbox / FluxDown 的许可证与上游来源不变。
- 构建：主程序 4,337,552 字节，7z 1,683,311 字节；主程序 SHA256 `c8c9e4418f8f068114abd5e7d63f94c049366a71081f3f158edc7b6b9111d589`；7z SHA256 `4a556cee46013fea454106b4417d9d498d2c0d04f29bb5a41b17cde43b2fc21b`；Authenticode Valid（`CN=MiniToolbox (wj5666619)`）。

## 历史版改动（v19.46.0）

- 资源中枢新增第五个页签「组件中心」：Winhance（539 项 Windows 调校，87.2 MB）、MyDouyin（七平台视频，28.1 MB）、Mirbox（压缩包挂盘，8.3 MB）、FluxDown（HTTP/FTP/BT/磁力/HLS/DASH，87.8 MB）四张官方原版卡片，统一提供下载、启动、项目主页与组件目录入口。
- 组件不随主程序打包；主程序保持约 4.14 MB；安装包类组件交给系统 UAC，便携包解压后启动。
- 霜白下补齐资源中枢页头三个直属 Label 的透明底，避免提示文字出现白色方块。

## 历史版改动（v19.44.0）

- 自动更新设置：新增 `Src\AutoUpdateCfg.cs` 与 `Src\AutoUpdateForm.cs`，入口在「关于 · 软件更新」版本卡的「自动更新」。可开关自动检查，频率支持每次启动、每天、每 3 天、每周；通道支持正式版与测试版，测试版缺少独立清单时自动回落正式版。
- 启动调度：`Program.cs` 的 25 秒静默检查接入同一套偏好，`ShouldCheckNow()` 按上次检查时间判断，成功后写回 `last`；关闭自动检查后不再在启动时联网比对，手动「立即检查」仍可用。
- 配置与兼容：设置写入 exe 同目录 `更新设置.txt`（auto / freq / channel / last），临时文件 + `File.Replace` 原子替换；覆盖安装 exe 时配置保留，删除文件恢复默认。面板采用无边框深色卡片、自绘胶囊开关，`AutoScaleMode.None` 固定像素布局，Win10 / 11 与 100–150% DPI 不挤压。
- 构建：主程序 4,313,488 字节，7z 1,677,128 字节；主程序 SHA256 `7925fb1aae54a68a36e68c9cb5d962ee3217376ce809162f727bd2f1d48ae230`；7z SHA256 `75a84c8afa9d10b5cee7827c9a04a16b2e4a74c20797da08352a0aeebd210a54`；Authenticode Valid。

## 历史版改动（v19.43.0）

- 全局语音听写：新增 `Src\DictationCore.cs` 与 `Src\DictationForm.cs`。按住 `Ctrl+Alt+D` 开始录音，松开后优先调用本机 Whisper（`-l auto`，中英混说）转写并粘贴回当前输入框；未装 Whisper 时回退 Windows 系统听写。录音 16 kHz / 单声道 / 16-bit PCM，识别与录音全程本地，不后台常驻，不上传音频；失败保留剪贴板并给出提示。
- 无损视频剪切 / 拼接：新增 `Src\VideoCutCore.cs` 与 `Src\VideoCutForm.cs`。FFmpeg `-map 0 -c copy` 默认不重编码，支持保留选中段、删除中间段、多段无损拼接；剪切点不在关键帧时提示会贴到最近关键帧，失败且手动勾选才允许重编码。测试输出 10.54 秒（目标 10 秒），删中段拼接输出 50.92 秒，视频与音频流均保留。
- PDF 页面管理：新增 `Src\PdfPagesCore.cs` 与 `Src\PdfPagesForm.cs`。缩略图预览、拖拽式排序、删页、90° 旋转、拆分与 qpdf 压缩，只另存新文件，原 PDF 不动；修复带 `..` 的路径被 WinRT 拒绝导致“读取失败”的问题。29 页 PDF 实测加载与压缩通过（776,142 → 745,096 字节）。
- 入口整合：增强工具中心新增三张卡片，标题更新为“三十二项本地能力”；语音页、PDF 工具箱、视频进阶页分别增加入口；热键中心新增 `dict` 项，默认 `Ctrl+Alt+D`。
- 构建：主程序 4,302,736 字节，7z 1,674,284 字节；主程序 SHA256 `7310772774673baa42c79d80ee3585e9138f6c0a8d56eede0b10030396c30733`；7z SHA256 `27277d7df742602db78b0d2cd795c876413e5d229ebb983c8065b90b96d5b68a`；Authenticode Valid。
## v19.42.0 · Windows 10 / 11 兼容性更新


- Windows 10 / 11 清单：新增 `app.manifest`，声明 `supportedOS` Win10 GUID 和 `asInvoker`，构建时用 `/win32manifest` 嵌入；系统不再按 Win8 兼容层把版本谎报成 `6.2.9200`，`Environment.OSVersion`、诊断日志与体检里的系统版本恢复真实 build。
- 兼容信息窗：关于页版本卡新增「兼容信息」入口，只读显示系统全名、build、x64/x86、manifest 状态、暗色标题支持与 OCR 语言数量；可一键复制报告，缺 OCR 语言包时直接打开 Windows 语言设置。
- 一键体检：新增「Windows 10/11 兼容」项。Win10 低于 1809 提示升级到 22H2；未装 OCR 语言包给出设置路径；Win10/11 正常时显示真实版本与 OCR 语言数。
- OCR 提示：识别失败时不再只写“未安装语言包”，改为给出 Windows 10/11 的「设置 → 时间和语言 → 语言和区域 → 添加语言 → 光学字符识别」路径。
- 兼容回退：保留 Win10 1809+ 的暗色标题 attr 19 / Win11 attr 20 双路径；DPI 仍按既有字体缩放和系统虚拟化运行，不改高分屏布局；不新增运行库、不写注册表、不需要管理员权限。
- 回归：窗体审计 86 个窗体 / 85 个审计，`ovf=6` 仍仅为 `EnhanceHubForm` 的 AutoScroll 画布误报，`clip=0 lowcontrast=0`；`/compatcheck` 输出真实系统为 Windows 11 Pro 26H2 · 10.0.26300.9974，manifest 已启用，OCR 1 种语言。
- 构建：主程序 4,255,120 字节，7z 1,659,378 字节；主程序 SHA256 `2817b1c8be15699ebe5e227df5f2af401f3182a54ae6e560198acf2ba5e0503a`；7z SHA256 `0f9a81741bfa9b779fff7102206a93d0e98eaebfbbc5fc1e046b000530b592b4`；Authenticode Valid。

## 本版改动（v19.41.0）

- OCR 框选：OCR 取字窗口新增「框选截图」，点一下即可在整屏上拖出矩形，只截需要识别的区域；主窗自动隐藏，Esc 取消，识别仍走本机 Windows.Media.Ocr，不上传图片。
- 局域网电脑 → 手机：局域网互传新增「发送文件到手机」，可多选文件直接放进「互传\发件箱」，重名自动加序号；手机刷新上传页即可在「从电脑下载」里点开；单文件超过 400 MB 会跳过并提示。
- 批量改名日期：日期模式从“统一套当天日期”改为读取照片 EXIF DateTimeOriginal / DateTimeDigitized，没有 EXIF 时退回文件修改时间，输出 `yyyyMMdd_HHmmss_原名`。
- 窗口增强：置顶、左右半屏、四分区、最大化 / 最小化、透明度、截图窗口、复制标题、保存 / 还原布局均已存在，本轮回归保留，不重复实现。
- 构建：主程序 4,244,368 字节，7z 1,655,841 字节；主程序 SHA256 `6c8abb2a3814b30316138e68c441d6799f53c955a20c0a32d4f429fbd841fb91`；Authenticode Valid。

## 本版改动（v19.40.0）

- Steam 成就库：参考 SAM / SamRewritten 的常用路径，把原来只能全库一键的流程补成“先选一款再处理”。成就页工具条新增「成就库」，打开后是页内选择器，不切页、不另开窗。
- 搜索与筛选：按游戏名或 AppID 实时过滤；可选「只看未全成就」，读取 `_achievement_progress.csv`（由「成就完成度」生成），没有统计文件时不做过滤。
- 列表与详情：显示游戏名、完成度 / 总成就、AppID、受保护标记、状态；选中一行后底部显示 `AppID · 保护数 · 进度`，并给出「解锁选中」「刷新」「关闭」。
- 单款解锁：复用已有直连通道，只对选中 AppID 执行；跑完立即复位单款限制，不会影响下一次全库。全库一键、旧游戏页、导出清单、打开上次报告、清空控制台、完成度统计均保留。
- 视觉修复：纸感主题下成就列表改为固定深色数据面，选中行、隔行底色、表头、计数与详情文字对比度统一；筛选勾选框在深色容器内不再白字消失。
- 构建：主程序 4,240,272 字节，7z 1,654,919 字节；主程序 SHA256 `db7c30f3d001c077687ef2a459a233e9dc49aa24b1115e685027571735fc41dc`；Authenticode Valid。

## 本版改动（v19.39.0）

- Steam 库价值：移除旧的 100 条抽样与“样本均价 × 全库条数”外推；改为按 AppID 访问 Steam 中国区 `appdetails`，一次最多 100 个批量核价，3 个后台线程并行，全库 920 条逐条覆盖。
- 统计口径：只汇总 `priced` 且 `final > 0` 的条目；免费、无价、未查到分别计数，不估算、不按 0 计入；界面明确“补全 / 重置成本，不是账号售价”。
- 界面：列头改为“国区现价”，价格显示 `final` 与折扣比例，按现价从高到低排序；顶部 40 条补全真实名称并缓存，后续扫描命中缓存约 2 秒完成。
- 缓存：`steam_price_cache_v2.txt` 改为 8 字段，旧 4/5 字段缓存直接忽略；有价 1 天、免费/无价 7 天、未查到 1 小时。
- 实测：本机 `D:\myq\steam` 920 条记录、298 条有价、515 条免费/无价、107 条未查到；总价 `¥24,351.76`，原价合计 `¥31,405.78`，库占 `244.4 GB`。旧页面 93 条样本均价 × 920 条得到的 `¥96,558` 已弃用。
- 构建：主程序 4,233,104 字节，7z 1,652,888 字节；SHA256 `7ccbbc5d1ecb3873425b48beeacb21b90fda7f4d307154b75aacdcf565750421`；Authenticode Valid。

## 本版改动（v19.38.1）

- 目标体积保护：目标 MB 不小于原文件时直接拒绝并提示，避免“压完反而更大”；目标需小于源文件，或改用质量优先。1MB 目标实测：720p 源 1.8MB → 946,860 字节（90%）。\n- 视频压缩重做：`Src/VideoCmp.cs` 改为 HandBrake 式两遍目标体积编码，按目标 MB 精算视频码率并预留音频 / 容器开销；新增 H.264 / H.265、CRF 18/22/26/30、快速 / 均衡 / 慢速、96/128/160 kbps 音频与限高。限高使用 `min(目标, 原高)`，720p 源不会被放大；输出 MP4 + faststart，保留视频与音频、剥离字幕 / 数据流。
- 转码 / 压缩窗口：`Src/EnhanceTranscode.cs` 新增编码、速度、音频三组控件；目标模式改走 `VideoCmp` 两遍核心，进度按百分比显示，完成后显示原文件比例。
- 批量压缩：`Src/VideoProForm.cs` 继续复用同一核心，目标体积与质量优先两条路径都获得两遍编码、音频码率与只降不升的限高；下载后自动压缩也同步。
- 构建：主程序 4,232,080 字节，7z 1,652,736 字节；SHA256 `cc1b095a79919c069b5146ccb322aacfa0f3f0ccac9600b77fc1e74ae128d7f0`；Authenticode Valid。

## 本版改动（v19.37.1）

- Office 元数据清理：docProps 清理后，重置 OOXML 内部 ZIP 条目的修改时间，避免原文件时间戳残留；正文、样式、关系与媒体不动。新增 ZIP 时间戳归一化测试，合成 OOXML 清理 emoved=8、条目时间全部 2000-01-01、正文保留、源文件不动。
- 构建：主程序 4,228,496 字节，7z 1,650,942 字节；SHA256 88ec76128820222d26c2b5218fbf48393f3a7b5915cecf664fca3d5204b5b3d9；Authenticode Valid。

## 本版改动（v19.37.0）

- 日常效率包：新增 `Src/OfficeMetaCore.cs` + `Src/OfficeMetaForm.cs`，清理 docx / docm / xlsx / xlsm / pptx / pptm 的作者、最后修改者、公司 / 管理器、自定义属性与创建 / 修改 / 修订时间；只改 `docProps`，正文不动，输出 `_clean` 文件，原文件保留。
- 数据格式工具箱：新增 `Src/DataToolCore.cs` + `Src/DataToolForm.cs`，支持 JSON 格式化 / 压缩、JSON ↔ CSV、XML 格式化；纯本地解析，不装 Python、不上传。
- 文件时间戳批量：新增 `Src/StampCore.cs` + `Src/StampForm.cs`，按文件夹批量设置或整体偏移创建 / 修改 / 访问时间；先预览、应用前确认、可撤销上次应用。
- 日常效率包入口：新增 `Src/DailyPackForm.cs`，在 2027 新工具包底部与 Ctrl+K 指令面板提供入口；已有二维码生成、端口与进程、屏幕取色 / 标尺不重复造。
- 构建：主程序 4,227,984 字节，7z 1,650,457 字节；SHA256 `22a6906e95f624fbc29845c1755511b68e1dbccdf556bf6590c994705b519a19`；Authenticode 状态 Valid。

## 本版改动（v19.36.1）

- 事件日志查看器：列表改为 `DarkListView` 全自绘，表头、数据行、隔行底色、选中态与空区统一深色；收起原生横向/纵向滚动条，滚轮浏览保留。
- 文件拆分 / 合并：每片大小改用 `NumberBox`，深色圆角输入槽与自绘上下三角步进器，保留 1–1024 MB 范围、键盘上下键和直接输入。
- 构建：主程序 4,190,096 字节，7z 1,639,841 字节；SHA256 `2c2c2ebe3bce4c106b973f8e7229db69f6c5a911e326ab90ec5737f7ac406801`；Authenticode 状态 Valid。

## 本版改动（v19.36.0）

- 文本 / 文件夹对比：新增 `Src/DiffForm.cs`。文本按行做 LCS 差异，目录递归比较大小与 SHA256；状态分为相同、大小不同、内容不同、仅左、仅右、无法读取；可忽略空白和大小写。单文件文本逐行着色，二进制只比哈希；只读，不覆盖原文件。
- 文件拆分 / 合并：新增 `Src/SplitJoinForm.cs`。按 MB 切片，生成 `原名.part001` 与 `原名.split.json`，清单记录整体 SHA256 和每片 SHA256；合并前逐片核对大小与哈希，再核对整体哈希，缺片、错片、整体不符都中止；先写 `.joining`，成功后才改名，不静默覆盖已有目标。
- 文件哈希基线：新增 `Src/HashBaselineForm.cs`。扫描目录生成 SHA256 基线 JSON，巡检输出新增、缺失、内容变化与仅时间变化；默认基线放在「文档\栖岚匣哈希基线\目录名.hash.json」，可导出 CSV；只读巡检，不删除目标文件。
- 图片元数据清理：新增 `Src/ExifCleanForm.cs`。JPEG 删除 APP1（EXIF / XMP）、APP13（IPTC）与 COM 注释；PNG 删除 `tEXt` / `zTXt` / `iTXt` / `eXIf` / `tIME`；不重新编码、保留 ICC，输出文件名加 `_clean`；会同时移除方向标记，界面提示先备份。
- 事件日志查看器：新增 `Src/EventLogForm.cs`。只读读取 Application / System / Setup / Security，按最近 1 小时 / 24 小时 / 7 天 / 30 天 / 全部、级别、Event ID 过滤，最多 200 / 500 / 1000 / 2000 条；详情区显示完整消息，可导出 CSV；不清理、不停用、不修改日志。
- ISO 挂载 / 卸载：新增 `Src/IsoMountForm.cs`。通过隐藏 PowerShell 调用 Windows `Mount-DiskImage` / `Dismount-DiskImage`，只读挂载，返回盘符并刷新 `DriveType=5` 光驱列表，可直接打开盘符；不安装第三方虚拟光驱，不写引导盘。挂载通常需要管理员权限，界面已提示。
- 增强工具中心扩到 26 项：`Src/EnhanceHub.cs` 改为 26 张卡、`Canvas + AutoScroll`，新增上述 6 张卡；窗口尺寸不变，卡片区可滚动，底部“整理内存 / 组件目录 / 关闭”固定。
- 搜索框命中修复：`Src/MainForm.Ui.cs` 的 `MakeInput` 增加透明命中层，单行输入框只有约 17px 编辑区，点击外圈槽位也会把焦点交给输入框；`Src/PaletteForm.cs` 打开全局搜索后强制 `Activate`、`Focus`、`SelectAll`。
- 构建：主程序 4,184,976 字节，7z 1,637,724 字节；SHA256 `e32e0d81ca314727249959ddae81d31aba660922119634fde4e9e386a8a26cb4`；已签名构建，Authenticode 状态 Valid。

## 本版改动（v19.35.4）

- 文件快速预览、卸载残留只读扫描、窗口四分区、命令面板四则运算计算器；工具包扩到 20 项；关于页反馈三条入口；版本卡只留更新日志；搜索框改为整条输入区可点击。
- 构建：主程序 4,096,512 字节，7z 1,619,565 字节；SHA256 `e51e0addc60ff00b9be0b9d4f546e222cac0225ed3aeeb0ea9d0f28811077c36`；未签名。
## 本版改动（v19.35.0）

- 视频下载新增 `Src/BilibiliCore.cs`：直接调用 B 站公开 Web API，支持 `b23.tv` 短链、`BV` / `av` 号与完整链接；解析标题、作者、分 P、封面、DASH 清晰度与字幕列表。
- 多 P / 合集：解析后下拉选择分 P，清晰度按高度排序并显示名称、编码与预估体积；封面预览、字幕与封面下载开关只在 B 站模式出现。
- 下载：DASH 音视频分离流用 FFmpeg 合并为 MP4；支持仅音频 MP3、单文件 durl 分段合并、SRT 字幕与封面保存；手动跟随 CDN 302，保留 Referer / Origin，修复部分分 P 403。
- 清晰度：匿名最高约 480P；新增 `bilibili_cookie.txt` 与「B站登录 / Cookie」弹窗，可读取账号有权访问的 1080P / 4K；不绕过登录、付费墙或 DRM。
- 构建：主程序 4,012,544 字节，7z 1,592,951 字节；SHA256 `f25e40cf8776ace49855088f10e70ba6cae493228e22074516ecf7493e6dccc6`；当前构建未签名。

## 本版改动（v19.33.1）

- 反馈与建议：关于页点击后弹出三入口——QQ 群（1090095824）/ 电报群、GitHub Issues、发送至作者邮箱；QQ 入口复制群号并尝试唤起客户端，失败时提示手动搜索。
- 版本卡：移除“复制版本号”按钮，只保留“更新日志”入口。
- 细节修复：关于页与反馈弹窗的关闭按钮改为无边框 `×`，避免部分主题下显示为方框。
- 构建：主程序 3,958,272 字节，7z 1,576,133 字节；SHA256 `5847424…d174d`；当前构建未签名。
## 本版改动（v19.33.0）

- 清理第二季：`CleanCore` 新增大文件、空文件夹、重复文件（大小分组 + SHA-256）、临时文件扫描；`CleanForm` 改为单一「开始扫描」+ 六种扫描类型，删除仍走回收站。
- 磁盘健康：`DiskCore` 读取 `Win32_DiskDrive` 与 `MSFT_PhysicalDisk`；smartctl 7.5 可选读取 NVMe/SATA 深度 SMART，非管理员会明确显示「未能读取 SMART 数据」与退出码，不误报成功。
- 全文搜索：`SearchCore` 解析 ripgrep JSON，支持忽略大小写、隐藏文件与 glob 过滤；`SearchForm` 列出文件、行号、内容与目录，双击用默认程序打开。
- 组件：smartctl 与 ripgrep 均按需下载到 `components`，下载后写 `README-COMPONENT.txt`；GPL 组件独立存放，不静态链接进 MIT 主程序。
- 构建：主程序 3,952,128 字节，7z 1,574,222 字节；SHA256 `db69916…e0952`；当前本地构建未签名。

## 本版改动（v19.31.0）

- 上游同步：KaTeX 0.16.22 → 0.19.1（MIT），离线 Markdown 页面公式 DOM、字体和 60 个字体文件全部回归通过。
- 构建链：7-Zip 26.04 → 26.06（Public Domain），用于 exe 的 7z 极限压缩。
- 重复文件：按 jdupes 的分层思路保留“大小 → 首段哈希 → 全文哈希”，新增卷序列号 + 文件索引识别，NTFS 硬链接不再被当成可释放重复。
- 图片压缩：按 Caesium / ImageMagick 的 EXIF 处理顺序，先纠正 Orientation 再缩放，手机竖拍照片不再被压成横图。
- 离线工具站：解压目录带版本号（`3top-88_v19310`），升级时不再因 WebView 占用旧目录而失败；旧目录会尽力清理。
- 构建：主程序 3,957,136 字节，7z 1,535,302 字节，ToolSite.zip 23,958,757 字节；SHA256 `db56b01e…b90a`；Authenticode Valid。

## 本版改动（v19.30.0）

- 文件加密：`FileCryptoCore.cs` 重写为 MTBX2 认证加密。版本化文件头 + PBKDF2-HMAC-SHA256（120,000 次，迭代数写入文件头）+ AES-256-CBC + HMAC-SHA256 Encrypt-then-MAC；全部先写临时文件再 `File.Replace` 原子换入；同路径加密/解密直接拒绝，篡改与错误密码不落明文；旧 MTBX1 文件保持可解密。
- 端口与进程：`PortCore.cs` 的 `ExecText` 改为异步读取 stdout/stderr，超时会真正 kill 并返回 `ERR 命令超时`；`KillPid/KillTree` 结束后用 `Process.GetProcessById` 验证进程确实消失，未消失返回失败和 taskkill 输出。
- 布局巡检：50 个独立窗体在 `/formaudit` 下 `ovf=0 clip=0`；10 个主页面在 100% / 125% / 150% 三档 DPI 下 `overflow=0 clipped=0 overlap=0`。09 资源中枢纳入 `CenterContent` 与 `UiAudit`，Release 卡标题/描述和 Token 输入不再压字。
- 离线工具站：补齐 `tools/template-tool/index.html`；修正 Markdown 工具 KaTeX 样式路径；新增 KaTeX 0.16.22 全套字体、`heic2any` 0.0.4 与 `UTIF.js` 3.1.0；88 个网页工具与 90 个 HTML 页面静态引用缺失为 0；离线包改用版本化缓存，旧包可离线兜底并在下次启动重试更新。
- 指令舱：拼音模糊用例从已下线的 `qdql`（清盘清理）更新为 `cpl`（C盘清理），`search_assert must_fail=0 fuzzy_fail=0`。
- 构建：主程序 3,957,136 字节，7z 1,535,302 字节，ToolSite.zip 23,958,757 字节；Authenticode Valid（`CN=MiniToolbox (wj5666619)`）；exe SHA256 `db56b01e9342e132e2e0352b3d614f35a1ffae302cbb4d2a67c89f4ac14fb90a`；7z SHA256 `86873f520ab88897a6f76b5fc31ab2015916c714e1cb55e1ea96b3c86aaf3ecf`。C# 文件总数仍为 154。

## 本版改动（v19.29.0）

- 三套材质：删除旧十套主题，收敛为墨海 `Liquid Obsidian`、霜白 `Liquid Pearl` 与云母 `Mica`。黑色为近黑蓝玻璃壳、冷青极光与紫蓝折光；白色为珍珠白内容区、深海军蓝玻璃壳、蓝粉折光；云母为暖白纸面、青灰玻璃与低对比描边。
- 外观中心：旧 5×2 十卡画廊改为横向三卡，95–115% 缩放与系统 DPI 跟随保留；旧主题配置按名称安全迁移到三套材质。
- 启动画面：固定 08「星河龙环」，不再随机抽取。`Src/SplashForm.cs` 改为 1000×600 全幅构图，镜头缓慢推进、龙环横移、星屑上浮闪烁、赤红晶核呼吸光；`08_星河龙环_启动.jpg` 作为 `SplashStarDragon.jpg` 嵌入 exe。
- 真实自检：签名、SHA-256、配置目录、磁盘余量、系统时间、启动位置与运行环境检查继续驱动启动进度与底部文案，没有额外假进度。
- 首页与会话：工作台按窗口宽度重排并铺满，Logo 右侧补回品牌名「栖岚匣」，顶部语言胶囊改为单次绘制，消除文字双影。
- 构建：主程序 3,947,408 字节，7z 1,531,055 字节；Authenticode Valid（`CN=MiniToolbox (wj5666619)`），SHA256 `da04fdd860967009de92e2386b2be427836e4b953ac7259c486fcc7015adbccf`；7z SHA256 `00104154d86fdd142a4d3c274f1bfb8c5e3c9282eb58bbf27ac667d59f60a8d2`。C# 文件总数仍为 154。
## 本版改动（v19.28.0）
- 文件指纹：一次顺序读取同时计算 SHA256 / SHA1 / MD5；支持拖放文件、粘贴官方摘要自动比对、双击复制摘要；全程本地计算，不打开网络连接。
- 大文件扫描：递归扫描所选目录，按 10 MB / 50 MB / 100 MB / 500 MB / 1 GB 阈值列出大文件；跳过 junction / symlink，支持停止、打开位置与 CSV 导出，全程只读。
- 接入方式：两项工具放入「电脑配置」页底部，并进入 Ctrl+K 指令面板；不新增页面，侧栏、快捷键、策略 gate 与 10 套主题保持不变。
- 构建：主程序 4,608,912 字节，7z 2,202,048 字节；Authenticode Valid（CN=MiniToolbox (wj5666619)），SHA256 `a380cd07…eaac9dc`。
- 兼容：10 套主题、10 个页面、09 资源中枢四页签、更新验签与侧栏搜索均保留；新增源码 2 个（`HashToolForm.cs`、`LargeFileForm.cs`），C# 文件总数 154。

### v19.27.0 改动
- 体积精简：启动画面精灵表与静态母图重新编码为渐进式 JPEG，`Src/SplashFrames.jpg` 1,135,680 → 776,690 字节，`Src/SplashArt.jpg` 150,390 → 74,638 字节；功能、页面与主题数量不变。
- 正式构建：主程序 5,024,656 → 4,589,968 字节（-8.65%），7z 2,633,978 → 2,197,064 字节（-16.6%）；签名 Valid，SHA256 `c296d71b…470fff3`。
- 09 资源中枢：RELEASE 分片下载、RADAR 五源福利雷达、LINK 网卡体检与 PARSE 链接解析四页签保留；PARSE 支持公开链接解析、格式选择、单 worker 顺序队列、停止与断点续传。
- 十套主题：曜石黑 / 深潜蓝 / 苔原绿 / 余烬橙 / 鸢尾紫 / 冷银灰 / 赤霞酒红 / 黄铜棕 / 冰川白 / 纸白全部保留；外观中心画廊、方向键切换、95–115% 缩放与系统 DPI 跟随不变。
- 界面收口：侧栏分组标题（常用 / 工具 / 系统 / 资源）稳定置顶，选中项去掉重复描边；资源中枢页签改为同页底色的分段胶囊，空态固定高度，进度条 / 百分比 / 按钮重新对齐；右上语言胶囊与 30px 窗口按钮统一为描边样式。

### v19.26.0 改动
- 界面从两套皮肤扩展为十套完整主题，每套拥有独立背景、侧栏、页头、卡片、输入、描边与强调色；`Src/ThemeProfile.cs` 提供统一语义令牌。
- 外观中心改为十主题画廊：点卡片即时预览、方向键移动、95–115% 缩放并跟随系统 DPI；应用并重启后全程序生效。
- 页面结构收敛为 9 个功能页 + 09 资源中枢，版本号只在左上 Logo 下方显示；侧栏品牌卡不再重复，搜索框保留。
- 纸白 / 冰川白两套浅色主题单独校正文字对比度、描边与悬停态；深色主题保持低饱和画布与单一强调色。

### v19.24 改动
- 首启三问：第一页改成“电脑熟练度 / 主要用途 / 最想先解决什么”三组单选，答案写入本机 `配置.json` 的 `beginner.*`；点“跳过”或按 Esc 只关闭引导，不写保存时间。
- 首页新手任务：移除快捷关机四连，换成“C 盘满了 / 新机开荒 / 软件装不上 / 网络连不上”4 张场景卡；按三问痛点排序，编号按当前顺序生成，点击直接进入对应焦点的只读体检。
- 只读一键体检：9 项检查（系统与内存、C 盘、临时文件、启动项、安全软件、网络、安装环境、设备状态、待重启更新），评分 `100 - 建议*15 - 注意*6`；只读、不清理、不下载，先看清问题再决定是否处理。
- 体检窗体：深色 / 纸感双皮肤实色背景，去除横向滚动条，评分与摘要不再重叠；行宽收窄、Tooltip 跟随皮肤，弹出后 300ms 内忽略“去处理”，避免场景卡点击的抬手误触。
- 首启皮肤页：皮肤卡固定纸白卡面与深墨标题，不再跟随被主题改写的 `Bg`；两页说明同步缩短，660×470 下完整可读。
- 主程序 5,097,360 字节，7z 包 2,666,910 字节；签名 Valid，SHA256 `e8997295…1246f5c`，SBOM 与更新清单同步为 v19.24。

### v19.23.1 改动
- 应用图标改为“玄绿赤印”融合稿：墨绿底、朱砂圆印、象牙白龙环、暖金工具箱；生成 16–256 px 多尺寸 ICO，任务栏与资源管理器可读。
- 官网图标统一为极简朱砂印：favicon.ico（16/24/32/48）、favicon-32、favicon-192/512、Apple Touch 180、PWA 192/512、品牌标 128；新增 `site.webmanifest`，OG 封面换成“单龙横贯”。
- 启动画面改为“单龙横贯”：1200×720 背景嵌入 exe（`Src/SplashArt.jpg`），水墨龙从工具箱升起、穿金色龙门、尾部化星河；标题、进度与阶段文案仍由 `SplashForm` 实时绘制，保留淡入/停留/淡出。
- 图标去黑边：应用图标从黑色方形底改为透明圆形徽记，16–256 px 十档全部重做；桌面、任务栏、窗口与快捷方式统一为无黑边圆印。
- 主程序 5,060,496 字节，7z 包 2,654,378 字节；签名 Valid，SHA256、SBOM 与更新清单已同步。

### v19.21 改动
- 新增 09「资源中枢」：侧栏新增“资源”组，RELEASE 下载 / RADAR 雷达 / LINK 网卡 三页签收进一个原生页面，页面总数变为十页。
- RELEASE 下载：输入 `owner/repo` 扫描公开 Release 与全部资产，按 Windows / macOS / Linux / Android / 其他归档；4/6/8 分片、`.part` 断点续传，直连失败自动切 `gh-proxy.com` / `ghproxy.net` / `gh-proxy.org` 镜像，Token 只存在进程内。
- RADAR 雷达：Epic、GamerPower、CheapShark、GitHub、Steam 五源并行采集，规则分类 + 本地 `radar_cache.json`；不依赖 AI、账号、Node 或 Docker。
- LINK 网卡：枚举 Up、非 Loopback / Tunnel 的活动网卡，显示 IPv4、网关、速率并测网关 / 公网延迟；只检测本机 HypoMux 安装并提供启动 / 官网入口，不内置 Wintun 或 sing-box 内核。
- 兼容性修复：`JavaScriptSerializer` 嵌套数组返回 `object[]` 时雷达列表为空，统一 `HubList` 兼容 `ArrayList/object[]/IList`；真实下载 `notepad-plus-plus` x64 MSI，分片拼接后 SHA256 与 GitHub digest 完全一致。
- 主程序 3,443,600 字节，7z 包 1,255,856 字节；签名 Valid，SHA256、SBOM 与更新清单已同步。

### v19.20 改动
- 纸感皮肤的 Steam 成就控制台恢复深墨底，标题、日志、空状态和进度条不再整块变白。
- 保存纸感皮肤后重启，功能色块不再沿用便当冷色：纸感改暖铜 / 赭石 / 苔绿，便当改深青 / 钢蓝 / 紫。
- 九个页面编号与侧栏顺序统一；音效关闭再开启可正常发声，“成功 / 完成”试听拆成两个事件；首页无任务时“取消当前任务”禁用并显示“暂无进行中的任务”。
- 空闲状态全页防误触：首页快捷关机、定时页开始 / 立即执行在任务中禁用，取消按钮在无任务时禁用；内存占比按已用 / 总量计算，避免 12.7 GB / 31.8 GB 却显示 39% 的口径不一致。
- 外观设置由五张缩略图收敛为两套，重排主题包与缩放区，去掉大片空白；官网皮肤网格同步改两列，390px 移动端无横向溢出。
- 主程序 3,388,304 字节，7z 包 1,239,069 字节；签名 Valid，SHA256 与更新清单已同步。
### v19.18 改动

- 启动瞬间页头一道约 650ms 的柔光从左侧扫到右侧后收掉；不改变窗口透明度，亚克力、纸感与五套皮肤保持原样。
- 窗口左缘补 1px 低亮度收边，与页头、状态条的横线接成同一个框；深色取青绿色，纸感取暖铜色。
- 只做启动与边缘光，布局、功能、快捷键、更新与校验链路均不变。
- 主程序 3,381,648 字节，7z 包 1,238,147 字节；更新清单、SHA256 与 SBOM 已同步。

### v19.17 改动

- 首页磁贴悬停改为 16ms 缓动：移入渐亮、移出渐暗，不再瞬间跳色；鼠标经过磁贴内的文字时不会误判为离开。
- 页头按上午 / 下午 / 晚上显示问候，首次打开更像被接待；磁贴补上 `Alt+数字` 直达提示。
- 只做交互质感升级，功能、五套皮肤、纸感与深色视觉语言不变。
- 主程序 3,380,112 字节，7z 包 1,237,252 字节；更新清单、SHA256 与 SBOM 已同步。

### v19.16 改动

- 工作台移除「实用工具」磁贴与独立小窗，托盘移除「主题色」菜单；`主题色.txt` 的读取、保存与同步一并删除。
- 工具站磁贴改为首页整行，避免左侧空洞；五套皮肤与皮肤色相联动保持原样。
- 官网同步改为 26 项原生工具、系统 / 媒体 / 文件 / 效率四类能力；移除旧的「05 实用」入口。
- 主程序 3,377,552 字节，7z 包 1,236,862 字节；更新清单、SHA256 与 SBOM 已同步。

### v19.15 改动

- 体积精简：主程序从 26.08 MB 降到 3.37 MB，7z 包 1.23 MB；88 个工具的 22.7 MB 离线包不再内嵌。
- 工具站改为按需加载：优先读程序目录 `工具站.zip` / `ToolSite.zip` / `site.zip`，没有就从官网 Pages 下载并缓存，失败会提示手动放置。
- 清理旧版本 7z、测试 exe、临时编译目录、调试截图、诊断包、重复封面、重复工具站包与可再生成的组件缓存，项目目录从 386.9 MB 降至 64.4 MB。
- FFmpeg / 视频组件包改为官网 Pages 按需下载，首次使用视频功能时自动部署，之后本地复用。
- 原有控制中心、任务中心、皮肤、音效和更新链路保持不变。

### v19.13 改动

- 工作台「全部功能」新增「工具站」磁贴，独立深色窗口打开，整站 88 个开源工具离线可用。
- 覆盖图像 / 文档 / 开发 / 媒体 / 办公 / 生活 / 设计 / 安全 / 数据 / 硬件 / 趣味 11 类，自带搜索与分类，首页点卡片即用。
- 全部在本机 WebView2 内核运行，文件不上传服务器；首次打开解压约 45 MB，之后离线秒开，todo / habit 等本地数据保留。
- 工具站源码为 MIT 许可（3top.top / e-CNY），离线包内保留 LICENSE 与来源说明，只把唯一外链预览图换成本地文件。
- 该版曾因离线资源全部进单文件，主程序由 2.2 MB 增至 26 MB；v19.15 已将工具站外置并按需加载。

### v19.12 改动

- 「反馈与建议」现在把诊断包发到 m18371900557@163.com，不再只提示“发给开发者”。
- 点「是」后自动复制邮件正文（版本、Windows 版本、诊断包路径、问题模板）并打开邮箱：有桌面邮件应用直接开写信窗口；没有则打开 163 网页邮箱。
- 诊断包需在邮件里手动作为附件添加；导出、审计与策略开关保持不变。

### v19.11 改动

- 工作台新增「实用工具」磁贴，点开独立深色小窗，六件常用小工具集中在一处。
- 文件哈希校验：MD5 / SHA-1 / SHA-256 / SHA-512，支持粘贴官方哈希一键比对。
- 图片取色与配色：点图任意位置取色，载入即提取 10 色主色板，复制 HEX。
- 电子印章：环形文字、五角星、做旧质感，支持朱红 / 深蓝 / 墨黑与透明 PNG 导出。
- 图片 Base64 双向互转、Unix 时间戳双向换算、16 位强随机密码批量生成；全部本机内存完成，不联网、不上传。
- v19.9 企业能力保留：策略、审计、更新验签、部署脚本不变。

### v19.10 改动

- 下线「投递文件」：侧栏入口、整窗拖放与投递遮罩一并撤掉。
- 文件拖进窗口不再触发分流跳转，需要处理文件时进对应功能页选择。
- 「开机自启」「关闭进托盘」两个开关上移，补上原投递卡片的位置，侧栏不再留空档。

### v19.9 改动

- 企业策略：程序目录或 `%ProgramData%\MiniToolbox\策略.json` 可禁用在线更新、禁用诊断导出、禁用指定功能页、强制详细日志；被禁用的页在侧栏与 `/go:` 跳转时都会被拦下。
- 审计日志：`日志\审计.log` 记录启动退出、系统清理、一键重装、安装更新、拒绝更新、导出诊断包，1MB 滚动两份。
- 更新包验签：除 SHA256 外，还校验新包证书指纹必须与当前程序一致，不一致或未签名直接拒绝。
- 企业部署：`部署.ps1` 支持安装 / 卸载 / 状态 / 机器级策略模板，装到 `%LOCALAPPDATA%`，注册开始菜单与「应用和功能」卸载项，无需管理员。
- 主程序补上文件版本号（19.9.0.0），资源管理器、任务管理器、卸载列表都可见。

详见 [企业管理指南.md](企业管理指南.md)。

### v19.8 改动

- 全仓 1,182 处空 `catch {}` 接入统一忽略日志：默认零开销（一次布尔判断即返回），只有配置里 `diagVerbose=true` 才逐条写 TRACE。
- 详细日志带位置：`已忽略 MainForm.Ui.cs:3837 | NullReferenceException: ...`，排障直接跳文件行，不用再猜哪里被吞。
- `MainForm.cs` 由 23,926 行拆成 6 个 partial 文件：界面构建与页面切换、Steam 解锁与工作台、首页与 Steam 价值、电脑配置/去水印/下载/音乐、壁纸与动效。
- 拆分后日志标签自动重算到新文件与真实行号，拆文件不影响日志可读性；编译产物与界面行为与 19.7 一致。
### v19.7 改动

- 统一诊断日志：`日志\栖岚匣.log` 分级记录，1MB 自动滚动保留 3 份；路径、用户名与令牌样式落盘前脱敏。
- 启动头一次写齐版本、系统、.NET、屏幕与工作区、启动参数、启动耗时，排查不用再问用户环境。
- 崩溃窗口升级：错误摘要 + 「重新启动 / 打开日志 / 复制诊断 / 继续使用」，后台线程异常退回系统提示，不再只是一个是/否框。
- 配置原子写：先写 `.tmp`，再 `Replace` 成正式文件并留 `.bak`；JSON 损坏时隔离为 `配置_损坏_*.json` 并从备份恢复，原因进日志。
- 启动自检：磁盘剩余、从临时目录运行、系统时钟异常、配置目录状态、单实例互斥体失败降级，全部只记录不打断启动。
- 关于页「反馈与建议」改为导出诊断包 zip：版本与环境 + 最近日志 + 配置，一个文件即可反馈。
- 更新链路留痕：候选源数量、SHA256 校验失败、每个源的下载失败、替换就绪都写日志。

### v19.6 改动

- 窗口位置记忆：退出时记录 x / y 与最大化状态，下次启动回到原处；屏幕变化或坐标越界时自动回主屏居中。
- 双击标题栏最大化 / 还原，按工作区尺寸展开，不盖任务栏；无边框窗体下也保持内容列居中。
- 单实例唤醒：再次双击 exe 不再弹提示框，直接激活已运行窗口；新增 `/go:槽名` 参数可直接落到指定页（如 `/go:clean`、`/go:music`）。
- 音效面板夜间静默时段可自定义：起止整点用深色时间菜单选择，写入 `音效夜间时段.txt`；`Esc` 先关面板、再退回工作台。
- 外观面板新增四套主题包（静谧便当 / 赛博霓虹 / 弹性色块 / 纸感手绘），皮肤与音色一次切换。
- 关于页新增「官方网站」入口，可直接打开看截图与更新日志。

### v19.5 改动

- 侧栏与功能卡图标底板统一到青绿 / 青 / 蓝 / 灰蓝一套冷色系，不再出现红黄粉混色。
- 右上角语言胶囊、最小化、关闭统一为同款圆角底板、同高 32px，悬停统一提亮。
- 功能卡图标与标题纵向对齐修正，文字块整体下移 3px，64px 卡高内视觉居中。

### v19.4 改动

- 工作台重排：壁纸只在页面上半部露脸，下半部渐隐压深，文字与卡片不再被背景照片干扰。
- 快捷开始分出层级：30 分钟为主按钮实心，1 小时 / 今晚 22:00 为次级，取消改为低调的灰字按钮。
- 最近使用去掉[跳转：]前缀、右侧加箭头；功能卡悬停出现同色箭头，说明字号 7.5改8。
- 内存卡副标题由[已用 x / y GB]改成[共 y GB · 占用 x%]，不再和主数字重复。

### v19.3 改动

- 新增官方网站：<https://wj5666619.github.io/MiniToolbox/>，含下载、功能、皮肤、实拍截图、更新日志与构建说明。
- 关于页「源码与编译」重写：给出仓库与官网地址、源码结构、`build.ps1` 与 csc 命令。

### v19.2 改动

- 精简增强中心：16 张卡收到 13 张，「隐私痕迹清理」「v7.1 七项新工具」「v7.2 五项新工具」入口撤下。
- v7.2 只保留高清录屏；页头副标题与指令舱同步去掉对应条目。

## 自动更新

启动 25 秒后后台读取仓库根目录的 `update.json`，比对 `version`；有新版本则按 `url` 下载，校验 `size` 与 `sha256`，通过才替换并重启。清单支持多源，校验失败自动换下一个源。

## 从源码构建

需要 .NET Framework 4.x 自带的 `csc.exe`，无需 Visual Studio、无需 NuGet。构建前确认根目录存在 `MiniToolbox.ico`、`Src\SplashArt.jpg`、`Src\SplashFrames.jpg`、`sam_tool.zip`、`clean_tool.zip`，以及 `refs\WV2Core.dll`、`WV2WinForms.dll`、`WV2Loader32.dll`、`WV2Loader64.dll`；输出为 `小工具箱.exe`，并把版本、大小、SHA256 写入 `发布\update.json`（克隆仓库无 `发布\` 时写入根目录 `update.json`，不会自动发 Release）。

```powershell
.\build.ps1          # 编译 → 签名 → 算 SHA256 写 update.json → 7z 打包
.\build.ps1 -NoSign  # 跳过签名，适合本地验证
```

> 仓库源码对应 v20.0.0；Release 里的二进制是已发布构建。自行构建的 exe 版本号与哈希可能不同，请以自己的 `update.json` 为准，不要覆盖官方发布资产。

`build.ps1` 已包含全部 `Src\*.cs`、WebView2 引用与 10 项内嵌资源；不要只手编 `定时关机.cs`，否则会缺类型和资源。需要手工排查时，以 `build.ps1` 的 `csc` 参数为准。

## 目录

```
定时关机.cs          入口、主窗口骨架、RoundBtn 自绘控件
MiniToolbox.ico      应用图标（龙脊折线，16–256 px）
Src\               199 个源文件（各功能页、主题、音效、配置、诊断、策略、审计、验签）与 SplashArt.jpg / SplashFrames.jpg
docs\              官方网站静态页（GitHub Pages 发布目录，含三套材质演示、资料中心、隐私、安全、更新日志与信任中心）
设计系统\           产品实机设计规范：MASTER.md、tokens.json、5 类页面模板
设计\静谧便当\      九页概念页面系统：双品牌 HTML、18 张截图、3×3 总览与 ZIP
refs\              WebView2 托管 DLL（编译引用 + 内嵌资源）
发布\              本地发版工作区（不上传；根目录 update.json 才是线上清单）
.github\           Actions 构建与 Issue / PR 模板
部署.ps1           企业安装 / 卸载 / 状态 / 机器级策略模板
策略示例.json       企业策略模板
企业管理指南.md     策略字段、审计动作、验签与排障说明
build.ps1          一键构建
LICENSE            MIT 许可证（原始代码）
THIRD-PARTY-NOTICES.md  第三方组件与许可说明
```

## 常见问题

**需要安装吗？** 不需要，单个 exe，退出不写注册表；卸载直接删文件。

**会联网吗？** 只在检查更新、查 Steam 价格、下载你指定的内容时联网；剪贴板、清理记录、配置均只存本地。

**支持哪些系统？** Windows 10 / 11 为主，Win 8.1 可运行。

## 安全与许可

- **安全披露**：请不要用公开 Issue 提交可被利用的漏洞；按 [SECURITY.md](SECURITY.md) 的私密渠道联系，附最小复现与版本号。
- **校验发布包**：只从 Releases 或官网下载，下载后核对页面公布的 SHA256；自签名证书只用于作者发布链路，不替代哈希校验。
- **源码许可**：原始代码采用 [MIT](LICENSE)。仓库内嵌或按需下载的第三方组件（如 Light-Help、FFmpeg、7-Zip、工具站项目）沿用各自许可证，详见 [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md)。
- **二次分发**：请保留出处、许可证与第三方声明；自签名证书不随代码分发，自行构建的版本请自行签名。

- Issues：<https://github.com/wj5666619/MiniToolbox/issues>
- 官网：<https://wj5666619.github.io/MiniToolbox/>
- 资料中心：<https://wj5666619.github.io/MiniToolbox/docs.html>
- 隐私与数据：<https://wj5666619.github.io/MiniToolbox/privacy.html>
- 安全政策：<https://wj5666619.github.io/MiniToolbox/security.html>
- 更新日志：[CHANGELOG.md](CHANGELOG.md) · 站点摘要：<https://wj5666619.github.io/MiniToolbox/changelog.html>
- QQ 用户群：`1090095824`
- 贡献指南：[CONTRIBUTING.md](CONTRIBUTING.md)
- 企业管理指南：<https://github.com/wj5666619/MiniToolbox/blob/main/企业管理指南.md>
- 部署脚本：<https://github.com/wj5666619/MiniToolbox/blob/main/部署.ps1>
- 策略模板：<https://github.com/wj5666619/MiniToolbox/blob/main/策略示例.json>









