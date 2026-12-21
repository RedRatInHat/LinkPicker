using System;
using System.Diagnostics;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using Map = System.Collections.Generic.Dictionary<string,object>;

internal static partial class Checks
{
    static Map Result(object obj) { return AgentJson.Read(AgentJson.Write(obj)); }
    static void AgentChecks(string temp,string output,Browser chrome,Browser plain)
    {
        string dir=Path.Combine(temp,"agent cases");
        Directory.CreateDirectory(dir);
        string relocated=Path.Combine(dir,"LinkPicker.Portable.exe");
        Check(AgentLinks.Removed(relocated) && !AgentLinks.Removed(Installation.Exe) &&
            !AgentLinks.Removed(Path.Combine(dir,"unmounted","LinkPicker.exe")),"distinguish absent executable, replacement and detached storage");
        var clients=new List<AgentClient>();
        string[] groups={"mcp_servers","mcp_servers","servers","mcpServers","mcpServers","mcp","mcp","servers"};
        string[] labels={"Codex","Codex Work","VS Code","Cursor","Claude Code","OpenCode","Other","Malformed"};
        string[] original={
            "model = \"fixture\"\r\n[mcp_servers.existing]\r\ncommand = 'some app'",
            "# comment\n[projects.'C:\\Users\\Dev\\Folder']\ntrust_level='trusted'\n",
            "{\n  // preserve comments\n  \"servers\": {\"other\": {\"command\":\"abc\"},},\n  \"inputs\": []\n}\n",
            "{\"mcpServers\":{},\"value\":42}",
            "{\"nested\":{\"flag\":true,\"key\":\"escaped\\\"value\"}}",
            "{\"mcp\":{\"sample\":{\"command\":[\"user\"],\"enabled\":false}},\"test\":[1,null,3.2e+9]}",
            "{\"mcp\":{\"linkpicker\":{\"command\":[\"another app\"]}}}","{ invalid"
        };
        for (int i=0;i<groups.Length;i++)
        {
            string file=Path.Combine(dir,"case"+i);
            File.WriteAllText(file,original[i],new UTF8Encoding(i==2));
            clients.Add(new AgentClient{Id="test"+i,Title=labels[i],FilePath=file,Group=groups[i],Installed=true});
        }
        var absent=new AgentClient { Id="missing", Title="VS Code · Codex Work", Group="servers",
            FilePath=Path.Combine(dir,@"new\mcp.json"),Installed=true };
        clients.Insert(3,absent);
        var links=new AgentLinks(dir,Installation.Exe,clients);
        var list=new List<Browser>{chrome,plain};
        string path=Path.Combine(dir,"settings.json");
        var setup=new LinkPicker(null,null,list,true,path){Connections=links};
        Check(!AgentJson.Read(links.StatusJson()).Get<bool>("initialized"),"status before first run");
        Check(!File.Exists(links.Ledger),"setup constructor never writes integrations");
        bool firstDisplay;
        var firstWindow=setup.StandaloneSettings(true,out firstDisplay);
        Check(firstDisplay && firstWindow.ShowInTaskbar && setup.Content==null &&
            LogicalTreeHelper.FindLogicalNode(firstWindow,"UndoAgents")!=null &&
            LogicalTreeHelper.FindLogicalNode(firstWindow,"WindowsSettings")==null,"one settings window with agent undo, no extra setup page");
        var state=links.Load();
        Check(state.Initialized && state.Items.Count==7,"only compatible detected clients connected");
        string registered=links.StatusJson();
        Check(!registered.Contains(dir) && !state.Items.Any(x=>registered.Contains(x.Token)) &&
            AgentJson.Read(registered).Get<object[]>("clients").Cast<Map>().Count(x=>x.Get<bool>("registered"))==7,
            "status reports only owned registrations without paths or binding IDs");
        Check(links.FirstRun()==null,"first launch is idempotent");
        foreach (var b in state.Items)
        {
            var c=clients.Single(x=>x.Id==b.Id);
            Check(links.Managed(c,b) && links.Active(c.Id,b.Token),"tracked entry "+c.Title);
            string raw=File.ReadAllText(c.FilePath);
            Check(raw.Contains("--mcp") && raw.Contains(b.Token),"managed launch marker "+c.Title);
        }
        Check(links.Clients.Where(x=>x.Group=="mcp_servers").All(c=>File.ReadAllText(c.FilePath).Contains("[mcp_servers.linkpicker]")),"TOML registrations");
        Check(File.ReadAllText(clients[2].FilePath).Contains("// preserve comments"),"JSONC comments preserved");
        Check(File.ReadAllBytes(clients[2].FilePath)[0]==239,"retains BOM");
        RenderDialog(firstWindow,Path.Combine(output,"agents-notice.png"));
        CheckHint(firstWindow,"UndoAgents","Codex");
        CheckHint(firstWindow,"Connect_test0",clients[0].FilePath);
        CheckHint(firstWindow,"DisconnectAgents");
        var win=firstWindow;
        Check(Find<TextBlock>(win,"AgentState_test0").Text==Strings.T("Зарегистрировано","Registered"),
            "configured is distinct from a negotiated session");
        Check(Find<CheckBox>(win,"Connect_test0").IsChecked==true &&
            !Find<CheckBox>(win,"Connect_test6").IsEnabled,"agents tab shows managed and protected state");
        Click(win,"GeneralTab");
        Find<CheckBox>(win,"NearCursor").IsChecked=true;
        Click(win,"AgentsTab");
        Click(win,"UndoAgents");
        CheckHint(win,"AgentsTab","MCP");
        Check(!VisibleContent(win).OfType<TextBlock>().Any(x=>x.Text.Contains("MCP") || x.Text.Contains("перезапуск")),
            "no persistent agent instructions once the notice is dismissed");
        RenderDialog(win,Path.Combine(output,"agents.png"));
        Click(win,"GeneralTab");
        Check(Find<CheckBox>(win,"NearCursor").IsChecked==true,"undo leaves unsaved preferences alone");
        win.Close();
        Check(links.Load().Items.Count==0 && !File.Exists(absent.FilePath) &&
            !Directory.Exists(Path.GetDirectoryName(absent.FilePath)),"undo removes only new entries and empty folders");
        Check(links.FirstRun()==null,"undo survives restarts");
        for (int i=0;i<original.Length;i++)
            Check(File.ReadAllText(Path.Combine(dir,"case"+i))==original[i],"exact round trip "+labels[i]);
        var first=clients[0];
        Check(links.Toggle(first,true),"individual reconnect");
        var item=links.Load().Items.Single();
        const string ping="{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"ping\"}";
        foreach (bool bom in new[]{false,true})
        {
            byte[] input=new UTF8Encoding(bom).GetPreamble().Concat(AgentJson.Utf8.GetBytes(ping+"\n\uFEFF"+ping+"\n")).ToArray();
            using (var reader=AgentServer.OpenInput(new MemoryStream(input)))
            {
                Check(reader.ReadLine()==ping && reader.ReadLine()=="\uFEFF"+ping,
                    "only the initial UTF-8 preamble is optional, BOM="+bom);
            }
        }
        var clientStart=new ProcessStartInfo(Installation.Exe,"--mcp "+item.Id+" "+item.Token) {
            WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true };
        using (var revoke=new EventWaitHandle(false,EventResetMode.ManualReset,AgentServer.EventName(item.Token)))
        using (var child=Process.Start(clientStart))
        {
            try
            {
                child.StandardInput.WriteLine(ping);
                var pong=child.StandardOutput.ReadLineAsync();
                Check(pong.Wait(3500) && pong.Result.Contains("result"),"live server ping");
                Check(!AgentServer.Connected(item.Token),"ping alone is not a negotiated client");
                child.StandardInput.WriteLine("{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-11-25\"}}");
                var hello=child.StandardOutput.ReadLineAsync();
                Check(hello.Wait(3500) && hello.Result.Contains("serverInfo") && AgentServer.Connected(item.Token),
                    "managed session marker follows handshake");
                Check(AgentJson.Read(links.StatusJson()).Get<object[]>("clients").Cast<Map>().Single(x=>x.Get<bool>("connected"))
                    .Get<string>("id")=="test0","diagnostics reports correct active client");
                var live=setup.SettingsWindow(new Preferences(),list,3);
                Check(Find<TextBlock>(live,"AgentState_test0").Text==Strings.T("Подключено","Connected"),
                    "active session is visible in settings");
                live.Close();
                Check(links.Toggle(first,false) && revoke.WaitOne(200) && !links.Active(first.Id,item.Token),"disconnect revokes running process");
                Check(child.WaitForExit(3000) && child.ExitCode==0,"revocation closes an idle server even with stdin open");
                Check(!AgentServer.Connected(item.Token),"session disappears after revocation");
            }
            finally
            {
                // Release the child working directory even if a handshake check fails.
                if (!child.HasExited)
                {
                    revoke.Set();
                    child.StandardInput.Close();
                    if (!child.WaitForExit(3000)) { child.Kill(); child.WaitForExit(); }
                }
            }
        }
        using (var stale=Process.Start(clientStart))
            Check(stale.WaitForExit(3000) && stale.ExitCode==3,"revoked command cannot reconnect");
        var fresh=new AgentLinks(Path.Combine(dir,"opt-out"),Installation.Exe,new List<AgentClient>{first});
        Check(fresh.Cleanup(null,false) && fresh.FirstRun()==null,"explicit disconnect opts out before first launch");
        Check(links.Toggle(first,true),"reconnect new entry");
        var previous=new AgentLinks.Change();
        previous.Added.Add(item);
        Check(links.Cleanup(previous,false) && links.Load().Items.Count==1,"old undo does not remove a later connection");
        File.AppendAllText(first.FilePath,"env = { USER_CHOICE = 'one' }\n");
        string keep=File.ReadAllText(first.FilePath);
        var cjson=clients[2];
        links.Toggle(cjson,true);
        string changed=File.ReadAllText(cjson.FilePath).Replace("\"type\":\"stdio\"","\"type\":\"stdio\",\"extra\":true");
        File.WriteAllText(cjson.FilePath,changed);
        Check(links.Cleanup() && File.ReadAllText(first.FilePath)==keep && File.ReadAllText(cjson.FilePath)==changed &&
            !File.Exists(links.Ledger),"shared uninstall preserves user-modified TOML and JSON");
        Check(links.Cleanup(),"repeated removal is safe");
        var damaged=clients[4];
        links.Toggle(damaged,true);
        File.WriteAllText(damaged.FilePath,"{edited: ");
        Check(links.Cleanup() && File.ReadAllText(damaged.FilePath)=="{edited: " && !File.Exists(links.Ledger),
            "revoke without overwriting externally damaged configuration");
        var locked=clients[1];
        Check(links.Toggle(locked,true),"connect before lock");
        var key=links.Load().Items.Single().Token;
        using (File.Open(locked.FilePath,FileMode.Open,FileAccess.Read,FileShare.None))
            Check(!links.Cleanup() && links.Load().Items.Single().Revoked && !links.Active(locked.Id,key),
                "revoke immediately even if config cannot be changed");
        Check(links.Cleanup() && File.ReadAllText(locked.FilePath)==original[1],"cleanup retries after lock released");
        File.Copy(Installation.Exe,relocated);
        var portable=new AgentLinks(dir,relocated,new List<AgentClient>{locked});
        Check(portable.Toggle(locked,true),"connect portable fixture");
        using (var removed=new ManualResetEvent(false))
        using (var watch=new AgentLinks.RemovalWatch(relocated,()=>{ if (portable.Cleanup()) removed.Set(); }))
        {
            File.Move(relocated,relocated+".old");
            File.Copy(Installation.Exe,relocated);
            Check(!removed.WaitOne(1950) && portable.Load().Items.Count==1,"replace is an update");
            File.Move(relocated,relocated+".renamed");
            Check(removed.WaitOne(5300) && !File.Exists(portable.Ledger) && File.ReadAllText(locked.FilePath)==original[1],
                "external executable rename invokes shared cleanup");
            removed.Reset();
            File.Move(relocated+".renamed",relocated);
            Check(portable.Toggle(locked,true),"reconnect after rename");
            File.Delete(relocated);
            Check(removed.WaitOne(5300) && File.ReadAllText(locked.FilePath)==original[1],"external removal cleans up");
        }
        var t=new AgentBinding{Token=Guid.NewGuid().ToString("N")};
        var oc=clients.First(c=>c.Title=="OpenCode");
        foreach (string v2 in new[]{"{}", "{\"mcp\":{}}", "{\"mcp\":{\"timeout\":1000}}",
            "{\"mcp\":{\"servers\":{\"other\":{\"type\":\"remote\",\"url\":\"https://example.org\"}}}}" })
        {
            string added=oc.Edit(v2,Installation.Exe,t,true);
            var node=AgentJson.Index(added).Field("mcp").Field("servers").Field("linkpicker");
            Check(node!=null && node.Field("enabled")==null && oc.Edit(added,Installation.Exe,t,false)==v2,
                "OpenCode 2 nested servers round trip");
            Check(oc.Edit(added,Installation.Exe,t,true)==null,"never duplicate nested server");
        }
        string old=oc.Edit(original[5],Installation.Exe,t,true);
        Check(AgentJson.Index(old).Field("mcp").Field("linkpicker")!=null &&
            oc.Edit(old,Installation.Exe,t,false)==original[5],"keep legacy OpenCode layout");
        string extra=oc.Edit("{}",Installation.Exe,t,true).Replace("\"servers\":{","\"servers\":{\"second\":{},");
        Check(oc.Edit(extra,Installation.Exe,t,false)=="{\"mcp\":{\"servers\":{\"second\":{}}}}","retain later servers");
        foreach (string conflict in new[]{"[mcp_servers.\"linkpicker\"]\n", "mcp_servers = {}\n","[mcp_servers.linkpicker.env]\nfoo=3\n"})
            Check(first.Edit(conflict,Installation.Exe,t,true)==null,"never duplicate a TOML registration");
        setup.Close();

        var tools=new AgentTools(path,"codex",scheme=>list);
        bool enabled=true;
        var server=new AgentServer(tools,()=>enabled);
        Func<string,Map,Map> call=(name,a)=>Result(tools.Call("linkpicker_"+name,a));
        var empty=new Map();
        var profile=(Map)call("profiles",empty).Get<object[]>("profiles")[0];
        string id=profile.Get<string>("id");
        Check(id.Length==32 && !AgentJson.Write(profile).Contains(temp),"opaque IDs without paths");
        Check(call("open",AgentJson.Object("url",link)).Get<bool>("choiceRequired"),"headless open never blocks for a picker");
        Check(call("settings",AgentJson.Object("nearCursor",true,"language","ru")).Get<bool>("nearCursor"),"save general settings");
        Check(call("profile",AgentJson.Object("profile",id,"alias","Работа","position",2)).Get<string>("name")=="Работа","profile alias and order");
        var put=call("rule",AgentJson.Object("action","create","address","example.org","source","Codex.exe","profile",id,"private",true));
        Check(!call("test",AgentJson.Object("url",link)).Get<bool>("choiceRequired"),"preview automatic app rule");
        Check(call("test",AgentJson.Object("url",link,"source","")).Get<bool>("choiceRequired"),"unknown is manual even via MCP");
        Captured(temp,delegate {Check(call("open",AgentJson.Object("url",link)).Get<bool>("opened"),"direct private dispatch");},
            "--incognito","--profile-directory=Profile 1","--",link);
        var export=call("transfer",AgentJson.Object("action","export")).Get<string>("json");
        Check(!export.Contains("chrome.exe") && !export.Contains("--mcp"),"agent export uses portable IDs");
        var preview=call("transfer",AgentJson.Object("action","preview","json",export));
        Check(preview.Get<int>("rules")==1 && preview.Get<object[]>("profiles").Cast<Map>().Any(x=>x.Get<string>("id")==id),"preview bindings");
        var copyPath=Path.Combine(dir,"transfer.json");
        var other=new AgentTools(copyPath,"codex",scheme=>list);
        var apply=AgentJson.Object("action","apply","json",export,"mapping",new Map());
        Check(Result(other.Call("linkpicker_transfer",apply)).Get<int>("pending")==1 && Preferences.Load(copyPath).Routes.Single().PendingProfile!=null,"unmapped profile stays pending");
        apply["mapping"]=AgentJson.Object(id,id);
        Check(Result(other.Call("linkpicker_transfer",apply)).Get<int>("mapped")==1 && Preferences.Load(copyPath).Routes.Single().Target==chrome.FileName+"|Profile 1","explicit import mapping");
        var ask=call("rule",AgentJson.Object("action","replace","id",put["id"],"address","example.org","ask",true));
        Check(call("test",AgentJson.Object("url",link)).Get<bool>("choiceRequired"),"always ask via MCP");
        call("rule",AgentJson.Object("action","delete","id",ask["id"]));
        Check(call("rules",empty).Get<object[]>("rules").Length==0,"remove by rule ID");
        call("profile",AgentJson.Object("profile",id,"hidden",true));
        foreach (var bad in new[]{AgentJson.Object("url",link,"profile",id),AgentJson.Object("url","file:///local"),
            AgentJson.Object("url","https://user@example.com"),AgentJson.Object("url",link,"profile",chrome.FileName),
            AgentJson.Object("url",link,"command","anything")})
        {
            bool refused=false;
            try { call("open",bad); } catch (ArgumentException) { refused=true; }
            Check(refused,"reject hidden profiles, local resources and arbitrary commands");
        }
        call("profile",AgentJson.Object("profile",id,"hidden",false));
        var picker=new LinkPicker(link,new Uri(link),list,true,path,"codex",null);
        Action next=null;
        string copied=null;
        picker.CopyText=x=>copied=x;
        picker.WindowAction(AgentJson.Object("action","copy"),x=>next=x);
        Check(copied==link,"window copy uses original URL");
        picker.WindowAction(AgentJson.Object("action","select","control","Scope","index",1),x=>next=x);
        Captured(temp,delegate {
            var result=Result(picker.WindowAction(AgentJson.Object("action","choose","profile",id,"private",true),x=>next=x));
            Check(result.Get<bool>("opened") && result.Get<bool>("saved"),"choose a profile and remember the scope in an open window");
        },"--incognito","--profile-directory=Profile 1","--",link);
        Check(next!=null && Preferences.Load(path).Routes.Single().Source=="codex","close after confirming dispatch");
        next();

        Func<string,Map,Map> rpc=(method,prm)=>Result(server.Handle(AgentJson.Write(new {jsonrpc="2.0",id="a",method,@params=prm})));
        Check(rpc("tools/list",empty).ContainsKey("error"),"handshake required");
        Check(rpc("server/discover",empty).ContainsKey("result"),"MCP discovery");
        var meta=AgentJson.Object("_meta",AgentJson.Object("io.modelcontextprotocol/protocolVersion","2026-07-28"));
        Check(rpc("tools/list",meta).Get<Map>("result").Get<object[]>("tools").Length==AgentTools.Catalog.Length,"modern version");
        Check(rpc("initialize",AgentJson.Object("protocolVersion","2025-06-18")).Get<Map>("result").Get<string>("protocolVersion")=="2025-06-18","legacy handshake");
        Check(server.Handle("{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}")==null,"notification has no response");
        Check(rpc("tools/call",AgentJson.Object("name","linkpicker_profiles")).Get<Map>("result").Get<bool>("isError")==false,"JSON RPC tool");
        enabled=false;
        Check(rpc("tools/list",empty).ContainsKey("error"),"live revocation");
    }
}
