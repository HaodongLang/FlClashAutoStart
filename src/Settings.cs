using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Map=System.Collections.Generic.Dictionary<string,object>;

internal static class Settings {
    internal static readonly string FileName=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"com.follow\clash\shared_preferences.json");
    internal static readonly string[] Keys={"silentLaunch","autoRun"};
    static readonly Encoding Utf8=new UTF8Encoding(false,true);

    internal static Map Parsed(string text) {
        var j=new JavaScriptSerializer();
        var prefs=j.Deserialize<Map>(text.TrimStart('\uFEFF'));
        return j.Deserialize<Map>((string)prefs["flutter.config"]);
    }
    static bool Flag(Map data,string name) {return (bool)data[name];}
    internal static int Port(Map cfg) {
        var patch=(Map)cfg["patchClashConfig"];
        return Convert.ToInt32(patch["mixed-port"]);
    }
    internal static string Flags(Map cfg) {
        var app=(Map)cfg["appSettingProps"];
        return (Flag(app,Keys[0])?"1":"0")+(Flag(app,Keys[1])?"1":"0");
    }
    internal static void CheckMode(Map cfg) {
        // TUN can coexist with the system proxy. Leave its state to FlClash.
        if(cfg["currentProfileId"]==null) throw new ModeError("no-profile");
        if(!Flag((Map)cfg["networkProps"],"systemProxy")) throw new ModeError("system-proxy-disabled");
        if(Flag((Map)cfg["appSettingProps"],"autoLaunch")) throw new ModeError("duplicate-autostart");
    }
    internal sealed class ModeError : InvalidOperationException {
        internal ModeError(string code) : base(code) {}
    }
    // Replace only the two JSON boolean tokens. Padding preserves file offsets.
    internal static string Patch(string raw,string desired) {
        if(!Regex.IsMatch(desired,@"^[01]{2}$")) throw new InvalidDataException();
        string before=Flags(Parsed(raw));
        for(int i=0;i<Keys.Length;i++) {
            if(before[i]==desired[i]) continue;
            var matches=Regex.Matches(raw,Regex.Escape("\\\""+Keys[i]+"\\\"")+@"\s*:\s*(false|true)");
            if(matches.Count!=1) throw new InvalidDataException();
            var m=matches[0].Groups[1];
            string value=desired[i]=='1'?"true ":"false";
            if(m.Value=="true" && raw[m.Index+4]==' ') raw=raw.Remove(m.Index+4,1);
            raw=raw.Remove(m.Index,m.Length).Insert(m.Index,value);
        }
        if(Flags(Parsed(raw))!=desired) throw new InvalidDataException();
        return raw;
    }
    internal static void Apply(string path,string desired,bool restoring) {
        using(var f=new FileStream(path,FileMode.Open,FileAccess.ReadWrite,FileShare.None)) {
            if(f.Length>2097152 || f.Length<20) throw new InvalidDataException();
            byte[] old=new BinaryReader(f).ReadBytes((int)f.Length);
            string text=Utf8.GetString(old);
            if(!restoring) CheckMode(Parsed(text));
            string next=Patch(text,desired);
            if(next==text) return;
            byte[] bytes=Utf8.GetBytes(next);
            try {
                if(bytes.Length==old.Length) {
                    for(int i=0;i<bytes.Length;i++) {
                        if(bytes[i]==old[i]) continue;
                        int start=i;
                        while(i<bytes.Length && bytes[i]!=old[i]) i++;
                        f.Position=start; f.Write(bytes,start,i-start);
                    }
                } else {
                    f.Position=0; f.Write(bytes,0,bytes.Length); f.SetLength(bytes.Length);
                }
                f.Flush(true);
                f.Position=0;
                if(Utf8.GetString(new BinaryReader(f).ReadBytes(bytes.Length))!=next) throw new IOException();
            } catch {
                f.Position=0; f.Write(old,0,old.Length); f.SetLength(old.Length); f.Flush(true); throw;
            }
        }
    }
}
