# 随附 0.9.1 验证记录

2026 年 12 月 27 日。测试使用虚构的建模订单，在 Linux 下编译 Windows x64 程序。Windows 界面和剪贴板试跑使用 Wine、Windows Desktop Runtime 8 和隔离显示环境。微信消息、窗口和菜单由测试程序模拟，文件实际写入磁盘，粘贴接收端为 Chromium 本地页面。尚未在原生 Windows 微信与 ChatGPT 之间联调。

## 四项回归

| 0.9 发生的误复制 | 0.9.1 的结果 |
| --- | --- |
| 把 160 × 104 的 PNG 当作原图 | 经同一条消息的「另存为」取得 1600 × 1040 原图，内容与样本完全一致。只有小图时拒绝整批复制。 |
| 同名且同为 184,241 字节的错版 PDF | 两种取件结果冲突时拦截。只有一个来源时要求选原件，选到不同内容时保留待核对状态。 |
| PDF 只写入前 8,192 字节 | 最后一次保存不完整，未整批复制。 |
| PNG 只写入前 4,096 字节 | 数据块不完整，未整批复制。 |

三轮回放使用原先 53 个场景的相同输入。每轮均获得以下结果。

- 25 个正常场景全部交付正确，4 个自动完成，21 个模拟用户提供了独立的 PDF 原件。
- 24 个保护场景中，22 个暂存，1 个因剪贴板变化而停止，1 个在缺少微信消息控件时只复制长图。
- 4 个故障场景中，1 个恢复了正确原图，3 个拦截。原先的缩略图检查只接受停止交付。本次也接受从同一消息恢复与参考原件逐字节一致的图片。该场景还包含一份需要手动核对的 PDF。
- 每轮核对 39,610 行聊天像素及交付的 56 份附件。9 个无关样本均未被打开，受监测的原文件未被改写。

另测 25 个正常场景的双菜单版本，全部自动完成。另存为正反对照 8 项、额外异常与恢复 17 项均通过。向 Chromium 实际粘贴 7 次，3 次按顺序收到长图、原图和 PDF，4 次拦截后收到 0 个文件。文件选择框另行测试了取消、选错、托盘重试和选对。

**范围限制**　上述场景包含按预期停止和人工核对流程，不能当作全自动成功率。两份内容相同的文件仍可能同为旧版。图片大小与画面比较只能筛查疑似缩略图。PDF 检查覆盖文件尾与交叉引用结构，无法替代完整的 PDF 阅读器。

## 从源码验证

需要 Python 3.10+、.NET SDK 8，首次构建需还原 .NET Framework 4.8 参考程序集。生成图片样本需要 Pillow。

~~~sh
python build_sdk.py
python demo/build.py
python build/vectors.py
dotnet build build/CheckIsland.csproj
dotnet run --project tests -c Release -- --integrity
dotnet run --project tests -c Release -- --lines
dotnet run --project tests -c Release -- --window
dotnet run --project tests -c Release -- --provider
dotnet run --project tests -c Release -- --selection
dotnet run --project tests -c Release -- build/case0.raw build/case1.raw
python build/package.py
~~~

`--integrity` 验证 PDF、PNG 和预览图规则。`--lines` 含两种模拟微信目录下的四项回归、快捷键和文件袋交付检查。测试目录由程序在临时位置创建，无需真实微信数据。这些仓库内的测试覆盖核心故障，与另行运行的 53 项系统模拟范围不同。

安装 Python Playwright，并将 `CHROMIUM_PATH` 指向本机 Chromium 后，可运行 `python tests/island_test.py` 和 `python tests/gesture_test.py` 验证离线演示。Windows 界面可通过 `python build_sdk.py --test-surface` 构建，运行 `build/bin/SurfaceCheck.exe` 验证各状态。常规程序为 `build/bin/SuiFu.exe`，便携压缩包位于 `deliver`。

[使用指南](guide.md) · [回到首页](../README.md)
