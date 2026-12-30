# 丝之歌 · Directional Needle Strike 设置增强补丁

给已有的 **Directional Needle Strike 1.2.10** 增加可拖动的 **F8 游戏内配置面板**。本项目不重写原版的战斗机制：仍是在释放蓄力斩时按住「上」或「下」来改变方向。

## 功能

- F8 打开或关闭设置；也可以点面板里的「关闭」。
- 默认简体中文，可切换 English、日本語、한국어、Español。设置立即生效，自动保存。
- 拖动标题栏调整位置，重启后保留；「重置位置」把面板移回左上角。
- 窗口变窄时语言按钮分行，空间不足时设置区可以滚动。
- Debug 文件日志默认关闭，和 BepInEx 的详细日志分开；关闭不删除旧日志。

## 安装（Windows）

1. 从原发布渠道取得 **Directional Needle Strike 1.2.10**，并安装适用于《空洞骑士：丝之歌》的 **BepInEx 5**。先运行一次游戏初始化 BepInEx，再退出。
2. 确认原 Mod 位于 `BepInEx\plugins\DirectionalNeedleStrike\DirectionalNeedleStrike.dll`，其 SHA-256 与下表一致。补丁拒绝覆盖其他构建。原 Mod 已经改过的，先恢复备份。
3. 下载这个仓库（**Code → Download ZIP**）并解压。在解压目录打开 **Windows PowerShell 5.1**，运行：

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File .\Manage-Mod.ps1 -Action Install -GameDirectory 'D:\Games\Hollow Knight Silksong'
   ```

   把示例路径换成自己的游戏目录。`-ExecutionPolicy Bypass` 仅作用于这次启动的 PowerShell；建议检视脚本后再运行。
4. 启动游戏，在主菜单或存档中按 **F8**。若要测试蓄力斩，先在存档中学会该招式；向下斩默认只在空中生效。

| 项目 | 要求 |
| --- | --- |
| 平台 | Windows，Steam / GOG 的游戏目录结构；需要 Windows 自带的 .NET Framework C# 编译器 |
| 原版 Mod | Directional Needle Strike 1.2.10 |
| 原 DLL SHA-256 | `C74CDA4F4121EC3FF30AD8EA2AD424759CBE04ED01AC948B5308BDD663FBB113` |
| 配置文件 | `BepInEx\config\com.suys.directionalneedlestrike.cfg` |

## 只生成、不安装

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File .\Manage-Mod.ps1 -Action Build -GameDirectory 'D:\Games\Hollow Knight Silksong' -OriginalDll 'C:\Mods\DirectionalNeedleStrike.dll'
```

默认生成到 `dist\DirectionalNeedleStrike.dll`。也可以用 `-OutputDll` 指定尚不存在的输出文件。此模式不修改游戏目录。

## 卸载和排查

退出游戏后运行安装命令，把 `-Action Install` 改为 `-Action Uninstall`。它会校验并还原备份，保留配置和存档。如果 DLL 已被其他更新覆盖，脚本不会自动回退；需要回退时，可手动检查并从 `DirectionalNeedleStrike.dll.before-f8-enhancement.bak` 恢复。

- **F8 没反应**：确认 `BepInEx\LogOutput.log` 有 `Directional Needle Strike 1.2.10 loaded`，游戏窗口有焦点，再按 F8。
- **上下斩方向不对**：先确认已学会蓄力斩，并在松开攻击键时持续按住目标方向。下斩还要满足空中限制（可在面板关闭）。
- **定位异常**：点「重置位置」，或退出游戏后把配置里的 `PanelPosition` 改回 `35,25`。
- **诊断**：启用 Debug 文件日志后，查看 `BepInEx\DirectionalNeedleStrike-debug.txt`；排查完建议关闭。

## 原 Mod 与发布说明

原 Mod 名为 **Directional Needle Strike**，插件标识为 `com.suys.directionalneedlestrike`。本仓库只包含 F8 增强补丁脚本和新增的界面源码，不包含原作者的 DLL 或完整战斗源码，也不包含游戏内容、第三方依赖或存档。请从你取得原 Mod 的发布渠道获取原版，不要把本项目当成独立可用的 Mod。原 Mod 和游戏内容的权利归各自权利人。

[全纹章录制清单与投稿草稿](docs/showcase.md)
