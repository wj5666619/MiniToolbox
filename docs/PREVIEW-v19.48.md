# 栖岚匣 v19.48.0 验收报告

日期：2026-12-06 ｜ 版本：19.48.0 ｜ 类型：Tools3000 全局输入能力第一批

## 结论

本版把「文本扩展」「CapsLock 方向层」「右键鼠标手势」三项全局输入能力合并为工具包第 36 项「全局输入增强」。三项默认关闭，只有用户显式开启后才安装 `WH_KEYBOARD_LL` / `WH_MOUSE_LL`；关闭后立即卸载，不常驻后台、不改系统键盘布局、不写注册表。

实现保持 MIT，按行为独立重写，不复制 Tools3000 的 GPL-3.0 源码。

## 交付内容

- `Src/PowerKeys.cs`：全局钩子、文本扩展、CapsLock 方向层、鼠标手势与设置持久化。
- `Src/PowerToolsForm.cs`：三项开关、规则编辑、保存并生效、全部停用、恢复默认。
- `Src/EnhanceHub.cs`：工具包标题改为「三十六项本地能力」，新增「全局输入增强」卡片。
- `Src/MainForm.cs`：启动恢复、命令面板入口、`/inputtest` 自测路由。
- `Src/UiKit.cs` / `Src/AssemblyInfo.cs`：版本升至 19.48.0 / 19.48.0.0。

## 功能口径

### 文本扩展

- 默认触发词：`;date`、`;time`、`;now`、`;sig`、`;mail`。
- 触发方式：在任意输入框输入触发词后按空格、Tab 或回车。
- 宏：`{date}`、`{time}`、`{datetime}`、`{weekday}`、`{user}`、`{clip}`。
- 规则格式：每行 `触发词=替换内容`；保存到 `配置.json` 的 `power.snippets`。
- 实现：低层键盘钩子识别触发键，`SendInput` Unicode 模式先退格删除触发词，再发送替换文本与分隔符。

### CapsLock 方向层

- 按住 CapsLock，I/J/K/L → 上/左/下/右；U/O → Home/End；H → Backspace；N → Delete；Space → Enter。
- 开启时 CapsLock 不再切换大小写；关闭后恢复系统原生行为。
- 只安装键盘钩子，不修改扫描码或系统键盘布局。

### 鼠标手势

- 按住右键拖动：L → Alt+Left 后退；R → Alt+Right 前进；U → Ctrl+Tab 下一个标签；D → Ctrl+Shift+Tab 上一个标签。
- 拖动后停顿超过 900ms 取消；前台是本应用时跳过；忽略注入事件；未识别手势不吞右键菜单。
- 关闭后立即卸载鼠标钩子。

## 自测结果

| 项目 | 结果 |
| --- | --- |
| `/inputtest` | PASS |
| 文本扩展 `;date` | `今天 2026-12-06` |
| 文本扩展 `;sig` | `—— 栖岚匣，轻量但不将就` |
| CapsLock I 映射 | 38 / `0x26` 上方向 |
| 手势归一化 `LLUUD` | `LUD` |
| 钩子安装 / 卸载 | 键盘、鼠标均无错误，关闭后状态全关 |
| `/formaudit` | 95 窗体 / 1593 控件 / ovf=0 / clip=0 / lowcontrast=0 |
| `/uiaudit` | 321 控件 / overflow=0 / clipped=0 / overlap=0 |
| 窗体尺寸 | 876×699 |

## 构建

- 主程序：4,422,544 字节。
- 7z：1,709,392 字节。
- EXE SHA256：`527d8b80c32da581544cf78d3311ad6be41fc8fa997600635f66d3b575fc2c00`。
- 7z SHA256：`bfc29ba16aefc1fe51407e8f57b3fd09461f2cb0e8f872c870f6144da4563e4c`。
- Authenticode：Valid，`CN=MiniToolbox (wj5666619)`（自签名）。

## 边界与未完成

- 真实物理键盘、真实鼠标手势、管理员权限窗口、密码管理器、远程桌面与输入法组合状态尚未人工复测；当前验收以核心逻辑与钩子安装 / 卸载为主。
- 125% / 150% DPI 与 Windows 10 实机尚未复测；`PowerToolsForm` 只做了 100% 截图。
- CapsLock 开启后不再切换大小写是明确取舍；需要原生 CapsLock 时关闭该开关。
- Tools3000 其余能力（文件对话框跳转、8 语离线 OCR、原位翻译、自动缩放录屏、Picasa 风格看图等）仍未实现。
- 本版不改变 GPL-3.0 路线：不复制上游源码，不引入独立运行时。
