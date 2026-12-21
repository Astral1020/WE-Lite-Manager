using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

public partial class App
{
    List<Wall> localRows;
    readonly HashSet<Wall> marked = new HashSet<Wall>();
    readonly Dictionary<Wall, CheckBox> marks = new Dictionary<Wall, CheckBox>();
    bool editing, settingView;
    static Visibility Visible(bool value)
    {
        return value ? Visibility.Visible : Visibility.Collapsed;
    }

    static bool CanEdit(Wall w)
    {
        return w != null && w.Local != null && w.Local.Managed && Workshop.Valid(w.Id);
    }

    bool InTrash
    {
        get
        {
            return Index("LocalSource") == 5;
        }
    }

    void InitLibrary()
    {
        Choices("LocalSource", "全部壁纸;已导入;内置壁纸;自建项目;下载缓存;回收站;仅有缓存;已有本机副本的缓存");
        Choices("LocalType", "全部类型;场景 | scene;视频 | video;网页 | web");
        Choices("VideoFilter", "不限视频参数;视频 ≤ 30 fps;视频 ≤ 10 Mbps;H.264 视频");
        Choices("LocalSort", "最近修改;占用从大到小;占用从小到大;名称 A–Z");
        foreach (var name in new[]
        {
            "LocalSource",
            "VideoFilter",
            "LocalSort",
            "LocalType"
        }

        )
        {
            Get<ComboBox>(name).SelectionChanged += delegate
            {
                if (mode != "Offline" || settingView)
                    return;
                if (name == "LocalSource")
                {
                    Get<TextBox>("Query").Clear();
                    suppressFit = true;
                    Get<ComboBox>("FitFilter").SelectedIndex = 0;
                    suppressFit = false;
                    settingView = true;
                    Get<ComboBox>("LocalType").SelectedIndex = 0;
                    Get<ComboBox>("VideoFilter").SelectedIndex = 0;
                    Get<ComboBox>("ResourceFilter").SelectedIndex = 0;
                    settingView = false;
                }

                if (localRows != null)
                    FilterLocal(1);
            };
        }

        B("RefreshLocal").Click += async delegate
        {
            await Load(1);
        };
        B("PickPage").Click += delegate
        {
            foreach (var cb in marks.Values)
                cb.IsChecked = true;
        };
        B("Unpick").Click += delegate
        {
            foreach (var cb in marks.Values)
                cb.IsChecked = false;
        };
        B("RemoveLocal").Click += async delegate
        {
            await Manage(new[] { selected }, false, false);
        };
        B("Batch").Click += async delegate
        {
            await Manage(marked.ToArray(), false, false);
        };
        B("PurgeBatch").Click += async delegate
        {
            await Manage(marked.ToArray(), true, false);
        };
        B("LocalLink").Click += delegate
        {
            try
            {
                if (CanEdit(selected))
                    Process.Start(selected.Link);
            }
            catch (Exception e)
            {
                ShowError(e);
            }
        };
        B("CopyId").Click += delegate
        {
            try
            {
                if (CanEdit(selected))
                {
                    Clipboard.SetText(selected.Id);
                    Status(Strings.T("已复制作品 ID。"));
                }
            }
            catch (Exception e)
            {
                ShowError(e);
            }
        };
    }

    static string Summary(IEnumerable<Wall> rows)
    {
        return rows.Count() + Strings.T(" 张 · ") + LocalStore.Format(rows.Sum(w => w.Bytes));
    }

    void FilterLocal(int requested)
    {
        int source = Index("LocalSource"), sort = Index("LocalSort");
        string type = Pick("LocalType"), query = Text("Query");
        var activeRows = localRows.Where(w => !w.Local.Trash).ToList();
        T("LocalSize").Text = Summary(activeRows.Where(w => w.Local.Source == "已导入"));
        T("OtherSize").Text = Strings.T("缓存   ") + Summary(activeRows.Where(w => w.Local.IsCache)) + Strings.T("\n回收站   ") + Summary(localRows.Where(w => w.Local.Trash));
        T("LocalHelp").Text = InTrash ? Strings.T("还原会放回原目录。彻底删除后无法恢复。") : source == 4 || source >= 6 ? Strings.T("缓存按作品 ID 匹配，版本可能不同。可从缓存导入，移除缓存不影响已导入副本。") : Strings.T("勾选卡片右上角可批量管理本页。内置壁纸和自建项目受保护。");
        int video = Index("VideoFilter");
        var list = localRows.Where(w => ResourceFilter.VideoMatches(w, video) && w.Local.Trash == InTrash && (InTrash || (source == 0 ? !w.Local.IsCache : source >= 6 ? w.Local.IsCache && Workshop.Has(w.Id) == (source == 7) : w.Local.Source == choiceKeys["LocalSource"][source])) && (type == "" || w.Tags[0] == type) && (w.Title + " " + w.Id + " " + String.Join(" ", w.Tags)).IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0);
        candidates = (sort == 1 ? list.OrderByDescending(w => w.Bytes) : sort == 2 ? list.OrderBy(w => w.Bytes) : sort == 3 ? list.OrderBy(w => w.Title) : list.OrderByDescending(w => w.Local.Date)).ThenBy(w => w.Id).ToList();
        ShowResults(requested);
    }

    void MakeMark(Grid cover, Wall w)
    {
        if (!CanEdit(w) || mode != "Offline")
            return;
        var cb = new CheckBox
        {
            ToolTip = Strings.T("勾选后批量管理"),
            Margin = new Thickness(7, 7, 0, 7),
            IsEnabled = !editing && !busy
        };
        marks[w] = cb;
        cb.Checked += delegate
        {
            marked.Add(w);
            UpdateMarks();
        };
        cb.Unchecked += delegate
        {
            marked.Remove(w);
            UpdateMarks();
        };
        cover.Children.Add(new Border { Child = cb, Background = ColorOf("#E5101824"), Margin = new Thickness(6), CornerRadius = new CornerRadius(5), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top });
    }

    void UpdateMarks()
    {
        bool enabled = marked.Count > 0 && !busy && !editing;
        T("Picked").Text = marked.Count == 0 ? Strings.T("未勾选壁纸") : Strings.T("已选 ") + Summary(marked);
        B("PickPage").IsEnabled = marks.Count > 0 && !busy && !editing;
        B("Unpick").IsEnabled = B("Batch").IsEnabled = B("PurgeBatch").IsEnabled = enabled;
        B("Batch").Content = InTrash ? Strings.T("还原勾选项") : Strings.T("移到回收站");
        B("Batch").Foreground = ColorOf(InTrash ? "#7DE6D6" : "#FFBCB5");
        B("Batch").Background = ColorOf(InTrash ? "#20474F" : "#412A34");
        B("PurgeBatch").Visibility = Visible(InTrash);
        foreach (var box in marks.Values)
            box.IsEnabled = !busy && !editing;
    }

    void LocalDetails(Wall w)
    {
        bool local = mode == "Offline";
        Get<StackPanel>("LocalActions").Visibility = Visible(local && w != null && w.Local != null);
        Get<UniformGrid>("OnlineActions").Visibility = Visible(!local);
        B("Action").Visibility = Visibility.Visible;
        B("Folder").Content = local && w != null ? Strings.T("打开所在文件夹") : Strings.T("打开壁纸目录");
        if (!local || w == null || w.Local == null)
            return;
        var e = w.Local;
        bool editable = CanEdit(w);
        bool imported = editable && !e.Trash && !e.IsCache;
        Get<UniformGrid>("VersionActions").Visibility = Visible(imported);
        bool available = imported && !busy && !editing && !Pending(w.Id) && e.Usage == null;
        B("UpdateItem").IsEnabled = available && !Workshop.Offline;
        B("RollbackItem").IsEnabled = available && VersionStore.HasBackup(w.Id);
        T("Meta").Text = e.Label + " · " + LocalStore.Format(w.Bytes) + " · " + e.Date.ToLocalTime().ToString("yyyy-MM-dd");
        T("Tags").Text = (editable ? "ID " + w.Id + "   ·   " : "") + String.Join("  /  ", w.Tags.Take(8));
        B("RemoveLocal").Visibility = B("LocalLink").Visibility = B("CopyId").Visibility = Visible(editable);
        B("RemoveLocal").IsEnabled = !busy && !editing;
        B("RemoveLocal").Content = e.Trash ? Strings.T("彻底删除此项") : e.IsCache ? Strings.T("缓存移到回收站") : Strings.T("删除此壁纸");
        T("LocalNote").Text = e.Trash ? Strings.T("还原目标：") + Strings.T(e.Source) : (e.Usage != null ? Strings.T("当前配置用于") + e.Usage + Strings.T("。建议先更换再删除。") : !editable ? Strings.T("受保护，仅可查看或应用。") : e.IsCache ? (Workshop.Has(w.Id) ? Strings.T("本机已有该 ID 的壁纸。") : Strings.T("可从缓存导入，无需重新下载。")) : Strings.T("删除后可以从回收站还原。"));
        if (e.Trash || e.IsCache)
        {
            B("Action").Content = e.Trash ? Strings.T("还原到原目录") : Workshop.Has(w.Id) ? Strings.T("已经导入") : Strings.T("从缓存导入");
            B("Action").IsEnabled = editable && !busy && !editing && (e.Trash || !Workshop.Has(w.Id));
        }
    }

    async Task Manage(Wall[] rows, bool purge, bool import)
    {
        if (editing || busy || rows.Length == 0 || !rows.All(CanEdit))
            return;
        bool restore = rows[0].Local.Trash;
        if (rows.Any(w => w.Local.Trash != restore) || purge && !restore)
            return;
        string verb = import ? Strings.T("从缓存导入") : purge ? Strings.T("彻底删除") : restore ? Strings.T("还原") : Strings.T("移到回收站");
        string message = verb + "  " + Summary(rows) + "\n\n" + String.Join("\n", rows.Take(5).Select(w => Strings.T(w.Local.Source) + " · " + w.Title.Substring(0, Math.Min(w.Title.Length, 60))));
        if (rows.Length > 5)
            message += Strings.T("\n另有 ") + (rows.Length - 5) + Strings.T(" 项");
        message += "\n\n" + (purge ? Strings.T("此操作无法撤销，将永久删除以上文件。") : import ? Strings.T("成功导入后将清理这份下载缓存，只保留壁纸库中的文件。") : restore ? Strings.T("还原至原目录。遇到同名项目将跳过。") : Strings.T("仍占磁盘空间，可在本机管理的回收站还原。不会更改 Steam 订阅。"));
        if (rows.Any(w => w.Local.Usage != null))
            message += Strings.T("\n\n注意：包含当前桌面或屏保使用的项目，删除可能导致显示中断。建议先更换。");
        if (MessageBox.Show(win, message, verb, MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
            return;
        editing = true;
        var failures = new List<string>();
        string imported = null;
        int previous = page;
        try
        {
            win.IsEnabled = false;
            Status(Strings.T("正在处理 ") + rows.Length + Strings.T(" 项…"));
            await Task.Run(() =>
            {
                foreach (var item in rows)
                {
                    try
                    {
                        if (import)
                        {
                            imported = WallpaperScanner.BeforeImport(item.Local.Dir) + " · " + LocalStore.RecoverCache(item);
                            ImportScanHistory(item.Local.Dir, item.Id);
                        }
                        else if (purge)
                            LocalStore.Purge(item);
                        else
                            LocalStore.Transfer(item);
                    }
                    catch (Exception ex)
                    {
                        failures.Add(item.Id + "  " + ex.Message);
                    }
                }
            });
        }
        finally
        {
            win.IsEnabled = true;
            editing = false;
        }

        await Load(previous);
        Status(imported ?? (verb + Strings.T("成功 ") + (rows.Length - failures.Count) + Strings.T(" 项，失败 ") + failures.Count + Strings.T(" 项。")));
        if (failures.Count > 0)
            MessageBox.Show(win, String.Join("\n", failures.Take(8)), Strings.T("部分项目未完成"), MessageBoxButton.OK, MessageBoxImage.Warning);
    }
}
