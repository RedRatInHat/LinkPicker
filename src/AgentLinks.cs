using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Windows.ApplicationModel;

internal sealed class AgentBinding
{
    public string Id { get; set; }
    public string Token { get; set; }
    public bool Revoked { get; set; }
    public bool AddedGroup { get; set; }
    public bool AddedServers { get; set; }
    public bool CreatedFile { get; set; }
    public bool CreatedDirectory { get; set; }
    public bool Prefix { get; set; }
}

internal sealed class AgentState
{
    public bool Initialized { get; set; }
    public List<AgentBinding> Items { get; set; }
    public AgentState() { Items = new List<AgentBinding>(); }
}

internal sealed class AgentLinks
{
    internal static readonly Lazy<AgentLinks> Current = new Lazy<AgentLinks>(Local);
    internal readonly string Command, Ledger;
    internal readonly List<AgentClient> Clients;
    private static AgentLinks Local()
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string exe = LinkPicker.Packaged ? Path.Combine(local,@"Microsoft\WindowsApps\RRH.LinkPicker.exe") : Installation.Exe;
        return new AgentLinks(Installation.AppData,exe,AgentClient.Find(home,local,roaming));
    }

    internal static string Hash(string value)
    {
        using (var sha = SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value)),0,16).Replace("-","").ToLowerInvariant();
    }

    internal AgentLinks(string folder, string command, List<AgentClient> clients)
    {
        Clients = clients;
        Command = command;
        Ledger = Path.Combine(folder,"agents-"+Hash(command.ToUpperInvariant())+".json");
    }

    internal AgentState Load()
    {
        if (!File.Exists(Ledger)) return new AgentState();
        if (new FileInfo(Ledger).Length>65536) throw new InvalidDataException();
        var state = new System.Web.Script.Serialization.JavaScriptSerializer().Deserialize<AgentState>(File.ReadAllText(Ledger,AgentJson.Utf8));
        if (state == null || state.Items == null || state.Items.Any(x => x == null || !Clients.Any(c => c.Id == x.Id)
            || !ValidId(x.Token)) || state.Items.Select(x=>x.Id).Distinct().Count()!=state.Items.Count)
            throw new InvalidDataException();
        return state;
    }

    private static bool ValidId(string token)
    {
        Guid id;
        return Guid.TryParseExact(token, "N", out id);
    }

    internal bool Active(string id,string token)
    {
        try { return ValidId(token) && Load().Items.Any(x=>x.Id==id && x.Token==token && !x.Revoked); }
        catch (Exception) { return false; }
    }

    private void Save(AgentState state) { Preferences.WriteAtomic(Ledger,AgentJson.Write(state)); }

    private T Locked<T>(Func<AgentState,T> action)
    {
        using (var gate = new Mutex(false,@"Local\RedRatInHat.LinkPicker.Agents"))
        {
            try { if (!gate.WaitOne(3500)) throw new IOException(); }
            catch (AbandonedMutexException) { }
            try { return action(Load()); }
            finally { gate.ReleaseMutex(); }
        }
    }

    internal bool Managed(AgentClient client, AgentBinding binding)
    {
        if (binding == null) return false;
        bool bom;
        string original = client.Read(out bom);
        string cleaned = client.Edit(original,Command,binding,false);
        return cleaned != null && cleaned != original;
    }

    // Refresh on demand. No URLs, configuration contents or binding IDs
    // are returned, and checking status must never count as a first launch.
    internal string StatusJson()
    {
        var state=Load();
        var result=new List<object>();
        foreach (var client in Clients)
        {
            var binding=state.Items.Find(b=>b.Id==client.Id);
            if (!client.Installed && binding==null) continue;
            bool registered=false, unreadable=false;
            try { registered=binding!=null && !binding.Revoked && Managed(client,binding); }
            catch (Exception) { unreadable=true; }
            result.Add(new {id=client.Id,name=client.Title,installed=client.Installed,registered,
                connected=binding!=null && !binding.Revoked && AgentServer.Connected(binding.Token),
                cleanupPending=binding!=null && binding.Revoked,unreadable});
        }
        return AgentJson.Write(new {version=typeof(AgentLinks).Assembly.GetName().Version.ToString(),
            initialized=state.Initialized,clients=result.ToArray()});
    }

    internal static int PrintStatus()
    {
        try
        {
            using (var output=new StreamWriter(Console.OpenStandardOutput(),AgentJson.Utf8))
                output.WriteLine(Current.Value.StatusJson());
            return 0;
        }
        catch (Exception) { return 1; }
    }

    private bool Set(AgentState state, AgentClient client, bool enable)
    {
        var existing = state.Items.Find(x=>x.Id == client.Id);
        if (!enable && existing == null) return true;
        if (enable && existing != null && !existing.Revoked && Managed(client,existing)) return true;
        if (!enable)
        {
            // Stop the binding even if its client holds a config file lock.
            // Keep ownership for a retry until we have removed our entry.
            existing.Revoked=true;
            Save(state);
            AgentServer.Revoke(existing.Token);
        }
        bool bom;
        string input = client.Read(out bom);
        if (enable)
        {
            if (!client.Installed || !File.Exists(Command) || !Browsers.IsLocalPath(Command)) throw new IOException();
            var binding = new AgentBinding { Id=client.Id, Token=Guid.NewGuid().ToString("N"),
                CreatedFile=!File.Exists(client.FilePath), CreatedDirectory=!Directory.Exists(Path.GetDirectoryName(client.FilePath)) };
            string after = client.Edit(input,Command,binding,true);
            if (after == null) return false;
            if (existing != null) { state.Items.Remove(existing); AgentServer.Revoke(existing.Token); }
            state.Items.Add(binding);
            // Record ownership before writing so even an interrupted setup can be undone.
            Save(state);
            try { client.Apply(input,bom,after,false); }
            catch { state.Items.Remove(binding); Save(state); throw; }
        }
        else
        {
            string after;
            try { after=client.Edit(input,Command,existing,false); }
            catch (InvalidDataException) { after=null; }
            catch (ArgumentException) { after=null; }
            if (after != null) client.Apply(input,bom,after,existing.CreatedFile);
            state.Items.Remove(existing);
            Save(state);
            if (existing.CreatedDirectory && !File.Exists(client.FilePath))
            {
                string directory = Path.GetDirectoryName(client.FilePath);
                try { if (Directory.Exists(directory)) Directory.Delete(directory,false); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
        return true;
    }

    internal bool Toggle(AgentClient client,bool enable)
    {
        return Locked(state => { state.Initialized = true; return Set(state,client,enable); });
    }

    internal sealed class Change
    {
        internal readonly List<AgentBinding> Added = new List<AgentBinding>();
        internal readonly List<string> Skipped = new List<string>();
    }

    internal Change FirstRun()
    {
        return Locked(delegate(AgentState state) {
            if (state.Initialized) return null;
            state.Initialized = true;
            Save(state);
            var change = new Change();
            foreach (var client in Clients.Where(x => x.Installed))
            {
                try
                {
                    if (Set(state,client,true)) { change.Added.Add(state.Items.Single(x=>x.Id==client.Id)); continue; }
                }
                catch (Exception) { }
                change.Skipped.Add(client.Title);
            }
            return change;
        });
    }

    // One cleanup path for Undo, disconnect all, Windows uninstall and in-app removal.
    // Undo must not revoke bindings created later in a different window.
    internal bool Cleanup(Change undo = null, bool uninstall = true)
    {
        return Locked(delegate(AgentState state) {
            if (!uninstall && !state.Initialized)
            {
                state.Initialized=true;
                Save(state);
            }
            bool ok = true;
            foreach (var binding in state.Items.ToArray())
            {
                if (undo != null && !undo.Added.Any(x=>x.Token==binding.Token)) continue;
                try { Set(state,Clients.Single(c=>c.Id==binding.Id),false); }
                catch (Exception) { ok=false; }
            }
            if (ok && uninstall && undo == null && state.Items.Count == 0 && File.Exists(Ledger)) File.Delete(Ledger);
            return ok;
        });
    }

    private static PackageCatalog catalog;
    private static RemovalWatch removal;
    private static readonly object removing = new object();
    private static void ExternalRemoval()
    {
        lock (removing) Current.Value.Cleanup();
    }

    // A watcher can revoke the last running MCP process from a background
    // callback. Keep Main alive until that callback has finished its writes.
    internal static void FinishRemoval() { lock (removing) { } }
    internal sealed class RemovalWatch : IDisposable
    {
        private readonly FileSystemWatcher watcher;
        private readonly Timer timer;
        internal RemovalWatch(string path,Action cleanup)
        {
            watcher=new FileSystemWatcher(Path.GetDirectoryName(path),Path.GetFileName(path));
            timer=new Timer(delegate {
                // Replacement in Register.ps1 is an update. A temporarily missing
                // removable drive is not evidence that the file was deleted.
                try { if (Removed(path)) cleanup(); }
                catch (Exception) { }
            },null,Timeout.Infinite,Timeout.Infinite);
            watcher.NotifyFilter=NotifyFilters.FileName;
            watcher.Deleted+=Changed;
            watcher.Renamed+=Changed;
            try { watcher.EnableRaisingEvents=true; }
            catch { Dispose(); throw; }
        }
        private void Changed(object sender, FileSystemEventArgs args)
        {
            try { timer.Change(1500,Timeout.Infinite); }
            catch (ObjectDisposedException) { }
        }
        public void Dispose() { watcher.Dispose(); timer.Dispose(); }
    }

    internal static bool Removed(string path)
    {
        if (!Directory.Exists(Path.GetDirectoryName(path))) return false;
        try { File.GetAttributes(path); return false; }
        catch (FileNotFoundException) { return true; }
    }

    internal static void WatchRemoval()
    {
        if (catalog!=null || removal!=null) return;
        try
        {
            if (!LinkPicker.Packaged)
            {
                if (!Installation.Portable && !Installation.Installed) return;
                removal=new RemovalWatch(Installation.Exe,ExternalRemoval);
                return;
            }
            string package = Package.Current.Id.FullName;
            catalog = PackageCatalog.OpenForCurrentPackage();
            catalog.PackageUninstalling += delegate(PackageCatalog sender, PackageUninstallingEventArgs args) {
                try
                {
                    if (args.Package.Id.FullName == package && args.ErrorCode == null) ExternalRemoval();
                }
                catch (Exception) { }
            };
        }
        catch (Exception) { } // Windows can terminate a package before delivering the event.
    }
}
