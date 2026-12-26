# 随附 SuiFu

把 Windows 微信里的整段聊天和对应的图片、文档一次粘贴或拖入 AI。长截图保留消息原貌，右侧的编号把每份原件和它在对话里出现的位置对应起来。

**0.4 试用版**　·　Windows 10 / 11 x64　·　本地处理　·　[操作说明](build/guide.txt)　·　[查看带编号的长图](docs/example.png)

**[下载 Windows 试用版](https://github.com/XXXia-art/SuiFu/raw/45b75b4a5f7ea002946312d270f533030765cd04/v0.4.0/SuiFu-0.4-Windows-x64.zip)**　·　[五份示例材料](https://github.com/XXXia-art/SuiFu/raw/45b75b4a5f7ea002946312d270f533030765cd04/v0.4.0/SuiFu-0.4-Example.zip)　·　[版本说明和其他下载](https://github.com/XXXia-art/SuiFu/releases/tag/v0.4.0)

若点击后没有开始下载，请先登录 GitHub，再从 [下载目录](https://github.com/XXXia-art/SuiFu/tree/downloads/v0.4.0) 打开所需文件并点击 **Download raw file**。

## 快速上手

1. 将 SuiFu-0.4-Windows-x64.zip 完整解压到本地，双击 SuiFu.exe。需要 .NET Framework 4.8 和 Microsoft Edge WebView2 Runtime。
2. 在微信按 Ctrl + Alt + X，框住滚动消息区。慢慢向上或向下滚动，按 F8 结束。
3. 暂时不要操作微信。随附会尝试回看刚截过的消息，通过「复制」或「另存为」取件。看到「已复制」后，在 AI 输入框按一次 Ctrl + V，核对数量后自行发送。
4. 若有漏件，点「定位」和「补原件」。手动调整后点「全部复制」。接收端不支持多文件粘贴时可用「按住拖出」。

> 自动取件为实验功能，默认开启，会滚动当前微信窗口、覆盖剪贴板并在本机保留文件副本。它依赖微信版本、可访问性控件和文件下载状态，可能漏件或只取得压缩图。请先用虚构示例试用，并注意客户资料的分享权限。程序不读取聊天数据库，不自行连接 AI 或发送消息。

![随附窗口中的虚构建模订单、图纸和文档](docs/preview.png)

## 示范

在界面选择「示例 · 图纸、PDF 和用料清单」。01 为聊天长图，右侧留白标明 02 对应旧图、03 对应新版、04 对应验收 PDF、05 对应用料清单。编号由同一组消息坐标生成。即使接收端改变排列，也能对照前后文判断哪版作废。示例素材均为虚构内容，不会触发自动复制。

## 构建

准备 Python 3.10 以上、Pillow、Node.js、npm 和 .NET SDK 8。可在 Windows 或 Linux 构建。以下命令从解压的源码根目录执行，首次安装依赖需要访问 npm 和 NuGet。

~~~sh
npm ci --ignore-scripts --prefix web
python build_sdk.py
~~~

输出在 build/bin。请将 SuiFu.exe、Microsoft.Web.WebView2.Core.dll、Microsoft.Web.WebView2.WinForms.dll、WebView2Loader.dll 一起分发，并附带许可文件。已有离线 NuGet 缓存时可用 python build_sdk.py --nuget-root 路径。单文件离线页为 build/app.html，本地收件测试为 build/receive.html。网页可以使用已有截图和用户提供的原件做匹配与导出，微信取件需要 Windows 宿主。

## 实现与边界

- source/Overlay.cs、CaptureSession.cs 和 Stitch.cs 只在用户启动后截取单个可见窗口的选区。按 F8 固定长图。拼接不确定时提示用户返回，回看不会改变长图。
- source/Walk.cs 将新画面与已冻结的长图比对，按相对位置记录附件行。在画面越过边界时，只操作仍完整落在原长图内的卡片。未完整出现的可疑卡片会阻止自动整批复制。
- source/WeChatMenu.cs、WindowsMessages.cs 和 MessageCommands.cs 限制目标为前台 Weixin 或 WeChat 的指定消息控件。仅尝试明确识别的复制或另存为命令。另存时只填写新建本地目录中的临时路径，验证对话框、所属进程与返回文件。不会读取聊天数据库。微信可能只提供压缩后的图片。
- source/Formats.cs 给出可附带的扩展名和常见文件头检查。程序不执行或解压附件。source/FilesIn.cs 校验剪贴板归属、序号和本地文件，手动 F6 补入只读取本次截图开始后的新剪贴板内容。位图副本需要人工确认。
- source/Program.cs 拦截 WebView2 内部地址，向本地界面提供本轮文件。source/Packet.cs 检查序号、名称、大小、文件类型，自动整批复制前还比对候选集及字节。自动复制授权一次有效，最长两分钟。WebView2 侧收到的确认仅表示 Windows 已提供文件列表。目标 AI 能接收多少仍需在输入框核实。
- web/receive.js 处理缺项提示、手工补件及本轮自动复制条件。web/context.js 与 web/margin.js 为预览、复制、拖出及 ZIP 共用编号和排序，标注写在聊天像素之外。web/find.js 对手工补充的图片和文档使用缩略图和文件名排查，匹配结果需核对。
- 桌面控件标签可参考 [pywechat 的语言与菜单定义](https://github.com/Hello-Mr-Crab/pywechat/blob/c1ccf09181546bd141412e8959802d1d67048921/src/pyweixin/Uielements.py#L554-L555) 和 [消息类型判断](https://github.com/Hello-Mr-Crab/pywechat/blob/c1ccf09181546bd141412e8959802d1d67048921/src/pyweixin/utils.py#L354-L366)。界面结构会随客户端变化。

## 复测

浏览器脚本依赖 Python Playwright 与 Chromium，默认使用 /usr/bin/chromium，可设置 CHROMIUM_PATH。先完成上面的构建，再按照以下顺序复测。

~~~sh
python build/vectors.py
dotnet run --project tests -c Release -- --provider
dotnet run --project tests -c Release -- build/case0.raw build/case1.raw
python tests/ui.py
python tests/context_test.py
python tests/one_step.py
python tests/replay.py
python build/package.py
~~~

- tests/ProviderTest.cs 提供测试专用的进程、窗口、可访问性控件、虚拟菜单和文件对话框。它运行实际的拼接、回看、消息筛选、菜单处理、临时文件读取验证与去重逻辑。测试场景涵盖两个方向、菜单缺失、画面越界、窗口切换、剪贴板冲突、位图副本与文件名不符。测试专用代码不进入桌面程序。
- tests/one_step.py 接收 --provider 生成的本轮消息顺序和位置，校验 5 份文件、自动复制次数、手工补件、新截图隔离和本地收件页。测试同时核对每个原件的字节和原聊天区的像素。tests/context_test.py 覆盖同名冲突、手动校正、重复出现与保留原截图。tests/replay.py 在不同显示比例的 Chromium 页面滚动，使用 C# 拼接，再检查导出后的模拟粘贴与拖入。
- 这些测试在 Linux 上运行。系统剪贴板、Windows 微信菜单和实际 AI 客户端之间的完整流程尚未在实机验证。请先用测试账户或无敏感信息的材料检验兼容性。测试时可用微信文件传输助手发送虚构订单的图纸、PDF 和清单，再按使用说明框选。请记录微信版本、能否读到卡片、能否保存原件、目标接收件数，不要提交聊天内容或客户文件。

## 依赖

构建脚本使用 .NET Framework 4.8 参考程序集和 WebView2 SDK。WebView2 相关许可和声明随二进制分发。Tesseract.js、Tesseract 引擎、中文及英文模型、fflate 相关许可见界面「开源组件与许可」和包内声明。构建时对 Tesseract.js 6.0.1 的离线语言初始化做了小改动，使用语言代码代替字节数组初始化引擎。
