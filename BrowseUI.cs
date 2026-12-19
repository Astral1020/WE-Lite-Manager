using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

public partial class App
{
    Window BrowseDialog(Action changed, Action<BrowseFilter> apply)
    {
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(Caption("浏览工具", "Browsing tools"), out body, out foot);
        var presets = Section(body, Caption("筛选预设", "Filter presets"));
        var resume = new CheckBox { Content = Caption("启动时恢复同一启动页的筛选与位置", "Restore filters and position on the same startup tab"), IsChecked = browse.Resume };
        resume.Click += delegate { browse.Resume = resume.IsChecked == true; if (!browse.Resume) browse.Last = null; };
        presets.Children.Add(resume);
        presets.Children.Add(Note(Caption("保存当前搜索词和筛选，不含链接、作品 ID、代理和收藏夹。", "Saves search and filters. Excludes links, item IDs, proxy and favorite folders.")));
        var saved = new ComboBox();
        presets.Children.Add(saved);
        Action refresh = () => {
            saved.ItemsSource = browse.Presets.Select(x => x.Name + "  ·  " + (x.Mode == "Online" ? Strings.T("创意工坊") :
                x.Mode == "Saved" ? Strings.T("本地收藏") : Strings.T("本机壁纸"))).ToArray();
            saved.SelectedIndex = browse.Presets.Count - 1;
        };
        refresh();
        var name = new TextBox { MaxLength = 48, ToolTip = Caption("新预设名称", "New preset name") };
        presets.Children.Add(Note(Caption("新预设名称", "New preset name")));
        presets.Children.Add(name);
        var row = Buttons(presets);
        ToolButton(row, Caption("保存当前筛选", "Save current filters"), () => {
            string text = name.Text.Trim();
            if (text.Length == 0 || browse.Presets.Any(p => text.Equals(p.Name, StringComparison.OrdinalIgnoreCase)))
            {
                foot.Text = Caption("请填写不重复的预设名称。", "Enter a unique preset name.");
                return;
            }
            browse.Presets.Add(Snapshot(text));
            name.Clear();
            refresh();
            foot.Text = Caption("已添加预设。", "Preset added.");
        });
        ToolButton(row, Caption("应用预设", "Apply preset"), () => {
            if (saved.SelectedIndex < 0) return;
            apply(browse.Presets[saved.SelectedIndex]);
            dialog.Close();
        });
        ToolButton(row, Caption("删除预设", "Delete preset"), () => {
            if (saved.SelectedIndex < 0 || !Confirm(dialog, Caption("删除所选预设？", "Delete selected preset?"))) return;
            browse.Presets.RemoveAt(saved.SelectedIndex);
            refresh();
        });

        var block = Section(body, Caption("工坊屏蔽", "Workshop blocks"));
        block.Children.Add(Note(Caption("影响工坊和浏览缓存。关键词匹配标题或标签，作者屏蔽需要作品提供作者 ID。",
            "Applies to Workshop and cached results. Keywords match titles or tags. Author blocks require an author ID.")));
        var rules = new ComboBox();
        var groups = new[] { browse.Items, browse.Authors, browse.Words };
        var labels = new[] { Caption("作品", "Item"), Caption("作者", "Author"), Caption("关键词", "Keyword") };
        Action update = () => {
            rules.ItemsSource = groups.SelectMany((list, i) => list.Select(s => labels[i] + "  ·  " + s)).ToArray();
            rules.SelectedIndex = rules.Items.Count - 1;
        };
        Action<int, string> add = (i, text) => {
            if (String.IsNullOrWhiteSpace(text) || groups[i].Contains(text, StringComparer.OrdinalIgnoreCase))
            {
                foot.Text = Caption("规则为空或已存在。", "Empty or duplicate rule.");
                return;
            }
            groups[i].Add(text);
            update();
            changed();
            foot.Text = Caption("已屏蔽  ·  ", "Blocked  ·  ") + text;
        };
        var item = selected;
        if (item != null && mode != "Offline")
        {
            block.Children.Add(Note(item.Title));
            row = Buttons(block);
            ToolButton(row, Caption("屏蔽作品", "Block item"), () => add(0, item.Id), Workshop.Valid(item.Id));
            ToolButton(row, Caption("屏蔽作者", "Block author"), () => add(1, item.AuthorId), Workshop.Valid(item.AuthorId));
        }
        block.Children.Add(Note(Caption("标题或标签关键词", "Title or tag keyword")));
        var keyword = new TextBox { MaxLength = 80 };
        block.Children.Add(keyword);
        ToolButton(Buttons(block), Caption("屏蔽关键词", "Block keyword"), () => { add(2, keyword.Text.Trim()); keyword.Clear(); });
        block.Children.Add(rules);
        update();
        ToolButton(Buttons(block), Caption("解除所选屏蔽", "Remove selected block"), () => {
            int i = rules.SelectedIndex;
            if (i < 0) return;
            foreach (var list in groups)
            {
                if (i < list.Count) { list.RemoveAt(i); break; }
                i -= list.Count;
            }
            update();
            changed();
            foot.Text = Caption("已解除屏蔽。", "Block removed.");
        });

        var recent = Section(body, Caption("浏览历史", "History"));
        var record = new CheckBox { IsChecked = browse.Record, Content = Caption("在本机记录最近点击的 100 张工坊作品", "Keep the last 100 clicked Workshop items locally") };
        record.Click += delegate { browse.Record = record.IsChecked == true; };
        recent.Children.Add(record);
        var history = new ComboBox { ItemsSource = browse.Recent.Select(x => x.Title + "  ·  " + x.Id).ToArray() };
        if (history.Items.Count > 0) history.SelectedIndex = 0;
        recent.Children.Add(history);
        row = Buttons(recent);
        ToolButton(row, Strings.T("原作页面"), () => {
            if (history.SelectedIndex >= 0)
                System.Diagnostics.Process.Start(new Wall { Id = browse.Recent[history.SelectedIndex].Id }.Link);
        }, !Workshop.Offline);
        ToolButton(row, Caption("清空历史", "Clear history"), () => {
            if (!Confirm(dialog, Caption("清空浏览历史？收藏和本机文件会保留。", "Clear history? Favorites and files will be kept."))) return;
            history.ItemsSource = null;
            browse.Recent.Clear();
            SaveBrowse();
        });
        return dialog;
    }
}
