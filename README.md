# 🎬 抖音无水印视频下载工具

> 支持单个视频下载、用户主页批量解析、图集及 Live 图下载，扫码登录后即可选择自己想要的画质！

[![Release](https://img.shields.io/github/v/release/DLWangSan/douyin_parse)](https://github.com/DLWangSan/douyin_parse/releases/latest)
[![C#](https://img.shields.io/badge/C%23-.NET%2010-512BD4.svg)](https://dotnet.microsoft.com/)
[![WPF](https://img.shields.io/badge/GUI-WPF-blue.svg)](https://github.com/DLWangSan/douyin_parse/tree/master/src/DouyinParse.App)
[![Windows](https://img.shields.io/badge/Windows-x64-0078D4.svg)](https://github.com/DLWangSan/douyin_parse/releases/latest)

## 📢 重要更新

**v3.0.0 正式发布！这次用 C# 重写了原来的 Python 版本，界面也从 Qt6 换成了 WPF。**

以前想用扫码登录，需要下载 357.5 MiB 的完整版。现在一个 **64.0 MiB** 的 EXE 就包含了扫码登录、批量下载和画质选择，**体积减小了约 82%**，比之前的精简版还小！

新版使用系统的 WebView2 打开登录页，省去了单独打包的 Chromium 浏览器。程序已内置 .NET 运行时，下载后双击即可使用，无需另外安装 Python 或 .NET。

**[📥 点击下载 v3.0.0（Windows x64）](https://github.com/DLWangSan/douyin_parse/releases/download/v3.0.0/DouyinParse-v3.0.0-win-x64.exe)**　|　[全部版本](https://github.com/DLWangSan/douyin_parse/releases)　|　[问题反馈](https://github.com/DLWangSan/douyin_parse/issues)

## ✨ 核心特性

### 🚀 技术亮点

- 🔄 **C# 重构**　基于 .NET 10 和 WPF，支持浅色、深色和跟随系统三种外观。
- 📦 **单文件发布**　一个 EXE 包含完整功能，3.0 起无需再区分完整版和精简版。
- 🔔 **版本更新**　在“设置”中点击“检查更新”，即可查看 GitHub 最新正式版。

### 🎯 功能特色

- ✅ **单个视频下载**　直接粘贴抖音分享文本或作品链接，支持封面预览、文案展示。
- ✅ **批量下载**　输入作者主页，或勾选“同时解析作者主页”，每次可解析 1～50 页。
- ✅ **灵活选择**　按视频、图集筛选，支持多选和全选，想下哪个选哪个。
- ✅ **扫码登录**　登录成功后自动保存 Cookie，本次运行立即生效。
- ✅ **视频质量选择**　支持批量设置分辨率，同一分辨率下也可以单独选择码率。
- ✅ **图集下载**　支持普通图集和实况图集，照片、Live 视频按原顺序编号保存。
- ✅ **下载管理**　支持暂停、继续、取消和失败重试。
- ✅ **配置管理**　自动保存下载目录、偏好画质、主页页数和主题设置。

## 📦 版本说明

| 版本 | 开发框架 | 扫码登录 | EXE 大小 |
| --- | --- | :---: | ---: |
| **[v3.0.0（推荐）](https://github.com/DLWangSan/douyin_parse/releases/tag/v3.0.0)** | **C# + WPF** | ✅ | **64.0 MiB** |
| [v2.0.6 完整版](https://github.com/DLWangSan/douyin_parse/releases/tag/v2.0.6) | Python + Qt6 | ✅ | 357.5 MiB |
| [v2.0.6 精简版](https://github.com/DLWangSan/douyin_parse/releases/tag/v2.0.6) | Python + Qt6 | ❌ | 81.0 MiB |

以上为 GitHub Releases 中实际发布的 EXE 大小。v3.0.0 比旧完整版小约 **82%**，比旧精简版小约 **21%**。

## 🎨 界面预览

### ☀️ 浅色模式

![v3.0.0 浅色模式，预览视频、图集和实况图集并批量选择画质](docs/v3-preview.png)

### 🌙 深色模式

![v3.0.0 深色模式，选择作品和下载位置](docs/v3-dark.png)

> 两张截图均使用软件内置的示例作品。打开软件，点击“载入示例作品”就能体验。

## 🚀 快速开始

### 方法一　使用可执行文件（推荐）

1. **下载软件**　前往 [Releases](https://github.com/DLWangSan/douyin_parse/releases/latest)，下载 Assets 中以 `win-x64.exe` 结尾的文件，放在有写入权限的文件夹中。
2. **首次登录**　打开软件 → 设置 → 扫码登录 → 使用抖音 App 扫码确认。
3. **开始下载**　复制分享链接 → 粘贴到“作品解析” → 点击“解析链接” → 选择画质 → 点击“下载选中”。

### 方法二　源码运行

在 Windows 上安装 .NET 10 SDK 后执行以下命令。

```powershell
git clone https://github.com/DLWangSan/douyin_parse.git
cd douyin_parse
dotnet run --project src/DouyinParse.App -c Release
```

## 📖 使用说明

### 单个视频下载

1. 在抖音 App 中点击视频右下角的“分享”，选择“复制链接”。
2. 在软件中按 Ctrl+L 定位到输入框，粘贴分享内容，按 Enter 解析。只有一个结果时会自动勾选。
3. 在“画质 / 数量”一栏选择视频版本，确认下方的保存位置，点击“下载选中”。

### 批量下载用户作品

1. 直接粘贴用户主页链接，或者粘贴任意作品链接并勾选“同时解析作者主页”。
2. 设置主页页数，默认 1 页，最多 50 页，点击“解析链接”。
3. 根据封面和文案勾选作品。可以先选“批量画质”，再单独调整某个视频。
4. 点击“下载选中”，在“下载队列”查看进度，在“未完成”中重试失败的任务。

### 下载图集和 Live 图

勾选图集后点击“下载选中”。每个图集保存到独立文件夹，图片和实况视频按原顺序编号，例如 `001.jpg`、`002.mp4`、`003.jpg`。

## 🔧 技术原理

- **画质选择**　“最高码率”会比较接口实际返回的多个视频版本。标有 ≈ 的码率根据文件大小和时长估算，不保证是上传原片。
- **本地解析**　按 Ctrl+O 或拖入可信的作品 JSON 文件，可以查看作品详情、主页列表和可选画质。封面和媒体下载仍需要有效的网络地址。

## 📁 文件结构

```text
douyin_parse/
├── src/DouyinParse.App/             # WPF 桌面版、扫码登录和下载管理
├── src/DouyinParse.Core/            # 链接、作品、画质和图集解析
├── src/DouyinParse.Infrastructure/  # 网络请求和会话管理
├── tools/DouyinParse.Cli/           # 命令行工具
├── tests/                           # 自动化测试
└── DouyinParse.slnx                 # .NET 解决方案
```

## ⚙️ 配置说明

- **默认下载目录**　`%USERPROFILE%\Downloads\Douyin Parse`，可在窗口底部更改。
- **软件设置**　`%LOCALAPPDATA%\DouyinParse\v3\preferences.json`。下载记录只在本次运行期间保留。
- **登录信息**　扫码成功后保存在启动工作目录的 `douyin_cookie.txt`。若设置了 `DOUYIN_COOKIE` 环境变量，重启后优先读取该变量。请勿分享 Cookie 或登录二维码。

## 🐛 常见问题

### Q：为什么提示未登录？

点击提示条右侧的“扫码登录”，确认后重新解析即可，原链接会保留。如果重启后又提示未登录，请检查启动工作目录和文件写入权限。

### Q：扫码登录窗口打不开怎么办？

如果提示缺少 WebView2，请安装 [Microsoft Edge WebView2 Runtime](https://developer.microsoft.com/microsoft-edge/webview2/) 后重试。

### Q：已经登录，仍然提示空响应或 HTTP 403？

请先在抖音中确认当前账号可以查看该作品，再检查登录是否过期。如需反馈，请附上软件版本、公开链接和具体报错，注意遮挡个人信息。

## 🐍 Python 旧版使用说明

仍在使用 [v2.0.6](https://github.com/DLWangSan/douyin_parse/releases/tag/v2.0.6) 的朋友，可以展开查看原版教程。

<details>
<summary>查看 v2.x 完整版、精简版、源码运行及常见问题</summary>

### 完整版 (`douyin_app_full.exe`)
- ✅ 自动获取Cookie功能（扫码登录）
- ✅ 所有核心功能
- 📦 体积较大（包含Playwright浏览器）

### 精简版 (`douyin_app_slim.exe`)
- ✅ 所有核心功能
- ❌ 需手动导入Cookie
- 📦 体积小巧

## 🎨 界面预览

### 功能标签页
1. **单个视频下载**：快速下载单个无水印视频
2. **主页/视频解析**：批量解析用户作品，支持封面预览和批量下载
3. **配置管理**：Cookie管理、保存路径设置

## 🚀 快速开始

### 方法一：使用可执行文件（推荐）

1. **下载对应版本**
   - 需要自动登录：下载 `douyin_app_full.exe`
   - 只需手动Cookie：下载 `douyin_app_slim.exe`

2. **首次使用**
   - **完整版**：打开软件 → 配置标签 → 点击"获取Cookie" → 扫码登录 → 自动保存
   - **精简版**：打开软件 → 配置标签 → 手动粘贴Cookie到文本框 → 保存

3. **开始使用**
   - **单个视频**：复制抖音分享链接 → 粘贴到"单个视频下载"标签 → 点击下载
   - **批量下载**：输入用户主页链接或任意视频链接 → 设置最大页数 → 解析 → 勾选要下载的视频 → 下载

### 方法二：源码运行

```bash
# 1. 克隆或下载项目
git clone --branch v2.0.6 https://github.com/DLWangSan/douyin_parse.git
cd douyin_parse

# 2. 安装依赖
pip install requests PySide6 playwright gmssl

# 3. 安装Playwright浏览器（仅完整版需要）
playwright install chromium

# 4. 配置Cookie
# 方式1：在配置界面扫码登录（完整版）
# 方式2：手动创建 douyin_cookie.txt 文件，粘贴Cookie内容

# 5. 运行程序
python qt_app.py          # 完整版
python qt_app_slim.py     # 精简版
```

## 📖 使用说明

### 获取Cookie（完整版）

1. 打开软件，切换到"配置"标签
2. 点击"获取Cookie"按钮
3. 等待二维码出现（无头浏览器自动打开）
4. 使用抖音APP扫码登录
5. 登录成功后，Cookie自动保存

### 手动导入Cookie（精简版）

1. 打开浏览器，访问 [抖音官网](https://www.douyin.com)
2. 登录账号
3. 打开开发者工具（F12）→ Network标签
4. 刷新页面，找到任意请求
5. 复制请求头中的 `Cookie` 值
6. 粘贴到软件的Cookie配置框中，保存

### 单个视频下载

1. 在抖音APP中，点击视频右下角"分享"按钮
2. 复制链接
3. 粘贴到"单个视频下载"标签的输入框
4. 点击"下载"按钮
5. 视频将保存到配置的下载目录

### 批量下载用户作品

1. 切换到"主页/视频解析"标签
2. 输入以下任一链接：
   - 用户主页链接：`https://www.douyin.com/user/xxx`
   - 任意视频链接：`https://www.douyin.com/video/xxx`
   - 图集链接：`https://v.douyin.com/xxx` 或 `https://www.douyin.com/note/xxx`
3. 设置最大页数（默认1页，最多20页）
4. 点击"解析"按钮
5. 等待解析完成，界面会显示所有内容的封面和文案
6. 表格中会显示内容类型（视频/图集）
7. 勾选要下载的内容（支持多选）
8. 如果下载视频，会弹出质量选择对话框（v2.0.1+）
9. 点击"下载选中"按钮

### 下载图集（v2.0.2+）

1. 解析图集链接后，表格中会显示"图集(x张)"
2. 勾选要下载的图集
3. 点击"下载选中"按钮
4. 图集会保存到独立文件夹中：
   - **静态图集**：保存为jpg/webp/png格式
   - **Live图集**：保存为MP4视频格式
5. 文件按序号命名（001.jpg, 002.webp, 003.mp4等）

## 📁 文件结构

```
dy_cursor/
├── qt_app.py              # 完整版GUI主程序
├── qt_app_slim.py         # 精简版GUI主程序
├── douyin_video_parser.py # 核心解析逻辑
├── abogus.py              # a_bogus算法实现
├── xbogus.py              # X-Bogus算法实现
├── douyin_cookie.txt      # Cookie存储文件
├── config.json            # 配置文件
└── downloads/             # 默认下载目录
```

## ⚙️ 配置说明

### config.json
```json
{
  "cookie": "你的Cookie字符串",
  "save_dir": "下载保存路径"
}
```

### douyin_cookie.txt
纯文本文件，存储Cookie字符串（优先读取此文件）

## 🐛 常见问题

### Q: Windows 解析时弹出 `OPENSSL_Uplink(...,08): no OPENSSL_Applink`
**A:** 请升级到 [v2.0.6](https://github.com/DLWangSan/douyin_parse/releases/tag/v2.0.6) 或更高版本。已确认旧版 EXE 在设置了 `SSLKEYLOGFILE` 环境变量时可触发此错误，无需为此额外安装 OpenSSL。

如需临时使用 v2.0.5，请在 EXE 所在目录打开命令提示符（cmd），依次运行以下命令。精简版请将文件名中的 `full` 改为 `slim`。

```bat
set "SSLKEYLOGFILE="
douyin_app_full_v2.0.5.exe
```

这只影响当前命令窗口和从中启动的程序，关闭窗口后无需恢复系统设置。

### Q: 提示"未找到视频"或"解析失败"
**A:**
- 检查Cookie是否有效（可能已过期）
- 尝试重新获取Cookie
- 确认分享链接格式正确

### Q: 下载的视频有 watermark
**A:**
- 确保使用的是最新版本
- 检查Cookie是否完整（需包含 `sessionid` 等关键字段）

### Q: 完整版无法获取Cookie
**A:**
- 确保网络连接正常
- 检查防火墙是否阻止浏览器启动
- 尝试使用精简版手动导入Cookie

### Q: 批量下载时提示"解析失败"
**A:**
- 检查输入的链接是否正确
- 确认用户主页是公开的
- 尝试减少最大页数

</details>

## 📝 更新日志

### v3.0.0 (2027-01-01) - C# 重构，体积减小约 82% 🎉

- 🔄 **全面重构**　从 Python + Qt6 迁移到 C# + WPF，新增深色模式。
- 📦 **体积优化**　保留扫码登录功能，EXE 从旧完整版的 357.5 MiB 缩小到 64.0 MiB。
- 🎬 **画质选择**　同一分辨率支持选择不同码率，新增批量画质设置。
- 📥 **下载队列**　支持暂停、继续、取消和重试，混合图集按顺序保存。
- 🔔 **检查更新**　可在设置中查看 GitHub 最新正式版。

### v2.0.6 (2027-01-01) - 修复 Windows 打包版解析崩溃
- 完整版和精简版在启动时忽略继承的 `SSLKEYLOGFILE`，修复创建 HTTPS 连接时可能出现的 [OpenSSL 弹窗和退出问题](https://github.com/DLWangSan/douyin_parse/issues/19)。HTTPS 证书校验保持启用。

### v2.0.5 (2026-11-05) - 修复解析 403 + 可见浏览器登录 🔧
- 🔧 **解析修复**：自动从 Cookie 携带 `UIFID` / `verifyFp`，解决 `ArgusSecurityPlugin Uifid Not Found`
- 🔧 **完整版登录**：改为弹出可见浏览器，用户自行完成登录与验证码，后台自动保存 Cookie
- 🔧 **说明**：`a_bogus` 算法未变，补全抖音网关要求的请求字段

### v2.0.4 (2026-08-03) - 修复完整版扫码登录 🔐
- 🔧 **登录修复**：修复扫码后不会自动提取 Cookie 的问题
- 🔧 **登录流程优化**：参考最新登录页逻辑，扫码确认后自动跳转并保存

### v2.0.3 (2026-07-16) - 修复解析算法 🔧
- 🔧 **算法修复**：同步最新 `a_bogus` / `X-Bogus` 签名实现
- 🔧 **签名修复**：修复 `a_bogus` 二次 URL 编码导致请求失败的问题
- 🔧 **API 对齐**：更新抖音 Web API 请求参数与请求头

### v2.0.2beta (2026-03-03) - 图集下载功能 🖼️
- ✨ **图集下载支持**：新增图片图集下载功能
- ✨ **Live图支持**：Live图（Live Photo）自动下载为MP4视频格式
- ✨ **内容类型检测**：自动识别视频和图集内容
- ✨ **多格式支持**：支持jpg、webp、png、gif、mp4等多种格式
- ✨ **Note格式支持**：支持 `/note/` 格式的链接
- 🔧 **智能去重**：自动去除重复图片，每个图集只下载一次
- 🔧 **文件夹组织**：每个图集自动创建独立文件夹
- 🔧 **格式自动识别**：根据实际内容自动识别文件格式

### v2.0.1-beta (2026-02-XX) - 视频质量选择功能 🎬
- ✨ **视频质量选择**：支持选择视频分辨率和码率
- ✨ **质量选择对话框**：现代化UI，支持滚动浏览所有可用质量
- ✨ **批量质量选择**：批量下载时统一选择视频质量
- ✨ **文件名增强**：下载的文件名包含质量后缀（如 `video_1080p.mp4`）
- 🔧 **智能去重**：自动去除重复的质量选项
- 🔧 **质量提取优化**：增强视频质量信息提取逻辑

### v2.0.0 (2026-01-24) - 全面重构更新 🎉
- 🔄 **完全重写**：旧代码已失效，采用最新的逆向算法
- ✅ 实现单个视频无水印下载
- ✅ 实现用户主页批量解析
- ✅ 实现自动Cookie获取（完整版）
- ✅ 现代化Qt6界面
- ✅ 支持封面预览和批量选择下载
- ✅ 采用最新的 `a_bogus` 和 `X-Bogus` 算法
- ✅ 支持最新抖音API调用方式

### v1.0.0 (旧版本 - 已失效)
- ⚠️ 旧版本代码由于抖音反爬机制升级已失效
- 仅保留作为历史记录

## 🙏 致谢

- 核心算法参考：[Douyin_TikTok_Download_API](https://github.com/Evil0ctal/Douyin_TikTok_Download_API) - 感谢原作者 Evil0ctal 的开源贡献！

## 🤝 贡献

欢迎提交 Issue 和 Pull Request！

## 📄 许可证

MIT License

## ⚠️ 免责声明

本工具仅供学习交流使用，请勿用于商业用途。下载的视频请遵守相关法律法规和平台规定。

---

**⭐ 如果这个工具对你有帮助，欢迎给个Star！**

## 📈 Star History

[![Star History Chart](https://star-history.dera.page/svg?repos=DLWangSan/douyin_parse&type=Date)](https://star-history.dera.page/#DLWangSan/douyin_parse&Date)
