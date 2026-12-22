using System;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Runtime.InteropServices;

internal enum Link { Offline, Unknown, Campus, Other }

internal static class Network {
    [DllImport("wlanapi.dll")] static extern uint WlanOpenHandle(uint v,IntPtr zero,out uint version,out IntPtr h);
    [DllImport("wlanapi.dll")] static extern uint WlanCloseHandle(IntPtr h,IntPtr zero);
    [DllImport("wlanapi.dll")] static extern uint WlanQueryInterface(IntPtr h,ref Guid id,int op,IntPtr zero,out uint n,out IntPtr p,IntPtr kind);
    [DllImport("wlanapi.dll")] static extern void WlanFreeMemory(IntPtr p);
    const string SSID="web.wlan.bjtu";

    static Link Wireless(Guid id) {
        IntPtr h,p; uint v,n;
        if(WlanOpenHandle(2,IntPtr.Zero,out v,out h)!=0) return Link.Unknown;
        try {
            // wlan_intf_opcode_current_connection; skip state, mode and profile name.
            if(WlanQueryInterface(h,ref id,7,IntPtr.Zero,out n,out p,IntPtr.Zero)!=0) return Link.Unknown;
            try {
                const int offset=8+256*2;
                if(n<offset+36 || Marshal.ReadInt32(p)!=1) return Link.Unknown;
                int size=Marshal.ReadInt32(p,offset);
                if(size<1 || size>32) return Link.Unknown;
                var bytes=new byte[size];
                Marshal.Copy(IntPtr.Add(p,offset+4),bytes,0,size);
                return Encoding.ASCII.GetString(bytes)==SSID ? Link.Campus : Link.Other;
            } finally { WlanFreeMemory(p); }
        } finally { WlanCloseHandle(h,IntPtr.Zero); }
    }

    internal static Link Current() {
        try {
            bool unknown=false,up=false;
            foreach(var nic in NetworkInterface.GetAllNetworkInterfaces()) {
                if(nic.OperationalStatus!=OperationalStatus.Up || nic.NetworkInterfaceType==NetworkInterfaceType.Loopback) continue;
                if(nic.NetworkInterfaceType==NetworkInterfaceType.Wireless80211) {
                    var kind=Wireless(new Guid(nic.Id));
                    if(kind==Link.Campus) return kind;
                    if(kind==Link.Unknown) unknown=true;
                }
                if(nic.GetIPProperties().GatewayAddresses.Count>0) up=true;
            }
            if(unknown) return Link.Unknown;
            return up?Link.Other:Link.Offline;
        } catch {return Link.Unknown;}
    }

    static HttpWebResponse Get(string url) {
        var r=(HttpWebRequest)WebRequest.Create(url);
        r.Proxy=null; r.AllowAutoRedirect=false; r.KeepAlive=false;
        r.Timeout=4000; r.ReadWriteTimeout=4000;
        r.AutomaticDecompression=DecompressionMethods.GZip|DecompressionMethods.Deflate;
        r.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        return (HttpWebResponse)r.GetResponse();
    }

    internal static bool OnlineReply(string text) {
        var m=Regex.Match(text,@"^\s*dr1003\((\{.*\})\)\s*;?\s*$",RegexOptions.Singleline);
        if(!m.Success) return false;
        var json=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(m.Groups[1].Value);
        return json.ContainsKey("result") && Convert.ToString(json["result"])=="1";
    }
    internal static bool CampusOnline() {
        try {
            using(var r=Get("https://login.bjtu.edu.cn/drcom/chkstatus?callback=dr1003&_="+DateTime.UtcNow.Ticks)) {
                if(r.StatusCode!=HttpStatusCode.OK || r.ContentLength>65536) return false;
                using(var sr=new StreamReader(r.GetResponseStream(),Encoding.GetEncoding(936))) {
                    var buf=new char[65537]; int n=sr.ReadBlock(buf,0,buf.Length);
                    return n<buf.Length && OnlineReply(new string(buf,0,n));
                }
            }
        } catch {return false;}
    }
    internal static bool Direct() {
        foreach(string url in new[]{"https://www.microsoft.com/","https://www.baidu.com/"}) {
            try {using(var r=Get(url)) if(r.StatusCode==HttpStatusCode.OK) return true;} catch(WebException e) {
                if(e.Response!=null) e.Response.Close();
            } catch {}
        }
        return false;
    }

    internal static string Gate(Link link,Func<bool> online,Func<bool> direct,Func<Link> current) {
        if(link==Link.Offline) return "waiting-network";
        if(link==Link.Unknown) return "waiting-ssid";
        if(link==Link.Campus && !online()) return "waiting-campus-login";
        if(!direct()) return "waiting-direct-internet";
        return current()==link ? "ready" : "network-changed";
    }
}
