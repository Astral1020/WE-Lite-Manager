# Language packs · 语言包

Place a trusted UTF-8 JSON file beside es.json and restart. Use a locale filename such as fr.json or pt-BR.json, a unique Name and a Messages object. Keys are the original Chinese captions in Strings.cs or the first argument to Caption. Keep placeholders, leading and trailing spaces and list separators intact. A malformed pack is skipped. Untranslated entries fall back to English. Some system dialogs and dynamic messages use the built-in languages. The Spanish example is partial.

将可信的 UTF-8 JSON 语言包放在 es.json 同目录并重启。文件名使用 fr.json 或 pt-BR.json 等语言代码，Name 为唯一显示名，Messages 用 Strings.cs 的中文原文或 Caption 的第一个参数作为键。保留占位符、首尾空格和列表分隔符。无效语言包将跳过，缺失条目回退到英文。部分系统对话框和动态消息使用内置语言。西班牙语示例仅覆盖部分界面。
