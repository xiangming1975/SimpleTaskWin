# SimpleTaskWin

一块漂浮在桌面上的玻璃质感 todo.txt 待办浮窗，融合三个项目的设计：

- [Simpletask Android](https://github.com/willemw12/simpletask-android) — todo.txt 解析与任务操作逻辑
- [GlassTXT](https://github.com/chenzhaoxuan0/GlassTXT) — 玻璃透明、独立不透明度、鼠标穿透、便携模式
- [Desktop-Tips](https://github.com/XYoung1201/Desktop-Tips) — 桌面常驻便签形态

**单文件约 280 KB**，纯 WinForms，零第三方依赖（需系统已装 .NET 8/9/10/11 桌面运行时）。

## 亮点

- **标准 todo.txt 语法**：`(A)` 优先级、创建日期、`@context`、`+project`、`due:`、`t:`、
  `rec:` 循环（含 `+N` 锚定原到期日、`b` 工作日）、`h:1` 隐藏、`uuid:` 令牌、任意 `key:value`
- **任意目录**：文件选择器、**拖 .txt 进窗口**、**命令行传路径**、托盘最近文件
- **玻璃质感**：亚克力模糊背景，玻璃底色与文字**独立不透明度**（GlassTXT 1.3 方案），
  设置里 0–100% 滑块实时调节
- **Simpletask 行为**：完成→归档 `done.txt`、循环任务重生、延期、优先级徽章、
  筛选、分组排序、future 隐藏、done.txt 查看与取消完成
- **GlassTXT 移植**：Ctrl+滚轮缩放（8–18pt）、`Ctrl+Alt+G` 鼠标穿透、Alt+左键拖动、
  回正位置、GBK 兼容读取、exe 旁 `config.json` 便携模式
- **UUID 支持**：设置开启后新任务自动追加 `uuid:<guid>`，列表与编辑框中不显示

## 运行

```
SimpleTaskWin.exe                  # 上次的文件，或弹选择器
SimpleTaskWin.exe D:\notes.txt     # 打开指定文件
SimpleTaskWin.exe --test           # todo.txt 逻辑自检
```

构建：`dotnet publish -c Release -r win-x64 --self-contained false /p:PublishSingleFile=true`

## 操作

| 操作 | 效果 |
| --- | --- |
| 点复选框 / Space | 完成 → 归档 done.txt（rec 任务自动重生） |
| 双击 / Enter / F2 | 编辑原始行（uuid 自动保留） |
| Ctrl+滚轮 | 缩放字号 |
| Ctrl+Up/Down | 文件顺序内移动任务 |
| Delete | 删除任务 |
| Ctrl+N | 快速添加（支持多行） |
| Ctrl+F | 搜索（Esc 关闭） |
| Ctrl+R | 重载文件（外部编辑自动重载） |
| Ctrl+, | 设置 |
| Ctrl+Shift+T | 切换置顶 |
| Ctrl+Alt+G | 鼠标穿透开/关 |
| Alt+左键拖动 | 任意位置拖动窗口 |
| – / ✕ 按钮 | 隐藏到托盘 / 退出 |

右键任务：优先级 A–F、延期 1d/1w/1m/1y/1b/选日期、复制原始行、重复、删除。
标题栏 🔍 图标也可呼出搜索。

## 文件

- `todo.txt` / `done.txt` — UTF-8（读兼容 BOM/UTF-16/GBK），外部编辑实时同步
- 配置：exe 旁 `config.json`（便携）或 `%APPDATA%\SimpleTaskWin\config.json`
