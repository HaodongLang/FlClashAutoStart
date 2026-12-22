using System;
using System.IO;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Text.RegularExpressions;
using System.Globalization;

// FlClash 0.9.5 saves its manual proxy choices per profile in profiles.selected_map.
// Only change the main group's JSON value, never write while the app is running.
internal static class FixedNode {
    internal const string Group="\u8282\u70b9\u9009\u62e9";
    internal const string Name="\u65b0\u52a0\u5761SG-HY2";
    const string Lib="winsqlite3.dll";
    const CallingConvention C=CallingConvention.Cdecl;
    [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_open_v2(byte[] file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_close(IntPtr db);
    [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_busy_timeout(IntPtr db,int ms);
    [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_prepare16_v2(IntPtr db,[MarshalAs(UnmanagedType.LPWStr)]string sql,int len,out IntPtr stmt,IntPtr tail);
    [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_bind_int64(IntPtr stmt,int index,long value);
    [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_column_int(IntPtr stmt,int col);
    [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport(Lib,CallingConvention=C)] static extern int sqlite3_changes(IntPtr db);
    const string PathKey="$."+Group;
    const string Read="SELECT CASE WHEN json_valid(selected_map) THEN CASE WHEN json_type(selected_map)='object' THEN coalesce(json_extract(selected_map,'"+PathKey+"')='"+Name+"',0) ELSE -1 END ELSE -1 END FROM profiles WHERE id=?1";
    const string Write="UPDATE profiles SET selected_map=json_set(selected_map,'"+PathKey+"','"+Name+"') WHERE id=?1 AND json_valid(selected_map) AND json_type(selected_map)='object'";
    static int Execute(IntPtr db,string sql,long id,bool query) {
        IntPtr stmt;
        if(sqlite3_prepare16_v2(db,sql,-1,out stmt,IntPtr.Zero)!=0) throw new IOException();
        try {
            if(id>0 && sqlite3_bind_int64(stmt,1,id)!=0) throw new IOException();
            int r=sqlite3_step(stmt);
            if(query && r==100) return sqlite3_column_int(stmt,0);
            if(!query && r==101) return sqlite3_changes(db);
            throw new IOException();
        } finally {sqlite3_finalize(stmt);}
    }
    internal static string Select(string path,long id,bool readOnly,Func<bool> running) {
        if(id<=0 || !File.Exists(path)) return "profile-unavailable";
        IntPtr db;
        // OPEN_READONLY or OPEN_READWRITE, never create a database.
        int rc=sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,readOnly?1:2,IntPtr.Zero);
        try {
            if(rc!=0) throw new IOException();
            sqlite3_busy_timeout(db,1200);
            int state=Execute(db,Read,id,true);
            if(state==1) return "fixed-node-ready";
            if(state<0) return "unsupported-profile";
            if(readOnly || running()) return "pending-app-exit";
            Execute(db,"BEGIN IMMEDIATE",0,false);
            // If the app restarted during the check, closing rolls back the transaction.
            if(running()) return "pending-app-exit";
            if(Execute(db,Write,id,false)!=1 || Execute(db,Read,id,true)!=1) throw new IOException();
            if(running()) return "pending-app-exit";
            Execute(db,"COMMIT",0,false);
            return "fixed-node-ready";
        } finally {if(db!=IntPtr.Zero)sqlite3_close(db);}
    }

    internal static bool Available(string yaml) {
        // Match exact YAML scalar names in the installed provider's flow-style lists.
        string group=@"^\s*-\s*\{\s*name:\s*['""]?"+Group+@"['""]?\s*,";
        string node=@"^\s*-\s*\{\s*name:\s*['""]?"+Name+@"['""]?\s*,";
        string member=@"(?:^|,)\s*['""]?"+Name+@"['""]?\s*(?:,|$)";
        bool defined=false,found=false;
        foreach(string line in File.ReadLines(yaml,Encoding.UTF8)) {
            if(line.Contains(Name) && Regex.IsMatch(line,node)) defined=true;
            if(line.Contains(Group) && Regex.IsMatch(line,group) && Regex.IsMatch(line,@"\btype:\s*['""]?select['""]?\s*,")){
                var list=Regex.Match(line,@"\bproxies:\s*\[(.*)\]");
                found=list.Success && Regex.IsMatch(list.Groups[1].Value,member);
            }
            if(defined && found) return true;
        }
        return false;
    }
    internal static string Check(bool readOnly) {
        var cfg=Settings.Parsed(File.ReadAllText(Settings.FileName));
        long id=Convert.ToInt64(cfg["currentProfileId"],CultureInfo.InvariantCulture);
        string dir=Path.GetDirectoryName(Settings.FileName);
        string yaml=Path.Combine(dir,"profiles",id.ToString(CultureInfo.InvariantCulture)+".yaml");
        if(!File.Exists(yaml)||!Available(yaml)) return "fixed-node-unavailable";
        return Select(Path.Combine(dir,"database.sqlite"),id,readOnly,Launcher.Running);
    }
    static string last;
    static void Log(string state) {
        if(last==state)return;
        File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"node-status.txt"),
            DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+" "+state+Environment.NewLine);
        last=state;
    }
    internal static string Ensure(bool readOnly) {
        for(int i=0;i<5;i++){
            try {
                string state=Check(readOnly);
                Log(state);
                return state;
            } catch(Exception ex) {
                if(i==4){Log("node-check-"+ex.GetType().Name);return "node-check-error";}
                Thread.Sleep(300);
            }
        }
        return "node-check-error";
    }

    // A separate logon task waits on the process handle and never starts FlClash.
    // This also covers launches from the user's original desktop shortcut.
    internal static int Watch() {
        bool first;
        using(var mutex=new Mutex(true,@"Local\FlClashAutoStart-NodeWatch",out first)) {
            if(!first)return 0;
            int session=Process.GetCurrentProcess().SessionId;
            Ensure(Launcher.Running());
            while(true) {
                bool exited=false;
                foreach(var p in Process.GetProcessesByName("FlClash")) using(p){
                    try {
                        if(p.SessionId!=session || p.HasExited || !String.Equals(p.MainModule.FileName,Launcher.App,StringComparison.OrdinalIgnoreCase)) continue;
                        p.WaitForExit();
                        exited=true;
                    } catch(InvalidOperationException){exited=true;}
                      catch(System.ComponentModel.Win32Exception){}
                }
                if(exited) Ensure(false);
                Thread.Sleep(1500);
            }
        }
    }
}
