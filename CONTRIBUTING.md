# 参与贡献 · Contributing

欢迎使用中文或英文提交 Issue 和 PR。提交前请搜索已有讨论。安全问题请先看 [SECURITY.md](SECURITY.md)。

Issues and pull requests are welcome in English or Chinese. Search existing discussions first. For security concerns, read [SECURITY.md](SECURITY.md).

遇到问题请先阅读[故障排查](TROUBLESHOOTING.md)。诊断报告可选，公开前请逐行检查。使用模拟数据描述复现步骤。

Start with [troubleshooting](TROUBLESHOOTING.md). Diagnostics are optional. Review each line before sharing and reproduce with dummy data.

## 构建与自检 · Build and test

自动化检查和发布流程见 [BUILD.md](BUILD.md)。See [BUILD.md](BUILD.md) for automated checks and packaging.

在 Windows x64 上使用 .NET Framework 4.8 和 WPF。建议选择较短的检出路径。关闭正在使用的开发版，在仓库根目录打开 PowerShell。

Use Windows x64 with .NET Framework 4.8 and WPF. Choose a short checkout path. Close any running development build and open PowerShell in the repository root.

```powershell
./build.ps1
$test = Start-Process .\bin\WE-Lite.exe -ArgumentList '--paging' -Wait -PassThru
if ($test.ExitCode -ne 0) { throw 'See bin/paging.log' }
```

| 参数 · Flag | 检查内容 · Coverage |
| --- | --- |
| `--paging` | 模拟队列、进度、分页、预加载和账号设置 · Simulated queue, progress, paging, preloading and login preferences |
| `--fit` | 适配、清单、备份回滚、诊断脱敏和安装保护 · Screen fit, manifests, rollback, diagnostic privacy and installer safeguards |
| `--library` | 设置与离线保护，临时目录导入和删除 · Settings, offline guards, import and removal in temporary folders |
| `--layout` | 使用已安装的 WE 内置壁纸生成布局截图 · Renders layouts using installed WE built-in wallpapers |
| `--check-search` | 合成样本及公开工坊连接尝试 · Synthetic fixture and a live Workshop search attempt |
| `--test` | 联网读取工坊和预览图，检查本机壁纸及模拟导入 · Live Workshop and preview requests, local inventory and simulated imports |

每次运行一个自检。测试界面时可用 `-ArgumentList '--layout','--english','--light'`。联网前请阅读[平台条款提示](README.md#许可与平台条款)。搜索自检退出码为零时，仍需查看 `bin/search-test.log` 中是否有 `live_error`。

Run one check at a time. For UI changes, try `-ArgumentList '--layout','--english','--light'`. Review the [platform terms](README.en.md#license-and-platform-terms) before online checks. Even if the search check exits successfully, inspect `bin/search-test.log` for `live_error`.

## 提交改动 · Pull requests

- 修复问题时请补充可复现的回归测试。新增诊断字段只接受固定枚举、布尔值或数值，禁止传入原始日志、异常文本、文件名或用户输入。
- Include a regression test for bug fixes. Limit diagnostic fields to fixed choices, booleans or numbers. Never pass through raw logs, exception messages, file names or user input.
- 每个 PR 聚焦一个问题，说明复现方法、改动及已运行和未运行的测试。界面改动请检查两种语言和主题。
- 使用合成数据。提交前检查 `git diff --cached`，移除个人路径、账号、日志、真实工坊页面、壁纸和第三方程序。请同步更新中英文文档。
- Keep each PR focused. Describe how to reproduce the issue, what changed and which checks you ran or skipped. Check both languages and theme options for UI changes.
- Use synthetic data. Review `git diff --cached` for personal paths, accounts, logs, captured Workshop pages, wallpapers and third-party binaries. Update both language guides together.
