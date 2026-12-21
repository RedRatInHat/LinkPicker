using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

// Only known per-user targets. Paths, command and transport never come from
// imported settings, URLs or MCP arguments.
internal sealed class AgentClient
{
    internal string Id, Title, FilePath, Group;
    internal bool Installed;
    internal bool Toml { get { return Group == "mcp_servers"; } }

    internal static List<AgentClient> Find(string home, string local, string roaming)
    {
        var result = new List<AgentClient>();
        var paths = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(';')
            .Select(x => x.Trim().Trim('"')).Where(Browsers.IsLocalPath).ToList();
        string programs = Path.Combine(local,"Programs");
        string system = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        Func<string,bool> cli = name => paths.Any(dir => File.Exists(Path.Combine(dir,name+".exe")) ||
            File.Exists(Path.Combine(dir,name+".cmd")));
        Func<string,bool> program = file => File.Exists(Path.Combine(programs,file)) || File.Exists(Path.Combine(system,file));
        Action<string,string,string,string,bool> add = (id,title,path,group,found) =>
            result.Add(new AgentClient { Id=id, Title=title, FilePath=path, Group=group, Installed=found });
        string codex = Path.Combine(home,".codex");
        string work = Path.Combine(home,".codex-work");
        bool code = program(@"Microsoft VS Code\Code.exe") || cli("code");
        bool hasCodex = cli("codex") || Directory.Exists(Path.Combine(local,@"Packages\OpenAI.Codex_2p2nqsd0c76g0"));
        add("codex","Codex",Path.Combine(codex,"config.toml"),"mcp_servers",hasCodex);
        add("codexwork","Codex Work",Path.Combine(work,"config.toml"),"mcp_servers",
            (code || hasCodex) && File.Exists(Path.Combine(work,"config.toml")) && File.Exists(Path.Combine(work,"Launch-VSCodeWork.ps1")));
        add("code","VS Code",Path.Combine(roaming,@"Code\User\mcp.json"),"servers",code);
        add("codework","VS Code · Codex Work",Path.Combine(roaming,@"Code-Codex-Work\User\mcp.json"),"servers",
            code && Directory.Exists(Path.Combine(roaming,@"Code-Codex-Work\User")) && File.Exists(Path.Combine(work,"Launch-VSCodeWork.ps1")));
        add("cursor","Cursor",Path.Combine(home,@".cursor\mcp.json"),"mcpServers",program(@"cursor\Cursor.exe") || cli("cursor"));
        add("claude","Claude Code",Path.Combine(home,".claude.json"),"mcpServers",
            cli("claude") || File.Exists(Path.Combine(home,@".local\bin\claude.exe")));
        string config = Path.Combine(home,@".config\opencode\opencode.json");
        bool opencode = program(@"ai.opencode.desktop\OpenCode.exe") || cli("opencode");
        add("opencode","OpenCode",config,"mcp",opencode && !File.Exists(config+"c"));
        add("opencodec","OpenCode",config+"c","mcp",opencode && File.Exists(config+"c"));
        return result;
    }

    private const string Key = "linkpicker";
    private static readonly Regex Header = new Regex(@"(?m)^[ \t]*\[[^\r\n]+");
    private static readonly Regex Reserved = new Regex(
        @"(?im)^[ \t]*\[?[ \t]*['""]?mcp_servers['""]?[ \t]*(=|\.[ \t]*['""]?linkpicker['""]?[ \t]*(?=[.=\]#\s]|$))");
    private const string Table = "[mcp_servers.linkpicker]";
    private string Entry(string executable, string binding)
    {
        var args = new[] { "--mcp", Id, binding };
        if (Toml) return Table + "\ncommand = " + AgentJson.Write(executable) + "\nargs = " + AgentJson.Write(args);
        if (Group == "mcp") return AgentJson.Write(new { type="local", command=new[]{executable}.Concat(args).ToArray() });
        return AgentJson.Write(new { type="stdio", command=executable, args=args });
    }

    // Work on snapshots. A readable but edited entry is now managed by its owner.
    internal string Edit(string input, string exe, AgentBinding binding, bool connect)
    {
        string entry = Entry(exe, binding.Token);
        if (Toml)
        {
            // Escaped table names are ambiguous. A literal project path such as
            // [projects.'C:\Users\...'] is common and is not a Unicode escape.
            if (input.Contains("\"\"\"") || input.Contains("'''") ||
                Regex.IsMatch(input,@"(?m)^[ \t]*\[[^\r\n]*""[^""\r\n]*?(?<!\\)\\(?:u[0-9a-fA-F]{4}|U[0-9a-fA-F]{8})"))
                throw new InvalidDataException();
            if (Regex.IsMatch(input,@"(?im)^[ \t]*['""]?linkpicker['""]?[ \t]*[.=]")) return null;
            var matches = Reserved.Matches(input);
            if (connect)
            {
                if (matches.Count > 0) return null;
                string nl = input.Contains("\r\n") ? "\r\n" : "\n";
                binding.Prefix = input.Length > 0 && !input.EndsWith("\n",StringComparison.Ordinal);
                return input + (binding.Prefix ? nl : "") + entry.Replace("\n",nl) + nl;
            }
            if (matches.Count == 0) return input;
            if (matches.Count != 1) return null;
            int first = matches[0].Index;
            var next = Header.Match(input, first+1);
            int last = next.Success ? next.Index : input.Length;
            string section = input.Substring(first,last-first);
            if (section.TrimEnd('\r','\n',' ','\t').Replace("\r\n","\n") != entry) return null;
            int end = first + section.TrimEnd('\r','\n',' ','\t').Length;
            if (end < last && input[end] == '\r') end++;
            if (end < last && input[end] == '\n') end++;
            if (binding.Prefix && end == input.Length && first > 0 && input[first-1] == '\n')
                first -= first > 1 && input[first-2] == '\r' ? 2 : 1;
            return input.Remove(first,end-first);
        }

        string source = input.Length == 0 ? "{}" : input;
        var root = AgentJson.Index(source);
        var group = root.Field(Group);
        if (group!=null && group.Fields==null) throw new InvalidDataException();
        // OpenCode 2 moved registrations to mcp.servers. Keep the existing
        // layout of legacy configurations and never duplicate a custom entry.
        bool nested = Group=="mcp" && (group==null || group.Field("servers")!=null ||
            !group.Fields.Values.Any(x=>x.Fields!=null && (x.Field("command")!=null ||
                x.Field("url")!=null || x.Field("type")!=null || x.Field("enabled")!=null)));
        var servers = nested && group!=null ? group.Field("servers") : null;
        if (nested && group!=null && group.Fields.Keys.Any(x=>String.Equals(x,Key,StringComparison.OrdinalIgnoreCase))) return null;
        var container = nested ? servers : group;
        var item = container == null ? null : container.Field(Key);
        if (container!=null && container.Fields.Keys.Any(x=>x!=Key && String.Equals(x,Key,StringComparison.OrdinalIgnoreCase))) return null;
        if (connect)
        {
            if (item != null) return null;
            binding.AddedGroup = group == null;
            binding.AddedServers = nested && servers == null;
            string field = "\"" + Key + "\":" + entry;
            if (binding.AddedServers) field = "\"servers\":{" + field + "}";
            if (group == null) field = "\"" + Group + "\":{" + field + "}";
            var parent = container ?? group ?? root;
            return source.Insert(parent.Start+1, field + (parent.Fields.Count > 0 ? "," : ""));
        }
        if (item == null) return input;
        string original = source.Substring(item.Start,item.End-item.Start);
        if (original != entry && !SameEntry(original,entry)) return null;
        if (binding.AddedGroup && container.Fields.Count == 1 && CanPrune(source,group))
            return Remove(source, root, group);
        if (nested && binding.AddedServers && CanPrune(source,servers)) return Remove(source,group,servers);
        return Remove(source, container, item);
    }

    private static bool CanPrune(string text, AgentJson.Span node)
    {
        if (node.Fields.Count != 1) return false;
        string part = text.Substring(node.Start,node.End-node.Start);
        return !part.Contains("/*") && !part.Contains("//");
    }

    private static bool SameEntry(string actual, string expected)
    {
        // Clients may reorder fields and reformat whitespace on exit.
        try
        {
            var a = AgentJson.Read(actual);
            var b = AgentJson.Read(expected);
            return a.Count == b.Count && b.All(p => a.ContainsKey(p.Key) &&
                AgentJson.Write(p.Value) == AgentJson.Write(a[p.Key]));
        }
        catch (Exception) { return false; }
    }

    private static string Remove(string text, AgentJson.Span parent, AgentJson.Span item)
    {
        if (item.Comma >= 0) text = text.Remove(item.Comma,1);
        text = text.Remove(item.Key,item.End-item.Key);
        if (item.Comma < 0 && parent.Fields.Count > 1)
        {
            int comma = parent.Fields.Values.Where(x => x.End < item.Key).Max(x => x.Comma);
            text = text.Remove(comma,1);
        }
        AgentJson.Index(text);
        return text;
    }

    private void ValidatePath()
    {
        if (!Browsers.IsLocalPath(FilePath)) throw new IOException();
        for (string part = FilePath; !String.IsNullOrEmpty(part); part = Path.GetDirectoryName(part))
        {
            try
            {
                if ((File.GetAttributes(part) & FileAttributes.ReparsePoint) != 0) throw new IOException();
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }

    internal string Read(out bool bom)
    {
        ValidatePath();
        bom = false;
        if (!File.Exists(FilePath)) return "";
        if (new FileInfo(FilePath).Length > AgentJson.Limit * 8) throw new IOException();
        byte[] raw = File.ReadAllBytes(FilePath);
        bom = raw.Length >= 3 && raw[0]==239 && raw[1]==187 && raw[2]==191;
        return AgentJson.Utf8.GetString(raw,bom ? 3 : 0, raw.Length - (bom ? 3 : 0));
    }

    internal void Apply(string before, bool bom, string after, bool removeEmpty)
    {
        if (after == null || before == after) return;
        bool currentBom;
        if (Read(out currentBom) != before || currentBom != bom) throw new IOException();
        if (removeEmpty && (after == "" || after == "{}")) { File.Delete(FilePath); return; }
        Preferences.WriteAtomic(FilePath,(bom ? "\uFEFF" : "") + after);
    }
}
