using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Path = System.IO.Path;

internal static class Installation
{
    internal const string PortableName = "LinkPicker Portable";
    internal const string PortableCap = @"Software\LinkPicker.Portable\Capabilities";
    internal const string PortableProg = "LinkPicker.Portable.WebLink";
    internal const string PortableHtml = "LinkPicker.Portable.HTML";
    private const string Registered = @"Software\RegisteredApplications";
    internal static readonly string Exe = Assembly.GetExecutingAssembly().Location;
    internal static readonly bool Portable = String.Equals(Path.GetFileName(Exe),"LinkPicker.Portable.exe",StringComparison.OrdinalIgnoreCase);
    internal static readonly string AppData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LinkPicker");
    internal static readonly string InstalledPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Programs","LinkPicker","LinkPicker.exe");
    internal static string Prog { get { return Portable ? PortableProg : "LinkPicker.WebLink"; } }
    internal static string HtmlProg { get { return Portable ? PortableHtml : "LinkPicker.HTML"; } }
    internal static bool Installed { get { return String.Equals(Exe,InstalledPath,StringComparison.OrdinalIgnoreCase); } }
    internal static bool DefaultHandler { get { return (LinkPicker.EffectiveDefaults() & LinkDefaults.All)!=0; } }

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int action, uint flags, IntPtr a, IntPtr b);

    internal static bool RegisteredHere(RegistryKey root, string exe)
    {
        return OwnsClass(root, PortableProg, exe);
    }

    private static bool OwnsClass(RegistryKey root, string prog, string exe)
    {
        using (var key = root.OpenSubKey(@"Software\Classes\" + prog + @"\shell\open\command"))
            return key != null && String.Equals(key.GetValue("") as string, "\"" + exe + "\" \"%1\"",StringComparison.OrdinalIgnoreCase);
    }

    private static void Value(RegistryKey root,string path,string name,string text)
    {
        using (var key = root.CreateSubKey(path)) key.SetValue(name,text,RegistryValueKind.String);
    }

    // An in-place portable update has no installer. Extend the registration
    // only if this exact executable already owns the web handler.
    internal static bool UpgradePortable(RegistryKey root, string exe)
    {
        if (!RegisteredHere(root,exe)) return false;
        using (var registered = root.OpenSubKey(Registered))
        using (var types = root.OpenSubKey(PortableCap+@"\FileAssociations"))
        {
            if (registered==null || !Object.Equals(registered.GetValue(PortableName),PortableCap) || types!=null) return false;
        }
        RegisterPortable(root,exe,true);
        return true;
    }

    internal static bool UpdatePortableRegistration()
    {
        if (!Portable || !UpgradePortable(Registry.CurrentUser,Exe)) return false;
        SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
        return true;
    }

    internal static void RegisterPortable(RegistryKey root, string exe, bool add)
    {
        string cls = @"Software\Classes\" + PortableProg;
        string html = @"Software\Classes\" + PortableHtml;
        var extensions = new[]{".html",".htm"};
        bool own = RegisteredHere(root,exe);
        using (var current = root.OpenSubKey(cls))
        using (var capabilities = root.OpenSubKey(PortableCap))
        using (var registered = root.OpenSubKey(Registered))
        {
            object target = registered == null ? null : registered.GetValue(PortableName);
            if ((target != null && !Object.Equals(target,PortableCap)) ||
                (!own && (current != null || capabilities != null || target != null))) throw new InvalidOperationException();
        }
        if (add)
        {
            using (var existing = root.OpenSubKey(html))
                if (existing != null && !OwnsClass(root,PortableHtml,exe)) throw new InvalidOperationException();
            string icon = "\"" + exe + "\",0";
            Value(root,cls,"",PortableName);
            Value(root,cls,"URL Protocol","");
            Value(root,html,"","HTML");
            foreach (var handler in new[]{cls,html})
            {
                Value(root,handler + @"\shell\open\command","","\"" + exe + "\" \"%1\"");
                Value(root,handler + @"\DefaultIcon","",icon);
            }
            foreach (var key in new[]{cls + @"\Application",html + @"\Application",PortableCap})
            {
                Value(root,key,"ApplicationName",PortableName);
                Value(root,key,"ApplicationIcon",icon);
                Value(root,key,"ApplicationDescription",Strings.T("Выбор браузера для ссылок","Choose where links open"));
            }
            Value(root,PortableCap + @"\URLAssociations","http",PortableProg);
            Value(root,PortableCap + @"\URLAssociations","https",PortableProg);
            foreach (string ext in extensions)
            {
                Value(root,PortableCap + @"\FileAssociations",ext,PortableHtml);
                Value(root,@"Software\Classes\" + ext + @"\OpenWithProgids",PortableHtml,"");
            }
            Value(root,Registered,PortableName,PortableCap);
        }
        else if (own)
        {
            using (var key = root.OpenSubKey(Registered,true))
                if (key != null) key.DeleteValue(PortableName,false);
            root.DeleteSubKeyTree(cls,false);
            if (OwnsClass(root,PortableHtml,exe))
            {
                foreach (string ext in extensions)
                    using (var key = root.OpenSubKey(@"Software\Classes\" + ext + @"\OpenWithProgids",true))
                        if (key != null) key.DeleteValue(PortableHtml,false);
                root.DeleteSubKeyTree(html,false);
            }
            root.DeleteSubKeyTree(PortableCap,false);
            using (var parent = root.OpenSubKey(@"Software\LinkPicker.Portable"))
                if (parent == null || parent.ValueCount != 0 || parent.SubKeyCount != 0) return;
            root.DeleteSubKey(@"Software\LinkPicker.Portable",false);
        }
    }

    internal static void Toggle(bool register)
    {
        if (!Portable || (!register && DefaultHandler)) throw new InvalidOperationException();
        RegisterPortable(Registry.CurrentUser,Exe,register);
        SHChangeNotify(0x08000000,0,IntPtr.Zero,IntPtr.Zero);
    }

    internal static bool OtherWindows(bool visibleOnly=false)
    {
        using (var me = Process.GetCurrentProcess())
            foreach (var process in Process.GetProcessesByName(me.ProcessName))
                using (process)
                try
                {
                    if (process.Id!=me.Id && process.SessionId==me.SessionId && (!visibleOnly || process.MainWindowHandle!=IntPtr.Zero) &&
                        String.Equals(process.MainModule.FileName,Exe,StringComparison.OrdinalIgnoreCase)) return true;
                }
                catch (InvalidOperationException) { }
                catch (System.ComponentModel.Win32Exception) { }
        return false;
    }

    internal static void StartRemoval()
    {
        if ((!Portable && !Installed) || OtherWindows()) throw new InvalidOperationException();
        var ps = Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");
        var info = new ProcessStartInfo(ps,"-NoLogo -NoProfile -NonInteractive -Command -") {
            UseShellExecute = false, RedirectStandardInput = true, RedirectStandardOutput = true, WorkingDirectory = Environment.SystemDirectory,
            CreateNoWindow = true
        };
        // The helper has no command-line uninstall mode and derives its target
        // from the live parent process. No registry paths or scripts from settings.
        info.EnvironmentVariables.Remove("PSModulePath");
        info.EnvironmentVariables["LP_REMOVE_PID"] = Process.GetCurrentProcess().Id.ToString();
        info.EnvironmentVariables["LP_REMOVE_ERROR"] = Strings.T("Не удалось начать удаление. Проверьте папку приложения.","Uninstall could not start. Check the app folder.");
        foreach (var name in new[]{"LICENSE","NOTICE","PRIVACY.md"})
            using (var doc = Assembly.GetExecutingAssembly().GetManifestResourceStream("Docs." + name))
            using (var sha = SHA256.Create())
                info.EnvironmentVariables["LP_" + Path.GetFileNameWithoutExtension(name)] = BitConverter.ToString(sha.ComputeHash(doc)).Replace("-","");
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(Exe))
            info.EnvironmentVariables["LP_REMOVE_HASH"] = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
        using (var script = new StreamReader(Assembly.GetExecutingAssembly().GetManifestResourceStream("Remove-LinkPicker.ps1")))
        using (var child = Process.Start(info))
        {
            child.StandardInput.WriteLine(script.ReadToEnd().TrimEnd());
            child.StandardInput.WriteLine();
            child.StandardInput.Close();
            var ready = child.StandardOutput.ReadLineAsync();
            if (!ready.Wait(8000) || ready.Result != "READY") throw new IOException();
        }
    }
}

internal sealed partial class LinkPicker
{
    internal static bool Packaged
    {
        get { uint length = 0; return GetCurrentApplicationUserModelId(ref length,null) == 122 && length > 1; }
    }

    private static string RemoveLabel { get { return T("Удалить приложение","Uninstall app"); } }
    private static string ChooseDefault { get { return T("Сначала выберите другое приложение для ссылок и HTML-файлов.","Choose another default for links and HTML files first."); } }

    private void InstallationControls(Window window, StackPanel list, Action refreshDefaults)
    {
        if (Installation.Portable && !Packaged)
        {
            Button toggle = null;
            Action refresh = delegate {
                string label = Installation.RegisteredHere(Registry.CurrentUser,Installation.Exe) ?
                    T("Убрать регистрацию","Remove registration") : T("Зарегистрировать в Windows","Register with Windows");
                ((TextBlock)toggle.Content).Text = label;
                System.Windows.Automation.AutomationProperties.SetName(toggle,label);
            };
            toggle = SmallButton("RegisterPortable","",delegate {
                try
                {
                    bool register = !Installation.RegisteredHere(Registry.CurrentUser,Installation.Exe);
                    if (!register && Installation.DefaultHandler) { MessageBox.Show(window,ChooseDefault,AppTitle); return; }
                    Installation.Toggle(register);
                    refresh();
                    refreshDefaults();
                    if (register && NeedsDefaults(CheckDefaults())) OpenDefaults(window);
                }
                catch (Exception) { MessageBox.Show(window,T("Не удалось изменить регистрацию. Проверьте, не зарегистрирована ли другая копия.","Registration failed. Check whether another copy is registered."),AppTitle); }
            });
            refresh();
            HoverHint(toggle, "HTTP, HTTPS, .html, .htm");
            list.Children.Add(toggle);
        }
        if (!Packaged && !Installation.Installed && !Installation.Portable) return;
        var remove = SmallButton("Uninstall",RemoveLabel, delegate { ConfirmRemoval(window).ShowDialog(); });
        if (Packaged) HoverHint(remove,T("Откроется список установленных приложений Windows. Найдите LinkPicker и выберите «Удалить».","Windows will open Installed apps. Find LinkPicker and choose Uninstall."));
        else HoverHint(remove,Installation.Exe);
        remove.Margin = new Thickness(0,12,0,0);
        remove.Height = 36;
        remove.HorizontalAlignment = HorizontalAlignment.Left;
        remove.Foreground = accent;
        list.Children.Add(remove);
    }

    internal Action BeginRemoval = Installation.StartRemoval;

    internal Window ConfirmRemoval(Window owner)
    {
        var dialog = Dialog(owner,T("Удалить LinkPicker?","Uninstall LinkPicker?"),520,350);
        if (!owner.IsVisible)
        {
            // When launched from Windows' Installed apps this is the only window.
            dialog.ShowInTaskbar = true;
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }
        dialog.Tag=RemovalDialog;
        var root = new DockPanel { Margin = new Thickness(20,16,20,16) };
        DialogHead(dialog,root);
        var status = Note("");
        status.Name = "RemovalStatus";
        status.Foreground = accent;
        var body = new StackPanel();
        body.Children.Add(Note(Packaged ?
            T("Удаление продолжится в параметрах Windows.", "Uninstall continues in Windows Settings.") :
            T("Эта копия LinkPicker, настройки и правила будут удалены.", "This copy of LinkPicker, its settings and rules will be deleted.")));
        if (!Packaged) body.Children.Add(Note(Installation.Exe));
        body.Children.Add(Note(T("Подключения к агентам будут отключены. Записи, изменённые вручную, сохранятся.",
            "Agents will be disconnected. Manually edited entries will be kept.")));
        if ((CheckDefaults() & LinkDefaults.All) != 0)
        {
            var note = Note(T("При следующем открытии ссылки или HTML-файла Windows может предложить выбрать браузер.",
                "Windows may ask you to choose a browser the next time you open a link or HTML file."));
            note.Name = "DefaultRemovalNote";
            body.Children.Add(note);
        }
        root.Children.Add(DialogActions(dialog,RemoveLabel,delegate {
            try
            {
                if (!Packaged && Installation.OtherWindows(true)) { status.Text = T("Закройте остальные окна LinkPicker и повторите попытку.","Close other LinkPicker windows and try again."); return; }
                // Windows Settings can be dismissed. Keep the opt-out on cancellation.
                if (!Links.Cleanup(null,!Packaged)) { status.Text=AgentError; return; }
                if (Packaged) { Process.Start(new ProcessStartInfo("ms-settings:appsfeatures") { UseShellExecute = true }); dialog.Close(); return; }
                if (!System.Threading.SpinWait.SpinUntil(()=>!Installation.OtherWindows(),1200)) { status.Text = T("Закройте остальные окна LinkPicker и повторите попытку.","Close other LinkPicker windows and try again."); return; }
                BeginRemoval();
                dialog.Close();
                if (owner.IsVisible) owner.Close();
                if (owner!=this && IsVisible) Close();
            }
            catch (Exception) { status.Text = T("Не удалось начать удаление. Проверьте папку приложения.","Uninstall could not start. Check the app folder."); }
        }));
        DockPanel.SetDock(status,Dock.Bottom);
        root.Children.Add(status);
        root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        dialog.Content = root;
        return dialog;
    }
}
