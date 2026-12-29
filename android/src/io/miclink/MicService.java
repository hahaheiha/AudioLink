package io.miclink;

import android.app.*;
import android.content.*;
import android.content.pm.ServiceInfo;
import android.media.*;
import android.net.wifi.WifiManager;
import android.os.*;
import java.io.*;

public final class MicService extends Service {
    static final String STOP="io.miclink.STOP", MUTE="io.miclink.MUTE", SILENCE="io.miclink.SILENCE";
    static final String LANGUAGE="io.miclink.LANGUAGE";
    static final String CHANNEL="transmission";
    static volatile boolean running, live, muted, silenced;
    static volatile int mode=Link.MIC, speakerPeak;
    private Link link;
    private static volatile Transport currentRoute=Transport.LAN;
    static Transport route() {return currentRoute;}
    static String destination() {
        Transport transport=route();
        return Lang.t(transport.label)+(transport==Transport.DIRECT?"":" · "+host);
    }
    static volatile long lastAudio;
    static boolean microphone() { return (mode&Link.MIC)!=0; }
    static boolean speaker() { return (mode&Link.SPEAKER)!=0; }
    static String label(int m) { return m==Link.MIC?"手机麦克风":m==Link.SPEAKER?"手机扬声器":"双向传音"; }
    static volatile String title="等待连接", host="", code="";
    private static volatile int retry;
    private static volatile String[] effects;
    private static volatile int echoStatus=Link.ECHO_OFF;
    static void loadLanguage(Context context) {
        String code=context.getSharedPreferences("interface",MODE_PRIVATE).getString("language",Lang.AUTO);
        Lang.select(code,java.util.Locale.getDefault());
    }
    static String displayTitle() {
        String text=title;
        return Lang.t(text)+("正在重连  ·  ".equals(text)?Integer.toString(retry):"");
    }
    static String description() {
        if (!microphone()) return Lang.t("电脑声音  ·  48 kHz 立体声");
        String[] enabled=effects;
        if (enabled==null) return Lang.t(micProfile)+(echoStatus==Link.ECHO_ON?Lang.t("  ·  手机回声消除"):
                echoStatus==Link.ECHO_FAILED?Lang.t("  ·  回声消除不可用"):"");
        if (enabled.length==0) return Lang.t("通话语音  ·  ")+Lang.t("未检测到已启用的系统音效");
        StringBuilder result=new StringBuilder(Lang.t("通话语音  ·  ")).append(Lang.t("已开启"));
        for (int i=0;i<enabled.length;i++) {
            if (i>0) result.append(Lang.t("、"));
            result.append(Lang.t(enabled[i]));
        }
        return result.toString();
    }
    private boolean preferVoice;
    private static volatile String micProfile="";
    static volatile int peak;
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
                .setSmallIcon(R.drawable.mic).setContentTitle("AudioLink  ·  "+displayTitle())
                .setContentText(live && microphone()?Lang.t(micProfile)+"   ·   "+destination():destination()+Lang.t("   ·   点按查看连接")).setOnlyAlertOnce(true)
                .setContentIntent(home).setOngoing(true).setCategory(Notification.CATEGORY_SERVICE);
        if (live && microphone()) b.addAction(new Notification.Action.Builder(null,muted?Lang.t("开启麦克风"):Lang.t("麦克风静音"),action(MUTE)).build());
        if (live && speaker()) b.addAction(new Notification.Action.Builder(null,silenced?Lang.t("恢复播放"):Lang.t("播放静音"),action(SILENCE)).build());
        b.addAction(new Notification.Action.Builder(null,Lang.t("停止"),action(STOP)).build());
        return b.build();
    }

    private void state(String text) {
        if (ending) return;
        title=text;
        ui.post(() -> { if (!ending) notifications.notify(7,notification()); });
    }

    private void updateChannel() {
        notifications.createNotificationChannel(new NotificationChannel(CHANNEL,Lang.t("音频传输"),
                NotificationManager.IMPORTANCE_LOW));
    }

    @Override public int onStartCommand(Intent intent,int flags,int id) {
        String verb=intent==null?STOP:intent.getAction();
        if (LANGUAGE.equals(verb)) {
            if (running && !ending) {
                loadLanguage(this);
                updateChannel();
                notifications.notify(7,notification());
            } else stopSelf();
        } else if (STOP.equals(verb)) {
            finish("已停止");
        } else if (MUTE.equals(verb) || SILENCE.equals(verb)) {
            if (live) {
                if (MUTE.equals(verb) && microphone()) muted=!muted;
                if (SILENCE.equals(verb) && speaker()) silenced=!silenced;
                state(label(mode));
            } else if (!running) stopSelf();
        } else if (!running && !ending) {
            mode=intent.getIntExtra("mode",Link.MIC);
            Transport transport=(Transport)intent.getSerializableExtra("transport");
            if (transport==null) {stopSelf();return START_NOT_STICKY;}
            currentRoute=transport;
            link=new Link(mode,transport);
            running=true;
            preferVoice=intent.getBooleanExtra("voice",false);
            host=intent.getStringExtra("address");
            title="正在连接";
            muted=silenced=false;
            notifications=getSystemService(NotificationManager.class);
            loadLanguage(this);
            updateChannel();
            try {
                if (Build.VERSION.SDK_INT>=30) {
                    int types=(microphone()?ServiceInfo.FOREGROUND_SERVICE_TYPE_MICROPHONE:0)
                            |(speaker()?ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PLAYBACK:0);
                    startForeground(7,notification(),types);
                } else if (Build.VERSION.SDK_INT==29 && mode==Link.SPEAKER) {
                    startForeground(7,notification(),ServiceInfo.FOREGROUND_SERVICE_TYPE_MEDIA_PLAYBACK);
                } else startForeground(7,notification());
                cpu=getSystemService(PowerManager.class).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK,"AudioLink:audio");
                cpu.acquire();
                WifiManager manager=getApplicationContext().getSystemService(WifiManager.class);
                if (transport.usesLan() && manager!=null) {
                    wifi=manager.createWifiLock(WifiManager.WIFI_MODE_FULL_HIGH_PERF,"AudioLink:wifi");
                    wifi.acquire();
                }
                worker=new Thread(this::transmit,"miclink-stream");
                worker.start();
            } catch (RuntimeException e) { finish("请检查权限并在应用前台连接"); }
        }
        return START_NOT_STICKY;
    }

    private void transmit() {
        Transport transport=link.route();
        boolean connected=false;
        int attempts=0;
        while (!ending) {
            echoStatus=Link.ECHO_OFF;
            try (PhoneEcho echo=mode==Link.BOTH?new PhoneEcho(()->EchoLibraries.load(getApplicationContext())):null;
                 Playback player=speaker()?new Playback(getSystemService(AudioManager.class),echo):null) {
                link.run(host,Build.MODEL,new Link.Listener() {
                    public void pairing(String digits) {
                        currentRoute=link.route();
                        code=digits;
                        state("等待电脑确认");
                    }
                    public void ready(OutputStream out) throws IOException {
                        currentRoute=link.route();
                        code="";
                        if (ending) return;
                        if (player!=null) player.start();
                        if (microphone()) record(out,player,echo);
                        else {
                            live=true;
                            state(label(mode));
                            while (!ending) {
                                out.write(2);
                                SystemClock.sleep(180);
                            }
                            out.write(Link.STOP);
                            out.flush();
                        }
                    }
                    public void echo(boolean enabled) {
                        if (echo!=null && !ending) echo.request(enabled);
                    }
                    public void play(byte[] pcm) throws IOException {
                        if (ending || player==null) return;
                        player.write(pcm,silenced);
                        int max=0;
                        for (int i=0;i<pcm.length;i+=2)
                            max=Math.max(max,Math.abs((pcm[i+1]<<8)|(pcm[i]&255)));
                        speakerPeak=max;
                        lastAudio=SystemClock.elapsedRealtime();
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
                peak=speakerPeak=0;
                if (++attempts>(connected?50:transport.initialRetries)) {
                    ui.post(() -> finish(transport.error));
                    return;
                }
                retry=attempts;
                state("正在重连  ·  ");
                try { Thread.sleep(Math.min(2000,attempts*500)); }
                catch (InterruptedException stop) { return; }
            }
        }
    }

    private void record(OutputStream stream,Playback player,PhoneEcho echo) throws IOException {
        android.os.Process.setThreadPriority(android.os.Process.THREAD_PRIORITY_AUDIO);
        final int min=AudioRecord.getMinBufferSize(48000,AudioFormat.CHANNEL_IN_MONO,AudioFormat.ENCODING_PCM_16BIT);
        if (min<=0) throw new Link.End("设备不支持 48 kHz 录音");
        // Leave room for a short blocked socket write without losing captured samples.
        // Each blocking read still requests just one 10 ms frame.
        try (Capture capture=Capture.open(preferVoice,Math.max(min*2,Link.FRAME*24))) {
            AudioRecord recorder=capture.recorder;
            if (ending) return;
            micProfile=capture.profile(preferVoice);
            effects=capture.voice?capture.enabledEffects():null;
            link.reportProfile(stream,capture.voice,preferVoice);
            live=true;
            state(label(mode));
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
                if (echo!=null && !capture.voice) {
                    int status=echo.filter(samples,player,silence);
                    if (status!=echoStatus) {
                        stream.write(status);
                        echoStatus=status;
                    }
                }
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
        if (live && link!=null) ui.postDelayed(link::close,350);
        else if (link!=null) {
            link.close();
            if (worker!=null) worker.interrupt();
        }
        if (wifi!=null && wifi.isHeld()) wifi.release();
        if (cpu!=null && cpu.isHeld()) cpu.release();
        stopForeground(STOP_FOREGROUND_REMOVE);
        live=running=false;
        code=host=micProfile="";
        effects=null;
        peak=speakerPeak=0;
        title=reason;
        stopSelf();
    }
    @Override public void onDestroy() {
        finish("已停止");
        super.onDestroy();
    }
}
