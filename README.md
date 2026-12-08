# DiskDelta · 磁盘变化查看器

一个便携式 Windows 图形工具，用两次扫描之间的文件和目录变化，帮助定位“磁盘空间去了哪里”。只读扫描，不内置删除或迁移功能；不联网，不上传扫描数据。

## 下载与使用

在本仓库 **Releases** 下载 `DiskDelta-v1.0.0-win-x64.zip`，解压后双击 `DiskDelta.exe`。

- 适用：Windows 10 / 11 **x64**，需 .NET Framework 4.8（较新的 Windows 通常已自带）。不需要 Python、Node.js、开发环境或安装程序。
- 建议将 EXE 放在 D 盘、其他数据盘或 U 盘的固定文件夹中，避免历史记录继续占用 C 盘。
- 选择磁盘或文件夹，点击 **开始扫描**。第一次建立基准；以后同一电脑、同一磁盘、同一目录的扫描自动对比最近一次记录。
- 从“基准快照”和“对比快照”选择任意两个历史记录，可重新计算差异。方向为 **基准 → 对比快照**。
- 文件变化：新增、变大、变小、删除、修改、类型改变，以及覆盖不全。
- 目录变化：逐层汇总，适合先定位增长最多的目录，再用路径筛选查看里面的文件。
- 当前大文件：按大小排序，方便发现压缩包、转储文件、下载和缓存。
- 空间分布 / 目录树：左侧按大小排列的目录树，右侧面积与大小成比例的矩形图及文件类型统计。双击目录矩形可深入，支持返回上一级、返回根目录。图中最多展示 23 个大项，其余合并；目录树可逐层查看其他项。双击文件类型可筛选大文件，选择“查看这里的变化”可联动变化列表。
- 双击条目或右键定位到资源管理器；删除的路径会打开最近仍存在的父目录。右键可复制完整路径。
- 支持路径关键词、变化类型筛选、点击列头按数值排序。界面每个列表最多显示 10,000 条；CSV 导出包含当前筛选后的**全部**结果。
- “覆盖与跳过”列出无权限、目录联接和云占位文件等。可按需“以管理员重开”，Windows 会显示正常的 UAC 提示；管理员也不保证能读所有系统目录。
- 扫描可以取消；取消的扫描不保存为历史。
- `Ctrl+F` 定位搜索框，`Esc` 取消扫描。类型下拉框按完整扩展名筛选，不依赖文件名的模糊匹配。

## 历史数据与隐私

默认写入 EXE 同目录的 `Data` 文件夹；如果不可写，会要求选择其他目录，不会静默改存 C 盘。`--data <目录>` 可指定位置。记录包含文件路径、逻辑大小、修改时间及用于防止跨电脑误比较的机器/卷标识；**不保存文件内容**。历史数据没有加密，可能暴露用户名和私人文件名，勿随意分享或上传 GitHub。

工具排除自己的历史目录。带着 EXE 到别的电脑可直接用，但会拒绝比较不同电脑或不同卷的快照。要保留历史，移动 EXE 时请同时移动 `Data`。历史可在工具关闭后自行备份或移走；程序不自动删除旧快照。文件很多时，快照和内存占用会增加。

## 怎样理解结果

**磁盘剩余空间变化**来自 Windows 提供的整盘空闲字节数；**文件/目录大小**是扫描可见文件的逻辑长度，两者不一定相等。

- 目录行包含全部子目录，不能将不同层级的目录行相加。
- 硬链接可能让同一份物理数据在多个路径重复计数；稀疏文件、压缩文件也与逻辑大小不同。
- 还原点、系统保留空间、NTFS 元数据、受保护目录、分页和休眠文件等可能无法枚举或无法准确归因。部分文件即使无权读取内容，也能读到大小。
- 目录联接、符号链接、云占位文件等重解析点会跳过，避免跟随到其他盘、循环扫描或下载云内容。需要检查这些目录时，请选择其真实目标路径。
- 如果任一次扫描中某路径存在覆盖缺口，相关文件和目录标为“覆盖不全”，不会把未扫描到的文件直接误判为删除。该类大小和变化值仅代表已观察到的部分。
- 在运行中的系统上逐个枚举文件，并非卷影快照；扫描期间文件仍可能变化。建议两次使用相同权限、相同根目录。
- “修改”仅依据大小及修改时间；不会读取文件内容进行哈希校验。相同大小和修改时间的内容变更不会被发现。移动或重命名通常表现为旧路径删除、新路径新增；不是实际净增长的证明。
- 只扫描文件夹时，顶部显示的空闲空间变化依然是**整个磁盘**的变化。

定位后，先确认文件归属。浏览器缓存可考虑浏览器自带清理，系统更新应使用 Windows 设置中的存储清理；不要仅凭大文件排名手工删除系统、开发环境或项目文件。

## 命令行

```powershell
.\DiskDelta.exe --data D:\DiskDeltaHistory
# GUI-subsystem EXE: use Start-Process -Wait -PassThru to wait for CLI operations.
$p = Start-Process .\DiskDelta.exe -ArgumentList '--scan C:\ --output D:\History\first.snapshot.gz' -Wait -PassThru
$p.ExitCode
Start-Process .\DiskDelta.exe -ArgumentList '--compare D:\History\first.snapshot.gz D:\History\second.snapshot.gz --csv D:\History\changes.csv' -Wait
```

输出目录应提前建立。包含空格的参数需按 Windows 命令行规则加双引号。成功退出码为 0，失败为 1；命令行失败时会尽量在 EXE 旁写 `DiskDelta-error.log`，不弹出阻塞式错误框。快照不可覆盖已有文件。

## 构建与验证

源码采用 C# 和 WinForms，只依赖 Windows .NET Framework，不使用 NuGet。

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\build.ps1 -Test
```

输出 `bin\DiskDelta.exe`。测试包含真实文件增删改、大小变化、压缩快照往返、覆盖缺口、跨电脑/卷校验、CSV 转义，以及实际 WinForms 窗口的连续扫描、历史、筛选、排序、取消和渲染。GUI 测试需要可用的 Windows 桌面会话。

程序未做商业代码签名，下载的新 EXE 可能触发 SmartScreen。发布页提供 SHA-256 用于校验。已在 Windows 10 x64 实机测试；无法保证所有硬件、权限、网络共享或 Windows 版本都具有相同行为。

约 90 万条记录的本机整盘快照已完成图形加载实测；大规模扫描可能占用约 1 GiB 或更多内存。完整测试范围和限制见 [VALIDATION.md](VALIDATION.md)。

## English

DiskDelta is a portable, read-only Windows desktop disk usage snapshot viewer. Compare two scans to find added, grown, shrunk, deleted and metadata-changed files, inspect directory totals and large files, open locations in Explorer, and export filtered changes to CSV. Requires Windows 10/11 x64 and .NET Framework 4.8. Run `DiskDelta.exe`; history stays in the adjacent `Data` folder. No telemetry, automatic updates or file deletion. Incomplete scan coverage is labeled explicitly. Logical file sizes are not physical allocation; hard links, compression, system metadata and protected paths can differ from volume free-space changes. Snapshots contain private file paths and should not be published.

MIT license.

## 设计参考

交互设计参考 [WinDirStat 官方项目](https://github.com/windirstat/windirstat) 的目录、文件类型、空间可视化之间的联动思路，以及 [KDE Filelight](https://apps.kde.org/filelight/) 的图形化逐层探索思路。此项目独立实现扫描、差异引擎和矩形分区图，没有复制这些项目的源码、图标或品牌资源。首版重点是便携、历史对比和只读排查，不包含清理、文件恢复、实时监视、暂停续扫或重复文件内容检测。
