# Codex 额度球

一个显示 Codex 剩余额度的水墨悬浮球。GPT 在干活，你可以把球甩出去，弹几下，解解压。

<p align="center">
  <img src="docs/demo.gif" width="640" alt="按住墨球边拖边蓄力，甩出去后沿着屏幕边缘反弹，最后用鼠标接住">
</p>

这是我的第一个开源项目。最开始只是想知道 Codex 还剩多少额度，后来发现，等它写代码的时候，手边有个球玩也挺好。

## 先把球放到桌面上

1. 在 64 位 Windows 上安装并登录 [Codex](https://developers.openai.com/codex/)，确认账号能查看用量。
2. 从 [Releases](https://github.com/max-lichen/codex-quota-ball/releases/latest) 下载 `codex-quota-ball-windows-x64.zip`，解压后双击 `CodexQuota.exe`。程序需要 .NET Framework 4.8。
3. 在屏幕右侧找到小球。单击看详情，右键可调整重力、隐藏或退出。找不到球时，右键任务栏托盘里的墨圈图标，选「恢复默认位置」。

## 怎么玩

| 想做什么 | 鼠标操作 |
| --- | --- |
| 挪个位置 | 左键慢拖，停一下再松手。 |
| 甩出去 | 快速划一段距离，趁手还在动时松开左键。球会拖着墨迹弹回来。 |
| 蓄力 | 按住左键，可以边拖边蓄。约 2.4 秒蓄满，出现方向箭头时松手就能发射。 |
| 放弃发射 | 停稳再松手，积下的能量会[散成一圈墨点](docs/pop.gif)。 |
| 接住球 | 左键点中飞行的球，或按住左键等球经过。球会停下并跟着鼠标走，松手放开。 |
| 调重力 | 右键选择「重力效果」。默认仅甩出时生效，也可以选「松手也下落」或「关闭重力」。 |

## 这个数字怎么看

<p align="center">
  <img src="docs/preview.png" width="418" alt="模拟数据，5 小时额度剩余 97%，周额度剩余 88%，球上显示 88%">
</p>

球上显示 **Codex 剩余百分比**。如果有多个额度周期，取剩余比例最低的一个。上图用的是模拟数据，5 小时额度还剩 97%，周额度还剩 88%，所以球上写着 **88%**。

每分钟自动刷新一次。单击小球能看到各周期的重置时间、倒计时和上次同步时间，也可以点「立即刷新」。同步失败时，详情会提示是否正在显示上一次的结果。

### 为什么显示「—」

- 首次同步未成功、账号未返回额度，或额度刚到重置时间、还在等待新数据时，球上会显示「—」。
- 先检查网络和 Codex 的登录状态。如果提示找不到 Codex，请确认 `codex.exe` 位于 `%LOCALAPPDATA%\OpenAI\Codex\bin\<版本号>\` 下，或将它所在的文件夹加入 `PATH`。

## 数据从哪里来

额度球通过本地 `codex.exe app-server --stdio` 调用 [Codex App Server](https://developers.openai.com/codex/app-server/) 的 `account/rateLimits/read`，沿用 Codex 的登录状态。它只查询额度，不会发起对话，也无需在球里输入 API 密钥。

额度球只将位置和重力偏好写入 `%LOCALAPPDATA%\CodexQuotaOrb\position.txt`。额度数据仅保留在内存中。程序没有独立的遥测服务。

## 从源码运行

在 64 位 Windows 上用 Windows PowerShell 5.1 打开项目目录。构建脚本使用 .NET Framework 自带的 C# 编译器和 WPF，无需安装 Visual Studio。

```powershell
.\build.ps1
.\CodexQuota.exe
```

运行 `.\test.ps1` 会重新编译并在当前 Windows 桌面会话中测试额度显示、自动刷新间隔、蓄力、反弹、重力和接球。测试使用模拟数据，无需登录 Codex。截图和测试结果写入 `checks\`，默认由 Git 忽略。

想改手感，可以从 [Motion.cs](Motion.cs) 的甩动判断与重力参数、[Charge.cs](Charge.cs) 的蓄力曲线开始。书法数字和山水在 [Ink.cs](Ink.cs)，墨迹拖尾在 [Tail.cs](Tail.cs)，额度读取在 [Quota.cs](Quota.cs)。

## 贡献者

- [max-lichen](https://github.com/max-lichen) 是项目作者，提出了把额度球甩出去解压的想法，设计了水墨风格和蓄力、接球等玩法。
- [Codex](https://github.com/codex) 作为 AI 编程助手，协助实现了额度同步、水墨绘制和弹跳物理效果，并参与测试和文档编写。

## 许可

[MIT](LICENSE) · 个人开源项目，与 OpenAI 无隶属关系。
