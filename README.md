# 栖岚匣 · PerchMist

> Windows 10 / 11 单文件工具箱。`v20.1.0` 追加了下载中心；v20.0.0 之后的其余功能已冻结，仓库主体保持归档。

## 归档说明

- **2026-12-06 发布 v20.0.0 后停止更新**：不再新增功能，不再处理新的 Issue / PR，不再主动发版。
- **仓库保持 Public**：仅用于保留源码、文档与历史 Release；代码、构建脚本和已发布二进制仍可查阅、下载。
- **2026-12-13 以 v20.1.0 追加「下载中心」**：分段下载 / BT / 视频 / 网页抓取 / 浏览器接管，位于 `Src/DownloadKit/`；这是 v20.0.0 之后唯一的例外版本，其余仍按归档处理。说明见 `docs/下载中心-MDM对照与实施.md`。
- **代码仍可使用**：项目以 MIT 许可开放，任何人可以自行编译、修改或分发，但请保留版权与许可声明。
- **为什么归档**：功能已完成收口，继续扩展会带来更高的维护与兼容成本；后续只保留历史版本，不再进行迭代。
- **不写注册表、不留后台服务、不默认安装驱动**：需要的大组件按需下载，核心功能本地运行。

## 它是什么

栖岚匣把常见 Windows 小事收进一个约 5.00 MB 的单文件程序：

- **磁盘与文件**：C 盘清理、大文件扫描、重复文件、空文件夹、文件指纹、哈希基线、拆分 / 合并、文件加密。
- **Steam**：库价值估值、成就管理、愿望单降价、游戏库统计。
- **视频与音频**：视频 / 音乐下载、无损剪切与拼接、视频压缩、格式转换、去水印。
- **屏幕与输入**：截图、录屏、滚动长截图、桌面贴图、OCR、全局听写、热键与鼠标手势。
- **系统与效率**：定时关机、保持唤醒、端口与进程、事件日志、ISO 挂载、局域网互传、批量改名。
- **资源中枢**：Release 批量下载、五源福利雷达、网卡体检、链接解析、组件中心。
- **下载**：多线程分段下载与续传、BT（magnet / 种子）、视频下载（yt-dlp）、网页抓取与 RSS、剪贴板监听、浏览器接管。
- **网页工具**：88 个离线网页工具，首次打开按需下载。

共计 **37 项原生工具 + 88 个网页工具**，墨海 / 霜白 / 云母三套材质可切换。

## 下载

| 文件 | 大小 | 说明 |
| --- | ---: | --- |
| [MiniToolbox.exe](https://github.com/wj5666619/MiniToolbox/releases/latest/download/MiniToolbox.exe) | 4,424,080 字节 | 单文件主程序，Windows 10 / 11，双击即用 |
| [MiniToolbox_v20.0.0.7z](https://github.com/wj5666619/MiniToolbox/releases/latest/download/MiniToolbox_v20.0.0.7z) | 1,709,835 字节 | 含主程序与主题配置，适合离线拷贝 |
| [全部版本](https://github.com/wj5666619/MiniToolbox/releases) | — | 历史 Release、校验和与 SBOM |

主程序 SHA256：`cb48f7e69d0139ccb3d5dd8359f1ebfd34afea9edd8adfaf7c9b9cdbbb7e3a1c`  
7z SHA256：`88a28f2d2ea4b3f5a637c31bea85793f85a97e344bc49603e3ce69e42d17cdf0`  
Authenticode：`Valid`（项目自签名证书，不在公共 CA 信任链）。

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
Src/                 223 个 C# 源文件
定时关机.cs           主入口
build.ps1            编译、签名与打包
发布/                发布脚本、update.json 与 v20.0.0 资产
官网/                官网静态站点
docs/                架构、模块图、验收与安全文档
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
