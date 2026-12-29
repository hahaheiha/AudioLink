using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace MicLink
{
    // Only manage our single reverse rule. Never replace another tool's mapping.
    sealed class UsbMapping
    {
        const string Phone="tcp:43963", Pc="tcp:43961";
        readonly Func<string,string> run;
        string serial;
        bool owned;

        public UsbMapping(Func<string,string> command) {run=command;}

        string Target()
        {
            foreach(string line in run("-d reverse --list").Split('\n'))
            {
                var parts=line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                if(parts.Length>=2 && parts[parts.Length-2]==Phone) return parts[parts.Length-1];
            }
            return null;
        }
        public string Check()
        {
            string id=run("-d get-serialno").Trim();
            if(String.IsNullOrEmpty(id) || id=="unknown") return "等待 USB 设备";
            if(serial==null) serial=id;
            if(serial!=id) return "已更换手机，请停止后重新启用 ADB。";
            string target=Target();
            if(target==Pc) return "USB 已就绪";
            owned=false;
            if(target!=null) return "手机端口 43963 已被占用，请检查其他转发。";
            run("-d reverse --no-rebind "+Phone+" "+Pc);
            owned=true;
            return "USB 已就绪";
        }
        public void Release()
        {
            if(owned && run("-d get-serialno").Trim()==serial && Target()==Pc)
                run("-d reverse --remove "+Phone);
            owned=false;
        }
        public static string Error(string message)
        {
            string error=message.ToLowerInvariant();
            if(error.Contains("unauthorized")) return "请解锁手机，允许此电脑进行 USB 调试。";
            if(error.Contains("more than one")) return "请只连接一台 USB 调试设备。";
            if(error.Contains("no device") || error.Contains("offline") || error.Contains("not found"))
                return "等待 USB 设备";
            return "ADB 连接失败，请检查数据线、驱动和调试授权。";
        }
    }

    sealed class UsbBridge : IDisposable
    {
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        readonly Func<bool> streaming;
        Thread worker;
        bool disposed;
        public string PathName {get;private set;}
        public volatile string Status="ADB 未启用";
        public bool Enabled {get {return worker!=null && worker.IsAlive;}}

        public UsbBridge(string saved,Func<bool> active)
        {
            streaming=active;
            if(File.Exists(saved) && Path.IsPathRooted(saved) &&
                String.Equals(Path.GetFileName(saved),"adb.exe",StringComparison.OrdinalIgnoreCase))
            {PathName=saved;return;}
            foreach(string root in new[]{AppDomain.CurrentDomain.BaseDirectory,
                Environment.GetEnvironmentVariable("ANDROID_HOME"),Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Android","Sdk")})
            {
                if(String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root)) continue;
                string candidate=Path.Combine(root,"platform-tools","adb.exe");
                if(File.Exists(candidate)) {PathName=candidate;return;}
            }
            foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';'))
            {
                try {
                    string folder=dir.Trim().Trim('"');
                    if(!Path.IsPathRooted(folder)) continue;
                    string candidate=Path.Combine(folder,"adb.exe");
                    if(File.Exists(candidate)) {PathName=candidate;return;}
                } catch(ArgumentException) {}
            }
        }

        string Run(string args)
        {
            var info=new ProcessStartInfo(PathName,args) {
                UseShellExecute=false,CreateNoWindow=true,WindowStyle=ProcessWindowStyle.Hidden,
                RedirectStandardOutput=true,RedirectStandardError=true,
                WorkingDirectory=Path.GetDirectoryName(PathName)
            };
            using(var process=Process.Start(info))
            {
                var output=process.StandardOutput.ReadToEndAsync();
                var errors=process.StandardError.ReadToEndAsync();
                if(!process.WaitForExit(5000))
                {
                    process.Kill();
                    throw new TimeoutException();
                }
                if(!Task.WaitAll(new Task[]{output,errors},1000)) throw new TimeoutException();
                if(process.ExitCode!=0) throw new IOException(errors.Result+" "+output.Result);
                return output.Result;
            }
        }

        public void Start(string path)
        {
            if(Enabled || !File.Exists(path)) return;
            PathName=path;
            stop.Reset();
            Status="正在检查 USB…";
            worker=new Thread(Watch){IsBackground=true,Name="AudioLink USB"};
            worker.Start();
        }
        void Watch()
        {
            var mapping=new UsbMapping(Run);
            do
            {
                // The stream has its own heartbeat. Avoid starting adb during calls or games.
                if(Status=="USB 已就绪" && streaming()) continue;
                try {Status=mapping.Check();}
                catch(Exception ex) {Status=UsbMapping.Error(ex.Message);}
            } while(!stop.WaitOne(3000));
            try {mapping.Release();}
            catch(Exception) {Status="未能清除转发，拔下数据线后重试。";return;}
            Status="ADB 未启用";
        }
        public void Stop() {stop.Set();}
        public void Dispose()
        {
            if(disposed) return;
            disposed=true;
            Stop();
            if(worker==null || worker.Join(3000)) stop.Dispose();
        }
    }
}
