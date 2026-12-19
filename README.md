# WE Lite Manager

简体中文 · [English](README.en.md) · [下载 Windows x64 版](https://github.com/Astral1020/WE-Lite-Manager/releases/latest)

Windows 上的 Wallpaper Engine 壁纸管理器。可按屏幕比例筛选创意工坊作品，通过 SteamCMD 单独下载，并管理本机壁纸和缓存。

> 在线浏览会访问工坊，使用前请阅读[许可与平台条款](#许可与平台条款)。

## 快速开始

1. 在 [Releases](https://github.com/Astral1020/WE-Lite-Manager/releases/latest) 的 Assets 下选择文件名以 `-win-x64.zip` 结尾的压缩包，完整解压到较短的路径。运行环境为 Windows x64 和 .NET Framework 4.8。
2. 打开 `bin\WE-Lite.exe` 即可浏览。可在右下角切换简体中文和 English。使用「WE 设置」检查或选择已安装的 Wallpaper Engine 目录。
3. 下载壁纸请在「设置 → 配置 SteamCMD」确认安装，或按下文手动准备。发布包不含 Wallpaper Engine 和 SteamCMD。

## 首次启动与设置

首次运行 v0.3.0 时先选择启动方式。选「创意工坊」会在线加载作品，选「本机壁纸」会先打开本机库，之后仍可联网。「完全离线使用」停用联网搜索、远程缩略图、下载和更新检查。点击「暂时离线」只在本次运行生效。要恢复联网，在「设置」选择前两项之一并保存。

- 「设置」可检查 WE 目录和独立模式、管理登录名、设置工坊代理、测试连接或手动查询 GitHub 最新正式版。更新不会自动下载。启动方式保存在本机数据目录的 `startup.txt`。
- 「配置 SteamCMD」会优先读取与 `bin` 同级的 `SteamCMD\steamcmd.exe`，没有安装文件时才从下方 Valve 地址获取。确认「核验并安装」后检查哈希和数字签名，失败时不安装。已有副本不会被覆盖。初次配置不会登录账号。

## 在电脑之间传递壁纸清单

1. 在「壁纸清单」中选择「已导入」「本地收藏」或「合并两者」。勾选作品或全选匹配项，再点击「导出所选」。
2. 将 JSON 文件复制到另一台电脑，点击「打开 JSON 清单」。可按「仅缺少项」和「适合我的屏幕」筛选，查看预计大小。改变筛选条件会清空勾选。
3. 核实作品 ID 与原作页面后，逐项点击下载。打开清单只做预览，不会自动下载、订阅或修改收藏。勾选用于导出，不是下载队列。

v1 清单最多 1,000 项、2 MiB，包含作品 ID、标题、标签与大小，不含壁纸文件、登录名或本机目录字段。标题、标签仍可能反映个人喜好，分享前请检查文件。不存在大小或画布信息的项目可能导致估算偏差。

## 语言与主题

右下角的两个下拉框可以直接切换界面语言和主题，首次启动默认简体中文、深色。可选深色、浅色或跟随系统，跟随系统会读取 Windows 的应用颜色模式，不更改系统设置。

切换语言后保留搜索词和筛选条件，从第一页重新加载。作品标题、简介和外部程序的文字保留原文。语言和主题保存在 `%LOCALAPPDATA%\WE Lite Manager\appearance.txt`。

## 从 Valve 获取 SteamCMD

SteamCMD 是 Valve 的命令行 Steam 客户端。浏览工坊和管理本机文件无需安装它。下载作品时请使用拥有 Wallpaper Engine 且有权访问该作品的账号。

1. **从官方文档出发。** 打开 [Valve Developer Community 的 SteamCMD 页面](https://developer.valvesoftware.com/wiki/SteamCMD)，在下载部分找到 **Windows**，选择 Windows 版 ZIP。也可以从 [Steamworks 官方文档](https://partner.steamgames.com/doc/sdk/uploading/distributing_gs?l=english) 的 **Running** 一节点击 **SteamCMD page** 进入该页面。这里仅借用官方导航，无需配置服务器。
2. **核对下载地址。** [Windows 压缩包直链](https://steamcdn-a.akamaihd.net/client/installer/steamcmd.zip) 指向 `steamcdn-a.akamaihd.net/client/installer/steamcmd.zip`。这是文件分发地址，浏览器可能直接开始下载。下载压缩包无需提供 Steam 密码或验证码。若域名或文件有疑问，请回到官方文档核对。
3. **解压并核验。** 把压缩包中的原始 `steamcmd.exe` 放到与 `bin` 同级的 `SteamCMD` 文件夹。先不要运行或更新它。在包含 `bin` 的文件夹中打开 PowerShell，执行以下只读检查。

~~~powershell
$file = '.\SteamCMD\steamcmd.exe'
Get-AuthenticodeSignature -LiteralPath $file |
    Select-Object Status, @{Name='Signer'; Expression={$_.SignerCertificate.Subject}}
Get-FileHash -LiteralPath $file -Algorithm SHA256
~~~

Windows 应显示 `Status` 为 `Valid`，签名者应为 Valve。也可右键文件，在「属性 → 数字签名 → 详细信息」中查看。v0.3.0 的 [SteamBootstrap.cs](https://github.com/Astral1020/WE-Lite-Manager/blob/v0.3.0/SteamBootstrap.cs) 固定了以下 SHA-256，对应解压后、首次更新前的 **steamcmd.exe**，并非 ZIP 文件。

```text
FC103A323D70CAAAC475AE1CFCACFD8EEC4C6B1E130005C4793F2013B4B019F8
```

签名无效、签名者不符或哈希不同，请暂停并核对来源和版本。Valve 可能更新安装文件，不要跳过校验。首次配置时，管理器会核验原始文件哈希和 Valve 数字签名，再复制到 `%LOCALAPPDATA%\WE Lite Manager\SteamCMD`。已有运行副本时会直接使用它，后续由 SteamCMD 自行更新。上面的 PowerShell 步骤可用于独立复核。

## 使用

1. 保留目录结构，双击 `bin\WE-Lite.exe`。独立 WE 默认位于 `%LOCALAPPDATA%\Programs\Wallpaper Engine`，导入目录为其下的 `projects\backup`。
2. 输入关键词，选左侧条件并点「应用筛选」。大小上限、排除词和隐藏已导入都参与自动补页。搜索基于 Steam 公共网页，不读取个人订阅。个人收藏只在本机保存。缩略图为静态预览。
3. 选择可信作品，点击「下载到本机」，按提示填写拥有 WE 的 Steam 登录名。也可直接在顶部粘贴 Steam 作品链接或数字 ID。确认后 Valve SteamCMD 会在独立窗口更新和登录。密码、验证码只输入到 SteamCMD。首次更新若窗口退出，重新点击下载。登录可能影响其他 Steam 会话。
4. 首次建议选一张小型、无依赖的场景壁纸。成功后到「本机壁纸」核对，在独立 WE 已运行时点「应用到桌面」。若列表未刷新，重新打开 WE 壁纸浏览器。
5. 如需关闭 WE 的 Steam 集成，可在「WE 设置」中配置 `nosteam.txt`。管理器只请求单个 `workshop_download_item`，不调用 `app_update`，不操作订阅。

## 缓存管理与 WE 设置

顶部「缓存管理」显示 SteamCMD 下载缓存、已核验重复副本、工坊浏览缓存和管理器回收站的占用。重复副本是下载缓存的一部分。清理前需确认，程序会再次逐文件核对内容，只删除与已导入目录完全一致的缓存。仅有缓存的作品可单独导入或移入回收站。历史 previous- 目录不纳入统计和清理。

「WE 设置」可检测本体、版本、进程、壁纸目录和 Steam 安装记录。选择其他安装目录后会记住路径。可创建缺失的壁纸目录，或启用、补齐独立模式标记。恢复 Steam 集成时会将空标记改名备份，非空文件受保护。切换后请完全退出并重新启动 WE。此处不安装或卸载 WE，也不更改 Steam 订阅。

## 本机管理

打开「本机壁纸」，左栏可切换已导入、内置、自建、下载缓存、回收站等范围。搜索框支持标题、标签和数字 ID。可以按文件修改时间、大小、名称排序。统计按已识别的项目文件总大小计算，不包括整个 SteamCMD 程序或历史下载残留。「重新扫描」可发现手工加入的项目。

- 单张可在右侧查看详情、打开所在文件夹或删除。勾选卡片右上角可批量管理，切页或重新筛选会取消勾选。内置、自建和非数字目录不可删除。
- 删除会把所选目录移至 WE Lite 自己的回收站，继续占用磁盘空间。可在「查看范围 → 回收站」还原或确认彻底删除。还原不会覆盖同名目录。删除不会修改 Steam 订阅、收藏及播放列表。若当前桌面或屏保正在使用，请先手动更换。使用标记来自 WE 配置，可能与实时运行状态有差异。
- 「下载缓存」只查看此管理器的 SteamCMD 工坊缓存。按 ID 匹配已导入项目，不能证明版本或内容完全相同。缓存可以单独删除，也可以在缺少本机副本时重新导入。独立 WE 原目录和管理器数据目录下各自的 .we-lite-trash 保存对应来源的回收项目。

## 翻页与账号

「下一页」旁的「预加载下一页」每次启动默认关闭。勾选后，在当前页凑满时后台按相同条件准备下一页，最多 30 张及其缩略图。到末尾只取剩余作品，不会下载壁纸本体。缩略图准备完成会显示「已就绪」。取消勾选会停止新请求，保留已有结果。切换筛选、重新搜索或切换页面会取消旧任务。条件很窄时可能需要访问较多工坊页面。

右下角可设置、更换或清除 Steam 登录名。首次下载未填写时会弹窗，确认后继续原来的下载确认流程。默认仅本次运行有效，勾选记住后登录名以明文保存在本机数据目录的 steam-login.txt。清除只影响管理器，SteamCMD 的会话需单独管理。密码及 Steam Guard 验证码只在 SteamCMD 输入。

## 智能屏幕适配

卡片区左上角显示窗口所在显示器的当前物理像素和比例。右上角切换「适合我的屏幕」即可立即筛选，无需重新搜索。在线工坊会顺序读取后续页面，按作品 ID 去重，满 30 张或到达末尾时停止。多出的作品保留给下一页。切换适配条件或屏幕会先重新筛选已读作品，再按需补齐。本机、收藏和离线缓存先筛选再分页。左栏的工坊分辨率条件会叠加，建议先选「所有分辨率」。

适配以等比铺满为准，右侧详情显示尺寸来源、两侧分别损失的比例和放大量。裁切总量不超过 0.1% 且无需放大的作品标为完美适配。裁切总量不超过 12% 且放大不超过 15% 的其余作品标为推荐。上述两类和带动态分辨率标签的作品都会进入推荐筛选。动态适配不保证具体构图。另可按指定比例、分辨率门槛筛选。

本地场景优先读取画布（包括支持的 PKGV0025 场景包），也会参考工坊标签及标题中的单个尺寸。无法判断时标为未知。画布和标签仅供估算，实际效果还取决于作者设置和 WE 的对齐模式。

## 年龄分级与连接

在左栏选择「所有人」「有争议」或「成人」，点击「应用筛选」。分级同时用于工坊请求和返回结果核对。「全部公开分级」不限制标签。SteamCMD 登录只用于下载，搜索不共享账号会话，部分分级可能没有公开结果。

如果显示 Steam 社区 HTTPS 连接中断，检查加速器是否已加速 Steam 社区，再点击「重新连接」。HTTP 代理留空使用系统设置，或填写可用的 HTTP 代理地址和端口，仅当前窗口有效。不要输入账号或密码。第一页读取失败时会改为在本机缓存中匹配标题、简介、ID 和标签。中途断线时保留已匹配的在线作品，点击「继续」重试。筛选较窄时可随时暂停或换条件重新搜索。自动补页只读取列表及预览，不下载壁纸本体。离线结果按缓存顺序显示，预览图仍需联网。

浏览缓存为本机数据目录下的 browse-cache.json，最多保存最近返回的 600 条公开作品元数据。可在「缓存管理」中单独清除。

## 数据与限制

- 收藏、SteamCMD 登录状态、日志和下载缓存保存在 `%LOCALAPPDATA%\WE Lite Manager`。不要分享该目录。SteamCMD 可能自行保存会话。新下载与手动从缓存导入均默认只留一份。校验项目后，同盘直接移入壁纸库，跨盘则复制并逐文件比对 SHA-256，全部一致才清理该作品缓存。失败或发生冲突时查看底部提示。不会自动清理历史缓存、回收站或其他作品。重新下载时已存在的同 ID 旧缓存仍单独保留在 SteamCMD 的 previous- 子目录中。
- 不自动覆盖已有壁纸。导入会拒绝部分可执行文件和链接，不能保证第三方内容安全。仅使用可信来源。暂不处理依赖、合集、私有订阅、批量队列及自动更新。
- 网页结构可能变化。网络失败可重新搜索。自动测试不覆盖真实账号登录、工坊下载和桌面切换。
- SteamCMD 由 Valve 提供，需单独下载。首次配置会核验哈希和签名后再复制到本机数据目录。后续更新由 Valve 提供。

## 构建与自检

需要 Windows x64、.NET Framework 4.8 和 WPF。在项目根目录用 PowerShell 运行 `./build.ps1`，再打开 `bin\WE-Lite.exe`。浏览无需额外依赖。下载配置见上方「从 Valve 获取 SteamCMD」。

在项目根目录运行 `Start-Process .\bin\WE-Lite.exe -ArgumentList '--test' -Wait`。自检会联网读取公开场景列表及预览图，扫描本地壁纸，在 bin 下的临时目录验证导入和拒绝覆盖，生成 test.log 及 bin/layout.png。不会登录或切换桌面。

搜索自检使用 `tests/fixtures/workshop.html` 中的三条合成数据，覆盖三个年龄分级。运行 `Start-Process .\bin\WE-Lite.exe -ArgumentList '--check-search' -Wait` 可验证解析、缓存和筛选。随后会尝试访问公开工坊，结果写入 `bin/search-test.log`。

## 许可与平台条款

WE Lite Manager 是独立社区项目，未获 Valve 或 Wallpaper Engine 开发商背书。项目原创代码、文档和合成测试样本采用 [MIT 许可证](LICENSE)。分发副本或实质性部分时须保留版权及许可声明。Steam、SteamCMD、Wallpaper Engine、相关商标及工坊作品各有其权利人，MIT 不授予这些第三方内容的使用或再分发权。

- **自动化访问。** [Steam 订户协议第 4 节](https://store.steampowered.com/subscriber_agreement/?l=schinese) 对自动化交互设有限制，违规可能导致账号或订阅受限或终止。选择启动时打开创意工坊会读取公开工坊，筛选时会自动补页，关闭预加载仍会补页。下载需用户确认后由程序调用 SteamCMD。项目未获得针对这些流程的特别授权。如无法确认使用方式获准，请勿运行相关功能。
- **作品与备份。** 请遵守上述协议第 2、6 节及 [Wallpaper Engine 工坊附加条款](https://store.steampowered.com/eula/431960_eula_0)。仅下载和备份有权使用的作品，未经许可不要重新发布壁纸、预览图或缓存。官方说明涵盖[关闭 Steam 集成](https://help.wallpaperengine.io/en/steam/ingame.html)和[个人备份](https://help.wallpaperengine.io/en/steam/backup.html)。这些设置不会授予新权限。
- **账号隐私。** 登录名会作为 SteamCMD 进程参数传入，可能出现在本机进程查看工具中。提交问题前请遮盖账号、个人路径、日志和截图中的隐私信息。
