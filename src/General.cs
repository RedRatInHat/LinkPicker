using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Microsoft.Win32;

internal sealed partial class LinkPicker
{
    private void GeneralPage(Window window, DockPanel page, Preferences draft, List<Browser> available, List<Destination> options)
    {
        var list = ItemsPanel(page);
        var refreshDefaults = DefaultCard(window,list);
        var near = new CheckBox { Name = "NearCursor", Content = T("Открывать окно выбора у курсора", "Show the picker near the cursor"),
            IsChecked = draft.NearCursor, Foreground = text, FontSize = 14, Height = 30,
            HorizontalContentAlignment = HorizontalAlignment.Stretch };
        StyleSwitch(near);
        HoverHint(near,T("Если выключить, окно откроется по центру экрана.",
            "When off, the picker opens in the center of the screen."));
        near.Checked += delegate { draft.NearCursor = true; };
        near.Unchecked += delegate { draft.NearCursor = false; };
        list.Children.Add(Card(near));
        var status = Note("");
        status.Name = "TransferStatus";
        status.Visibility = Visibility.Collapsed;
        status.FontWeight = FontWeights.SemiBold;
        var bar = new DockPanel();
        const string filter = "LinkPicker (*.json)|*.json";
        var export = IconButton("Export", T("Экспорт настроек", "Export settings"), ExportIcon, delegate {
            var dialog = new SaveFileDialog { Filter = filter, FileName = "LinkPicker.json", DefaultExt = ".json",
                OverwritePrompt = true, Title = T("Экспорт настроек", "Export settings") };
            try
            {
                if (dialog.ShowDialog(window) != true) return;
                draft.SetOrder(options);
                draft.Export(dialog.FileName);
                status.Text = T("Настройки сохранены в файл ", "Settings exported to ") + Path.GetFileName(dialog.FileName);
            }
            catch (Exception) { status.Text = T("Не удалось записать файл. Выберите другое имя или папку.", "Could not write the file. Try another location."); }
            status.Visibility = Visibility.Visible;
        });
        var import = IconButton("Import", T("Импорт настроек", "Import settings"), ImportIcon, delegate {
            var dialog = new OpenFileDialog { Filter = filter, CheckFileExists = true,
                Title = T("Импорт настроек", "Import settings") };
            try
            {
                if (dialog.ShowDialog(window) != true) return;
                var reviewed = new Preferences();
                var candidates = reviewed.Import(dialog.FileName);
                if (candidates.Count != 0)
                {
                    var review = ImportReview(window, reviewed, candidates, reviewed.Choices(available));
                    review.ShowDialog();
                    if (!Object.Equals(review.Tag, true)) return;
                }
                draft.ApplyImport(reviewed);
                options.Clear();
                options.AddRange(draft.Choices(available));
                near.IsChecked = draft.NearCursor;
                int missing = draft.Routes.Count(r => !r.Ask && Preferences.Resolve(r, options) == null);
                status.Text = T("Загружено правил — ", "Rules loaded — ") + draft.Routes.Count +
                    (missing == 0 ? "" : T(". Без профиля — ", ". Rules that need a profile — ") + missing);
            }
            catch (Exception) { status.Text = T("Не удалось прочитать файл настроек LinkPicker.", "Could not read the LinkPicker settings file."); }
            status.Visibility = Visibility.Visible;
        });
        HoverHint(export,T("Экспорт настроек", "Export settings") + Environment.NewLine +
            T("В JSON сохранятся правила, настройки профилей и локальные пути.",
              "The JSON file includes rules, profile settings and local paths."));
        HoverHint(import,T("Импорт настроек", "Import settings") + Environment.NewLine +
            T("Настройки заменятся после сохранения. Выбирайте только проверенные файлы.",
              "Imported settings replace your current settings only after you save. Use trusted files."));
        export.Margin = new Thickness(8,0,0,0);
        foreach (var b in new[] { export, import }) { DockPanel.SetDock(b, Dock.Right); bar.Children.Add(b); }
        var description = new TextBlock { Text=T("Перенос настроек", "Transfer settings") + "  ·  JSON",
            FontSize=14, VerticalAlignment=VerticalAlignment.Center, TextWrapping=TextWrapping.Wrap };
        bar.Children.Add(description);
        list.Children.Add(Card(bar));
        status.Foreground = text;
        list.Children.Add(status);
        InstallationControls(window,list,refreshDefaults);
    }

    internal Window ImportReview(Window owner, Preferences imported, List<Entry> candidates, List<Destination> local)
    {
        var window = Dialog(owner, T("Сопоставить профили", "Match profiles"), 620, 550);
        var root = new DockPanel { Margin = new Thickness(20,16,20,16) };
        DialogHead(window,root);
        var selected = new Dictionary<Entry,Destination>();
        root.Children.Add(DialogActions(window,T("Применить", "Apply"),delegate {
            imported.BindImported(candidates,selected);
            window.Tag = true;
            window.Close();
        }));
        var list = ItemsPanel(root);
        foreach (Entry previous in candidates)
        {
            string label = previous.ImportLabel + (previous.Hidden ? T("  ·  Скрыт", "  ·  Hidden") : "");
            var group = new StackPanel();
            var header = FieldLabel(label);
            header.TextWrapping = TextWrapping.Wrap;
            group.Children.Add(header);
            TextBlock caption;
            Button match = null;
            string skip = T("Пропустить профиль", "Skip profile");
            match = Selector("ImportTarget",skip,SiteIcon,delegate { match.ContextMenu.IsOpen = true; },out caption);
            match.ContextMenu = DropMenu(match);
            Action<Destination> bind = delegate(Destination item) {
                if (item == null) selected.Remove(previous);
                else selected[previous] = item;
                caption.Text = item == null ? skip : item.LocalLabel;
                HoverHint(match,caption.Text + Environment.NewLine +
                    T("Выберите профиль на этом ПК. Для пропущенных профилей браузер выбирается вручную.",
                      "Match a local profile. Skipped profiles will prompt for a browser."));
                AutomationProperties.SetName(match,label + " → " + caption.Text);
            };
            bind(null);
            Action populate = delegate {
                var menu = match.ContextMenu;
                menu.Items.Clear();
                if (match.ActualWidth > 0) menu.Width = match.ActualWidth;
                Destination current;
                selected.TryGetValue(previous,out current);
                menu.Items.Add(Option(skip,null,OnceIcon,current == null,delegate { bind(null); }));
                foreach (var item in local)
                {
                    var option = Option(item.Original,item.LocalLabel,SiteIcon,current == item,delegate { bind(item); },item.Browser);
                    option.IsEnabled = item == current || !selected.ContainsValue(item);
                    if (!option.IsEnabled) option.Opacity = .45;
                    menu.Items.Add(option);
                }
            };
            match.ContextMenu.Opened += delegate { populate(); };
            group.Children.Add(match);
            list.Children.Add(Card(group));
        }
        window.Content = root;
        return window;
    }
}
