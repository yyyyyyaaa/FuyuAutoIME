# 赋予自动输入法 (FuyuAutoIME)

Windows **按应用无感自动切换输入法**工具（WPF + Fluent Design）。  
当切换到指定软件（如设计软件、3D 建模、IDE、编辑器等）时自动切换为英文/中文模式，避免按下单键快捷键时误弹拼音候选框；切回聊天或浏览器等日常应用时自动恢复中文输入。

## 功能特性

- **通用规则引擎**：自由添加、编辑、删除任意 `.exe` 目标软件规则，支持为每个软件独立指定切换为 `EN`（英文）或 `ZH`（中文）。
- **事件驱动、低资源占用**：基于 Win32 前台窗口事件钩子（非轮询），空载 CPU 占用接近 0%。
- **启动避让安全盾**：基于 `WaitForInputIdle` 探测目标软件初始化状态，避免在大型软件（如 Photoshop 2024 等）启动/UXP 加载期间提前投递输入法消息导致冻结卡死。
- **离开自动恢复中文**：切出目标软件后静默恢复中文输入，并自动跳过任务栏、桌面、开始菜单等系统外壳进程。
- **实时诊断与仿真演练**：主界面支持一键探测规则库内所有目标软件的运行与输入就绪状态，并提供模拟切换演练按钮。
- **现代 Fluent UI**：基于 [WPF-UI](https://github.com/lepoco/wpfui)，支持深色/浅色主题切换、托盘常驻、关闭确认与开机静默自启。

## 运行环境

- Windows 10 / 11 (x64)
- [.NET 8.0 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0)（使用框架依赖版本时）

## 构建与发布

```powershell
# 开发运行
dotnet run

# 发布单文件 EXE（依赖系统 .NET 8 Desktop Runtime）
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o ./publish
```

### 命令行参数

- `--tray` / `-minimized`：启动后直接最小化到系统托盘后台运行。
- `--snapshot`：渲染主窗口快照并保存为 `window_snapshot.png` 后退出。

## 目录结构

```text
FuyuAutoIME/
├── Models/       # 配置与规则数据模型
├── Services/     # 窗口钩子、输入法切换、启动安全盾、单实例与自启服务
├── ViewModels/   # MVVM 主视图模型
├── Views/        # 规则编辑与关闭确认弹窗
├── MainWindow.xaml(.cs)
└── App.xaml(.cs)
```

## 开源协议

[MIT License](./LICENSE)
