# 源码导航

- 主界面和静态预览见 Main.xaml、Launcher.cs 和 Portrait.cs。
- Core.cs 调用本机 Blender，import.py 负责转换入口，skeleton.py 读取本机游戏骨架，convert.py 和 validate.py 完成转换及校验。
- Setup.cs 管理安装与还原，ChillBP.cs 是游戏内插件。
- Feedback.cs 在本机生成用户指定的反馈包。

构建步骤见[项目首页](../README.md)。请勿提交模型、存档、日志或本地路径配置。
