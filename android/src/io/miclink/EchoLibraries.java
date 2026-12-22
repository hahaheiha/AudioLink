package io.miclink;

import android.content.Context;
import android.os.Build;
import android.os.Process;
import java.io.*;

/** Optional, signed APK assets keep the basic app installable on 32-bit devices. */
final class EchoLibraries {
    private static boolean loaded;
    static synchronized void load(Context context) throws IOException {
        if (loaded) return;
        if (!Process.is64Bit() || Build.SUPPORTED_64_BIT_ABIS.length==0)
            throw new IOException("64-bit WebRTC unavailable");
        String abi=Build.SUPPORTED_64_BIT_ABIS[0];
        File dir=new File(context.getCodeCacheDir(),"echo-"+abi);
        if (!dir.isDirectory() && !dir.mkdirs()) throw new IOException("Cannot create echo directory");
        for (String name:new String[]{"libc++_shared.so","libwebrtc-audio-processing-2.so","libphoneecho.so"}) {
            File dest=new File(dir,name);
            File temp=File.createTempFile("aec",".tmp",dir);
            try {
                try (InputStream in=context.getAssets().open("echo/"+abi+"/"+name);
                     FileOutputStream out=new FileOutputStream(temp)) {
                    if (!temp.setReadOnly()) throw new IOException("Cannot protect native library");
                    byte[] bytes=new byte[32768];
                    for (int n;(n=in.read(bytes))!=-1;) out.write(bytes,0,n);
                }
                if (!temp.renameTo(dest)) throw new IOException("Cannot publish native library");
                System.load(dest.getAbsolutePath());
            } finally { if (temp.exists()) temp.delete(); }
        }
        loaded=true;
    }
}
