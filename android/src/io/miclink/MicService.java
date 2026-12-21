package io.miclink;

import android.app.*;
import android.content.*;
import android.media.*;
import android.net.wifi.WifiManager;
import android.os.*;
import java.io.*;

public final class MicService extends Service {
    static final String STOP="io.miclink.STOP", MUTE="io.miclink.MUTE";
    static final String CHANNEL="transmission";
    static volatile boolean running, live, muted;
    static volatile String title="等待连接", host="", code="", processing="";
    private boolean preferVoice;
    static volatile int peak;
    private final Link link=new Link();
    private PowerManager.WakeLock cpu;
    private WifiManager.WifiLock wifi;
    private NotificationManager notifications;
    private volatile boolean ending;
    private Thread worker;
    private final Handler ui=new Handler(Looper.getMainLooper());

    @Override public IBinder onBind(Intent intent) { return null; }

    private PendingIntent action(String action) {
        Intent intent=new Intent(this,MicService.class).setAction(action);
        return PendingIntent.getService(this,0,intent,PendingIntent.FLAG_IMMUTABLE);
    }

    private Notification notification() {
        PendingIntent home=PendingIntent.getActivity(this,0,new Intent(this,MainActivity.class),
                PendingIntent.FLAG_IMMUTABLE);
        Notification.Builder b=new Notification.Builder(this,CHANNEL)
                .setSmallIcon(R.drawable.mic).setContentTitle("MicLink  ·  "+title)
                .setContentText(host+"   ·   点按查看连接").setOnlyAlertOnce(true)
                .setContentIntent(home).setOngoing(true).setCategory(Notification.CATEGORY_SERVICE);
        if (live) b.addAction(new Notification.Action.Builder(null,muted?"取消静音":"静音",action(MUTE)).build());
        b.addAction(new Notification.Action.Builder(null,"停止",action(STOP)).build());
        return b.build();
    }

    private void state(String text) {
        if (ending) return;
        title=text;
        ui.post(() -> { if (!ending) notifications.notify(7,notification()); });
    }

    @Override public int onStartCommand(Intent intent,int flags,int id) {
        String verb=intent==null?STOP:intent.getAction();
        if (STOP.equals(verb)) {
            finish("已停止");
        } else if (MUTE.equals(verb)) {
            if (live) {
                muted=!muted;
                state(muted?"麦克风已静音":"正在传音");
            } else if (!running) stopSelf();
        } else if (!running && !ending) {
            running=true;
            preferVoice=intent.getBooleanExtra("voice",false);
            host=intent.getStringExtra("address");
            title="正在连接";
            muted=false;
            notifications=getSystemService(NotificationManager.class);
            notifications.createNotificationChannel(new NotificationChannel(CHANNEL,"麦克风连接",
                    NotificationManager.IMPORTANCE_LOW));
            try {
                startForeground(7,notification());
                cpu=getSystemService(PowerManager.class).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK,"MicLink:audio");
                cpu.acquire();
                WifiManager manager=getApplicationContext().getSystemService(WifiManager.class);
                if (manager!=null) {
                    wifi=manager.createWifiLock(WifiManager.WIFI_MODE_FULL_HIGH_PERF,"MicLink:wifi");
                    wifi.acquire();
                }
                worker=new Thread(this::transmit,"miclink-stream");
                worker.start();
            } catch (RuntimeException e) { finish("请授权麦克风并从前台启动"); }
        }
        return START_NOT_STICKY;
    }

    private void transmit() {
        boolean connected=false;
        int attempts=0;
        while (!ending) {
            try {
                link.run(host,Build.MODEL,new Link.Listener() {
                    public void pairing(String digits) {
                        code=digits;
                        state("等待电脑确认");
                    }
                    public void ready(OutputStream out) throws IOException {
                        code="";
                        if (!ending) record(out);
                    }
                });
            } catch (Link.End e) {
                ui.post(() -> finish(e.getMessage()));
                return;
            } catch (Exception e) {
                if (ending) return;
                if (live) { connected=true; attempts=0; }
                live=false;
                code="";
                peak=0;
                if (++attempts>(connected?50:3)) {
                    ui.post(() -> finish("连接失败，请检查网络和电脑防火墙"));
                    return;
                }
                state("正在重连  ·  "+attempts);
                try { Thread.sleep(Math.min(2000,attempts*500)); }
                catch (InterruptedException stop) { return; }
            }
        }
    }

    private void record(OutputStream stream) throws IOException {
        android.os.Process.setThreadPriority(android.os.Process.THREAD_PRIORITY_AUDIO);
        final int min=AudioRecord.getMinBufferSize(48000,AudioFormat.CHANNEL_IN_MONO,AudioFormat.ENCODING_PCM_16BIT);
        if (min<=0) throw new Link.End("设备不支持 48 kHz 录音");
        try (Capture capture=Capture.open(preferVoice,Math.max(min*2,Link.FRAME*6))) {
            AudioRecord recorder=capture.recorder;
            if (ending) return;
            processing=capture.describe(preferVoice);
            live=true;
            state(muted?"麦克风已静音":"正在传音");
            byte[] pcm=new byte[Link.FRAME+1];
            short[] samples=new short[Link.FRAME/2];
            pcm[0]=Link.AUDIO;
            while (!ending) {
                int pos=0;
                while (pos<samples.length) {
                    int count=recorder.read(samples,pos,samples.length-pos,AudioRecord.READ_BLOCKING);
                    if (count<=0) throw new IOException("录音中断");
                    pos+=count;
                }
                if (ending) break;
                boolean silence=muted;
                int amplitude=0;
                for (int i=0;i<samples.length;i++) {
                    int value=silence?0:samples[i];
                    pcm[i*2+1]=(byte)value;
                    pcm[i*2+2]=(byte)(value>>8);
                    amplitude=Math.max(amplitude,Math.abs(value));
                }
                peak=amplitude;
                stream.write(pcm);
            }
            stream.write(Link.STOP);
            stream.flush();
        } catch (IllegalStateException | SecurityException | IllegalArgumentException | UnsupportedOperationException e) {
            throw new Link.End("麦克风不可用，请检查权限或其他录音应用");
        }
    }

    private void finish(String reason) {
        if (ending) return;
        ending=true;
        // Let the capture thread signal an intentional stop, with a hard deadline
        // in case the network write is blocked.
        if (live) ui.postDelayed(link::close,350);
        else {
            link.close();
            if (worker!=null) worker.interrupt();
        }
        if (wifi!=null && wifi.isHeld()) wifi.release();
        if (cpu!=null && cpu.isHeld()) cpu.release();
        stopForeground(STOP_FOREGROUND_REMOVE);
        live=running=false;
        code=host=processing="";
        peak=0;
        title=reason;
        stopSelf();
    }
    @Override public void onDestroy() {
        finish("已停止");
        super.onDestroy();
    }
}
