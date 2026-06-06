# 一键重连 (ReconnectButton) — 实现计划

## 1. 目标

一款 Windows 系统托盘工具，监测"Internet 选项 → 连接 → 局域网设置"的代理配置状态：

| 配置状态 | 界面表现 |
|---|---|
| **仅**"自动检测设置"被勾选 | 绿色指示灯 + "网络正常" |
| 任何其他情况（开启了代理/脚本/全部关闭） | 红色指示灯 + "一键重连"按钮 |

点击"一键重连"后，将局域网设置恢复为：**仅勾选"自动检测设置"**。

---

## 2. 技术选型

| 项目 | 选择 | 理由 |
|---|---|---|
| 语言 | **C# (.NET 10)** | Windows 原生，系统托盘支持好，P/Invoke 方便 |
| UI 框架 | **WinForms** | 轻量，NotifyIcon 成熟，borderless 弹窗简单 |
| 设置读写 | **WinINet API (P/Invoke)** | 官方 API，比直接解析注册表二进制 blob 更可靠 |
| 编译产物 | **单文件 self-contained exe** | 免安装，直接运行 |

### WinINet 关键 API

```
wininet.dll:
  InternetQueryOptionW()  — 读取当前代理配置
  InternetSetOptionW()    — 写入代理配置 + 广播变更通知
```

### 需要 P/Invoke 的结构与常量

```
INTERNET_PER_CONN_OPTION_LIST
INTERNET_PER_CONN_OPTION
INTERNET_OPTION_PER_CONNECTION_OPTION  = 75
INTERNET_OPTION_SETTINGS_CHANGED       = 39
INTERNET_OPTION_REFRESH                = 37

PROXY_TYPE_DIRECT        = 0x1
PROXY_TYPE_PROXY         = 0x2
PROXY_TYPE_AUTO_PROXY_URL= 0x4
PROXY_TYPE_AUTO_DETECT   = 0x8
```

### 正常/异常判断逻辑

```
正常： flags == PROXY_TYPE_AUTO_DETECT
      && AutoConfigURL 为空
      && ProxyServer 为空

异常： 上述条件不满足（代理开启 / 脚本开启 / 全部关闭 / 组合）
```

---

## 3. 项目结构

```
D:\reconnected_button\
├── plan.md                      ← 本文件
├── ReconnectButton\
│   ├── ReconnectButton.csproj   ← 项目文件 (net10.0-windows, WinForms)
│   ├── Program.cs               ← 入口：Application.Run(TrayContext)
│   ├── TrayAppContext.cs        ← ApplicationContext: NotifyIcon + 左键弹出面板
│   ├── StatusPanel.cs           ← 弹窗面板：borderless Form，状态显示 + 按钮
│   ├── InternetSettings.cs      ← WinINet P/Invoke 封装（查询/设置/刷新）
│   └── app.manifest             ← 单实例互斥体（可选）
└── publish\
    └── ReconnectButton.exe      ← 发布后的单文件可执行
```

---

## 4. 各文件详细设计

### 4.1 `Program.cs`

```csharp
using System;
using System.Windows.Forms;

namespace ReconnectButton;

static class Program
{
    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new TrayAppContext());
    }
}
```

### 4.2 `InternetSettings.cs` — 核心逻辑

- `QueryStatus()` → 返回 `(bool isNormal, int flags, string autoConfigUrl, string proxyServer)`
  - 调用 `InternetQueryOption` 读取默认连接（`pszConnection = null`）的 flags / auto-config-url / proxy-server
- `ResetToAutoDetect()` → 恢复为仅自动检测
  - 用 `InternetSetOption` 写入 `flags = PROXY_TYPE_AUTO_DETECT`
  - 清空 `AutoConfigURL`、`ProxyServer`、`ProxyBypass`
  - 调用 `InternetSetOption(INTERNET_OPTION_SETTINGS_CHANGED)` + `INTERNET_OPTION_REFRESH` 广播变更
- `CheckAndFix()` → 整合：先查状态，如异常则修复，返回操作结果

### 4.3 `TrayAppContext.cs` — 系统托盘

- 继承 `ApplicationContext`
- 创建 `NotifyIcon`，图标使用系统内置 network 图标（或嵌入资源）
- **左键点击托盘图标** → 在托盘上方弹出 `StatusPanel`
- **右键菜单** → "退出"选项
- 可选：`Timer` 定时轮询（每 2 秒），检测到配置异常时更新面板状态

### 4.4 `StatusPanel.cs` — 弹窗面板

- `FormBorderStyle = None`，无边框
- `ShowInTaskbar = false`
- `TopMost = true`
- 尺寸约 200×100，圆角（通过 `DwmSetWindowAttribute`）
- 布局：
  ```
  ┌──────────────────────────┐
  │  [图标]  网络正常          │   ← 正常态：绿色圆点 + 文字
  └──────────────────────────┘

  ┌──────────────────────────┐
  │  [图标]  网络异常          │   ← 异常态：红色圆点 + 文字
  │  [  一键重连  ]           │   ← 按钮
  └──────────────────────────┘
  ```
- 弹出位置：计算任务栏位置，在其上方贴边弹出
- 失去焦点时自动隐藏
- 点击"一键重连" → 调用 `InternetSettings.ResetToAutoDetect()` → 刷新面板显示

---

## 5. 实现步骤

| 步骤 | 内容 |
|---|---|
| **Step 1** | 创建 .NET WinForms 项目，搭建 `Program.cs` + `TrayAppContext.cs` 骨架 |
| **Step 2** | 实现 `InternetSettings.cs`：P/Invoke 声明 + `QueryStatus()` + `ResetToAutoDetect()` |
| **Step 3** | 实现 `StatusPanel.cs`：弹窗 UI、位置计算、两种状态切换、按钮事件 |
| **Step 4** | 集成：托盘左键弹出面板、定时轮询刷新状态、焦点丢失隐藏 |
| **Step 5** | 添加应用图标（嵌入资源），右键退出菜单 |
| **Step 6** | 测试：手动改 Internet 选项验证检测和修复功能 |
| **Step 7** | 发布为单文件 exe：`dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true` |

---

## 6. 关键考量

| 项目 | 说明 |
|---|---|
| **权限** | 读/写 `HKEY_CURRENT_USER` 下的 Internet Settings，普通用户权限即可，无需管理员 |
| **生效时机** | `InternetSetOption` + `SETTINGS_CHANGED` + `REFRESH` 可立即生效，无需重启浏览器 |
| **轮询开销** | 每 2 秒一次 WinINet API 调用，开销极小，不影响系统性能 |
| **开机自启** | 暂不实现，后续可加：写 `HKCU\...\Run` 注册表项 |
| **多实例** | 使用 `Mutex` 确保只运行一个实例 |

---

## 7. 备选方案（如 C# 不可行）

如果 .NET SDK 版本不兼容或缺少 WinForms 模板，可改用 **Python + pystray + tkinter**：

- `pystray` — 系统托盘图标
- `tkinter` — 弹出面板
- `winreg` / `ctypes` — 直接读写注册表/调用 WinINet API
- `pyinstaller` — 打包为单文件 exe

但 Python 方案打包体积较大（~30MB+），且启动速度慢于 .NET 原生编译。
