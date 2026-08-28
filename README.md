<img src="src/QFrame/res/QFrame.ico" width="96" height="96" align="right" alt="QFrame logo">

# QFrame 开发系统

> 轻量级、内置 AI 的 C# 集成开发环境（IDE）。完全基于 .NET 生态从源码自举构建，无需安装数 GB 的 Visual Studio，仅依赖系统自带的 .NET Framework 即可编译运行，并深度集成 Queen AI 助手，可在编辑器内直接对话、答疑与辅助编码。

QFrame 以 WinForms 承载界面、AvalonEdit (WPF) 作为代码编辑器、Roslyn 提供语义级智能感知与诊断。整个 IDE 仅依赖系统 .NET Framework 自带的 csc 即可由 C# 源码编译，安装包体积小、启动迅速、依赖精简，轻量化是其首要设计目标。

## 功能特性

- **Queen AI 助手**：内置对话面板，支持对接 OpenAI 兼容接口。在编码过程中可直接提问、解释选中代码并生成代码片段，全部 AI 交互均在编辑器内完成，无需切换至浏览器或其它应用。
- **轻量化设计**：无需安装 Visual Studio，仅依赖系统自带的 csc 即可由 C# 源码自举编译；第三方依赖精简，体积远小于传统重型 IDE，可在普通配置的机器上流畅运行并快速启动。
- **代码编辑器**：语法高亮、行号、自动缩进、括号匹配。
- **智能感知**：基于 Roslyn 的自动补全，列表按输入前缀排序；`↑` / `↓` 方向键选择，`Enter` / `Tab` 接受，`Esc` 关闭，点击编辑区外自动收起。
- **错误列表**：实时诊断（错误 / 警告），按严重程度着色；诊断描述随系统语言本地化（中文 Windows 下显示中文）。
- **项目系统**：管理 `.qsln` 解决方案与项目文件，含解决方案资源管理器、生成、生成并运行。
- **多分辨率布局**：窗口位置、分隔条比例、各面板可见性按屏幕分辨率分别保存并恢复。
- **主题**：浅色 / 深色 / 跟随系统。

## 环境要求

- Windows 10 / 11
- .NET Framework 4.7.2 或更高版本
- PowerShell 5.1+（用于 `build.ps1`）

> 本项目使用 Windows 原生 API 与 WinForms/WPF，仅支持 Windows。

## 构建与运行

无需安装 Visual Studio，在项目根目录执行：

```powershell
# 使用 PowerShell 运行构建脚本（调用系统 csc 编译）
.\build.ps1

# 运行（或在文件资源管理器中双击 bin\QFrame.exe）
.\bin\QFrame.exe
```

运行单元测试：

```powershell
.\build.ps1 -Tests
```

> 构建依赖 `packages/` 中的 NuGet 包；若目录缺失请先还原 NuGet 包。

## 目录结构

```
QFrame/
├─ src/QFrame/        # 主程序源码（App / UI / Editor / IntelliSense / Queen …）
├─ src/QFrame/res/    # 图标等资源
├─ tests/             # 单元测试
├─ packages/          # NuGet 还原的第三方依赖
├─ samples/           # 示例项目
├─ build.ps1          # 编译脚本
└─ README.md
```

## 配置 Queen AI

1. 打开「工具 / 选项」或对应设置入口。
2. 填写 `QueenApiUrl` 与 `QueenApiKey`（你的 OpenAI 兼容接口凭据）。

## 许可证

本项目采用 [MIT 许可证](LICENSE)。
