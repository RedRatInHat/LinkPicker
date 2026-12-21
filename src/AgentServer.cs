using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Map = System.Collections.Generic.Dictionary<string,object>;

// One stdio process per client connection. No listening TCP port and no
// dependency on the WPF message loop for ordinary agent operations.
internal sealed class AgentServer
{
    private static readonly string[] Legacy={"2025-11-25","2025-06-18","2025-03-26","2024-11-05"};
    private const string Modern="2026-07-28";
    private const string Protocol="io.modelcontextprotocol/protocolVersion";
    private readonly AgentTools tools;
    private readonly Func<bool> enabled;
    private readonly object info=new {name="LinkPicker",version=typeof(AgentServer).Assembly.GetName().Version.ToString()};
    private bool initialized;
    internal bool Negotiated { get; private set; }

    internal AgentServer(AgentTools actions,Func<bool> active) { tools=actions; enabled=active; }

    internal static string EventName(string token) { return @"Local\RRH.LinkPicker.Revoke."+token; }
    private static string SessionName(string token) { return @"Local\RRH.LinkPicker.McpSession."+token; }

    // Each negotiated session holds a handle. Windows drops the name when
    // the final session exits, including abnormal exits.
    internal static bool Connected(string token)
    {
        EventWaitHandle session;
        try
        {
            if (EventWaitHandle.TryOpenExisting(SessionName(token),out session))
                using (session) return session.WaitOne(0);
        }
        catch (UnauthorizedAccessException) { }
        catch (WaitHandleCannotBeOpenedException) { }
        return false;
    }

    internal static void Revoke(string token)
    {
        try
        {
            EventWaitHandle gate;
            if (EventWaitHandle.TryOpenExisting(EventName(token),out gate)) using (gate) gate.Set();
        }
        catch (UnauthorizedAccessException) { }
        catch (WaitHandleCannotBeOpenedException) { }
    }

    private static object Error(object id,int code,string message)
    {
        return new { jsonrpc="2.0",id,error=new { code,message } };
    }
    private static object Reply(object id,object result) { return new { jsonrpc="2.0",id,result }; }

    internal object Handle(string line)
    {
        Map request;
        try { request=AgentJson.Read(line); }
        catch (Exception) { return Error(null,-32700,"Invalid JSON"); }
        object id;
        bool respond=request.TryGetValue("id",out id);
        try
        {
            if (request.Get<string>("jsonrpc")!="2.0" || request.Get<string>("method")==null ||
                (respond && !(id is string || id is int || id is long))) return Error(null,-32600,"Invalid request");
            // Notifications never execute tools or produce responses.
            if (!respond) return null;
            if (!enabled()) return Error(id,-32000,"LinkPicker integration is disconnected.");
            string method=request.Get<string>("method");
            var p=request.Get("params",new Map());
            string version=p.Get<Map>("_meta").Get<string>(Protocol);
            if (version!=null && version!=Modern)
                return new {jsonrpc="2.0",id,error=new {code=-32022,message="Unsupported protocol version",
                    data=new { supported=new[]{Modern},requested=version }}};
            var capabilities=new { tools=new {} };
            if (method=="server/discover")
            {
                Negotiated=true;
                return Reply(id,new {resultType="complete",supportedVersions=new[]{Modern},capabilities,
                    instructions=AgentTools.Instructions,ttlMs=0,cacheScope="private",
                    _meta=AgentJson.Object("io.modelcontextprotocol/serverInfo",info)});
            }
            if (method=="initialize")
            {
                string requested=p.Get<string>("protocolVersion");
                if (requested==null) return Error(id,-32602,"Missing protocolVersion");
                initialized=Negotiated=true;
                return Reply(id,new {protocolVersion=Legacy.Contains(requested)?requested:Legacy[0],
                    serverInfo=info,capabilities,instructions=AgentTools.Instructions});
            }
            if (method=="ping") return Reply(id,version==Modern ? (object)new {resultType="complete"} : new {});
            if (!initialized && version!=Modern) return Error(id,-32600,"Initialize first or provide the protocol version.");
            if (version==Modern && (method=="tools/list" || method=="tools/call")) Negotiated=true;
            if (method=="tools/list") return Reply(id,new {resultType="complete",tools=AgentTools.Catalog,ttlMs=0,cacheScope="private"});
            if (method!="tools/call") return Error(id,-32601,"Method not found");
            string name=p.Get<string>("name");
            if (!AgentTools.Catalog.Any(t=>(string)t["name"]==name)) return Error(id,-32602,"Unknown tool");
            bool failed=false;
            string result;
            try { result=AgentJson.Write(tools.Call(name,p.Get("arguments",new Map()))); }
            catch (Exception error)
            {
                failed=true;
                result=error is AgentFault ? error.Message :
                    error is InvalidOperationException ? "State changed or a dialog is busy. Inspect again." :
                    error is ArgumentException ? "Invalid parameters." : "LinkPicker could not complete this action.";
            }
            return Reply(id,new { resultType="complete",content=new[]{new {type="text",text=result}},isError=failed });
        }
        catch (Exception) { return respond ? Error(id,-32602,"Invalid parameters") : null; }
    }

    // Some Windows clients prefix the pipe with a UTF-8 BOM. Match only
    // that preamble, retaining strict UTF-8 and BOM-free responses.
    internal static StreamReader OpenInput(Stream input)
    {
        return new StreamReader(input,new UTF8Encoding(true,true),false,4096,true);
    }

    // Consume an oversized message through its newline, never parse its tail as a command.
    private static string Line(TextReader input)
    {
        var b=new StringBuilder();
        int ch;
        while ((ch=input.Read())>=0 && ch!='\n')
            if (b.Length<=AgentJson.Limit) b.Append((char)ch);
        if (ch<0 && b.Length==0) return null;
        return b.Length>AgentJson.Limit ? "" : b.ToString();
    }

    internal static int Run(string[] args,AgentLinks connections=null)
    {
        try
        {
            if (args.Length!=1 && args.Length!=3) return 2;
            bool manual=args.Length==1;
            string source=manual ? "linkpicker" : args[1]=="codexwork" ? "codex" : args[1]=="codework" ? "code" :
                args[1]=="opencodec" ? "opencode" : args[1];
            var dispatch=new AgentTools(Preferences.FilePath,source,Browsers.Find);
            return Serve(dispatch,manual ? (Func<bool>)(()=>true) : ()=>(connections ?? AgentLinks.Current.Value).Active(args[1],args[2]),manual?null:args[2]);
        }
        catch (Exception) { return 1; }
    }

    internal static int Serve(AgentTools dispatch,Func<bool> active,string token)
    {
        EventWaitHandle session=null;
        try
        {
            if (!active()) return 3;
            var server=new AgentServer(dispatch,active);
            using (var revoked=new EventWaitHandle(false,EventResetMode.ManualReset,token==null?null:EventName(token)))
            using (var reader=OpenInput(Console.OpenStandardInput()))
            using (var writer=new StreamWriter(Console.OpenStandardOutput(),AgentJson.Utf8) { AutoFlush=true,NewLine="\n" })
            {
                if (!active()) return 3;
                for (;;)
                {
                    var read=Task.Run(()=>Line(reader));
                    using (var ready=((IAsyncResult)read).AsyncWaitHandle)
                    {
                        if (WaitHandle.WaitAny(new WaitHandle[]{revoked,ready})==0) return 0;
                    }
                    string message=read.Result;
                    if (message==null) return 0;
                    object response=server.Handle(message);
                    if (token!=null && session==null && server.Negotiated)
                        session=new EventWaitHandle(true,EventResetMode.ManualReset,SessionName(token));
                    if (response!=null) writer.WriteLine(AgentJson.Write(response));
                }
            }
        }
        catch (Exception) { return 1; }
        finally { if (session!=null) session.Dispose(); }
    }
}

internal sealed class AgentFault : ArgumentException
{
    internal AgentFault(string reason) : base(reason) { }
}
