# 随附 SuiFu

把 **1 张完整的聊天长截图和这次多选复制的全部可用附件** 一次粘贴或拖入 AI 输入框。长图保留文字、缩略图、文件卡片和更正顺序。附件各自保留文件内容。不会额外生成聊天文本、清单或压缩包。

**[下载随附 0.5 · Windows 10 / 11 x64 试用版（15.7 MiB）](https://github.com/XXXia-art/SuiFu/raw/56d7ee6067f2f0b271a6cfba0ecdb485d5495c63/v0.5.0/SuiFu-0.5-Windows-x64.zip)**

请先登录有本仓库访问权限的 GitHub 账号。如果没有自动下载，打开 [SuiFu-0.5-Windows-x64.zip 文件页](https://github.com/XXXia-art/SuiFu/blob/56d7ee6067f2f0b271a6cfba0ecdb485d5495c63/v0.5.0/SuiFu-0.5-Windows-x64.zip)，点右上角的 **Download raw file**。绿色 **Code** 菜单中的 **Download ZIP** 下载的是源码。

[v0.5.0 发布说明](https://github.com/XXXia-art/SuiFu/releases/tag/v0.5.0)　·　[使用说明](build/guide.txt)　·　[查看长图示例](docs/example.png)　·　[五份练习材料](https://github.com/XXXia-art/SuiFu/raw/56d7ee6067f2f0b271a6cfba0ecdb485d5495c63/v0.5.0/SuiFu-0.5-Example.zip)　·　[离线演示及校验值](https://github.com/XXXia-art/SuiFu/tree/downloads/v0.5.0)　·　[旧版 0.4](https://github.com/XXXia-art/SuiFu/releases/tag/v0.4.0)

## 在 Windows 微信中使用

1. 右键点击 **SuiFu-0.5-Windows-x64.zip**，选择「全部解压」，再双击解压目录中的 **SuiFu.exe**。保留同目录的三个 DLL。程序未签名，需要 .NET Framework 4.8 和 Microsoft Edge WebView2 Runtime。
2. 在微信多选该段聊天中的图片、PDF 等附件，点击「复制」。如果仍处于多选界面，可以先退出多选。不要再复制其他内容。
3. 保持微信在前台，按 **Ctrl + Alt + B**，核对框选提示中的附件数。框住消息区，慢慢滚动，按 **F8** 完成。
4. 看到「已复制」后，到 AI 输入框按一次 **Ctrl + V**。发送前核对数量和版本。若未自动复制，回到随附核对后点「全部复制」。目标不支持多文件粘贴时用「按住拖出」。

也可以先用「选择截图」打开一张长图，回到微信多选复制附件，再在随附点「粘贴附件」或按 Ctrl + V，确认后点「全部复制」。已有长图时单张图片也计入附件。换客户时先清空。

> 多选模式只处理剪贴板中实际提供的文件。不能从截图补回没有复制出来的原件，也不能证明微信给的是未压缩的原图。仅提供位图、文件过期、下载未完成或格式不支持时，请先检查本地原件。每批最多 30 份、合计不超过 100 MB，单图不超过 20 MB。程序不读取微信聊天数据库、不长期监听剪贴板、不代发消息。输出副本保存在本机 %LOCALAPPDATA%\SuiFu\Outbox。

![随附窗口中的虚构建模订单、图纸和文档](docs/preview.png)

## 试一次虚构订单

选择包内「练习聊天长图.png」。打开「练习原件」文件夹，按 Ctrl + A、Ctrl + C，回到随附点「粘贴附件」，再点「全部复制（5）」。打开「本地收件测试.html」按 Ctrl + V，即可核对收到的五份材料。也可以选择内置的「示例 · 图纸、PDF 和用料清单」。

01 是聊天长图，02 是后来作废的旧图，03 是新版图纸，04 是验收 PDF，05 是用料清单。自动定位只用于排序和标注。位置未确认的多选文件会列在图尾，没有箭头，也可以手动「标位置」。在「带附件截图」或「粘贴附件」前关闭标注，纯多选批次会跳过定位，直接保留原截图和文件列表顺序。ZIP 仅供用户单独点击下载。

原有的 **Ctrl + Alt + X** 仍可用。「框选聊天」的自动回看是独立实验功能，默认开启，会滚动微信并尝试从消息菜单取件，可能改写剪贴板。只想先截长图时取消勾选即可。**Ctrl + Alt + B 不使用回看功能。**

## 构建

准备 Python 3.10 以上、Pillow、Node.js、npm 和 .NET SDK 8。可在 Windows 或 Linux 构建。以下命令从解压的源码根目录执行，首次安装依赖需要访问 npm 和 NuGet。

~~~sh
npm ci --ignore-scripts --prefix web
python build_sdk.py
~~~

输出在 build/bin。请将 SuiFu.exe、Microsoft.Web.WebView2.Core.dll、Microsoft.Web.WebView2.WinForms.dll、WebView2Loader.dll 一起分发，并附带许可文件。已有离线 NuGet 缓存时可用 python build_sdk.py --nuget-root 路径。单文件离线页为 build/app.html，本地收件测试为 build/receive.html。网页可以使用已有截图和用户提供的原件做匹配与导出，微信取件需要 Windows 宿主。

## 实现与边界

- source/FilesIn.cs 和 SelectionBatch.cs 只在主动操作时读取 Windows 文件列表（CF_HDROP），校验文件、格式和容量，按列表逐份保留同名或同内容文件。无法读全时整批拒绝。不会根据消息文字解析路径。自动合并前会核对剪贴板序号和微信进程。通过快捷键在微信启动时还检查窗口句柄。无法确认时须手动复制，窗口一致也不能证明当前会话相同。
- web/selection.js 将多选附件绑定到当次长图，换图不会复用上一批文件。完整的多选批次只对缩略图和文件名区域做本地定位。即使没有匹配到位置，仍保留本次明确复制的文件。按钮直接使用 Windows 文件列表，浏览器粘贴只能使用浏览器提供的文件。

- source/Overlay.cs、CaptureSession.cs 和 Stitch.cs 只在用户启动后截取单个可见窗口的选区。按 F8 固定长图。拼接不确定时提示用户返回，回看不会改变长图。
- 仅在「框选聊天」自动回看模式中，source/Walk.cs 将新画面与已冻结的长图比对，按相对位置记录附件行。在画面越过边界时，只操作仍完整落在原长图内的卡片。未完整出现的可疑卡片会阻止自动整批复制。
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
dotnet run --project tests -c Release -- build/case0.raw build/case1.raw
python tests/ui.py
python tests/context_test.py
python tests/one_step.py
python tests/multi_select.py
python tests/replay.py
python build/package.py
~~~

- tests/SelectionTests.cs 生成多选批次，覆盖文件来源、数量、字节、同名重复、剪贴板变化、大小边界和无效文件。tests/multi_select.py 将它们交给模拟的 WebView 通道，检查一次复制、反序文件、单图、未定位、手动粘贴、旧请求丢弃、聊天像素、原件字节和本地收件页。
- tests/ProviderTest.cs 提供测试专用的进程、窗口、可访问性控件、虚拟菜单和文件对话框。它运行实际的拼接、回看、消息筛选、菜单处理、临时文件读取验证与去重逻辑。测试场景涵盖两个方向、菜单缺失、画面越界、窗口切换、剪贴板冲突、位图副本与文件名不符。测试专用代码不进入桌面程序。
- tests/one_step.py 接收 --provider 生成的本轮消息顺序和位置，校验 5 份文件、自动复制次数、手工补件、新截图隔离和本地收件页。测试同时核对每个原件的字节和原聊天区的像素。tests/context_test.py 覆盖同名冲突、手动校正、重复出现与保留原截图。tests/replay.py 在不同显示比例的 Chromium 页面滚动，使用 C# 拼接，再检查导出后的模拟粘贴与拖入。
- 这些测试在 Linux 上运行。系统剪贴板、Windows 微信菜单和实际 AI 客户端之间的完整流程尚未在实机验证。请先用测试账户或无敏感信息的材料检验兼容性。测试时可用微信文件传输助手发送虚构订单的图纸、PDF 和清单，再按使用说明框选。请记录微信版本、能否读到卡片、能否保存原件、目标接收件数，不要提交聊天内容或客户文件。

## 依赖

构建脚本使用 .NET Framework 4.8 参考程序集和 WebView2 SDK。WebView2 相关许可和声明随二进制分发。Tesseract.js、Tesseract 引擎、中文及英文模型、fflate 相关许可见界面「开源组件与许可」和包内声明。构建时对 Tesseract.js 6.0.1 的离线语言初始化做了小改动，使用语言代码代替字节数组初始化引擎。
