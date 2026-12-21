using System;
using System.Runtime.InteropServices;

namespace MicLink
{
    // Owned by a single receiver. Access is serialized by the receiver's gate.
    // Keep scalar state, not a COM object, so the UI thread can restore audio
    // during tray exit even if a socket is blocked on a worker thread.
    sealed class LocalPlayback
    {
        string deviceId;
        bool originalMute;
        float originalLevel;
        public bool Active {get {return deviceId!=null;}}

        public static bool Supported(Endpoint source)
        {
            return source!=null && !String.IsNullOrEmpty(source.DeviceId) && !source.VirtualCable && !source.Steam;
        }
        public void Start(Endpoint source)
        {
            if(Active || !Supported(source)) return;
            using(var volume=new LoopbackSource.EndpointVolume(source.DeviceId))
            {
                originalMute=volume.Muted;
                originalLevel=volume.Level;
                deviceId=source.DeviceId;
                if(!originalMute) volume.Muted=true;
                if(!volume.Muted) throw new InvalidOperationException("设备未能静音");
            }
        }
        public void End(bool restore)
        {
            if(!Active) return;
            try
            {
                if(!restore) return;
                using(var volume=new LoopbackSource.EndpointVolume(deviceId))
                {
                    // Don't rewrite the volume unless something actually changed.
                    if(originalMute && !volume.Muted) volume.Muted=true;
                    if(Math.Abs(volume.Level-originalLevel)>.0001f) volume.Level=originalLevel;
                    if(volume.Muted!=originalMute) volume.Muted=originalMute;
                }
            }
            finally {deviceId=null;}
        }
    }

    sealed partial class LoopbackSource
    {
        [ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IVolume
        {
            void RegisterControlChangeNotify(IntPtr callback);
            void UnregisterControlChangeNotify(IntPtr callback);
            void GetChannelCount(out uint count);
            void SetMasterVolumeLevel(float db,IntPtr context);
            void SetMasterVolumeLevelScalar(float level,IntPtr context);
            void GetMasterVolumeLevel(out float db);
            void GetMasterVolumeLevelScalar(out float level);
            void SetChannelVolumeLevel(uint channel,float db,IntPtr context);
            void SetChannelVolumeLevelScalar(uint channel,float level,IntPtr context);
            void GetChannelVolumeLevel(uint channel,out float db);
            void GetChannelVolumeLevelScalar(uint channel,out float level);
            void SetMute([MarshalAs(UnmanagedType.Bool)] bool mute,IntPtr context);
            void GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
        }

        // Always address the endpoint that the user approved, even when the
        // default device changes while a phone is connected.
        internal sealed class EndpointVolume : IDisposable
        {
            IVolume volume;
            public EndpointVolume(string id)
            {
                IDevices devices=null;
                IDevice device=null;
                try
                {
                    devices=(IDevices)new Enumerator();
                    devices.GetDevice(id,out device);
                    Guid iid=typeof(IVolume).GUID;
                    object obj;
                    device.Activate(ref iid,23,IntPtr.Zero,out obj);
                    volume=(IVolume)obj;
                }
                finally { Release(device);Release(devices); }
            }
            public bool Muted
            {
                get { bool value;volume.GetMute(out value);return value; }
                set { volume.SetMute(value,IntPtr.Zero); }
            }
            public float Level
            {
                get {float value;volume.GetMasterVolumeLevelScalar(out value);return value;}
                set {volume.SetMasterVolumeLevelScalar(value,IntPtr.Zero);}
            }
            public void Dispose() { Release(volume);volume=null; }
        }
    }
}
