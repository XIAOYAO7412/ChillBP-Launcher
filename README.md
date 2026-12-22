# ChillBP Launcher

把自己在 [BP Character Studio](https://github.com/NinePendoragon/BP-Character-Studio) 导出的角色带进《Chill with You: Lo-Fi Story》。在 Windows 上导入、预览和切换模型，保留游戏原有的语音与身体动作。

**启动器 0.0.2 · 游戏插件 1.4.1**　非官方社区工具。发行包不含角色模型、预览图片、语音、存档或游戏文件。首次启动时模型库为空。

## 快速开始

1. 准备 Windows 64 位、.NET Framework 4.8、Steam 版游戏和 Blender 4.4.x。开发测试使用 Blender 4.4.3。
2. 使用 BP Character Studio 导出自己的 `.blend`，保留原始 Character 网格、Character Pose 骨架、贴图、UV 和描边数据。需要眨眼、嘴型时请同时导出面部动作包。
3. 将发行压缩包解压至可写的独立目录，双击 `ChillBP-Launcher.exe`。确认游戏和 Blender 的位置。若未识别，请点「更改」分别选中 `Chill With You.exe` 和 `blender.exe`。
4. 点击导入区域或拖入一份可信的 `.blend`。启动器会调用本机 Blender，在本地读取游戏场景的骨架信息并转换角色。转换完成后可旋转预览。
5. 完全退出游戏，选中角色，点击「应用选中模型」，再通过 Steam 启动。进入房间后按 **F8** 可临时切换原角色。再次按下切回替换模型。
6. 如需移除插件，退出游戏后点击「还原原版」。启动器的本地模型库会保留。

首次使用默认关闭自动应用。如果启用「导入完成后自动应用」，游戏运行时仍只加入模型库。没有面部动作包也可以导入，缺失的眨眼和口型不会自动生成。预览仅供确认外观，实际光照以游戏为准。

## 兼容与备份

- 仅适配 BP Character Studio 导出结构，暂不支持任意 Blender 工程、FBX 或 VRM。发饰、服装和非标准骨架可能需要单独适配。
- 插件依赖游戏当前的 Windows Mono 版本。更新游戏前建议还原原版。游戏清单与备份不一致时，先检查游戏版本或其他模组，避免强制覆盖。
- 应用时会写入游戏数据目录下的 Managed/ChillBP.dll、ChillBP 文件夹以及两份 Unity 初始化清单。原版清单备份存放于游戏数据目录的 ChillBP 文件夹，请勿手动删除。
- 转换后的模型保存在启动器旁的 Models 文件夹。路径设置保存在 paths.local.txt，最近一次转换日志保存在 LastImport.log。这些文件只供本机使用。换电脑请重新选择路径。
- 旧版使用者请保留旧启动器和自己的原始模型。公开版在独立文件夹中使用，需要重新导入模型。遇到旧版安装不兼容时，先用对应版本还原。

## 遇到问题

在启动器点击「打包反馈」，写明复现步骤、预期与实际效果。渲染问题请补充时段、光照和动作。无需提供游戏存档。

默认 ZIP 仅包含 `report.txt`，其中列出你填写的描述、系统与软件版本、文件是否存在以及上次转换结果分类。不会自动上传。请在提交前自行检查描述中的个人信息。

- **导入失败** 时，可以手动附加出现问题的原始 .blend，文件可能很大。
- **显示异常** 时，可以选中对应模型并勾选附加转换后的 .cbp，便于复现渲染问题。
- 模型附件默认关闭，保存前需要再次确认。附件可能包含角色外观、贴图、动作、脚本和个人路径。请只分享你有权提供的内容。带 PRIVATE 标记的包请勿公开上传。
- 请通过本项目的 GitHub Issues 提交文字报告。公开工单只贴已检查的文字，确需模型时再与维护者约定私下传输方式。不要公开发布存档、完整日志、游戏资源或私人模型。

## 从源码构建

在装有游戏及 .NET Framework 4.8 的 Windows 电脑上，从项目根目录打开 PowerShell，运行以下命令。将示例路径换成本机的游戏目录。

```powershell
.\build.ps1 -Game "D:\SteamLibrary\steamapps\common\Chill with You Lo-Fi Story"
```

输出为 `build\ChillBP-Launcher.exe`。游戏插件和转换脚本已内嵌，无需分发编译目录中的 DLL。构建仅在本地引用游戏程序集。

## 致谢与灵感来源

- [NinePendoragon / BP-Character-Studio](https://github.com/NinePendoragon/BP-Character-Studio) 提供了将《蓝色协议》角色导出为 Blender 模型的工具。ChillBP 的导入流程针对该工具的导出格式开发。
- [lihualuolingyu-wq / chill-whale-mod](https://github.com/lihualuolingyu-wq/chill-whale-mod) 的「蓝色大肥鱼」角色替换 MOD 启发了这个项目。也可以观看 [作者在哔哩哔哩的演示](https://www.bilibili.com/video/BV1UQWo6TEqT/)。

感谢两位作者的分享。本项目与上述项目及游戏官方无隶属关系。请遵守各工具和素材的使用条款。

