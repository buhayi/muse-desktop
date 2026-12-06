# muse-desktop

这是一个非官方的 Windows 客户端。它用 Microsoft Edge WebView2 打开 [muse.ai](https://muse.ai/) 当前的网页，也就是 Meta 的 Muse AI 助手；没有重写界面、复制后端或提供离线服务。

## 使用

1. 在 Windows 10/11（64 位、x64）上，将 `muse-desktop-win-x64.zip` **全部解压**到一个文件夹。
2. 双击 `muse-desktop.exe`。不需要安装这个客户端或使用管理员权限。
3. 启动后会自动打开 Muse 官网。未登录时直接显示官网的登录界面；已登录时继续使用客户端保存的会话，不会继承默认浏览器的登录状态。

运行需要联网、.NET Framework 4.8（或 4.8.1）和 [Microsoft Edge WebView2 Evergreen Runtime](https://developer.microsoft.com/microsoft-edge/webview2/)。应用无数字签名，仅使用可信来源提供的版本。

## 快速切换账号

- 点击窗口左上角的白色小圆球打开账号面板，带浅蓝底和勾的是当前账号。点击其他账号即可切换，不需要先退出当前账号。
- 在面板里点「添加新账号」，填写仅本机显示的名称后点「创建」，再去 Muse 官网页面登录。添加只创建独立的本机会话，不会替你注册官网账号。每个账号首次使用时需要自行登录。
- 旧版会话继续在「默认账号」中使用，下次启动会打开上次使用的账号。如果官网会话过期，需要在该账号里重新登录。

## 官方登录流程

参考 [BotArk 的 Muse 登录窗口](https://github.com/qybaihe/botark/blob/main/src/main/muse/museSessionManager.ts#L1724) 和[登录 URL 规则](https://github.com/qybaihe/botark/blob/main/src/main/muse/museLoginHelpers.ts)。官网的 `AYMH` 中转可能经过 Facebook 等 Meta 域名检查会话，这不表示必须用 Facebook 账号登录。由官网打开的登录弹窗与主窗口共用同一个 WebView2 配置；应用不会读出或导出 Cookie、令牌、密码或验证码，也不改浏览器标识。

普通站外链接由默认浏览器打开。若某个登录提供商限制嵌入式登录，请使用官网提供的其他登录方式，或在系统浏览器中访问 [muse.ai](https://muse.ai/)；浏览器里登录不会同步回客户端。应用无法改变站点的地区、账户或浏览器限制。

账号名称、上次使用的账号、各账号的网站会话和缓存由本机保存到 `%LOCALAPPDATA%\MuseDesktop\WebView2`。删除解压目录即可移除客户端；退出客户端后另行删除上述目录可清除本地会话和缓存，不会删除云端账号数据。

## 从源码构建

需要 Visual Studio 2022 或 Visual Studio Build Tools（包含 C# 编译器）、PowerShell，以及用于首次获取 NuGet 依赖的网络。

```powershell
.\scripts\Build.ps1 -Package
.\tests\Test-Navigation.ps1
.\tests\Test-Accounts.ps1
```

可执行文件输出到 `src\MuseDesktop\bin\Release\muse-desktop.exe`，ZIP 输出到 `dist\muse-desktop-win-x64.zip`。应用图标可通过 `scripts\New-AppIcon.ps1` 重新生成。

## 源码包

运行 `.\scripts\Pack-Source.ps1` 可生成单独的 `dist\muse-desktop-source.zip`。它只打包源码、图标、项目配置、说明和脚本，不包含编译产物、账号列表、登录 Cookie 或 WebView2 用户数据。解压后可按上文构建。

源码包不会改变已安装客户端的数据。新用户首次运行时没有已有的登录会话；在已经使用过客户端的电脑上，普通版仍会读取该 Windows 用户自己的本地会话。不要把运行生成的账号或 WebView2 数据目录提交到公开仓库。

## 许可证

本项目源码采用 [MIT 许可证](LICENSE)。Microsoft Edge WebView2 等第三方依赖仍适用各自的许可证。
