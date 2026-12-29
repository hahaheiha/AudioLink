using System;

namespace MicLink
{
    static class UsbTest
    {
        static void Expect(bool value,[System.Runtime.CompilerServices.CallerLineNumber] int line=0)
        {
            if(!value) throw new Exception("USB bridge check failed at line "+line);
        }
        static void Main(string[] args)
        {
            // Exercise the actual background process runner without a connected phone.
            if(args.Length>0 && (args[0]=="-d" || args[0]=="devices"))
            {
                switch(String.Join(" ",args))
                {
                    case "devices -l":Console.WriteLine("fake-phone device model:iQOO_Z8");return;
                    case "-d get-serialno":Console.WriteLine("fake-phone");return;
                    case "-d reverse --list":Console.WriteLine("UsbFfs tcp:43963 tcp:43961");return;
                    default:throw new Exception("Unexpected ADB operation");
                }
            }
            using(var bridge=new UsbBridge(()=>false))
            {
                bridge.Start(typeof(UsbTest).Assembly.Location);
                Expect(System.Threading.SpinWait.SpinUntil(()=>bridge.Ready && bridge.Model=="iQOO Z8",5000));
                bridge.Stop();
                Expect(System.Threading.SpinWait.SpinUntil(()=>!bridge.Enabled,2000));
                Expect(bridge.Status==UsbBridge.Off);
            }
            string serial="phone",target=null;
            int created=0,removed=0;
            Func<string,string> command=arguments=>{
                switch(arguments)
                {
                    case "devices -l":return "other device model:Other\nphone device model:iQOO_Z8";
                    case "-d get-serialno":return serial;
                    case "-d reverse --list":return "UsbFfs tcp:1234 tcp:1234\r\n"+
                        (target==null?"":"UsbFfs tcp:43963 "+target+"\r\n");
                    case "-d reverse --no-rebind tcp:43963 tcp:43961":
                        Expect(target==null);created++;target="tcp:43961";return "";
                    case "-d reverse --remove tcp:43963":
                        Expect(target=="tcp:43961");removed++;target=null;return "";
                    default:throw new Exception(arguments);
                }
            };
            var map=new UsbMapping(command);
            Expect(map.Check()=="USB 已就绪" && map.Check()=="USB 已就绪" && created==1);
            Expect(map.Model=="iQOO Z8");
            serial="another";
            Expect(map.Check()!="USB 已就绪" && created==1);
            serial="phone";target=null;
            Expect(map.Check()=="USB 已就绪" && created==2);
            map.Release();
            Expect(removed==1 && target==null);
            target="tcp:1234";
            Expect(map.Check()!="USB 已就绪");
            map.Release();
            target="tcp:43961";
            Expect(map.Check()=="USB 已就绪");
            map.Release();
            Expect(removed==1 && created==2);
            target=null;map.Check();target="tcp:1234";map.Release();
            Expect(removed==1 && created==3);
            Expect(UsbMapping.Error("error: no devices found").Contains("传输文件"));
            Expect(UsbMapping.Error("error: device unauthorized").Contains("解锁"));
            Expect(UsbMapping.Error("error: more than one device/emulator").Contains("一台"));
            Expect(Receiver.UsbAdapter("Remote NDIS based Internet Sharing Device"));
            Expect(!Receiver.UsbAdapter("Realtek PCIe GbE Family Controller"));
            string file=System.IO.Path.GetFullPath("build/usb-test-"+Guid.NewGuid()+".txt");
            try
            {
                var settings=new UsbSettings(file);
                Expect(!settings.Enabled);
                Expect(settings.Save(true,"C:\\SDK\\adb.exe"));
                settings=new UsbSettings(file);
                Expect(settings.Enabled && settings.PathName=="C:\\SDK\\adb.exe");
                Expect(settings.Save(false,settings.PathName) && !new UsbSettings(file).Enabled);
                Expect(!UsbSettings.Valid(typeof(UsbTest).Assembly.Location));
            }
            finally {System.IO.File.Delete(file);}
            var local=System.Net.IPAddress.Loopback;
            Expect(ConnectionRequest.Parse(8,local)==null && ConnectionRequest.Parse(13,local)==null);
            Expect(ConnectionRequest.Parse(9,System.Net.IPAddress.Parse("192.168.1.10"))==null);
            Expect(ConnectionRequest.Parse(9,local).Route==Transport.Direct);
            Console.WriteLine("USB preference, model, route and local-only checks OK");
            Console.WriteLine("USB adapter, ADB authorization, forward ownership, replug and conflict checks OK");
        }
    }
}
