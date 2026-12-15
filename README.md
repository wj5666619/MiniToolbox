# 栖岚匣 · PerchMist

> Windows 10 / 11 单文件工具箱。只进行功能迭代与 Bug 修复补丁，不再新增独立工具品类。

## 维护说明

- **维护范围**：只做功能迭代与 Bug 修复补丁（v20.1.0 的「下载中心」、v20.2.0 的侧栏导航改版、v20.2.1 的更新下载重写、v20.3.0 的系统激活页、v20.4.0 的剪贴板历史改版与显示守卫都属此范围内的迭代）；不新增独立工具品类，不接第三方解析接口。
- **版本线**：v20.0.0 全页面视觉重做与收口；v20.1.0 追加下载中心（分段下载 / BT / 视频 / 抓取 / 浏览器接管）；v20.2.0 侧栏改为分类手风琴并下线「增强工具中心」窗口；v20.2.1 重写更新下载链路（断点续传 / 可取消 / 镜像交错 / 细进度条）；v20.3.0 新增系统激活页（授权状态 / 安装密钥 / 在线激活 / 电话激活 ID）；v20.4.0 剪贴板历史可缩放·预览折叠·全套键盘操作，并新增显示/电源变更守卫；v20.4.1 机械盘友好扫描（自动后台 I/O）与剪贴板窗四处补漏；v20.5.0 侧栏手风琴展开/收缩改固定时长三次缓出，底色与字体改缓存，滚轮改平滑滚动；v20.6.0 空态统一为「图标 + 主文 + 副文」并支持按页定制文案，指令舱最近项在搜索态置顶；v20.7.0 全部小工具改成收进主界面的「工具坞」单窗显示（不再多开窗口，返回栈 + Esc 回退），下载补上全局限速、实时速度回显与续传进度修正；v20.7.1 侧栏精简，去掉重复的「快捷指令」「检查更新」两行（热键与指令舱入口保留）；v20.7.2 下载按 GitHub digest 做 SHA256 校验、续传元数据记住分片数、分片/限速/保存目录落配置，工具坞按需开关外层滚动条。
- **仓库保持 Public**：源码、文档、构建脚本与历史 Release 均可查阅、下载。
- **代码仍可使用**：项目以 MIT 许可开放，任何人可以自行编译、修改或分发，但请保留版权与许可声明。
- **为什么收窄**：功能已基本够用，横向铺开新品类的维护与兼容成本过高，纵向打磨与修缺陷更划算。
- **不写注册表、不留后台服务、不默认安装驱动**：需要的大组件按需下载，核心功能本地运行。

## 它是什么

栖岚匣把常见 Windows 小事收进一个约 5.3 MB 的单文件程序：

- **磁盘与文件**：C 盘清理、大文件扫描、重复文件、空文件夹、文件指纹、哈希基线、拆分 / 合并、文件加密。
- **Steam**：库价值估值、成就管理、愿望单降价、游戏库统计。
- **视频与音频**：视频 / 音乐下载、无损剪切与拼接、视频压缩、格式转换、去水印。
- **屏幕与输入**：截图、录屏、滚动长截图、桌面贴图、OCR、全局听写、热键与鼠标手势。
- **系统与效率**：系统激活（授权状态 / 密钥 / 在线激活）、定时关机、保持唤醒、端口与进程、事件日志、ISO 挂载、局域网互传、批量改名。
- **资源中枢**：Release 批量下载、五源福利雷达、网卡体检、链接解析、组件中心。
- **下载**：多线程分段下载与续传、BT（magnet / 种子）、视频下载（yt-dlp）、网页抓取与 RSS、剪贴板监听、浏览器接管。
- **网页工具**：88 个离线网页工具，首次打开按需下载。

共计 **38 项原生工具 + 88 个网页工具**，墨海 / 霜白 / 云母三套材质可切换。

## 下载

| 文件 | 大小 | 说明 |
| --- | ---: | --- |
| [MiniToolbox.exe](https://github.com/wj5666619/MiniToolbox/releases/latest/download/MiniToolbox.exe) | 5,274,384 字节 | 单文件主程序，Windows 10 / 11，双击即用 |
| [MiniToolbox_v20.3.0.7z](https://github.com/wj5666619/MiniToolbox/releases/latest/download/MiniToolbox_v20.3.0.7z) | 1,968,135 字节 | 主程序压缩包，适合离线拷贝 |
| [全部版本](https://github.com/wj5666619/MiniToolbox/releases) | — | 历史 Release、校验和与 SBOM |

主程序 SHA256：`d4cf568ca77d30c6d31206fa4b8bdba44b43a7b7caabbbdd530ea7940740dfd9`  
7z SHA256：`b98ebde59bdb4277c8debb56b6fc8c2e529e7b3460322f7245a129162b2cbcdf`  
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
Src/                 236 个 C# 源文件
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
