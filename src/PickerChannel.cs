using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Win32.SafeHandles;
using Map = System.Collections.Generic.Dictionary<string,object>;

// One short request per connection. No URL in discovery, pipe names or files.
// Restrict both ends to this executable, interactive user and logon session.
internal sealed class PickerChannel : IDisposable
{
    [DllImport("kernel32.dll")] private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe,out int pid);
    [DllImport("kernel32.dll")] private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe,out int pid);
    private static readonly int session=Process.GetCurrentProcess().SessionId;
    private static readonly string self=WindowId(Process.GetCurrentProcess());
    private readonly LinkPicker picker;
    private volatile bool closed;
    private readonly object gate=new object();
    private NamedPipeServerStream current;

    internal static string WindowId(Process process)
    {
        return process.Id+"-"+process.StartTime.ToUniversalTime().Ticks.ToString("x");
    }
    private static string Pipe(string id) { return "RRH.LinkPicker."+session+"."+id; }
    private static bool Ours(Process p)
    {
        return p.SessionId==session && String.Equals(p.MainModule.FileName,Installation.Exe,StringComparison.OrdinalIgnoreCase);
    }
    internal PickerChannel(LinkPicker window)
    {
        picker=window;
        new Thread(delegate() {
            try { Listen(); }
            catch (Exception) { } // The ordinary picker must still work if IPC is unavailable.
        }) {IsBackground=true,Name="LinkPicker Windows"}.Start();
    }
    public void Dispose()
    {
        lock (gate) { closed=true; if (current!=null) current.Dispose(); }
    }

    private static void Write(PipeStream pipe,string data)
    {
        byte[] bytes=AgentJson.Utf8.GetBytes(data+"\n");
        if (bytes.Length>AgentJson.Limit) throw new IOException();
        var sent=pipe.WriteAsync(bytes,0,bytes.Length);
        if (!sent.Wait(2000)) throw new TimeoutException();
    }

    private static string Read(PipeStream pipe)
    {
        var elapsed=Stopwatch.StartNew();
        var buffer=new byte[4096];
        using (var data=new MemoryStream())
        {
            while (data.Length<AgentJson.Limit)
            {
                var read=pipe.ReadAsync(buffer,0,buffer.Length);
                if (!read.Wait(3000) || elapsed.ElapsedMilliseconds>5000 || read.Result==0) throw new IOException();
                int end=Array.IndexOf(buffer,(byte)10,0,read.Result);
                data.Write(buffer,0,end<0 ? read.Result : end);
                if (end>=0) return AgentJson.Utf8.GetString(data.ToArray());
            }
            throw new IOException();
        }
    }

    private void Listen()
    {
        var acl=new PipeSecurity();
        acl.SetAccessRuleProtection(true,false);
        acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),
            PipeAccessRights.FullControl,AccessControlType.Deny));
        acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,AccessControlType.Allow));
        while (!closed)
        {
            NamedPipeServerStream pipe;
            try
            {
                lock (gate)
                {
                    if (closed) return;
                    current=pipe=new NamedPipeServerStream(Pipe(self),PipeDirection.InOut,2,PipeTransmissionMode.Byte,
                        PipeOptions.Asynchronous,4096,4096,acl);
                }
            }
            catch (Exception) { return; }
            using (pipe)
            try
            {
                pipe.WaitForConnection();
                int pid;
                if (!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out pid)) continue;
                using (var peer=Process.GetProcessById(pid)) if (!Ours(peer)) continue;
                var args=AgentJson.Read(Read(pipe));
                object result;
                Action after=null;
                try
                {
                    result=picker.Dispatcher.Invoke(()=>picker.WindowAction(args,x=>after=x),DispatcherPriority.Normal,
                        CancellationToken.None,TimeSpan.FromSeconds(2));
                }
                catch (Exception) { after=null; result=new { failure="Window changed, is busy or does not support this action. Inspect again." }; }
                Write(pipe,AgentJson.Write(result));
                // Leave the final reply readable until the client closes its end.
                pipe.ReadAsync(new byte[1],0,1).Wait(750);
                if (after!=null) picker.Dispatcher.BeginInvoke(after);
            }
            catch (Exception) { if (closed) return; }
        }
    }

    private static Map Request(string id,Map args,int wait)
    {
        int pid;
        if (id==null || id.Length>40 || !Int32.TryParse(id.Split('-')[0],out pid) || pid<=0) throw new AgentFault("Invalid window ID.");
        using (var process=Process.GetProcessById(pid))
        {
            AgentTools.Require(WindowId(process)==id && Ours(process),"Stale window ID.");
            using (var pipe=new NamedPipeClientStream(".",Pipe(id),PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Identification))
            {
                pipe.Connect(wait);
                int server;
                AgentTools.Require(GetNamedPipeServerProcessId(pipe.SafePipeHandle,out server) && pid==server,"Wrong picker process.");
                Write(pipe,AgentJson.Write(args));
                var result=AgentJson.Read(Read(pipe));
                if (result.ContainsKey("failure")) throw new AgentFault("Window changed or action unavailable. Inspect again.");
                return result;
            }
        }
    }

    internal static object List()
    {
        var windows=new List<Map>();
        using (var selfProcess=Process.GetCurrentProcess())
            foreach (var process in Process.GetProcessesByName(selfProcess.ProcessName))
                using (process)
                try
                {
                    if (process.Id==selfProcess.Id || process.MainWindowHandle==IntPtr.Zero || !Ours(process)) continue;
                    windows.Add(Request(WindowId(process),AgentJson.Object("action","summary"),150));
                }
                catch (Exception) { }
        return new {windows};
    }

    internal static object Send(Map args) { return Request(args.Get<string>("window"),args,1250); }
    internal static string Id { get { return self; } }
}
