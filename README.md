# Douyin Parse

Windows 上的抖音作品解析与下载工具。粘贴分享文本、作品链接或作者主页，预览封面、选择画质，再把视频、图集和实况图集保存到本地。

**[下载最新正式版](https://github.com/DLWangSan/douyin_parse/releases/latest)**　·　[版本记录](https://github.com/DLWangSan/douyin_parse/releases)　·　[反馈问题](https://github.com/DLWangSan/douyin_parse/issues)

![Douyin Parse 作品列表，展示视频画质选择、图集类型和批量下载](docs/v3-preview.png)

## 第一次使用

1. 在发布页的 **Assets** 中下载名称以 `win-x64.exe` 结尾的文件。3.0 适用于 64 位 Windows，已包含 .NET 运行时，无需安装 Python 或 .NET。
2. 将 EXE 放进一个有写入权限的固定文件夹，双击运行。可以先点 **载入示例作品**，用内置的短片和图集体验下载。
3. 在 **作品解析** 中粘贴链接，按 Enter。若提示未登录，点提示条上的 **扫码登录**，用抖音 App 确认后重新解析。
4. 勾选作品，选择画质，点 **下载选中**。默认保存在 `%USERPROFILE%\Downloads\Douyin Parse`，也可以在窗口底部更改位置。

扫码登录需要 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。如果登录窗口提示缺少组件，请安装对应的 Evergreen Runtime。

## 怎样选择作品和画质

| 想做什么 | 操作 |
| --- | --- |
| 保存单个作品 | 粘贴分享文本或作品链接。只解析出一条结果时会自动选中。 |
| 批量选择作者的作品 | 直接粘贴主页，或在粘贴作品链接后勾选 **同时解析作者主页**。页数可设为 1 到 50。 |
| 比较同一分辨率的不同版本 | 展开作品右侧的画质菜单，查看码率和可用的文件大小。 |
| 保存混合图集 | 选择图集后下载，图片和实况视频会按原始顺序编号，存入独立文件夹。 |
| 管理下载任务 | 在 **下载队列** 暂停、继续或取消任务，在 **未完成** 中重试。任务记录仅保留到本次退出。 |
| 从文件导入 | 将可信的 JSON 拖入窗口，或按 Ctrl+O。支持作品对象、作品数组、`aweme_detail` 和 `aweme_list`。每个文件最大 32 MiB。 |

**最高码率** 只比较本次响应中实际提供的版本。标有 ≈ 的数值由文件大小和时长估算，包含音频和容器开销。高码率不能证明文件是上传原片。导入 JSON 时，封面和媒体地址仍可能需要联网，也可能已经过期。

## 更新与迁移

在 **设置 → 版本更新** 中点击 **检查更新**。应用只在点击时查询 GitHub 最新正式版。发现更新后，打开发布页下载新版，等待下载任务完成，退出旧程序，再将新 EXE 放到原文件夹中。

3.0 使用 C# 和 WPF。使用旧版的用户可以保留原有下载文件，主题、画质和下载位置在新版中单独设置。仍需 Python 版时可下载 [v2.0.6](https://github.com/DLWangSan/douyin_parse/releases/tag/v2.0.6)。

## 登录和常见问题

**重启后为什么又提示未登录？**

扫码登录会立即更新本次会话，并尝试将登录信息写入启动工作目录的 `douyin_cookie.txt`。从快捷方式或命令行启动时，工作目录可能与 EXE 所在目录不同。若设置了 `DOUYIN_COOKIE` 环境变量，重启后它优先于本地文件。

**登录后仍然提示空响应或 HTTP 403 怎么办？**

先在抖音中确认该账号可以查看作品，并检查登录是否过期。短链能跳转只说明作品地址可以识别。若详情服务没有返回可用数据，应用无法列出画质。反馈时请附上应用版本、公开链接和完整报错。

**哪些文件需要保密？**

登录文件以明文保存。不要分享 `douyin_cookie.txt`、环境变量内容、扫码二维码或 WebView2 用户数据。应用偏好保存在 `%LOCALAPPDATA%\DouyinParse\v3\preferences.json`，浏览器数据位于同级的 `WebView2` 目录。

## 从源码构建

在 Windows 上安装 .NET 10 SDK，然后从仓库根目录运行以下 PowerShell 命令。

```powershell
dotnet build DouyinParse.slnx -c Release
dotnet test DouyinParse.slnx -c Release --no-build
dotnet run --project src/DouyinParse.App -c Release --no-build
```

生成 Windows x64 自包含压缩单文件。

```powershell
dotnet publish src/DouyinParse.App -c Release -r win-x64 -p:PublishProfile=Windows -o dist/windows
```

[桌面应用](src/DouyinParse.App) 负责界面与下载队列，[解析核心](src/DouyinParse.Core) 处理链接、作品和画质，[基础设施](src/DouyinParse.Infrastructure) 负责数据请求和会话。[命令行工具](tools/DouyinParse.Cli) 支持单独验证链接识别和 JSON 解析。

```powershell
dotnet run --project tools/DouyinParse.Cli -- --help
dotnet run --project tools/DouyinParse.Cli -- file ./detail.json --best
```

请仅保存你有权使用的内容，尊重作者权益和隐私。
