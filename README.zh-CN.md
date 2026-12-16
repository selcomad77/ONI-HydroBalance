# ONI-HydroBalance

[English](README.md) · [技术分析](docs/technical-analysis.zh-CN.md) · [实验报告](docs/verification.zh-CN.md)

这是两个独立的《缺氧》Mod，已在 **Windows 版 U60-766861** 上测试。在种植冰霜小麦的液培砖里，存水可能在一、二倍速下几乎不降温，切到三倍速后又明显降温。日志显示，模拟引擎刚报告的温度变化有时会在下一次同步中消失。

| Mod | 功能 | 使用场景 |
| --- | --- | --- |
| [HydroBalance 0.1.2](src/HydroBalance/Balance.cs) | 根据延迟返回的热量修正液培砖内水和泥土的温度 | 在存档副本中试用临时修复 |
| [HydroTrace 0.1.0](src/HydroTrace/Trace.cs) | 记录选中液培砖的质量、温度、换热量及消息顺序 | 短时间诊断 |

[Steam 创意工坊订阅](https://steamcommunity.com/sharedfiles/filedetails/?id=3857382229) · [反馈问题](https://github.com/selcomad77/ONI-HydroBalance/issues)

**HydroBalance 仍为实验版。** 最低构建号为 766861。后续版本只要通过启动时的方法、字段和模拟数据布局检查，就可以加载补丁。检查失败时会跳过补丁，并在 Player.log 中记录原因。检查无法识别所有模拟时序变化或官方修复。如果更新后发生异常，请先停用并反馈游戏版本、启用的模组和复现步骤。请勿同时启用本地版和工坊版。

**HydroTrace 是独立可选的诊断工具。** 它使用非托管指针读取原生模拟数据，未设置最高构建号保护，请仅在已验证的版本使用。本项目由玩家独立维护。

## 构建和安装

需要 PowerShell 7.2 或更高版本，以及带 Roslyn 的 .NET SDK（使用 SDK 11 验证）。通过 Steam 浏览游戏本地文件，将下方示例路径替换为实际路径。构建脚本读取本机游戏程序集和自带的 Harmony，输出到 dist 目录。仓库不分发游戏文件。

~~~powershell
./build.ps1 -Managed 'C:\游戏安装路径\OxygenNotIncluded\OxygenNotIncluded_Data\Managed'
~~~

也可以设置环境变量 ONI_MANAGED 指向该目录。将 dist 下需要的文件夹复制到 Windows「文档」中的以下位置。每个 Mod 文件夹下应直接包含对应的 DLL、mod.yaml 和 mod_info.yaml。

~~~text
Klei/OxygenNotIncluded/mods/local/
  HydroBalance/
  HydroTrace/
~~~

在游戏中启用所需 Mod 并重启。可在 Player.log 中检查对应 Mod 的 ready 消息。日常试用只需启用 HydroBalance。停用后重启即可停止运行。请保留未修改的存档用于对照，停用 Mod 无法撤销已经保存的殖民地变化。

## 复现与采样

1. 在有冷却回路的液培砖上种植冰霜小麦，注入温水，剪断灌溉水管并排空输入端，确保小麦仍在生长。
2. 仅启用 HydroTrace，选中**液培砖本体**，在 1×、2×、3× 下分别记录相同的模拟时长。取消选中以关闭 CSV。重载相同初始存档，同时启用两个 Mod 重复实验。再测试持续供水。
3. 日志位于 %USERPROFILE%/AppData/LocalLow/Klei/Oxygen Not Included/HydroTrace。每个文件达到 25 万行后停止记录。采样有额外开销，测性能时请停用 HydroTrace。

~~~powershell
python tools/analyze.py path/to/trace.csv
python tools/verify_live.py path/to/trace.csv
~~~

第一条命令汇总原始返回值。修复生效时原始温度依然可能回跳。第二条命令核对本轮写入结束后的温度，在当前目录新建 verification.csv。请从可写且没有同名文件的目录运行。脚本要求完整连续地跟踪同一份水和泥土，且每次同步只处理一帧。详见[实验边界](docs/verification.zh-CN.md)。

构建完成后，在新的 PowerShell 进程中使用同一个 Managed 路径运行兼容性测试。脚本会让编译后的检查逻辑读取本机游戏程序集，并验证九种不匹配情况。

~~~powershell
./tests/compatibility.ps1 -Managed 'C:\游戏安装路径\OxygenNotIncluded\OxygenNotIncluded_Data\Managed'
~~~

## 离线测试

需要 Python 3.10 以上版本的标准库和 PowerShell 7。在项目根目录打开新的终端运行以下命令。

~~~powershell
python tests/test_trace.py
python tests/fixtures.py
./tests/replay.ps1
python tools/schedule.py
~~~

回放通过模拟游戏接口运行修正逻辑，检查质量和局部能量收支。Harmony 挂接、原生调度、性能和殖民地整体影响仍需在游戏内验证。

[版本记录](CHANGELOG.md) · 项目原创代码和文档使用 [MIT 许可证](LICENSE)。游戏及其资产归各自权利人所有。
