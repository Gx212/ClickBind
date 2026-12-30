# ClickBind

![Platform](https://img.shields.io/badge/platform-Windows%2010%2F11-0078D6?style=flat-square&logo=windows)
![Size](https://img.shields.io/badge/size-~141%20KB-22C55E?style=flat-square)
![Dependencies](https://img.shields.io/badge/dependencies-zero-2563EB?style=flat-square)
[![Build](https://github.com/Gx212/ClickBind/actions/workflows/build.yml/badge.svg)](https://github.com/Gx212/ClickBind/actions/workflows/build.yml)
[![Release](https://img.shields.io/github/v/release/Gx212/ClickBind?style=flat-square)](https://github.com/Gx212/ClickBind/releases)
[![License: MIT](https://img.shields.io/badge/license-MIT-64748B?style=flat-square)](LICENSE)

极致轻量的 Windows 桌面小工具：将全局快捷键绑定到屏幕上的指定坐标位置，支持**分组切换**、**多点循环点击**、**8× 像素放大镜拾取器**、**点击波纹提示**与**高 DPI（100% / 125% / 150% / 200%）自适应界面**。

> **Zero external dependencies.** 使用 C# 5 + WinForms + Win32 P/Invoke 编写，直接通过 Windows 自带的 `csc.exe` 编译为 **~141 KB** 单文件程序（含 16–256px 多尺寸应用图标），开箱即用。

---

## 核心特性

- **分组管理与一键切换**
  - 左侧分组栏支持新建、编辑、删除分组，实时展示各组绑定数量与切换热键状态。
  - **仅激活当前分组的点击热键**：不同分组可以复用同一个快捷键（例如「办公常用」与「游戏副本」都绑定 `F8` 点击不同位置），互不冲突。
  - 支持为每个分组设置**全局切换快捷键**（例如 `Ctrl + Alt + 1`、`Ctrl + Alt + 2`），在任意窗口中按下即可切换分组，并弹出无焦点顶部提示条。
  - 系统托盘右键菜单提供「切换分组」子菜单，后台也可快速切换。
  - 新增/编辑绑定时可选择「所属分组」，随时将绑定移动到其他分组；兼容旧版无分组的 `clickbind.ini`，自动迁移至「默认分组」。
- **精准屏幕坐标拾取器**
  - 冻结当前整个虚拟桌面画面（悬停菜单、弹窗也能精准拾取）。
  - 自带十字准星、**8× 像素放大镜**、实时 `(X, Y)` 坐标与 `#RRGGBB` 色值显示。
  - 支持方向键微调 `1px`、`Shift + 方向键` 微调 `10px`、`左键 / Enter` 确认、`右键 / Esc` 取消。
- **单点与多点循环点击模式**
  - 除传统单点绑定外，支持**多点循环模式**：为同一个快捷键（如 `Alt + 1`）添加 2 个及以上点击位置，第 1 次按点击 `#1`，第 2 次按点击 `#2`，到末尾后自动回到 `#1` 循环往复。
  - 编辑弹窗支持连续「拾取添加」、选中后「拾取替换」、手动输入 `X/Y` 添加、上移/下移调整顺序与删除；列表实时显示下次将触发的序号（悬停可查看全部点位坐标）。
- **交互式快捷键录制**
  - 点击录制框直接按下单键（`F1~F12`、`Pause` 等）或组合键（`Ctrl / Alt / Shift / Win`）。
  - 编辑期间自动挂起已注册热键避免误触发；实时检测同组重复及与分组切换热键的冲突。
- **顺手的点击细节**
  - 支持左键单击、右键单击、左键双击、中键单击。
  - 可选**点击后恢复鼠标原位置**，触发点击不打乱当前鼠标位置。
  - 组合键触发时自动等待修饰键松开（最长 300ms），避免目标程序误判为 `Ctrl + Click` / `Alt + Click`。
  - 可选穿透式、不抢焦点的抗锯齿**点击波纹提示**。
- **极致轻量与高 DPI 适配**
  - 全局热键基于内核级 `RegisterHotKey` 事件驱动，后台待机无轮询。
  - 启用 `PerMonitorV2` 高 DPI 感知并显式缩放布局与文本宽度（列表列宽、侧边栏、弹窗、拾取器信息栏），在高分屏缩放下文字清晰完整。
  - 支持单实例运行（重复启动自动唤醒已有窗口）与关闭窗口最小化到托盘。
  - 配置便携保存在同目录 UTF-8 `clickbind.ini`（记事本可直接查看/编辑）。

---

## 快速开始

### 方式一：直接下载（推荐）

前往 [Releases 页面](https://github.com/Gx212/ClickBind/releases) 下载最新的 `ClickBind.exe`（约 141 KB），放到任意目录双击即可运行。

> 运行时会在 `ClickBind.exe` 同目录生成 `clickbind.ini` 保存你的个人分组与坐标配置。

### 方式二：从源码编译

无需安装 Visual Studio、.NET SDK、Python 或 Node.js，Windows 10/11 自带编译器即可：

```powershell
# 克隆仓库
git clone https://github.com/Gx212/ClickBind.git
cd ClickBind

# 一键编译（或直接双击 build.bat）
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

编译完成后会在根目录生成 `ClickBind.exe`。

---

## 项目结构

```text
├── build.bat / build.ps1      # 一键编译脚本（调用 Windows 自带 csc.exe）
├── .github/workflows/build.yml # GitHub Actions 自动构建验证
├── src/
│   ├── app.ico                # 多尺寸应用图标（16–256px PNG-in-ICO）
│   ├── app.manifest           # Per-Monitor V2 DPI 感知与 Common Controls v6
│   ├── Program.cs             # 入口、DPI 初始化、单实例唤醒
│   ├── NativeMethods.cs       # Win32 P/Invoke、DPI 缩放辅助、按键格式化
│   ├── Models.cs              # 分组/绑定模型、INI 读写、点击引擎、动态图标
│   ├── Overlays.cs            # 全屏放大镜拾取器、点击波纹、分组切换提示条
│   ├── EditGroupForm.cs       # 新建 / 编辑分组弹窗（含切换快捷键）
│   ├── EditBindingForm.cs     # 新增 / 编辑绑定弹窗与快捷键录制控件
│   └── MainForm.cs            # 主界面、分组侧边栏、WM_HOTKEY 监听、托盘菜单
├── LICENSE
└── README.md
```

---

## 技术路线

- **语言 / 框架**：C# 5 + WinForms + Win32 API（`RegisterHotKey` / `SendInput` / `UpdateLayeredWindow` / `GetDpiForWindow`）
- **编译器**：Windows 内置 `C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe`
- **系统要求**：Windows 10 / 11（64 位或 32 位，内置 .NET Framework 4.x）

---

## 已知限制

- **管理员权限窗口（UIPI）**：如果目标窗口以管理员身份运行，Windows 会拦截普通权限进程发送的模拟点击。如需操作管理员窗口，请右键「以管理员身份运行」`ClickBind.exe`。
- **部分全屏独占游戏**：反作弊或 Raw Input 机制可能屏蔽 `SendInput` 模拟点击。
- **屏幕绝对坐标**：当前使用虚拟桌面绝对像素坐标，适合固定窗口位置或全屏应用。

## License

基于 [MIT License](LICENSE) 开源。
