# WorkTreeGUI

一个用于 **管理 Git Worktree** 的 Windows 桌面工具（WPF），支持多仓库、列出/新增/删除 worktree，并把仓库列表持久化到用户 AppData。

## 先决条件

- **Windows 10/11**
- **Git**（确保 `git` 在 PATH 里）
- **.NET SDK 9**（本仓库默认 `net9.0-windows`）

## 运行（开发）

在仓库根目录执行：

```powershell
dotnet build .\WorkTreeGUI.sln
dotnet test .\WorkTreeGUI.sln
dotnet run --project .\src\WorkTreeGui.App\WorkTreeGui.App.csproj
```

## 项目结构

- `src/WorkTreeGui.App/`：WPF 主程序
- `tests/WorkTreeGui.Tests/`：单元测试
- `tools/WorkTreeGui.IconGen/`：构建时生成图标资源的小工具

## 构建（Debug/Release）

- Debug：

```powershell
dotnet build .\WorkTreeGUI.sln -c Debug
```

- Release：

```powershell
dotnet build .\WorkTreeGUI.sln -c Release
```

## 使用

- **添加仓库**：点“添加仓库”，选择一个 Git 仓库根目录
- **查看 worktrees**：选择仓库后会自动加载 `git worktree list --porcelain`
- **新增 worktree**：点“新增Worktree”，填写路径/分支/起点/是否 detached
- **删除 worktree**：点“删除Worktree”，可选择是否 `--force`
- **Prune**：执行 `git worktree prune` 清理无效 worktree 元数据
- **Status 面板**：选中 worktree 后会调用 `git status --porcelain` 懒加载并缓存

## 配置文件（持久化）

应用会把配置写到：

- `%AppData%\WorkTreeGUI\settings.json`

内容包含仓库列表与上次选择的仓库 ID。

## 日志

应用日志写入：

- `%AppData%\WorkTreeGUI\app.log`

如果你在运行时遇到“闪退/无输出”，也可以查看：

- `%AppData%\WorkTreeGUI\fatal.log`

## 发布（Release）

生成 Release：

```powershell
dotnet publish .\src\WorkTreeGui.App\WorkTreeGui.App.csproj -c Release
```

说明：构建/发布时会自动运行 `tools/WorkTreeGui.IconGen` 生成 `src/WorkTreeGui.App/Assets/app.ico`，并将其作为 exe 图标嵌入。

发布产物目录：

- `.\src\WorkTreeGui.App\bin\Release\net9.0-windows\publish\`

如果你需要单文件/自包含发布，可以在此基础上加参数（例如 `-r win-x64 --self-contained true` 等）。

例如（win-x64，自包含，单文件）：

```powershell
dotnet publish .\src\WorkTreeGui.App\WorkTreeGui.App.csproj -c Release -r win-x64 --self-contained true /p:PublishSingleFile=true
```

