# 随附 SuiFu

**在 Windows 微信里点两条横线，把中间的聊天长截图和附件一起交给 AI。** 长图保留对话、图片缩略图、文件卡片和前后顺序。图纸、PDF 等文件各自独立，方便 AI 对照原件理解「上面那张作废，按新的做」。

这是 **0.6 两线选段试用版**。可先打开试用包中的「两线选段演示.html」练习。网页仅使用虚构的聊天和预置文件，不连接微信。下面是网页演示中的换图示例。

![从客户更正要求开始选段，截取新版图纸和 PDF](docs/preview.png)

[查看桌面版导出示例](docs/selected.png)　·　[使用说明](build/guide.txt)　·　[完整练习长图](docs/example.png)　·　[已发布的 0.5 多选版](https://github.com/XXXia-art/SuiFu/releases/tag/v0.5.0)

## 用两条横线选聊天

1. 完整解压 **SuiFu-0.6-Windows-x64.zip**，运行 **SuiFu.exe**。保留同目录的三个 DLL。适用于 Windows 10 / 11 x64，需要 .NET Framework 4.8 和 Microsoft Edge WebView2 Runtime。试用版未签名。
2. 切到微信，把鼠标放在消息区，按 **Ctrl + Alt + L**。随附识别消息列表的左右边界，显示跟随鼠标的绿色横线。
3. 在第一条消息上方的空隙单击。滚动到另一端，在最后一条消息下方单击。也可以用短横划落线，从下往上选，或在同一屏连点两处。**第二次落线就结束，省去预先多选、框选和 F8。** 选段时右键或 Esc 取消，也能点「重选起点」。
4. 等待随附生成长图并回看取件。看到「已复制」后，在 AI 输入框按一次 **Ctrl + V**，核对总数和版本再发送。接收端不支持多文件粘贴时，可用「按住拖出」。

自动回看默认开启，结束后会滚动前台微信，尝试从消息菜单复制或另存选段内的图片、文件，可能覆盖剪贴板。请让窗口保持可见，暂时不要操作微信。按 Esc 可停止取件并保留截图。只想截长图时，可提前取消「选段或框选后回看取件」。

> 这是实验功能，尚未在真实 Windows 微信和 AI 输入框联合验证。不同微信版本提供的消息列表和菜单不同，未下载、过期、只有位图的文件可能拿不到原件。横线若切过已识别的附件，程序会提示核对。没有自动复制时，请对照长图，用「补原件」或「粘贴附件」补齐缺少的文件，再点「全部复制」。微信提供的图片可能经过压缩。

## 已有长图或微信无法识别消息区

- **已有长图**　用「选择截图」打开长图，回到微信多选复制图片和文件，在随附点「粘贴附件」即可。换客户时请先清空。
- **已多选复制附件**　在微信前台按 **Ctrl + Alt + B**，核对附件数，框住消息区，缓慢滚动，按 **F8** 合并。此模式直接使用本次剪贴板文件列表，不回看微信。还可用 **Ctrl + Alt + X** 手动框选、滚动、按 **F8** 截图。
- **数据范围**　每批最多 30 份附件，合计不超过 100 MB，每张图片不超过 20 MB。程序不读取聊天数据库，不长期监听剪贴板，不代发消息。复制和拖出会在本机 %LOCALAPPDATA%\SuiFu\Outbox 留下文件副本。

## 试一次虚构订单

打开「两线选段演示.html」，点「看一次换图示例」，或在左侧对话中手动点选两条横线。预设区间包含新版图纸和验收 PDF，排除了上方作废的旧图和下方的用料清单。网页可下载裁出的长图和两份练习原件。桌面版在启用标注时还会将对应的编号和文件名加在长图右侧，横线和灰色遮罩不会进入导出图。

想验证多选复制，可以在随附点「选择截图」，打开「练习聊天长图.png」。在「练习原件」文件夹中按 Ctrl + A、Ctrl + C，回到随附点「粘贴附件」，再点「全部复制（5）」。打开「本地收件测试.html」按 Ctrl + V 核对五份材料。01 是聊天长图，02 是作废的旧图，03 是新版图纸，04 是验收 PDF，05 是用料清单。位置不明的多选文件会列在图尾，支持手动「标位置」。关闭标注后，纯多选批次直接保留原截图和文件顺序。

## 构建

准备 Python 3.10 以上、Pillow、Node.js、npm 和 .NET SDK 8。可在 Windows 或 Linux 构建。以下命令从解压的源码根目录执行，首次安装依赖需要访问 npm 和 NuGet。

~~~sh
npm ci --ignore-scripts --prefix web
python build_sdk.py
~~~

输出在 build/bin。请将 SuiFu.exe、Microsoft.Web.WebView2.Core.dll、Microsoft.Web.WebView2.WinForms.dll、WebView2Loader.dll 一起分发，并附带许可文件。已有离线 NuGet 缓存时可用 python build_sdk.py --nuget-root 路径。两线选段演示为 build/line-demo.html，单文件离线页为 build/app.html，本地收件测试为 build/receive.html。网页可以使用已有截图和用户提供的原件做匹配与导出，微信取件需要 Windows 宿主。

## 实现与边界

- source/ChatPane.cs 仅在前台微信进程中查找可见的消息列表，无法唯一确认时停止。source/LineOverlay.cs 在消息区显示辅助横线，取图前隐藏。source/ChatLines.cs 把两次点击换算到拼接图上的位置，按上下边界裁切。选段过程中支持向上、向下和中途折返。鼠标落线时记录屏幕上显示的消息位置，随后发生的滚动惯性不会重定起点或终点。
- source/FilesIn.cs 和 SelectionBatch.cs 只在主动操作时读取 Windows 文件列表（CF_HDROP），校验文件、格式和容量，按列表逐份保留同名或同内容文件。无法读全时整批拒绝。不会根据消息文字解析路径。自动合并前会核对剪贴板序号和微信进程。通过快捷键在微信启动时还检查窗口句柄。无法确认时须手动复制，窗口一致也不能证明当前会话相同。
- web/selection.js 将多选附件绑定到当次长图，换图不会复用上一批文件。完整的多选批次只对缩略图和文件名区域做本地定位。即使没有匹配到位置，仍保留本次明确复制的文件。按钮直接使用 Windows 文件列表，浏览器粘贴只能使用浏览器提供的文件。

- source/Overlay.cs、CaptureSession.cs 和 Stitch.cs 只在用户启动后截取单个可见窗口的选区。两线模式由第二次单击结束，框选模式由 F8 结束。拼接不确定时提示用户返回，回看不会改变长图。
- 「两线选段」和「框选聊天」开启回看时，source/Walk.cs 将新画面与已冻结的长图比对，按相对位置记录附件行。在画面越过边界时，只操作仍完整落在选段内的卡片。未完整出现的可疑卡片会阻止自动整批复制。
- source/WeChatMenu.cs、WindowsMessages.cs 和 MessageCommands.cs 限制目标为前台 Weixin 或 WeChat 的指定消息控件。仅尝试明确识别的复制或另存为命令。另存时只填写新建本地目录中的临时路径，验证对话框、所属进程与返回文件。不会读取聊天数据库。微信可能只提供压缩后的图片。
- source/Formats.cs 给出可附带的扩展名和常见文件头检查。程序不执行或解压附件。source/FilesIn.cs 校验剪贴板归属、序号和本地文件，手动 F6 补入只读取本次截图开始后的新剪贴板内容。位图副本需要人工确认。
- source/Program.cs 拦截 WebView2 内部地址，向本地界面提供本轮文件。source/Packet.cs 检查序号、名称、大小、文件类型，自动整批复制前还比对候选集及字节。自动复制授权一次有效，最长两分钟。WebView2 侧收到的确认仅表示 Windows 已提供文件列表。目标 AI 能接收多少仍需在输入框核实。
- web/receive.js 处理缺项提示、手工补件及本轮自动复制条件。web/context.js 与 web/margin.js 为预览、复制、拖出及 ZIP 共用编号和排序，标注写在聊天像素之外。web/find.js 对手工补充的图片和文档使用缩略图和文件名排查，匹配结果需核对。
- 桌面控件标签可参考 [pywechat 的语言与菜单定义](https://github.com/Hello-Mr-Crab/pywechat/blob/c1ccf09181546bd141412e8959802d1d67048921/src/pyweixin/Uielements.py#L554-L555) 和 [消息类型判断](https://github.com/Hello-Mr-Crab/pywechat/blob/c1ccf09181546bd141412e8959802d1d67048921/src/pyweixin/utils.py#L354-L366)。界面结构会随客户端变化。

## 复测

浏览器脚本依赖 Python Playwright 与 Chromium，默认使用 /usr/bin/chromium，可设置 CHROMIUM_PATH。先完成上面的构建，再按照以下顺序复测。

~~~sh
python build/vectors.py
dotnet run --project tests -c Release -- --selection
dotnet run --project tests -c Release -- --provider
dotnet run --project tests -c Release -- --lines
dotnet run --project tests -c Release -- build/case0.raw build/case1.raw
python tests/ui.py
python tests/context_test.py
python tests/one_step.py
python tests/multi_select.py
python tests/replay.py
python tests/line_web.py
python tests/line_demo.py
python build/package.py
~~~

- tests/LineTests.cs 和 tests/LineSessionTests.cs 测试消息区识别、两次落线、惯性滚动、滚动折返、边界裁切、取消、遮挡和跨界卡片。tests/line_web.py 核对同一段聊天向上或向下选取时的输出、文件内容和复制条件。tests/line_demo.py 测试独立演示的点击、拖动、触屏、键盘和下载结果。
- tests/SelectionTests.cs 生成多选批次，覆盖文件来源、数量、字节、同名重复、剪贴板变化、大小边界和无效文件。tests/multi_select.py 将它们交给模拟的 WebView 通道，检查一次复制、反序文件、单图、未定位、手动粘贴、旧请求丢弃、聊天像素、原件字节和本地收件页。
- tests/ProviderTest.cs 提供测试专用的进程、窗口、可访问性控件、虚拟菜单和文件对话框。它运行实际的拼接、回看、消息筛选、菜单处理、临时文件读取验证与去重逻辑。测试场景涵盖两个方向、菜单缺失、画面越界、窗口切换、剪贴板冲突、位图副本与文件名不符。测试专用代码不进入桌面程序。
- tests/one_step.py 接收 --provider 生成的本轮消息顺序和位置，校验 5 份文件、自动复制次数、手工补件、新截图隔离和本地收件页。测试同时核对每个原件的字节和原聊天区的像素。tests/context_test.py 覆盖同名冲突、手动校正、重复出现与保留原截图。tests/replay.py 在不同显示比例的 Chromium 页面滚动，使用 C# 拼接，再检查导出后的模拟粘贴与拖入。
- 这些测试在 Linux 上运行。系统剪贴板、Windows 微信菜单和实际 AI 客户端之间的完整流程尚未在实机验证。请先用测试账户或无敏感信息的材料检验兼容性。测试时可用微信文件传输助手发送虚构订单的图纸、PDF 和清单，再按使用说明选取两条横线。请记录微信版本、能否读到卡片、能否保存原件、目标接收件数，不要提交聊天内容或客户文件。

## 依赖

构建脚本使用 .NET Framework 4.8 参考程序集和 WebView2 SDK。WebView2 相关许可和声明随二进制分发。Tesseract.js、Tesseract 引擎、中文及英文模型、fflate 相关许可见界面「开源组件与许可」和包内声明。构建时对 Tesseract.js 6.0.1 的离线语言初始化做了小改动，使用语言代码代替字节数组初始化引擎。
