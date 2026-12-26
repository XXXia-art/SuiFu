<h1 align="center">随附 SuiFu</h1>

<p align="center">
  <img src="docs/chatgpt-dog.png" width="192" alt="一只系着花纹方巾的黑白小狗，拿着手机微笑">
</p>

<p align="center"><strong>嘿，chatgpt，chatgpt，帮我和客户对接一下</strong></p>

**在微信里点两处，在 AI 对话框里粘贴一次。** 随附 0.8 把这段聊天截成一张长图，按顺序附上能从微信取到并核对的原件。文字、图片缩略图和文件卡片都留在原来的位置。

<p align="center"><img src="docs/island.png" width="540" alt="随附的同一个小胶囊，依次显示待命、快捷键设置和复制结果"></p>

[使用说明](build/guide.txt) · [操作预览](docs/preview.png) · [展开设置](docs/settings.png) · [带编号的长图样例](docs/selected.png)

## 在微信里使用

1. 如果 0.7 或 0.7.1 正在运行，再双击一次旧版退出。把 **SuiFu-0.8-Windows-x64.zip** 解压到独立目录，运行 **SuiFu.exe**。适用于 Windows 10 / 11 x64 和 .NET Framework 4.8，无需管理员权限或 WebView2。此试用版未签名。
2. 打开微信主窗口里的聊天，或使用独立聊天窗口。把鼠标放在右侧消息之间，按 **Ctrl + Alt + L**。点击第一条消息上方的空隙，滚到另一端，再点击最后一条消息下方的空隙。可以反向选择。
3. 让微信留在前台，等胶囊显示结果。随附会回看选段，通过微信正常的「复制」或「另存为」尝试取得原件。**不需要预先多选、复制或切换模式。**
4. 切到 ChatGPT 等支持文件粘贴的输入框，按 **Ctrl + V**。请核对附件数量、版本和清晰度，再自行发送。

长图以 01 开头，原件从 02 开始，按首次出现顺序排列。长图右边的数字对应文件名前的编号。相同原件可复用编号。边注超出图片限制时保留原始长图。纯文字选段只复制长图。

## 0.8 的改动

- **主窗口定位**　先读 Windows UI Automation 的消息列表。列表不可用时，利用窗口栏、会话标题、侧栏分界和输入框边缘区分多条分隔线。不会用固定的侧栏宽度截屏。
- **滚动**　先转发滚轮，再按需对齐画面。第一处标记前不做滚动拼接。定点后复用取图缓冲区，静止时检查画面变化，减少横线重复隐藏。连续滚动仍须保留相邻画面的重叠部分。
- **横线**　只随高度变化。青色实心端点是已选起点，蓝色空心端点是当前指向的位置。按 Esc、点右键或再按一次快捷键可取消。
- **附件**　同一个快捷键处理所有选段。程序不会把之前复制的文件混进本次结果。能识别专用消息控件，以及已确认属于当前消息列表、带有明确媒体或文件卡片标识的标准列表项。
- **胶囊**　待命尺寸为 150 × 44 个逻辑像素。点名称展开，点按键录入新组合。开关立即启用或释放快捷键，绑定失败时保留原来的可用组合。拖动名称可移动，收起后点托盘图标或再次启动新版可找回。设置和复制结果在同一处显示。

## 核对结果

| 胶囊提示 | 剪贴板里有什么 |
| --- | --- |
| 已复制长图和 N 份附件 | 长图和本次已核对的 N 份原件 |
| 已复制长图 | 在可读范围内没有识别到附件，只有一张长图 |
| 仅复制长图 | 微信无法提供足够的消息信息，附件未经核对，请对照聊天检查 |
| 未复制或已暂存 | 未确认整批复制。剪贴板可能还留着取件时的临时内容，请先检查本地材料 |

看不到横线时，请把聊天标题、消息和输入框完整放在同一块屏幕上，收起聊天详情，移开遮挡。仍有歧义时会停止选段。出现「未接上」时请往回滚动一点。横线切到附件卡片、文件未下载、画面更换或剪贴板被其他程序更新都会影响交付。

## 数据与限制

- 按下快捷键后才定位前台微信。用于判断布局的整窗画面仅在内存中处理。随附不读取聊天数据库，不扫描微信文件夹，不后台轮询剪贴板，不连接模型，不代发消息。
- 按 **Win + R**，输入 `%LOCALAPPDATA%\SuiFu` 打开本地目录。`Outbox` 是备妥的文件，`Review` 是待核对的材料，`Working` 是另存时的临时目录。`settings.ini` 只记录开关与快捷键。退出不会清理文件或剪贴板。
- 接收端可能在粘贴时就上传文件。请只分享获得授权的内容，确认上传完成后再清理本地副本。
- 两条线至少相距 18 像素，单轮不超过 5 分钟、28,000 像素高或 4,000 万像素。附件最多 30 份、合计 100 MB，单图不超过 20 MB。过期文件、动态表情、语音或无法通过微信菜单取得的文件不保证可取。接收端可能还有自己的格式和大小限制。
- 本版在 Linux 交叉编译并用模拟窗口测试。尚未在真实 Windows 微信与 ChatGPT 间联调。建议先用「文件传输助手」中的一张图片和一份 PDF 验证。

## 构建和验证

默认构建需要 Python 3.10 或更新版本和 .NET SDK 8。首次还原 .NET Framework 4.8 参考程序集需要 NuGet。常规构建使用预编译图标和数字字形。

~~~sh
python build_sdk.py
python demo/build.py
python build/package.py
~~~

主程序位于 `build/bin/SuiFu.exe`，便携包和源码包位于 `deliver`。要同时生成练习材料和视频，请在打包前执行下面的测试与演示命令。生成测试向量需要 Pillow。演示测试使用 Python Playwright 和 Chromium，可通过 `CHROMIUM_PATH` 设置浏览器路径。视频录制还需要 FFmpeg。

~~~sh
dotnet build build/CheckIsland.csproj
python build/vectors.py
dotnet run --project tests -c Release -- --window
dotnet run --project tests -c Release -- --lines
dotnet run --project tests -c Release -- --provider
dotnet run --project tests -c Release -- --selection
dotnet run --project tests -c Release -- build/case0.raw build/case1.raw
python tests/island_test.py
python tests/gesture_test.py
python demo/showcase.py
python demo/film.py
python build/package.py
~~~

界面由 [WPF 胶囊](shortcut/Island.xaml) 和[窗口控制器](shortcut/Island.cs)构成，运行时只加载程序内嵌的标记。全局快捷键由[消息窗口](shortcut/Port.cs)接收。[聊天识别](source/ChatPane.cs)、[布局定位](source/ChatLayout.cs)、[实时选段](source/CaptureSession.cs)、[拼接](source/Stitch.cs)和[文件交付](shortcut/Delivery.cs)分别做范围和来源校验。[布局回归测试](tests/WindowTests.cs)用匿名色块模拟三栏微信窗口。旧版 WebView2 界面仅供 `--classic` 兼容构建和回归测试，默认程序不加载网页。

## 设计参考

胶囊采用[紧凑与展开两种信息层级](https://developer.apple.com/design/human-interface-guidelines/live-activities)。[动效](https://developer.apple.com/design/human-interface-guidelines/motion)集中在开关和尺寸变化，频繁移动的横线保持静态。[操作反馈](https://developer.apple.com/design/human-interface-guidelines/feedback)在胶囊原位短暂显示。交互调研还参考了 [CleanShot X](https://cleanshot.com/) 的截图交付和 [NotchDrop](https://www.notchdrop.com/) 的小型文件入口。所有界面、双线图标和离线示例均在本项目内绘制。
