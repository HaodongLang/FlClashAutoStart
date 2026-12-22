using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;

internal class Launcher {
    internal const string App=@"D:\FlClash\FlClash.exe";
    static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
    static readonly string Original=Path.Combine(Root,"original-flags.txt");
    static readonly string Ran=Path.Combine(Root,"session.txt");
    static readonly int Desktop=Process.GetCurrentProcess().SessionId;
    static string last;
    static void Status(string value) {
        if(value==last) return;
        File.WriteAllText(Path.Combine(Root,"status.txt"),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+value+Environment.NewLine);
        last=value;
    }

    [DllImport("advapi32.dll",SetLastError=true)]
    static extern bool GetTokenInformation(IntPtr token,int info,IntPtr buffer,int length,out int required);
    internal static string SessionKey(){
        using(var who=WindowsIdentity.GetCurrent()) {
            IntPtr ptr=Marshal.AllocHGlobal(128);
            try {
                int n;
                // TOKEN_STATISTICS.AuthenticationId is the logon LUID.
                if(!GetTokenInformation(who.Token,10,ptr,128,out n)) throw new InvalidOperationException();
                return Marshal.ReadInt64(ptr,8).ToString("X")+"-"+Desktop;
            } finally { Marshal.FreeHGlobal(ptr); }
        }
    }
    internal static bool Running(){
        foreach(var p in Process.GetProcessesByName("FlClash")) using(p) {
            try {if(!p.HasExited && p.SessionId==Desktop) return true;}
            catch(InvalidOperationException){}
        }
        return false;
    }

    internal static bool ProxyReady() {
        try {
            using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Internet Settings")){
                if(Convert.ToInt32(k.GetValue("ProxyEnable"))!=1) return false;
                string server=Convert.ToString(k.GetValue("ProxyServer"));
                int port=Settings.Port(Settings.Parsed(File.ReadAllText(Settings.FileName)));
                if(server!="127.0.0.1:"+port && server!="localhost:"+port) return false;
                foreach(var a in IPGlobalProperties.GetIPGlobalProperties().GetActiveTcpListeners()) {
                    if(a.Port==port && (IPAddress.IsLoopback(a.Address)||a.Address.Equals(IPAddress.Any)||a.Address.Equals(IPAddress.IPv6Any))) return true;
                }
            }
        } catch {}
        return false;
    }

    [DllImport("kernel32.dll")] static extern ulong GetTickCount64();
    static int Launch() {
        string id=SessionKey();
        if(File.Exists(Ran)&&File.ReadAllText(Ran)==id &&
           File.GetLastWriteTimeUtc(Ran)>DateTime.UtcNow.AddMilliseconds(-(double)GetTickCount64())) return 0;
        int count=0,errors=0;
        while(true) {
            if(Running()) {
                Status(ProxyReady()?"already-running-proxy-ready":"already-running");
                File.WriteAllText(Ran,id);
                return 0;
            }
            if(!File.Exists(App)){ Status("missing-app"); return 2; }
            Link link=Network.Current();
            string gate=Network.Gate(link,Network.CampusOnline,Network.Direct,Network.Current);
            if(gate=="ready") {
                if(Running()) continue;
                if(!File.Exists(Original)){Status("missing-settings-baseline");return 3;}
                try {Settings.Apply(Settings.FileName,"11",false);}
                catch(IOException) { if(++errors>=5)throw; Thread.Sleep(2000);continue; }
                catch(Settings.ModeError e) {Status(e.Message);return 4;}
                string selected=FixedNode.Ensure(false);
                if(selected!="fixed-node-ready"){
                    if(Running())continue;
                    Status(selected);
                    return 6;
                }
                if(Network.Current()!=link || Running()) continue;
                using(var p=Process.Start(new ProcessStartInfo(App) {
                    WorkingDirectory=Path.GetDirectoryName(App),UseShellExecute=false,
                    CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden
                })) {
                    File.WriteAllText(Ran,id);
                    Status("started");
                    for(int i=0;i<60;i++){
                        Thread.Sleep(1000);
                        if(!Running()) {Status("app-closed");return 0;}
                        if(ProxyReady()){Status("proxy-ready");return 0;}
                    }
                    Status("proxy-not-confirmed");return 5;
                }
            }
            Status(gate);
            int delay=++count<9 ? 4 : count<25 ? 12 : 30;
            Thread.Sleep(delay*1000);
        }
    }

    [STAThread] static int Main(string[] args){
        try {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            if(args.Length==1 && args[0]=="--watch-node") return FixedNode.Watch();
            using(var single=new Mutex(false,@"Local\FlClashAutoStart-v1")){
                try {if(!single.WaitOne(0)) return 0;} catch(AbandonedMutexException){}
                try {
                    if(args.Length==0) return Launch();
                    if(args.Length!=1) return 10;
                    if(args[0]=="--prepare"){
                        var cfg=Settings.Parsed(File.ReadAllText(Settings.FileName));
                        Settings.CheckMode(cfg);
                        Settings.Patch(File.ReadAllText(Settings.FileName),"11");
                        if(!File.Exists(Original)) File.WriteAllText(Original,Settings.Flags(cfg));
                        return 0;
                    }
                    if(args[0]=="--restore"){
                        if(Running()) return 7;
                        if(File.Exists(Original)) Settings.Apply(Settings.FileName,File.ReadAllText(Original),true);
                        return 0;
                    }
                    return 10;
                } finally {single.ReleaseMutex();}
            }
        } catch(Exception e){try {Status("error-"+e.GetType().Name);}catch{}return 1;}
    }
}
