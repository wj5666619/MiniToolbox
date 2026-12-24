# 栖岚匣 · PerchMist

> Windows 10 / 11 单文件工具箱。只进行功能迭代与 Bug 修复补丁，不再新增独立工具品类。

## 它是什么

栖岚匣（PerchMist）把常见的 Windows 小事收进一个约 5.1 MB（5,322,512 字节）的单文件程序：

- **磁盘与文件**：C 盘清理、大文件扫描、重复文件、空文件夹、文件指纹、哈希基线、拆分 / 合并、文件加密。
- **Steam**：库价值估值、成就管理、愿望单降价、游戏库统计。
- **视频与音频**：视频 / 音乐下载、无损剪切与拼接、视频压缩、格式转换、去水印。
- **屏幕与输入**：截图、录屏、滚动长截图、桌面贴图、OCR、全局听写、热键与鼠标手势。
- **系统与效率**：系统激活（授权状态 / 密钥 / 在线激活）、定时关机、保持唤醒、端口与进程、事件日志、ISO 挂载、局域网互传、批量改名。
- **资源中枢**：Release 批量下载、五源福利雷达、网卡体检、链接解析、组件中心。
- **下载**：多线程分段下载与续传、BT（magnet / 种子）、视频下载（yt-dlp）、网页抓取与 RSS、剪贴板监听、浏览器接管。
- **网页工具**：88 个离线网页工具，首次打开按需下载。

共计 **36 项原生工具 + 88 个网页工具**（网页工具首次打开按需下载约 24 MB，之后本地缓存秒开），墨海 / 霜白 / 云母三套材质可切换；界面是**工具坞单窗**，所有小工具在主窗口内切换并带返回栈，不再多开窗口。

- **适合**：想把清盘、关机、看图、下载、录屏、成就、传文件这些零碎事收进一个程序的普通用户与运维；核心功能本地运行，不联网也能用。
- **不适合**：需要云端同步、多人协作或集中管控的场景——本程序不写注册表、不留后台服务、不采集遥测。

## 界面

工具坞单窗：左侧分类手风琴，右侧是工具内容区，带返回栈与 `Esc` 回退（v20.8.6 实拍）：

![工具坞](docs/assets/workbench_v2086.png)

墨海 / 霜白 / 云母三套材质，一键换整体观感：

![三套材质](docs/assets/themes_v1930.jpg)

媒体工作室：下载队列、剪切拼接、压缩与转格式在同一条链路上：

![媒体工作室](docs/assets/media-studio-v20.png)

## 下载

| 文件 | 大小 | 说明 |
| --- | ---: | --- |
| [MiniToolbox.exe](https://github.com/wj5666619/MiniToolbox/releases/latest/download/MiniToolbox.exe) | 5,322,512 字节（5.1 MiB） | 单文件主程序，Windows 10 / 11，双击即用 |
| [MiniToolbox_v20.8.7.7z](https://github.com/wj5666619/MiniToolbox/releases/latest/download/MiniToolbox_v20.8.7.7z) | 1,982,723 字节 | 主程序压缩包，适合离线拷贝 |
| [全部版本](https://github.com/wj5666619/MiniToolbox/releases) | — | 历史 Release、校验和与 SBOM |

当前版本 **v20.8.7**。主程序 SHA256：`0fcfdd8b3f6f483e39d562e2fd87a24e66fe7ad03d12c431b5c81d88ec2ba874`  
7z SHA256：`f95c9daecac3300d2b1d320206ab77dc112c307187b172abb20ef93b8dabd58d`  
Authenticode：`Valid`（项目自签名证书，不在公共 CA 信任链）。

## 快速上手

1. 下载上面的 `MiniToolbox.exe`，放进一个**不在 Steam 安装目录、不需要管理员权限**的文件夹，双击运行。
2. 首次启动会走一遍引导（选材质、是否开机自启、更新源），之后所有小工具都在主窗口左侧的**工具坞**里。
3. 要用网页工具时，第一次打开会按需下载约 24 MB 的离线站点，之后走本地缓存。
4. 更新在「关于 · 软件更新」里：多源并发探速后下载、带 SHA256 校验，失败可回退到上一个版本。

## 隐私

不写注册表、不留后台服务、不采集遥测；联网只发生在「下载组件 / 网页工具 / 更新程序」这三件事上，下载内容与解析结果都留在本机。完整说明见 [PRIVACY.md](PRIVACY.md) 与[信任中心](https://wj5666619.github.io/MiniToolbox/trust.html)。

## 维护说明

- **维护范围**：只做功能迭代与 Bug 修复补丁（v20.1.0 的「下载中心」、v20.2.0 的侧栏导航改版、v20.2.1 的更新下载重写、v20.3.0 的系统激活页、v20.4.0 的剪贴板历史改版与显示守卫都属此范围内的迭代）；不新增独立工具品类，不接第三方解析接口。
- **版本线**：v20.x 的逐条改动见 [CHANGELOG.md](CHANGELOG.md) 与[官网更新日志](https://wj5666619.github.io/MiniToolbox/changelog.html)；这里只保留当前形态——单 exe、工具坞单窗（v20.7.0 起所有小工具收进主界面，不再多开窗口）。
- **仓库保持 Public**：源码、文档、构建脚本与历史 Release 均可查阅、下载。
- **代码仍可使用**：项目以 MIT 许可开放，任何人可以自行编译、修改或分发，但请保留版权与许可声明。
- **为什么收窄**：功能已基本够用，横向铺开新品类的维护与兼容成本过高，纵向打磨与修缺陷更划算。
- **不写注册表、不留后台服务、不默认安装驱动**：需要的大组件按需下载，核心功能本地运行。

## 从源码构建

需要 Windows、.NET Framework 4.x 的 `csc.exe`；仓库已带 `refs/`、`app.manifest` 与图标资源。

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

- `-NoSign`：跳过签名，产出未签名 exe。
- `-NoPack`：只编译，不生成 7z。
- 构建脚本会递归编译 `Src/**/*.cs`，校验版本号，写入 `发布\update.json`，再调用 7zr 打包。

## 仓库结构

```text
Src/                 219 个 C# 源文件（Core / DownloadKit / Engines）
定时关机.cs           主入口
build.ps1            编译、签名与打包
docs/                官网静态站点（GitHub Pages 从这里发布）+ 架构、模块图、验收与安全文档
refs/                WinMD 与 WebView2 引用
app.manifest         Windows 10 / 11 应用清单
```

## 文档

- [v20.0.0 验收报告](docs/PREVIEW-v20.0.md)
- [架构说明](docs/ARCHITECTURE-v20.md)
- [模块地图](docs/MODULE-MAP-v20.md)
- [更新日志](CHANGELOG.md)
- [官网](https://wj5666619.github.io/MiniToolbox/)
- [安全与信任中心](https://wj5666619.github.io/MiniToolbox/security.html)

## 许可

[MIT License](LICENSE)。Copyright (c) 2026 wj5666619 / MiniToolbox contributors。

## 归档

本项目参考过开源社区的工具组织方式与交互思路，其中部分能力与 [Tools3000](https://github.com/yuan278501381/Tools3000) 做过行为层面的同步；未复制其 GPL-3.0 源码，相关实现均按本仓库 MIT 许可独立完成。

第三方组件（qpdf、ripgrep、smartmontools、Whisper、FFmpeg、yt-dlp、7-Zip 等）按需下载，各自遵循原许可证；完整清单见 Release 中的 `sbom.cdx.json` 与 `SHA256SUMS.txt`。