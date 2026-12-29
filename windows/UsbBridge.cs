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
        public const string Ready="USB 已就绪";
        const string Phone="tcp:43963", Pc="tcp:43961";
        readonly Func<string,string> run;
        string serial;
        bool owned;
        public string Model {get;private set;}

        // Only query the model once and only display it for the selected USB serial.
        string DeviceName()
        {
            try
            {
                foreach(var line in run("devices -l").Split('\n'))
                {
                    var fields=line.Split((char[])null,StringSplitOptions.RemoveEmptyEntries);
                    if(fields.Length<2 || fields[0]!=serial || fields[1]!="device") continue;
                    foreach(var field in fields)
                        if(field.StartsWith("model:",StringComparison.Ordinal))
                            return field.Substring(6).Replace('_',' ');
                }
            }
            catch(Exception) { /* Model display is optional. */ }
            return "";
        }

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
            if(String.IsNullOrEmpty(id) || id=="unknown") return "未识别手机？请将 USB 用途切换为「传输文件」。";
            if(serial==null) serial=id;
            if(serial!=id) return "已更换手机，请重新勾选 USB 直连。";
            string target=Target();
            if(Model==null) Model=DeviceName();
            if(target==Pc) return Ready;
            owned=false;
            if(target!=null) return "手机端口 43963 已被占用，请检查其他转发。";
            run("-d reverse --no-rebind "+Phone+" "+Pc);
            owned=true;
            return Ready;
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
                return "未识别手机？请将 USB 用途切换为「传输文件」。";
            return "请检查数据线、驱动和调试授权。";
        }
    }

    sealed class UsbSettings
    {
        readonly string file;
        public bool Enabled {get;private set;}
        public string PathName {get;private set;}

        public UsbSettings(string file)
        {
            this.file=file;
            try
            {
                var lines=File.ReadAllLines(file);
                if(lines.Length!=2) return;
                Enabled=lines[0]=="on";
                PathName=lines[1];
            }
            catch(IOException) {}
            catch(UnauthorizedAccessException) {}
        }

        public bool Save(bool enabled,string path)
        {
            Enabled=enabled;
            PathName=path;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllLines(file,new[]{enabled?"on":"off",path??""});
                return true;
            }
            catch(IOException) {return false;}
            catch(UnauthorizedAccessException) {return false;}
        }

        public static bool Valid(string path)
        {
            return !String.IsNullOrEmpty(path) && path.Length>3 && path[1]==':' &&
                (path[2]=='\\' || path[2]=='/') && File.Exists(path) &&
                String.Equals(Path.GetFileName(path),"adb.exe",StringComparison.OrdinalIgnoreCase);
        }

        public static string Find(string saved)
        {
            if(Valid(saved)) return saved;
            foreach(string root in new[]{AppDomain.CurrentDomain.BaseDirectory,@"C:\Android\sdk",
                Environment.GetEnvironmentVariable("ANDROID_HOME"),Environment.GetEnvironmentVariable("ANDROID_SDK_ROOT"),
                Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Android","Sdk")})
            {
                if(String.IsNullOrWhiteSpace(root) || !Path.IsPathRooted(root)) continue;
                string candidate=Path.Combine(root,"platform-tools","adb.exe");
                if(Valid(candidate)) return candidate;
            }
            foreach(string dir in (Environment.GetEnvironmentVariable("PATH")??"").Split(';'))
            {
                try {
                    string folder=dir.Trim().Trim('"');
                    if(!Path.IsPathRooted(folder)) continue;
                    string candidate=Path.Combine(folder,"adb.exe");
                    if(Valid(candidate)) return candidate;
                } catch(ArgumentException) {}
            }
            return null;
        }
    }

    sealed class UsbBridge : IDisposable
    {
        readonly ManualResetEvent stop=new ManualResetEvent(false);
        readonly Func<bool> streaming;
        Thread worker;
        bool disposed;
        string PathName;
        public const string Off="无需网络共享，手机需开启 USB 调试。";
        public volatile string Status=Off;
        public bool Ready {get {return Status==UsbMapping.Ready;}}
        public volatile string Model;
        public bool Enabled {get {return worker!=null && worker.IsAlive;}}

        public UsbBridge(Func<bool> active) {streaming=active;}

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
            Model=null;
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
                if(Ready && streaming()) continue;
                try {string state=mapping.Check();Model=mapping.Model;Status=state;}
                catch(Exception ex) {Status=UsbMapping.Error(ex.Message);}
            } while(!stop.WaitOne(3000));
            try {mapping.Release();}
            catch(Exception) {Status="未能清除转发，拔下数据线后重试。";return;}
            Status=Off;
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
