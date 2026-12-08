using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace PebbleDock;

public partial class DockWindow
{
    private static MenuItem ActionItem(string label, string glyph, Action action)
    {
        var icon = new TextBlock { Text = glyph, FontFamily = new FontFamily("Segoe MDL2 Assets"), FontSize = 15 };
        icon.SetResourceReference(TextBlock.ForegroundProperty, "ThemeAccent");
        var item = new MenuItem { Header = label, Icon = icon };
        item.Click += (_, _) => action();
        return item;
    }

    private ContextMenu MakeDockMenu()
    {
        var menu = new ContextMenu();
        menu.Items.Add(ActionItem("选择应用或文件…", "\uE710", ChooseFiles));
        menu.Items.Add(ActionItem("选择文件夹…", "\uE8B7", ChooseFolder));
        menu.Items.Add(new Separator());
        menu.Items.Add(ActionItem("设置…", "\uE790", OpenAppearance));
        menu.Items.Add(ActionItem("退出 Dock", "\uE7E8", Close));
        return menu;
    }

    private ContextMenu MakePinMenu(string path)
    {
        var menu = new ContextMenu();
        menu.Items.Add(ActionItem("打开", "\uE8A7", () => Launch(path)));
        menu.Items.Add(new Separator());
        menu.Items.Add(ActionItem("从 Dock 移除", "\uE738", () =>
            Commit(paths.Where(entry => !StringComparer.OrdinalIgnoreCase.Equals(entry, path)).ToList())));
        return menu;
    }

    private void ShowDockMenu(object sender, RoutedEventArgs e) => OpenAbove(MakeDockMenu(), MenuButton);

    private static void OpenAbove(ContextMenu menu, Button button)
    {
        menu.PlacementTarget = button;
        menu.Placement = PlacementMode.Top;
        menu.VerticalOffset = -4;
        menu.IsOpen = true;
    }

    private void ChooseFiles()
    {
        var dialog = new OpenFileDialog
        {
            Title = "添加到 Pebble Dock", Multiselect = true, DereferenceLinks = false, CheckFileExists = true,
            Filter = "所有文件 (*.*)|*.*|应用和快捷方式 (*.exe;*.lnk;*.url)|*.exe;*.lnk;*.url"
        };
        if (dialog.ShowDialog(this) == true) Append(dialog.FileNames);
    }

    private void ChooseFolder()
    {
        using var dialog = new Forms.FolderBrowserDialog { Description = "选择要固定到 Dock 的文件夹", ShowNewFolderButton = false };
        if (dialog.ShowDialog(new DialogOwner(this)) == Forms.DialogResult.OK)
            Append(new[] { dialog.SelectedPath });
    }

    private void Append(string[] additions)
    {
        if (Commit(DockLibrary.Insert(paths, additions, paths.Count))) Viewport.ScrollToRightEnd();
    }

}
