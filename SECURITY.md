# 安全问题 · Security reports

## 私下报告 · Report privately

如果仓库的 **Security** 页面显示 **Report a vulnerability**，请使用该私密入口。如果没有此入口，可在公开 Issue 中仅请求维护者提供私密联系方式。请勿公开漏洞细节、复现文件或受影响用户的信息。

If the repository's **Security** tab offers **Report a vulnerability**, use that private channel. If unavailable, open a public issue requesting a private contact method only. Keep vulnerability details, reproduction files and affected users' information out of public posts.

[v1.0 数据流、测试和限制 · Data flows, testing and limitations](docs/review.md)

便携模式的 `bin/Data` 和任何模式下的 `recovery` 子目录均包含私人数据。不要随程序一起分享。外部语言包可以改变界面文字，只安装来源可信的文件。

Keep portable `bin/Data` and every `recovery` folder private. Never bundle them with the program. Translation packs can change interface text. Install only trusted files.

## 报告内容 · What to include

私下说明受影响的版本或提交、Windows 版本、触发条件、实际影响及使用模拟数据的最少复现步骤。如已知规避方法，也请说明。

In private, include the affected version or commit, Windows version, prerequisites, impact and minimal steps using dummy data. Include a workaround if known.

## 保护隐私 · Protect personal data

- 不要提供密码、Steam Guard 验证码、令牌、Cookie、会话文件或整个 `%LOCALAPPDATA%\WE Lite Manager` 目录。
- 分享截图或错误片段前，遮盖登录名、Steam ID、用户路径、代理地址和命令行参数。请勿上传真实壁纸或未处理的日志。
- Never send passwords, Steam Guard codes, tokens, cookies, session files or the contents of `%LOCALAPPDATA%\WE Lite Manager`.
- Redact login names, Steam IDs, user paths, proxy addresses and process arguments from screenshots and error excerpts. Avoid real wallpaper files and raw logs.

下载前可查阅 [SteamCMD 核验步骤](README.md#从-valve-获取-steamcmd)。如果签名或哈希异常，请停止运行该文件。

Review the [SteamCMD verification steps](README.en.md#get-steamcmd-from-valve). If the signature or hash is unexpected, do not run the file.
