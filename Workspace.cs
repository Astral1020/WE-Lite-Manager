using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

public partial class App
{
    void InitWorkspace()
    {
        var root = (DockPanel)win.Content;
        root.SizeChanged += delegate { AdjustWorkspace(root.ActualWidth); };
        var query = Get<TextBox>("Query");
        Action prompt = () => T("QueryPrompt").Visibility = Visible(query.Text.Length == 0 && !query.IsKeyboardFocused);
        query.TextChanged += delegate { prompt(); };
        query.IsKeyboardFocusWithinChanged += delegate { prompt(); };
        var cards = Get<WrapPanel>("Cards");
        Get<ScrollViewer>("Scroll").PreviewMouseWheel += (sender, e) => {
            if (Keyboard.Modifiers != ModifierKeys.Control) return;
            var slider = Get<Slider>("TileWidth");
            slider.Value = Math.Max(slider.Minimum, Math.Min(slider.Maximum, slider.Value + Math.Sign(e.Delta) * 16));
            e.Handled = true;
        };
        win.PreviewKeyDown += (sender, e) => {
            if (Keyboard.Modifiers == ModifierKeys.Control)
            {
                if (e.Key == Key.F) { query.Focus(); query.SelectAll(); e.Handled = true; }
                if (e.Key >= Key.D1 && e.Key <= Key.D3 && !editing)
                {
                    B(new[] { "Online", "Offline", "Saved" }[(int)e.Key - (int)Key.D1]).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    e.Handled = true;
                }
                return;
            }
            if (Keyboard.Modifiers != ModifierKeys.None || editing) return;
            if (query.IsKeyboardFocused && e.Key == Key.Down && active != null)
            {
                active.Focus();
                e.Handled = true;
                return;
            }
            var tile = Keyboard.FocusedElement as Border;
            if (tile == null || tile.Parent != cards) return;
            var tiles = cards.Children.OfType<Border>().ToArray();
            int index = Array.IndexOf(tiles, tile);
            if (index < 0) return;
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                GalleryWindow(tiles.Select(t => (Wall)t.Tag).ToArray(), index).ShowDialog();
                return;
            }
            int cols = cards.ItemWidth > 0 ? Math.Max(1, (int)(cards.ActualWidth / cards.ItemWidth)) : 1;
            int delta = e.Key == Key.Left ? -1 : e.Key == Key.Right ? 1 : e.Key == Key.Up ? -cols : e.Key == Key.Down ? cols : 0;
            if (delta == 0) return;
            e.Handled = true;
            index = Math.Max(0, Math.Min(tiles.Length - 1, index + delta));
            var next = tiles[index];
            next.Focus();
            next.BringIntoView();
            var wall = (Wall)next.Tag;
            Select(wall, next);
            RememberVisit(wall);
        };
    }

    void AdjustWorkspace(double width)
    {
        var nav = Get<DockPanel>("Nav");
        bool compact = width < 1060;
        DockPanel.SetDock(nav, compact ? Dock.Top : Dock.Left);
        nav.Margin = new Thickness(0,0,0,compact ? 4 : 0);
        foreach (var name in new[] { "WorkshopPanel", "FolderPane", "LocalPanel" })
            Get<Border>(name).Width = width < 920 ? 204 : 236;
        Get<Border>("Inspector").Width = width < 920 ? 242 : 286;
        Get<Slider>("TileWidth").MaxWidth = width < 1000 ? 160 : 230;
        Get<Slider>("TileWidth").HorizontalAlignment = HorizontalAlignment.Left;
        Get<Slider>("TileWidth").Width = Math.Min(230, Math.Max(78, width - 795));
    }

    void WireCard(Border tile, Wall w)
    {
        tile.Focusable = true;
        System.Windows.Automation.AutomationProperties.SetName(tile, w.Title ?? "");
        tile.MouseEnter += delegate { if (tile != active) tile.BorderBrush = ColorOf("#576E87"); };
        tile.MouseLeave += delegate { if (tile != active) tile.BorderBrush = null; };
    }

    void EmptyState()
    {
        var message = T("Empty");
        message.Visibility = Visible(pics.Count == 0);
        message.Text = mode == "Saved" ? Caption("这里还没有匹配的收藏。\n在创意工坊选择一张壁纸，点击「本地收藏」。",
            "No matching favorites.\nSelect a Workshop item and add it to Favorites.") :
            mode == "Offline" ? Caption("没有匹配的本机壁纸。\n检查查看范围、资源条件和壁纸目录。",
            "No matching local wallpapers.\nCheck source, resource filters and library folder.") :
            Caption("没有找到壁纸。\n请检查筛选条件或底部的连接提示。", "No results.\nCheck filters or the connection status below.");
    }
}
