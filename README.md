# Directional Needle Strike · 丝之歌方向蓄力斩

**创意与版本需求：[@yusheng4568](https://github.com/yusheng4568)**

这是《空洞骑士：丝之歌》的 Directional Needle Strike 官方项目仓库。Mod 让八个纹章的蓄力斩都能朝上或朝下释放，并提供可拖动的 F8 设置面板。发布包是**完整 Mod**，不需要先安装旧版，也不需要运行补丁脚本。

## AI 制作声明

本 Mod 的最初创意及各版本的更新、调整需求由 [@yusheng4568](https://github.com/yusheng4568) 提出，Mod 的制作与代码实现基本由 AI 完成。

## 下载与安装（Windows）

1. 安装适用于《空洞骑士：丝之歌》的 **BepInEx 5**，运行游戏一次，确认 `BepInEx\plugins` 文件夹已生成，然后退出游戏。
2. 从 [GitHub Releases](https://github.com/yusheng4568/silksong-directional-needle-strike/releases/tag/v1.2.10-sword-art-pose) 下载 `DirectionalNeedleStrike-1.2.10-Sword-Art-Pose.zip`。
3. 把压缩包中的 `BepInEx` 文件夹合并到游戏根目录（`Hollow Knight Silksong.exe` 所在目录）。已装旧版的，先备份旧 DLL，再用新版覆盖；不要同时保留两份 `.dll`。
4. 确认 DLL 位于下列路径。启动游戏，按 **F8** 打开设置。

```text
Hollow Knight Silksong/
└── BepInEx/
    └── plugins/
        └── DirectionalNeedleStrike/
            └── DirectionalNeedleStrike.dll
```

## 怎么用

先在存档中学会蓄力斩。按住攻击键蓄力，在**松开攻击键的同时**按住「上」或「下」。不按方向则保留原版横斩。下斩默认要求角色在空中，可以在面板里关闭这项限制。

- **上下剑技动作**：仅上下蓄力斩的人物姿势随出招方向转动，收招后回正；不改变普攻、横斩、判定、位移或特效。
- **F8 设置**：默认简体中文，也支持英语、日语、韩语和西班牙语。设置立即生效并自动保存。
- **移动面板**：拖动标题栏，松开鼠标保存位置；点击「重置位置」回到默认位置。
- **猎手上斩**：特效起点与下斩按 180° 对位，修正上斩偏前。不改变下斩、角色位移或其他纹章。
- **日志**：Debug 文件日志默认关闭，与 BepInEx 的详细日志开关独立。

## 卸载与排查

- **卸载**：退出游戏后删除 `BepInEx\plugins\DirectionalNeedleStrike\DirectionalNeedleStrike.dll`。想回退时，把备份的旧 DLL 放回原位。无需删除存档或配置。
- **F8 没反应**：确认游戏窗口有焦点，并检查 `BepInEx\LogOutput.log` 中是否出现 `Directional Needle Strike 1.2.10 loaded`。
- **上下斩方向不对**：确认已经学会蓄力斩，并在松开攻击键时还按着目标方向；如果是下斩，再检查是否在空中。
- **配置文件**：`BepInEx\config\com.suys.directionalneedlestrike.cfg`。开启 Debug 文件日志后可查看 `BepInEx\DirectionalNeedleStrike-debug.txt`。

## 版本及源码说明

当前发布是 **1.2.10 · 上下剑技动作对齐**。发布包中只有 Mod DLL 和本教程，不包含 BepInEx、游戏文件、存档或视频。仓库中的 `src/` 和 `Manage-Mod.ps1` 是面板和修正的构建工具，不是完整的原始战斗源码；普通玩家直接安装 Release 包即可。

本仓库目前仅公开部分源码，未发布完整 Mod 源码，也未采用开源许可证。仓库可公开访问，不等于已授予修改或再分发许可。

`DirectionalNeedleStrike.dll` SHA-256：`995379FEE434A661D2770C9F34981EC6CCDAB8C71364649241F270409582D1CF`
