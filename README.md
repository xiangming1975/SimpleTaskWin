# SimpleTaskWin

一块漂浮在桌面上的玻璃质感 todo.txt 待办浮窗，融合三个项目的设计：

- [Simpletask Android](https://github.com/willemw12/simpletask-android) — todo.txt 解析与任务操作逻辑
- [GlassTXT](https://github.com/chenzhaoxuan0/GlassTXT) — 玻璃透明、独立不透明度、鼠标穿透、便携模式
- [Desktop-Tips](https://github.com/XYoung1201/Desktop-Tips) — 桌面常驻便签形态

**单文件约 280 KB**，纯 WinForms，零第三方依赖（需系统已装 .NET 8/9/10/11 桌面运行时）。

> 当前版本 **v1.1.0**。更新日志见文末[版本](#版本)一节。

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

### 窗口

| 操作 | 效果 |
| --- | --- |
| 拖动标题栏 / 空白区 | 移动窗口 |
| Alt+左键拖动 | 在列表任意位置拖动窗口 |
| 窗口边缘 | 拖动调大小（最小 220×120） |
| 📌 图钉按钮 | 切换总是置顶（蓝色填充=置顶中，灰色轮廓=普通） |
| ☰ 菜单按钮 | 弹出与托盘相同的应用菜单（最近文件、打开、显示/隐藏、穿透、回正、设置、退出） |
| – / ✕ 按钮 | 隐藏到托盘 / 退出（托盘双击恢复） |
| 托盘右键 | 最近文件、打开、穿透、回正、设置、退出 |
| Ctrl+滚轮 | 缩放字号（8–18pt，头部显示当前值） |
| Ctrl+Shift+T | 切换总是置顶（与图钉同步） |
| Ctrl+Alt+G | 鼠标穿透开/关（穿透时点击穿过窗口；再按恢复） |
| Ctrl+, | 设置 |

### 任务

| 操作 | 效果 |
| --- | --- |
| 点复选框 / Space | 完成 → 归档 done.txt（rec 任务自动重生） |
| 双击 / Enter / F2 | 编辑原始行（uuid 自动保留） |
| Up / Down | 移动焦点 |
| Ctrl+Up/Down | 文件顺序内移动任务 |
| Home / End | 跳到列表首/尾 |
| Delete | 删除任务（done.txt 视图中删除归档行） |
| Ctrl+N | 在浮窗内展开添加输入框（支持粘贴多行） |
| ＋ add task… | 点击后在按钮下方展开内嵌输入框：Enter 添加，Esc 关闭，支持原始 todo.txt 语法与多行粘贴 |
| Ctrl+F / 🔍 按钮 | 搜索（Esc 关闭并清空） |
| Ctrl+R | 重载文件（外部编辑自动重载） |
| 右键任务 | 优先级 A–F、延期 1d/1w/1m/1y/1b/选日期、阈值延期、重复、复制原始行、删除 |

设置页含：效果、主题、玻璃/文字/整窗不透明度、字号、排序、done.txt 显示、future/hidden 过滤、新建任务加日期/UUID；从 SimpleTask Slim 移植的选项包括完成时保留优先级、到期日期着色、日期独立一行、大写分组标题、保存延迟（0.5–5 秒）。

## 版本

- **1.1.0** — 点击 add task 改为在主窗口底部内嵌输入框（不再弹出右下角独立窗口）；从 SimpleTask Slim 移植保持完成优先级、到期日期着色、日期独立行、大写分组标题、保存延迟设置
- **1.0.9** — 图钉改为预渲染单色位图（MDL2 E718），修复系统字体回退导致图标变成礼物袋的问题
- **1.0.8** — 图钉按钮改用 Segoe MDL2 Assets 单色图钉字形（E719），与 📌 emoji 造型一致
- **1.0.7** — 标题栏新增 ☰ 菜单按钮，弹出与托盘一致的应用菜单；穿透状态在菜单中显示勾选
- **1.0.6** — 修复 Effect=None 时窗口全黑：玻璃关闭后所有自绘表面改用正常不透明配色
- **1.0.5** — 隐藏任务栏图标（托盘为唯一入口）；窗口四周加 1px 描边，与桌面/其他窗口分界清晰；拖动/缩放期间自动从亚克力降级为普通模糊，消除拖动滞后
- **1.0.4** — 设置页修正：移除多余的“Open another todo.txt”按钮（托盘菜单已有），下拉框加标签，修正重叠
- **1.0.3** — 图钉图标重绘为真实图钉形状；README 补全快捷键表与版本记录
- **1.0.2** — 标题栏图钉按钮（可见的置顶开关）；置顶状态在对话框关闭后重新声明
- **1.0.1** — 任务栏/托盘/标题栏改用彩色应用图标（此前为默认灰黑图标）
- **1.0.0** — 首个发布：todo.txt 解析、玻璃浮窗、Simpletask 行为、GlassTXT 移植功能

## 文件

- `todo.txt` / `done.txt` — UTF-8（读兼容 BOM/UTF-16/GBK），外部编辑实时同步
- 配置：exe 旁 `config.json`（便携）或 `%APPDATA%\SimpleTaskWin\config.json`
