using System;
using System.IO;
using System.Net;
using System.Web.Script.Serialization;
using System.Collections.Generic;

internal class Tests {
    static void Test(bool result,string label) {
        Console.WriteLine(label+" "+(result?"PASS":"FAIL"));
        if(!result)throw new Exception(label);
    }
    static int Main(){
        try {
            ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
            Func<bool> never=()=>{throw new Exception("unexpected call");};
            Test(Network.Gate(Link.Campus,()=>false,never,()=>Link.Campus)=="waiting-campus-login","Unauthenticated campus");
            Test(Network.Gate(Link.Campus,()=>true,()=>true,()=>Link.Campus)=="ready","Online campus");
            Test(Network.Gate(Link.Campus,()=>true,()=>false,()=>Link.Campus)=="waiting-direct-internet","Campus with no direct internet");
            Test(Network.Gate(Link.Other,never,()=>true,()=>Link.Other)=="ready","Other network");
            Test(Network.Gate(Link.Offline,never,never,()=>Link.Offline)=="waiting-network","No network");
            Test(Network.Gate(Link.Unknown,never,never,()=>Link.Unknown)=="waiting-ssid","Unknown SSID");
            Test(Network.Gate(Link.Other,never,()=>true,()=>Link.Campus)=="network-changed","Network changed");
            Test(Network.OnlineReply("dr1003({\"result\":1});")&&!Network.OnlineReply("dr1003({\"result\":0})")&&!Network.OnlineReply("<html>"),"Authentication response");
            string text=File.ReadAllText(Settings.FileName);
            var cfg=Settings.Parsed(text);
            Settings.CheckMode(cfg);
            string revised=Settings.Patch(text,"11");
            Test(Settings.Flags(Settings.Parsed(revised))=="11" && Settings.Patch(revised,"11")==revised,"Startup flags");
            Test(Settings.Patch(revised,Settings.Flags(cfg))==text,"No other preferences changed");
            Test(Launcher.SessionKey()==Launcher.SessionKey(),"Logon session");
            Console.WriteLine("Current profile (read only): "+FixedNode.Check(true));
            if(File.Exists("fixture.sqlite")){
                Test(FixedNode.Select("fixture.sqlite",42,true,()=>false)=="pending-app-exit","Read-only leaves different node intact");
                Test(FixedNode.Select("fixture.sqlite",42,false,()=>true)=="pending-app-exit","Running app left alone");
                int calls=0;
                Test(FixedNode.Select("fixture.sqlite",42,false,()=>++calls==3)=="pending-app-exit","Rollback on concurrent restart");
                Test(FixedNode.Select("fixture.sqlite",42,true,()=>false)=="pending-app-exit","Rollback verified");
                Test(FixedNode.Select("fixture.sqlite",42,false,()=>false)=="fixed-node-ready","Switch main group after exit");
                Test(FixedNode.Select("fixture.sqlite",42,true,()=>true)=="fixed-node-ready","Selection persisted");
            }
            string sample=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"mock-"+Guid.NewGuid().ToString("N")+".json");
            var fixture=new {currentProfileId=1,appSettingProps=new {silentLaunch=false,autoRun=false,autoLaunch=false},networkProps=new {systemProxy=true},patchClashConfig=new {tun=new {enable=false}},selection="unchanged"};
            var j=new JavaScriptSerializer();
            var mock=j.Serialize(new Dictionary<string,string>{{"flutter.config",j.Serialize(fixture)}});
            try {
                foreach(bool enabled in new[]{true,false}) {
                    var input=j.Serialize(new Dictionary<string,string>{{"flutter.config",j.Serialize(new {
                        currentProfileId=42,appSettingProps=fixture.appSettingProps,networkProps=fixture.networkProps,
                        patchClashConfig=new {tun=new {enable=enabled}},selection="unchanged"
                    })}});
                    File.WriteAllText(sample,input);
                    Settings.Apply(sample,"11",false);
                    var output=File.ReadAllText(sample);
                    Test(Settings.Flags(Settings.Parsed(output))=="11" && Settings.Patch(output,"00")==input,
                         "Silent startup preserves TUN "+enabled);
                }
                File.WriteAllText(sample,mock);
                Settings.Apply(sample,"11",false);
                Test(Settings.Flags(Settings.Parsed(File.ReadAllText(sample)))=="11","Write two flags in mock");
                Settings.Apply(sample,"00",true);
                Test(File.ReadAllText(sample)==mock,"Restore original mock settings");
            } finally {File.Delete(sample);}
            var link=Network.Current();
            Console.WriteLine("Live network: "+link+" / "+Network.Gate(link,Network.CampusOnline,Network.Direct,Network.Current));
            Console.WriteLine("App running: "+Launcher.Running()+"; proxy active: "+Launcher.ProxyReady());
            return 0;
        } catch(Exception e) { Console.WriteLine(e.GetType().Name); return 1; }
    }
}
