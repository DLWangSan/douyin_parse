# 🎬 抖音无水印视频下载工具

## v3 开发分支 · Windows 桌面预览版

本分支包含 C# 解析核心、WPF 桌面应用和命令行工具。日常使用请下载 [v2.0.6 稳定版](https://github.com/DLWangSan/douyin_parse/releases/tag/v2.0.6)。下方的 Python 文档对应保留的 v2 代码。

**预览版支持 WebView2 扫码登录与本地 Cookie。** 在线详情和主页请求已接入 v2 的 `a_bogus` / `X-Bogus` 签名、Web 请求参数与请求头，并从 Cookie 注入 `UIFID` / `s_v_web_id` 上下文；在线是否成功仍取决于 Cookie 有效性和抖音网关策略。离线示例和 JSON 导入可独立使用。

![桌面版的作品列表、画质选择与下载位置](docs/v3-preview.png)

在 Windows 上安装 .NET 10 SDK，然后从仓库根目录运行 `dotnet run --project src/DouyinParse.App -c Release`。v3 不需要 Python。

- 点击 **载入示例作品** 即可离线体验。示例包含两档清晰度的短片、图集和实况图集，勾选后可以保存到本地。
- 拖入可信的 JSON 文件，或按 Ctrl+O 导入。支持原始作品、`aweme_detail`、`aweme_list` 和作品数组。列表会尝试加载网络封面，下载需要文件中的媒体地址仍然有效。
- 在列表中批量指定分辨率，或按作品选择码率。悬停可查看完整画质信息。队列支持暂停、继续、取消和重试，记录仅保留到本次退出。
- 默认下载目录为 `%USERPROFILE%\Downloads\Douyin Parse`。主题、保存位置、偏好画质和主页页数写入 `%LOCALAPPDATA%\DouyinParse\v3\preferences.json`。
- 在 **设置** 中点击 **扫码登录** 打开内置浏览器，使用抖音 App 扫码（也可使用验证码或密码）登录。登录成功后 Cookie 写入启动目录的 `douyin_cookie.txt`，并在本次运行立即生效。内置浏览器基于 WebView2，缺少 Microsoft Edge WebView2 Runtime 时会给出提示。

### 本地会话

如果解析作品或主页时看到 **未登录**，可直接点击提示条上的 **扫码登录**。登录成功后，点击 **解析链接** 重试，原链接会保留。若已有登录会话但接口仍返回空响应，程序会显示原始错误。

桌面版“设置”中的“扫码登录”使用 WebView2 打开抖音登录页。登录成功后从内置浏览器读取 Cookie，保存到启动工作目录的 `douyin_cookie.txt`，并立即更新当前会话，无需重启。若设置了环境变量 `DOUYIN_COOKIE`，下次启动仍以环境变量为准。

桌面版和命令行首次请求作品详情或主页列表时，先读取环境变量 `DOUYIN_COOKIE`。若未设置或为空白，则读取启动工作目录中的 `douyin_cookie.txt`。两者都没有时以访客身份请求。文件请使用单行 UTF-8 文本，允许带 BOM。

Cookie 只随发往 `https://www.douyin.com` 的作品详情和主页列表请求发送。短链跳转、封面预览和媒体下载不会附加该 Cookie。程序不会将它写入设置。请勿提交或分享包含登录信息的文件。

详情和主页列表请求会先尝试 `a_bogus` 签名，失败后回退 `X-Bogus`；遇到 `403 Uifid Not Found` 时不再回退。详情请求失败时按 v2 逻辑改用笔记页 Referer 重试（外部重定向不会被跟随）。Cookie 中的 `UIFID` / `UIFID_TEMP` 会写入 `uifid` 参数和请求头，`s_v_web_id` 会写入 `verifyFp` / `fp` 参数。

代码中可通过 `new DouyinWebSource(cookie)` 显式指定会话，或调用 `DouyinWebSource.UpdateCookie(cookie)` 更新已有实例。传入空字符串即可关闭本地会话读取。

接入自定义数据源时，实现 [IDouyinSource](src/DouyinParse.Core/IDouyinSource.cs) 的短链解析、作品详情和作者列表方法，在 [App.xaml.cs](src/DouyinParse.App/App.xaml.cs) 的 `CreateSource()` 中返回该实例。详情和列表返回的 `JsonElement` 需在调用结束后仍然可读。使用临时 `JsonDocument` 时请返回 `RootElement.Clone()`。

### 构建与命令行验证

在 Windows 上从仓库根目录运行以下命令。

```powershell
dotnet build DouyinParse.slnx -c Release
dotnet test DouyinParse.slnx -c Release --no-build
dotnet run --project tools/DouyinParse.Cli -c Release --no-build -- resolve "https://www.douyin.com/note/12345"
'{"aweme_detail":{"aweme_id":"12345","video":{"play_addr":{"url_list":["https://media.example/clip.mp4"]}}}}' | dotnet run --project tools/DouyinParse.Cli -c Release --no-build -- file -
```

| 命令 | 作用 |
|---|---|
| `resolve <分享文本>` | 提取作品 ID 或作者标识，短链需要联网 |
| `file <文件路径或 ->` | 离线读取详情、单个作品或分页 JSON，支持标准输入 |
| `parse <作品链接>` / `meta <作品链接>` | 在线请求媒体详情或元数据 |
| `list <主页或作品链接> [页数]` | 逐页输出作品链接，默认一页 |
| `file <详情文件> --best` / `parse <作品链接> --best` | 列出单个视频的候选版本和最高已知码率地址 |

针对 [#6](https://github.com/DLWangSan/douyin_parse/issues/6) 和 [#10](https://github.com/DLWangSan/douyin_parse/issues/10)，`--best` 同时比较码率列表、主播放地址和 H.264 / H.265 播放地址。相同分辨率可以有多档码率。默认模式保留 v2 的选择逻辑。

- `declared_bit_rate` 表示声明码率。缺少声明时，按文件字节数和时长估算平均总码率 `estimated_bit_rate`，其中包含音频和容器开销。两者的单位均为 bit/s。字段说明见[示例响应文档](https://docs.justoneapi.com/zh/api/douyin-tiktok-china/video-details-v2)。
- `best_url` 只从响应中已有的播放地址中选取。所有码率均未知时返回 `null`，仍列出可用地址。文件大小或高码率不能证明某一档就是上传原片。

命令行工具只列出候选地址，不下载媒体或验证其可播放性。命令成功时退出码为 0，参数或文件错误为 2，网络或 HTTP 错误为 3，响应格式或内容错误为 4，用户中止为 130。

- [解析核心](src/DouyinParse.Core) 包含链接、元数据、清晰度、图集和作者分页逻辑。通过 `IDouyinSource` 将数据获取与解析分开。
- [HTTP 实现](src/DouyinParse.Infrastructure) 只向支持的站点发起请求，逐次校验短链跳转，拒绝访问时保留 HTTP 状态码。`Signing/` 下包含纯 C# 的 SM3、`a_bogus`（SM3 + RC4）和 `X-Bogus`（MD5 + RC4）实现，不依赖 Python 或第三方库。
- [对照测试](tests/DouyinParse.Core.Tests) 使用 v2.0.6 对合成输入生成的 [基准结果](tests/DouyinParse.Core.Tests/Fixtures/legacy.json)，覆盖 13 组分享文本、12 组详情。`SigningTests` 使用 v2 Python 实现生成的固定向量校验 SM3、`a_bogus`、`X-Bogus` 和参数编码；其余用例离线模拟重定向、签名回退、Cookie 上下文、Cookie 解析保存与会话热更新、分页、错误和取消。
- 图集按原始顺序保留每项首选媒体，完整 URL 相同才去重。旧版无序集合按成员比较，另行检查新版顺序和预览图。混合图集以 `image_data.items` 中每项的 `is_live` 为准。

---

## v2 稳定版说明

> 纯Python实现，逆向算法突破反爬，无需浏览器自动化，高效稳定！

## 📢 重要更新

**本项目已全面重构更新！**

原项目代码（多年前的版本）由于抖音反爬机制升级已经失效。本项目已完全重写，采用最新的逆向算法（`a_bogus` 和 `X-Bogus`），支持：
- ✅ 最新的抖音API调用方式
- ✅ 完整的登录Cookie管理
- ✅ 现代化Qt6图形界面
- ✅ 批量下载功能
- ✅ 用户主页解析


[![Python](https://img.shields.io/badge/Python-3.8+-blue.svg)](https://www.python.org/)
[![License](https://img.shields.io/badge/License-MIT-green.svg)](LICENSE)
[![Qt6](https://img.shields.io/badge/GUI-Qt6-purple.svg)](https://www.qt.io/)

## ✨ 核心特性

### 🚀 技术亮点
- **纯Python实现**：完全逆向 `a_bogus` 和 `X-Bogus` 算法，无需依赖浏览器自动化
- **高效稳定**：直接调用API，速度快、资源占用低
- **突破反爬**：完美绕过抖音的反爬虫机制，稳定获取无水印视频

### 🎯 功能特色
- ✅ **单个视频下载**：输入分享链接，一键获取无水印视频
- ✅ **批量下载**：支持用户主页批量解析，最多可解析20页视频
- ✅ **智能识别**：输入单个视频链接，自动找到用户主页并解析所有作品
- ✅ **可视化界面**：现代化Qt6界面，支持封面预览、文案展示
- ✅ **灵活选择**：批量下载时支持多选，想下哪个选哪个
- ✅ **自动登录**：完整版支持扫码登录自动获取Cookie（可选）
- ✅ **配置管理**：Cookie和保存路径持久化存储
- ✅ **视频质量选择**：支持选择视频分辨率和码率（v2.0.1+）
- ✅ **图集下载**：支持下载图片图集和Live图（Live Photo）（v2.0.2+）

## 📦 版本说明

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
git clone <repository-url>
cd dy_cursor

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

## 🔧 技术原理

### 算法逆向
- **a_bogus算法**：SM3哈希 + RC4加密 + 浏览器指纹
- **X-Bogus算法**：MD5哈希 + RC4加密
- 纯Python实现，无需JavaScript引擎

> **核心算法参考**：本项目的 `a_bogus` 和 `X-Bogus` 算法实现参考自开源项目 [Douyin_TikTok_Download_API](https://github.com/Evil0ctal/Douyin_TikTok_Download_API)，感谢原作者的开源贡献！

### 无水印提取
- 识别 `play_addr` 中的 `uri` 参数
- 构造无水印播放地址：`aweme.snssdk.com/aweme/v1/play/?video_id={uri}`
- 或直接替换 `playwm` 为 `play`

### API调用
- 使用 `requests` 库直接调用抖音API
- 自动生成签名参数，绕过反爬检测
- 支持Cookie认证，获取完整视频信息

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

## 📝 更新日志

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

## 📈 Star History[![Star History Chart](https://star-history.dera.page/svg?repos=DLWangSan/douyin_parse&type=Date)](https://star-history.dera.page/#DLWangSan/douyin_parse&Date)
