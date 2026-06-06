# 一键重连 (OnClickConnected)

Windows 系统托盘工具 — 监测并一键修复"Internet 选项 → 局域网设置"中的代理配置。

## 功能

| 场景 | 行为 |
|---|---|
| 仅"自动检测设置"被勾选（正常状态） | 面板显示 🟢 **网络正常** |
| 代理 / PAC 脚本 / 手动配置被开启 | 面板显示 🔴 **网络异常** + **一键重连**按钮 |
| 点击"一键重连" | 恢复为仅"自动检测设置"，立即生效 |

程序常住系统托盘，每 2 秒自动监测；配置变更时弹出警告通知。

## 截图

```
正常状态:                    异常状态:
┌──────────────────────┐    ┌──────────────────────┐
│  ● 网络正常           │    │  ● 网络异常           │
│  仅自动检测设置        │    │  检测到代理或脚本配置变更│
└──────────────────────┘    │  ┌──────────────────┐ │
                            │  │    一键重连       │ │
                            │  └──────────────────┘ │
                            └──────────────────────┘
```

## 运行环境

- Windows 10 / 11（64 位）
- 普通用户权限即可（无需管理员）

## 下载

从 [Releases](../../releases) 页面下载最新的 `ReconnectButton.exe`：

| 版本 | 大小 | 说明 |
|---|---|---|
| `ReconnectButton.exe`（自包含） | ~108 MB | 免安装，直接运行 |
| `framework-dependent/ReconnectButton.exe` | ~175 KB | 需安装 [.NET 9 桌面运行时](https://dotnet.microsoft.com/download/dotnet/9.0) |

## 使用方式

1. 双击 `ReconnectButton.exe` 启动
2. 程序出现在屏幕右下角系统托盘中
3. **左键**点击托盘图标 → 弹出状态面板
4. **右键**点击托盘图标 → 显示状态 / 退出
5. 如果配置异常，点击面板中的红色"一键重连"按钮即可恢复

## 技术实现

- **语言**：C# / .NET 9 / WinForms
- **核心 API**：`wininet.dll` — `InternetQueryOption` / `InternetSetOption`
- **编译**：`dotnet publish -c Release -r win-x64 --self-contained -p:PublishSingleFile=true`

### 原理

通过 WinINet API 读写 `INTERNET_OPTION_PER_CONNECTION_OPTION`，查询/修改默认 LAN 连接的代理标志位、PAC 脚本 URL 和代理服务器地址。修改后通过 `INTERNET_OPTION_SETTINGS_CHANGED` + `INTERNET_OPTION_REFRESH` 向所有运行中的应用广播变更，立即生效。

### 项目结构

```
├── ReconnectButton/
│   ├── ReconnectButton.csproj   ← 项目文件
│   ├── Program.cs               ← 入口 + 单实例互斥体
│   ├── TrayAppContext.cs        ← 系统托盘 + 状态轮询
│   ├── StatusPanel.cs           ← 弹出面板 UI
│   ├── InternetSettings.cs      ← WinINet P/Invoke 封装
│   └── Logger.cs                ← 诊断日志
├── plan.md                      ← 设计计划
├── .gitignore
└── README.md
```

## 开发

```powershell
# 编译（框架依赖）
dotnet build -c Release

# 发布自包含单文件
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o publish

# 发布框架依赖单文件（体积小）
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish\framework-dependent
```

## License

MIT
