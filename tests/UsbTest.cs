using System;

namespace MicLink
{
    static class UsbTest
    {
        static void Expect(bool value) {if(!value) throw new Exception("USB bridge check failed");}
        static void Main(string[] args)
        {
            // Exercise the actual background process runner without a connected phone.
            if(args.Length>0 && args[0]=="-d")
            {
                switch(String.Join(" ",args))
                {
                    case "-d get-serialno":Console.WriteLine("fake-phone");return;
                    case "-d reverse --list":Console.WriteLine("UsbFfs tcp:43963 tcp:43961");return;
                    default:throw new Exception("Unexpected ADB operation");
                }
            }
            using(var bridge=new UsbBridge(null,()=>false))
            {
                bridge.Start(typeof(UsbTest).Assembly.Location);
                Expect(System.Threading.SpinWait.SpinUntil(()=>bridge.Status=="USB 已就绪",5000));
                bridge.Stop();
                Expect(System.Threading.SpinWait.SpinUntil(()=>!bridge.Enabled,2000));
                Expect(bridge.Status=="ADB 未启用");
            }
            string serial="phone",target=null;
            int created=0,removed=0;
            Func<string,string> command=arguments=>{
                switch(arguments)
                {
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
            Expect(UsbMapping.Error("error: device unauthorized").Contains("解锁"));
            Expect(UsbMapping.Error("error: more than one device/emulator").Contains("一台"));
            Expect(Receiver.UsbAdapter("Remote NDIS based Internet Sharing Device"));
            Expect(!Receiver.UsbAdapter("Realtek PCIe GbE Family Controller"));
            Console.WriteLine("USB adapter, ADB authorization, forward ownership, replug and conflict checks OK");
        }
    }
}
