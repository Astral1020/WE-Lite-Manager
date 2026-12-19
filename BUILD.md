# 构建和发布 · Build and release

## 本机离线验证

在 Windows x64 上安装 .NET Framework 4.8、Git 和 PowerShell 7.2 或以上版本。建议使用较短的仓库路径。在仓库根目录运行以下命令。

```powershell
./tools/Build-Release.ps1
```

默认构建 Git 的 HEAD。开发期间可用 `-Staged` 构建暂存区快照。两种模式均忽略未跟踪文件和未暂存的修改。可选的 `-Tag vX.Y.Z` 要求程序集版本和文件版本均为 `X.Y.Z.0`。

脚本在独立的 `bin/ci-<随机标识>/src` 目录中编译并运行测试，无需安装 Steam、SteamCMD 或 Wallpaper Engine。中英文各覆盖深色、浅色、跟随系统三种主题的适配和布局检查，另在中文深色和英文浅色下测试模拟搜索、队列、分页和本机库。测试使用 `--ci` 隔离数据和合成壁纸样本。联网搜索、真实登录或下载、桌面切换和物理设备兼容性需另行验证。

脚本输出 `bin/ci-<随机标识>/release`，包含 ZIP 和 `SHA256SUMS.txt`。打包白名单涵盖程序、文档、图标、语言和合成样本。可选的 `docs/` 下会加入已跟踪的 Markdown、PNG、GIF 和 WebP，请预先检查截图是否脱敏。脚本逐文件核对解压结果。旧框架编译器和 ZIP 时间戳可能导致相同源码两次构建的哈希不同，请核验实际发布的文件。

额外运行西班牙语示例的界面布局检查。布局测试用 125%、150% 和 200% 离屏渲染验证绘制路径。实际混合缩放、多屏热插拔和不同系统仍需在设备上测试。

The sample Spanish pack has an additional layout check. Off-screen rendering at 125%, 150% and 200% exercises the drawing path. Mixed-DPI devices, hot-plugging and different Windows versions still require hardware tests.

## GitHub Actions

仓库提供工作流模板 `tools/windows.yml`。拥有 workflow 写入权限的维护者将它放在 `.github/workflows/windows.yml` 并提交后，以下触发器才生效。本地打包脚本可独立运行。

The workflow ships as `tools/windows.yml`. A maintainer with workflow write access must commit it at `.github/workflows/windows.yml` to enable these triggers. Local packaging works independently.


1. 向 main 推送或提交 PR 会触发只读的 Windows 构建。测试通过后，`windows-x64` 产物保留 7 天。不会自动发布。
2. 建议在仓库的 Environments 中把 `release` 限定到受保护的 main 分支，按需要设置审核人。工作流本身不会配置保护规则。首次推送工作流文件时，维护者的凭据需允许修改 Actions 工作流。
3. 先更新程序集版本、文档、变更记录和客户端标识。进入 Actions → Windows build and release → Run workflow，选择 main，填写全新标签。默认不勾选 publish，可先运行并核对构建包。
4. 公开发布需再次手动触发并勾选 publish。只有来源仓库的 main 可以进入发布任务。任务仅使用本次运行中通过测试的产物，核对 SHA-256、main 提交和标签后，用 GitHub CLI 创建正式版并上传 ZIP 与校验文件。发布任务不会执行仓库中的程序。已有标签会阻止发布。若上传中断，先检查 GitHub 上的标签与草稿状态。

## Local offline verification

Use Windows x64, .NET Framework 4.8, Git and PowerShell 7.2 or newer. Choose a short checkout path. Run `./tools/Build-Release.ps1` at the repository root for HEAD, or add `-Staged` to build the Git index. Both ignore untracked files and unstaged changes. The optional `-Tag vX.Y.Z` requires assembly and file versions of `X.Y.Z.0`.

The script compiles in `bin/ci-<id>/src`. Tests use `--ci` with isolated data and synthetic projects. No Steam, SteamCMD or Wallpaper Engine installation is needed. Layout and screen fit tests cover Chinese and English across dark, light and system themes. Chinese dark and English light also exercise fixture search, queue, paging and library operations. Verify live search, authentication, actual downloads, desktop playback and physical devices separately.

Find the ZIP and `SHA256SUMS.txt` in `bin/ci-<id>/release`. The allowlist includes the app, documentation, icons, translations and synthetic fixtures. Review tracked Markdown, PNG, GIF and WebP files under the optional `docs/` folder for private information before release. The script verifies extracted files individually. Compiler metadata and timestamps can vary between builds. Use the checksum from the same release.

## Publishing on GitHub

1. Pull requests and pushes to main run a read-only Windows build. Successful builds retain the `windows-x64` artifact for seven days.
2. Configure the `release` environment to restrict deployments to protected main and add reviewers if desired. The workflow does not configure these rules. Pushing workflow files requires credentials with workflow editing privileges.
3. Update assembly versions, documentation, changelog and client identifier. In Actions → Windows build and release → Run workflow, select main and enter a new version tag. Leave publish unchecked for a dry run.
4. To publish publicly, dispatch again with publish enabled. The release job is restricted to the original repository on main. It verifies the tested artifact digest, current main commit and unused tag. GitHub CLI creates a stable release with generated notes, ZIP and checksum. The privileged job never runs repository code. If an upload fails, inspect tags and draft releases before retrying.
