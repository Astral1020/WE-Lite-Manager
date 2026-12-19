using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using FolderMap = System.Collections.Generic.Dictionary<string, System.Collections.Generic.List<string>>;

public partial class App
{
    FolderMap folders = new FolderMap();
    string folderFile;
    string currentFolder; // null: all, empty: unfiled
    bool foldersLocked;

    static FolderMap ReadFolders(string path, List<Wall> favorites)
    {
        var map = new JavaScriptSerializer { MaxJsonLength = 12000000 }.Deserialize<FolderMap>(File.ReadAllText(path));
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var ids = new HashSet<string>(favorites.Select(w => w.Id));
        if (map == null) throw new InvalidDataException();
        foreach (var pair in map.ToArray())
        {
            if (!ValidFolderName(pair.Key) || !names.Add(pair.Key) || pair.Value == null)
                throw new InvalidDataException();
            map[pair.Key] = pair.Value.Where(ids.Contains).Distinct().ToList();
        }
        return map;
    }

    static bool ValidFolderName(string name)
    {
        return name.Length > 0 && name.Length <= 40 && name.Trim() == name &&
            !name.Any(Char.IsControl) && !name.Equals("__type", StringComparison.OrdinalIgnoreCase);
    }

    void InitFolders(bool test)
    {
        if (!test)
        {
            folderFile = Path.Combine(Path.GetDirectoryName(favoriteFile), "favorite-folders.json");
            try
            {
                if (File.Exists(folderFile)) folders = ReadFolders(folderFile, stars);
            }
            catch (Exception ex)
            {
                foldersLocked = true;
                ShowError(ex);
            }
        }
        RefreshFolders();
    }

    List<Wall> FolderItems()
    {
        if (currentFolder == null) return stars.ToList();
        bool unfiled = currentFolder == "";
        var ids = new HashSet<string>(unfiled ? folders.Values.SelectMany(v => v) : folders[currentFolder]);
        return stars.Where(w => ids.Contains(w.Id) != unfiled).ToList();
    }

    static void SaveFolderJson(string file, object data)
    {
        string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, new JavaScriptSerializer { MaxJsonLength = 12000000 }.Serialize(data));
            if (File.Exists(file)) File.Replace(temporary, file, null);
            else File.Move(temporary, file);
        }
        finally
        {
            if (File.Exists(temporary)) File.Delete(temporary);
        }
    }

    FolderMap CopyFolders()
    {
        return folders.ToDictionary(p => p.Key, p => p.Value.ToList());
    }

    static string FavoriteImage(Wall w)
    {
        if (!String.IsNullOrEmpty(w.Image) || w.Project != null || !Workshop.Has(w.Id))
            return w.Image;
        try { return Workshop.Local(Path.Combine(Workshop.Backup, w.Id)).Image; }
        catch { return null; }
    }

    void StoreFolders(FolderMap next, List<Wall> favorites)
    {
        if (foldersLocked)
            throw new InvalidDataException(Caption("请先修复 favorite-folders.json 并重启。",
                "Repair favorite-folders.json and restart before editing favorites."));
        if (folderFile != null)
        {
            SaveFolderJson(folderFile, next);
            try
            {
                if (favorites != stars) SaveFolderJson(favoriteFile, favorites);
            }
            catch
            {
                try { SaveFolderJson(folderFile, folders); }
                catch { foldersLocked = true; throw; }
                throw;
            }
        }
        folders = next;
        stars = favorites;
        BackupFavorites();
    }

    void SetMembership(Wall w, FolderMap next, IEnumerable<string> membership, bool keep)
    {
        if (w == null || !Workshop.Valid(w.Id)) throw new InvalidDataException(Strings.T("作品 ID 无效。"));
        foreach (var pair in next)
        {
            pair.Value.RemoveAll(id => id == w.Id);
            if (keep && membership.Contains(pair.Key)) pair.Value.Add(w.Id);
        }
        var favorites = stars;
        if (!keep) favorites = stars.Where(item => item.Id != w.Id).ToList();
        else if (!stars.Any(item => item.Id == w.Id))
        {
            var snapshot = w.Project == null ? w : new Wall {
                Id = w.Id, Title = w.Title, Description = w.Description, Tags = w.Tags ?? new string[0],
                Info = w.Info ?? "", Bytes = w.Bytes, SizeSource = w.SizeSource
            };
            favorites = stars.Concat(new[] { snapshot }).ToList();
        }
        StoreFolders(next, favorites);
    }

    void ToggleFavorite(Wall w)
    {
        SetMembership(w, CopyFolders(), new string[0], !stars.Any(item => item.Id == w.Id));
        ShowFolder(currentFolder);
    }

    async void ShowFolder(string name)
    {
        currentFolder = name;
        RefreshFolders();
        if (mode == "Saved") await Load(1);
        else if (selected != null) Select(selected, active);
    }

    void FolderButton(StackPanel panel, string key, string label, int count)
    {
        var button = ToolButton(panel, "", () => ShowFolder(key));
        button.Content = Note(label + "  ·  " + count, "#EDF2FB");
        button.HorizontalContentAlignment = HorizontalAlignment.Left;
        button.Padding = new Thickness(10, 4, 10, 4);
        if (currentFolder == key) button.Background = ColorOf("#286E86");
    }

    void RefreshFolders()
    {
        var panel = Get<StackPanel>("FoldersPanel");
        panel.Children.Clear();
        panel.Children.Add(Note(Caption("本地收藏", "Favorites"), "#F2F6FF", 16));
        FolderButton(panel, null, Caption("全部收藏", "All favorites"), stars.Count);
        if (foldersLocked)
        {
            panel.Children.Add(Note(Caption("收藏夹读取失败，收藏暂时只读。", "Folders unavailable. Favorites are read-only.")));
            return;
        }
        FolderButton(panel, "", Caption("未分组", "Unfiled"), stars.Count - folders.Values.SelectMany(v => v).Distinct().Count());
        var head = Note(Caption("收藏夹", "Folders"), "#7FE3D1", 15);
        head.Margin = new Thickness(0, 18, 0, 0);
        panel.Children.Add(head);
        ToolButton(panel, Caption("＋ 新建收藏夹", "+ New folder"), () => EditFolder(null, null));
        bool custom = !String.IsNullOrEmpty(currentFolder);
        var row = Buttons(panel);
        ToolButton(row, Caption("重命名", "Rename"), () => EditFolder(currentFolder, null), custom);
        ToolButton(row, Caption("删除", "Delete"), () => {
            if (!Confirm(win, Caption("仅删除收藏夹，保留所有收藏？", "Delete this folder and keep its favorites?") + "\n" + currentFolder)) return;
            var next = CopyFolders();
            next.Remove(currentFolder);
            StoreFolders(next, stars);
            ShowFolder(null);
        }, custom);
        foreach (var pair in folders.OrderBy(p => p.Key)) FolderButton(panel, pair.Key, pair.Key, pair.Value.Count);
    }

    void AssignFolders(Wall w)
    {
        if (w != null) EditFolder(null, w);
    }

    void EditFolder(string original, Wall w)
    {
        StackPanel body;
        TextBlock foot;
        var dialog = ToolWindow(w != null ? Caption("添加到收藏夹", "Save to folders") :
            original == null ? Caption("新建收藏夹", "New folder") : Caption("重命名收藏夹", "Rename folder"), out body, out foot);
        dialog.Height = Math.Min(dialog.Height, w == null ? 370 : 540);
        var checks = new Dictionary<string, CheckBox>();
        if (w != null)
        {
            var list = Section(body, w.Title);
            list.Children.Add(Note(Caption("可多选。不勾选任何收藏夹时，仅保留收藏。", "Select any number of folders. Clear all to keep this favorite unfiled.")));
            foreach (var pair in folders.OrderBy(p => p.Key))
            {
                var box = new CheckBox { Content = Note(pair.Key, "#EDF2FB"), IsChecked = pair.Value.Contains(w.Id) };
                checks.Add(pair.Key, box);
                list.Children.Add(box);
            }
        }
        body.Children.Add(Note(w != null ? Caption("同时新建并加入（可选）", "Also add to a new folder (optional)") :
            Caption("收藏夹名称", "Folder name")));
        var input = new TextBox { Text = original ?? "", MaxLength = 40 };
        body.Children.Add(input);
        var footer = (DockPanel)foot.Parent;
        var save = ToolButton(footer, Caption("保存", "Save"), () => {
            string name = input.Text.Trim();
            var next = CopyFolders();
            if (w == null || name.Length > 0)
            {
                if (!ValidFolderName(name) || next.Keys.Any(k => k != original && k.Equals(name, StringComparison.OrdinalIgnoreCase)))
                {
                    foot.Text = Caption("名称无效或已存在。", "Invalid or duplicate name.");
                    return;
                }
                var ids = original == null ? new List<string>() : next[original];
                if (original != null) next.Remove(original);
                next.Add(name, ids);
            }
            if (w == null) StoreFolders(next, stars);
            else
            {
                var names = checks.Where(p => p.Value.IsChecked == true).Select(p => p.Key).ToList();
                if (name.Length > 0) names.Add(name);
                SetMembership(w, next, names, true);
            }
            dialog.Close();
            ShowFolder(w == null ? name : currentFolder);
        });
        DockPanel.SetDock(save, Dock.Right);
        footer.Children.Remove(save);
        footer.Children.Insert(0, save);
        save.IsDefault = true;
        if (w == null) dialog.Loaded += delegate { input.Focus(); input.SelectAll(); };
        dialog.ShowDialog();
    }
}
