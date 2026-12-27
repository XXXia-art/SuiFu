<h1 align="center">随附 SuiFu</h1>

<p align="center">
  <img src="docs/chatgpt-dog.png" width="192" alt="一只系着花纹方巾的黑白小狗，拿着手机微笑">
</p>

<p align="center"><strong>嘿，chatgpt，chatgpt，帮我和客户对接一下</strong></p>

<p align="center">
  <a href="https://github.com/XXXia-art/SuiFu/raw/refs/heads/main/docs/pocket-motion.mp4">
    <picture>
      <source media="(prefers-reduced-motion: reduce)" srcset="docs/pocket-still.png">
      <img src="docs/pocket-motion.webp" width="800" alt="随附 0.9 的蓝色文件袋从 1 项展开到 3 项、5 项，依次装入聊天长图、PDF、表格、图片和文档，最后合盖显示「已复制」">
    </picture>
  </a>
</p>

<p align="center">
  <strong>0.9 伸缩文件袋预览</strong>　·　<a href="https://github.com/XXXia-art/SuiFu/raw/refs/heads/main/docs/pocket-motion.mp4">高清 MP4（13.8 秒）</a>
</p>

## 当前下载版本 0.7.1

**在微信里点两处，在 AI 对话框里粘贴一次。** 随附 0.7.1 是一个约 210 KB 的 Windows 快捷键工具。没有主窗口、任务栏按钮、常驻的工具条或托盘菜单。

**[下载随附 0.7.1 · Windows 10 / 11 x64 修复版（约 154 KiB）](https://github.com/XXXia-art/SuiFu/raw/28adf7d5c55d7ddbf5e12716fdb00e67420ec62d/v0.7.1/SuiFu-0.7.1-Windows-x64.zip)**

文件名为 **SuiFu-0.7.1-Windows-x64.zip**。如果没有自动开始下载，请打开[压缩包文件页](https://github.com/XXXia-art/SuiFu/blob/28adf7d5c55d7ddbf5e12716fdb00e67420ec62d/v0.7.1/SuiFu-0.7.1-Windows-x64.zip)，点击右上角的 **Download raw file**。 绿色 **Code** 菜单中的 **Download ZIP** 只包含源码。

[0.7.1 发布说明](https://github.com/XXXia-art/SuiFu/releases/tag/v0.7.1)　·　[使用说明](build/guide.txt)　·　[SHA-256 校验值](https://github.com/XXXia-art/SuiFu/blob/28adf7d5c55d7ddbf5e12716fdb00e67420ec62d/v0.7.1/SHA256SUMS.txt)　·　[旧版 0.7.0](https://github.com/XXXia-art/SuiFu/releases/tag/v0.7.0)

**0.7.1 兼容修复**　支持通过消息列表标识、鼠标下的控件或前台微信分隔线定位聊天区。普通模式用 **Ctrl + Alt + L**，微信多选复制后用 **Ctrl + Alt + B**。

![随附两笔选段的离线交互演示，左侧说明只在样例中出现](docs/preview.png)

[使用说明](build/guide.txt)　·　[导出长图示例](docs/selected.png)　·　[图标](docs/icon.png)

## 操作

1. 先退出正在运行的旧版，再将 **SuiFu-0.7.1-Windows-x64.zip** 全部解压到独立文件夹，运行 **SuiFu.exe**。适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8。无需安装、管理员权限或 WebView2。试用版未签名。再次运行同一程序即退出，开机启动设置保持不变。
2. 微信在前台，鼠标移到右侧聊天消息之间，按 **Ctrl + Alt + L**。将手写根号的横线对准第一条消息上方的空隙，单击或横向轻划。可向上或向下滚动，再点另一端的空隙。第二笔就会完成选段。按 Esc 或右键可取消，取件中可按 Esc 停止。
3. 保持微信窗口不动，等蓝色的勾出现。在 ChatGPT 输入框按 **Ctrl + V**。粘贴前后都核对数量。若只看到「仅长图」，请检查是否漏掉附件。用户决定何时发送。

01 是长图，按原有顺序保留文字、图片缩略图、文件卡片和后续更正。自动取件模式从 02 起按首次出现的位置排列附件。编号写在原聊天区域右侧，不覆盖聊天。相同文件的多次出现会沿用同一个编号。没有额外的聊天文本、清单或压缩包。

## 如果看不到横线，或只拿到了长图

- 先最大化微信，收起聊天详情栏，让标题、消息和输入框都在同一屏幕上。鼠标放在聊天气泡之间。支持深色和浅色主题。
- 橙色「仅复制长图」表示没有可供核对的消息控件，已复制的文件只有长图。若能找到附件却取件失败，或分隔线切到卡片，仍会暂存并提示核对。
- 要自己指定附件，先在同一微信聊天里**多选图片、PDF 等附件并复制**，退出微信多选状态，按 **Ctrl + Alt + B**，照常点两条线。确认蓝勾旁的已选附件数，再按 **Ctrl + V**。此方式逐项保留微信复制出来的文件顺序和重复项，不猜测它们在截图里的位置，请自行核对是否属于所选对话。
- 0.7 与 0.7.1 共用后台运行标记。若旧版仍在运行，第一次双击会让旧版退出，之后再启动新版即可。

## 这两笔从哪里来

[个人主页](https://xxxia-art.github.io/)的光标是手写的 [√3](https://github.com/XXXia-art/XXXia-art.github.io/blob/main/assets/decorative/sqrt3-handwritten-c.svg)，左边是《孤独的根号三》。随附把根号的横杠延长为选段线。第一笔留在起点，第二笔和它相遇。文件写进剪贴板并回读一致后，根号收成一个勾。图标用两端一实一空的线呼应选段。

- 纸色、深墨色、链接蓝和左暖右冷的微光取自[主页样式](https://github.com/XXXia-art/XXXia-art.github.io/blob/main/styles/main.css)。附件数字像书页边注，客户材料上没有签名或水印。
- 参照 Apple 的[动效](https://developer.apple.com/design/human-interface-guidelines/motion)、[反馈](https://developer.apple.com/design/human-interface-guidelines/feedback)与[辅助功能](https://developer.apple.com/design/human-interface-guidelines/accessibility)指南。水平笔迹有轻微缓动，竖直坐标始终贴着鼠标。实心与空心区分起止。关闭 Windows 动画效果时省略笔迹缓动和勾的过渡。
- 交互样例用虚构订单说明动作，支持单击、横向短划、滚轮、触屏、键盘和模拟粘贴。页面不访问微信、不访问系统剪贴板、不上传或联网。左侧标题、说明和接收区仅供演示，不随桌面程序启动。

## 边界与隐私

- 只在用户按下快捷键后查询前台微信的消息列表。无可用列表时，在内存里分析微信窗口分隔线，定位用的整窗图像不写入磁盘。选段内的附件通过微信本身的复制和另存为菜单取得。回看会滚动聊天，可能短暂显示微信菜单或保存框并改写剪贴板。没有读聊天数据库、持续监听剪贴板或向模型发送消息的功能。
- 已识别的附件切边、缺件、只有位图、画面中断或剪贴板被改写时，程序不会确认整批复制。提示「未复制」或「已暂存」时，请先不要粘贴。此时微信可能把单个附件留在了剪贴板。文件过期、未下载、客户端不提供相应控件都可能导致漏件。微信返回的图片可能是压缩版。
- 备妥的文件（含单独的长图）写入 %LOCALAPPDATA%\SuiFu\Outbox，待核对材料写入 %LOCALAPPDATA%\SuiFu\Review。Working 是另存时的临时目录。为了让文件在退出后仍可粘贴，程序不会自动删除已交付副本。只操作有权分享的内容，并在接收端读取后按需清理。
- 最多 30 份附件、合计 100 MB，每张图片不超过 20 MB。选段须在一个显示器内，两线相距至少 18 像素。上限 5 分钟、28,000 像素高和 4,000 万像素。支持常用图片、PDF、Office、CSV、文本、压缩包及部分建模文件，详见 [Formats.cs](source/Formats.cs)。实际文件数量和格式取决于微信与接收端。
- 本次在 Linux 交叉编译，系统和微信事件通过模拟适配器测试。真实 Windows 微信、系统剪贴板和 GPT 联合流程尚未实机验证。建议先在文件传输助手发送一张图、一份 PDF 和一条更正消息，选中三条后核对长图及两份附件。

## 构建和验证

在源码根目录执行。默认构建只需要 Python 3.10 以上和 .NET SDK 8。首次还原 .NET Framework 4.8 参考程序集需要 NuGet，已有缓存时可传入 --nuget-root 路径。

~~~sh
python build_sdk.py
python build/package.py
~~~

默认产物为 build/bin/SuiFu.exe。源码里的 0.6 窗口版和网页组件仅供回归验证，不会编入默认程序。需要旧版时，先运行 npm ci --ignore-scripts --prefix web，再运行 python build_sdk.py --classic，输出在 build/classic。

测试向量需要 Pillow，交互演示测试和录制使用 Python Playwright 和 Chromium。浏览器路径默认是 /usr/bin/chromium，可用 CHROMIUM_PATH 指定。可选的无声样片另需 FFmpeg。

~~~sh
python build/vectors.py
dotnet run --project tests -c Release -- --selection
dotnet run --project tests -c Release -- --provider
dotnet run --project tests -c Release -- --lines
dotnet run --project tests -c Release -- build/case0.raw build/case1.raw
python demo/build.py
python tests/gesture_test.py
python demo/film.py
~~~

- [快捷键入口](shortcut/Port.cs)只创建一个接收系统消息的句柄。只有选段时临时显示[手写光标](source/Penmanship.cs)和横线。完成提示不抢焦点，退出会释放快捷键。
- [聊天区识别](source/ChatPane.cs)通过 UI Automation 匹配前台进程、消息列表和几何范围。[布局定位](source/ChatLayout.cs)在控件缺失时匹配标题分隔线和输入框上沿，遇到重叠或无法判断的边界时停止。[布局测试](tests/LayoutTests.cs)只使用虚构的彩色方块。控件标识参考 [weixin-windows-mcp](https://github.com/softsci/weixin-windows-mcp/blob/afb225df938cfa3ad8f798833cd1d558e12254e6/src/weixin_windows_mcp/windows_weixin.py) 和 [pywechat](https://github.com/Hello-Mr-Crab/pywechat/blob/c1ccf09181546bd141412e8959802d1d67048921/src/pyweixin/Uielements.py#L554-L555)。[两线定位](source/ChatLines.cs)记录点击时屏幕上的位置，支持折返与滚动惯性。取图前隐藏辅助层。
- [文件整理](shortcut/Delivery.cs)再次核对消息位置、文件来源和完整性。[文件剪贴板](shortcut/FileClipboard.cs)只写本轮文件列表，持有系统剪贴板时再次校验序号，写入后逐项回读。只有校验成功才显示勾。
- [入口测试](tests/PortTests.cs)使用模拟的窗口和消息循环运行实际快捷键分派。[取件测试](tests/NativeTests.cs)验证原件字节、顺序、重复、缺件、拒绝跨批次文件及多文件粘贴结构。[演示测试](tests/gesture_test.py)逐像素比对浏览器与 C# 的输出。
- 图标和边注数字已预编译。更新时用 python shortcut/compile_art.py 从站点提供的手写矢量笔画和系统衬线字体重建，标准编译无需运行该脚本。
