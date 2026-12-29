package io.miclink;

import android.Manifest;
import android.app.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.graphics.*;
import android.graphics.drawable.GradientDrawable;
import android.net.wifi.WifiManager;
import android.os.*;
import android.provider.Settings;
import android.text.InputType;
import android.view.*;
import android.widget.*;
import java.util.*;

public final class MainActivity extends Activity {
    private static final int INK=0xff14243a,GRAY=0xff56667d,BLUE=0xff215ae1,GREEN=0xff54e6bc,
            LIGHT=0xffe6edfc,BG=0xfff6f8fd;
    private final Handler handler=new Handler(Looper.getMainLooper());
    private final Map<String,Discovery.Peer> seen=new LinkedHashMap<>();
    private Discovery scan;
    private final Button[] routes=new Button[2];
    private boolean direct;
    private Transport targetTransport;
    private LinearLayout network,usb;
    private WifiManager.MulticastLock multicast;
    private TextView status,detail,hint,processing,modeHint,voiceHint,format;
    private Button mute,stop,battery,silence;
    private final Button[] modes=new Button[3];
    private int mode=Link.MIC;
    private Switch voice;
    private LinearLayout list,idle;
    private EditText manual;
    private String target="";
    private Meter meter,playMeter;
    private boolean visible;
    private int dp(int n) { return Math.round(n*getResources().getDisplayMetrics().density); }
    private GradientDrawable shape(int color,int radius) {
        GradientDrawable g=new GradientDrawable();
        g.setColor(color);g.setCornerRadius(dp(radius));return g;
    }
    private LinearLayout box(LinearLayout parent) {
        LinearLayout box=new LinearLayout(this);
        box.setOrientation(LinearLayout.VERTICAL);
        if (parent!=null) parent.addView(box,-1,-2);
        return box;
    }
    private TextView text(LinearLayout parent,String s,int size,int color,boolean bold) {
        TextView v=new TextView(this);
        v.setText(s);v.setTextSize(size);v.setTextColor(color);
        if (bold) v.setTypeface(Typeface.DEFAULT_BOLD);
        v.setPadding(0,dp(5),0,dp(5));parent.addView(v,-1,-2);
        return v;
    }
    private Button button(LinearLayout parent,String s,boolean primary,View.OnClickListener cb) {
        Button b=new Button(this);
        b.setAllCaps(false);b.setText(s);b.setTextSize(15);b.setTypeface(Typeface.DEFAULT_BOLD);
        b.setTextColor(primary?Color.WHITE:BLUE);b.setBackground(shape(primary?BLUE:LIGHT,12));
        b.setStateListAnimator(null);b.setOnClickListener(cb);
        b.setPadding(dp(12),dp(9),dp(12),dp(9));
        LinearLayout.LayoutParams params=new LinearLayout.LayoutParams(-1,-2);
        params.topMargin=dp(10);parent.addView(b,params);return b;
    }
    private final class Meter extends View {
        private final Paint paint=new Paint(Paint.ANTI_ALIAS_FLAG);
        private float value;
        private final boolean playback;
        Meter(boolean playback) { super(MainActivity.this); this.playback=playback; }
        @Override protected void onDraw(Canvas canvas) {
            int peak=playback?(SystemClock.elapsedRealtime()-MicService.lastAudio>250?0:MicService.speakerPeak):MicService.peak;
            double db=20*Math.log10(Math.max(1,peak)/32768.0);
            value=MicService.live && !(playback?MicService.silenced:MicService.muted)?Math.max(value*.78f,(float)(1+db/54)):0;
            int tint=playback?0xff85baff:GREEN;
            paint.setTextSize(dp(12));paint.setColor(tint);
            canvas.drawText(playback?Lang.t("电脑声音"):Lang.t("麦克风"),0,getHeight()/2f+dp(4),paint);
            float width=(getWidth()-dp(62))/30f;
            for (int i=0;i<30;i++) {
                paint.setColor(i<value*30?tint:0xff32465e);
                float x=dp(62)+i*width;
                canvas.drawRoundRect(x,dp(8),x+width*.62f,getHeight()-dp(7),dp(2),dp(2),paint);
            }
        }
    }
    @Override public void onCreate(Bundle saved) {
        super.onCreate(saved);
        MicService.loadLanguage(this);
        ScrollView scroll=new ScrollView(this);
        scroll.setBackgroundColor(BG);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR);
        scroll.setOnApplyWindowInsetsListener((v,insets)->{
            v.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),
                    insets.getSystemWindowInsetRight(),insets.getSystemWindowInsetBottom());
            return insets;
        });
        LinearLayout page=box(null);page.setPadding(dp(22),dp(16),dp(22),dp(30));
        scroll.addView(page,-1,-2);
        LinearLayout header=box(page);
        header.setOrientation(LinearLayout.HORIZONTAL);
        header.setGravity(Gravity.CENTER_VERTICAL);
        TextView brand=text(header,"AudioLink",28,INK,true);
        brand.setLayoutParams(new LinearLayout.LayoutParams(0,-2,1));
        brand.setSingleLine();
        brand.setAutoSizeTextTypeUniformWithConfiguration(16,28,1,android.util.TypedValue.COMPLEX_UNIT_SP);
        Button language=button(header,Lang.t("语言")+" ▾",false,v->chooseLanguage());
        language.setLayoutParams(new LinearLayout.LayoutParams(-2,-2));
        language.setContentDescription("语言 / Language");
        text(page,Lang.t("手机麦克风   /   手机扬声器"),14,GRAY,false).setPadding(0,0,0,dp(16));
        LinearLayout hero=box(page);hero.setBackground(shape(INK,20));
        hero.setPadding(dp(19),dp(16),dp(19),dp(16));
        status=text(hero,Lang.t("等待连接"),23,Color.WHITE,true);
        detail=text(hero,"",14,0xffc0cfe6,false);
        meter=new Meter(false);hero.addView(meter,-1,dp(34));
        playMeter=new Meter(true);hero.addView(playMeter,-1,dp(34));
        format=text(hero,"",13,0xffc0cfe6,false);
        processing=text(page,"",14,GRAY,false);
        mute=button(page,Lang.t("静音"),true,v->command(MicService.MUTE));
        silence=button(page,Lang.t("播放静音"),true,v->command(MicService.SILENCE));
        stop=button(page,Lang.t("停止连接"),false,v->command(MicService.STOP));
        idle=box(page);idle.setPadding(0,dp(16),0,0);
        text(idle,Lang.t("手机用途"),17,INK,true);
        LinearLayout row=box(idle);row.setOrientation(LinearLayout.HORIZONTAL);
        String[] titles={Lang.t("麦克风"),Lang.t("扬声器"),Lang.t("双向")};
        for (int i=0;i<3;i++) {
            final int selected=i+1;
            Button b=modes[i]=button(row,titles[i],false,v->choose(selected));
            b.setPadding(dp(1),0,dp(1),0);
            b.setAutoSizeTextTypeUniformWithConfiguration(11,15,1,android.util.TypedValue.COMPLEX_UNIT_SP);
            LinearLayout.LayoutParams params=new LinearLayout.LayoutParams(0,dp(46),1);
            if (i>0) params.leftMargin=dp(6);
            b.setLayoutParams(params);
        }
        modeHint=text(idle,"",14,GRAY,false);
        modeHint.setPadding(0,dp(10),0,dp(12));
        voice=new Switch(this);
        voice.setText(Lang.t("通话语音"));
        voice.setTextSize(17);voice.setTextColor(INK);
        voice.setTypeface(Typeface.DEFAULT_BOLD);
        voice.setChecked(getPreferences(MODE_PRIVATE).getBoolean("voice",false));
        idle.addView(voice,-1,dp(48));
        voiceHint=text(idle,"",14,GRAY,false);
        voiceHint.setPadding(0,0,0,dp(14));
        voice.setOnCheckedChangeListener((view,enabled)->{
            getPreferences(MODE_PRIVATE).edit().putBoolean("voice",enabled).apply();
            voiceHint.setText(modeDescription(enabled));
        });
        voiceHint.setText(modeDescription(voice.isChecked()));
        choose(getPreferences(MODE_PRIVATE).getInt("mode",Link.MIC));
        text(idle,Lang.t("连接方式"),17,INK,true);
        LinearLayout paths=box(idle);paths.setOrientation(LinearLayout.HORIZONTAL);
        String[] labels={"网络连接","USB 直连"};
        for (int i=0;i<labels.length;i++) {
            final boolean selectDirect=i==1;
            Button b=routes[i]=button(paths,Lang.t(labels[i]),false,v->selectPath(selectDirect));
            b.setPadding(dp(2),0,dp(2),0);
            b.setAutoSizeTextTypeUniformWithConfiguration(10,15,1,android.util.TypedValue.COMPLEX_UNIT_SP);
            LinearLayout.LayoutParams params=new LinearLayout.LayoutParams(0,dp(46),1);
            if(i!=0) params.leftMargin=dp(6);
            b.setLayoutParams(params);
        }
        usb=box(idle);
        text(usb,Lang.t("用数据线连接，开启手机 USB 调试并授权可信电脑。在电脑勾选「USB 直连」即可，无需共享网络。"),14,GRAY,false);
        button(usb,Lang.t("连接电脑"),true,v->requestConnection(Transport.LOOPBACK,Transport.DIRECT));
        button(usb,Lang.t("打开开发者选项"),false,v->openUsbSettings(true));
        network=box(idle);
        text(network,Lang.t("可用同一局域网或 USB 网络共享。共享时电脑上网可能消耗手机流量。"),14,GRAY,false);
        hint=text(network,Lang.t("正在搜索，请打开电脑端 AudioLink。"),14,GRAY,false);
        list=box(network);
        button(network,Lang.t("重新搜索"),false,v->{
            if (scan!=null && scan.isAlive()) scan.refresh(); else beginSearch();
            Toast.makeText(this,Lang.t("正在搜索电脑"),Toast.LENGTH_SHORT).show();
        });
        button(network,Lang.t("打开网络共享设置"),false,v->openUsbSettings(false));
        text(network,Lang.t("手动连接"),17,INK,true).setPadding(0,dp(22),0,dp(5));
        manual=new EditText(this);
        manual.setSingleLine();manual.setTextSize(16);
        manual.setHint(Lang.t("输入电脑 IPv4 地址"));
        manual.setText(getPreferences(MODE_PRIVATE).getString("last",""));
        manual.setInputType(InputType.TYPE_CLASS_PHONE);
        manual.setKeyListener(android.text.method.DigitsKeyListener.getInstance("0123456789."));
        network.addView(manual,-1,dp(50));
        button(network,Lang.t("连接此地址"),true,v->connectManual(manual.getText().toString().trim()));
        selectPath(getPreferences(MODE_PRIVATE).getBoolean("direct",false));
        text(page,Lang.t("锁屏传音"),17,INK,true).setPadding(0,dp(24),0,dp(4));
        text(page,Lang.t("请允许后台运行，并将 AudioLink 的电池用量设为「无限制」。接通后即可锁屏，通知栏可静音或停止。"),14,GRAY,false);
        battery=button(page,Lang.t("打开电池设置"),false,v->{
            try { startActivity(new Intent(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS)); }
            catch (ActivityNotFoundException ex) { appSettings(); }
        });
        setContentView(scroll);
        if (saved!=null) {
            target=saved.getString("target","");
            targetTransport=(Transport)saved.getSerializable("targetTransport");
            manual.setText(saved.getString("manual",manual.getText().toString()));
        }
    }

    @Override protected void onSaveInstanceState(Bundle state) {
        super.onSaveInstanceState(state);state.putString("target",target);state.putSerializable("targetTransport",targetTransport);
        state.putString("manual",manual.getText().toString());
    }
    private void chooseLanguage() {
        SharedPreferences prefs=getSharedPreferences("interface",MODE_PRIVATE);
        String[] codes={Lang.AUTO,Lang.ZH,Lang.EN};
        int current=Arrays.asList(codes).indexOf(prefs.getString("language",Lang.AUTO));
        new AlertDialog.Builder(this).setTitle("语言 / Language")
            .setSingleChoiceItems(new String[]{Lang.t("跟随系统"),"简体中文","English"},current,(dialog,index)->{
                dialog.dismiss();
                if (index==current) return;
                prefs.edit().putString("language",codes[index]).apply();
                MicService.loadLanguage(this);
                if (MicService.running) command(MicService.LANGUAGE);
                recreate();
            }).show();
    }
    private void appSettings() {
        startActivity(new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
                android.net.Uri.parse("package:"+getPackageName())));
    }
    private String modeDescription(boolean enabled) {
        return enabled?Lang.t("当前模式 · 通话语音\n按手机能力启用降噪、回声消除和自动增益。"):Lang.t("当前模式 · 普通麦克风\n沿用手机默认录音处理，建议游戏语音使用。");
    }
    private void choose(int selected) {
        mode=selected;
        getPreferences(MODE_PRIVATE).edit().putInt("mode",mode).apply();
        for(int i=0;i<modes.length;i++) {
            boolean active=mode==i+1;
            modes[i].setSelected(active);
            modes[i].setBackground(shape(active?BLUE:LIGHT,11));
            modes[i].setTextColor(active?Color.WHITE:BLUE);
        }
        voice.setVisibility(mode==Link.SPEAKER?View.GONE:View.VISIBLE);
        voiceHint.setVisibility(voice.getVisibility());
        modeHint.setText(mode==Link.MIC?Lang.t("手机收音，发送给电脑上的语音应用。"):
            mode==Link.SPEAKER?Lang.t("在手机上听电脑声音，无需麦克风权限。音量用手机媒体音量键调节。"):
            Lang.t("外放时可在电脑端开启回声消除。戴耳机时建议关闭。"));
        meters(mode);
    }
    private void meters(int selected) {
        meter.setVisibility((selected&Link.MIC)!=0?View.VISIBLE:View.GONE);
        playMeter.setVisibility((selected&Link.SPEAKER)!=0?View.VISIBLE:View.GONE);
        format.setText("48 kHz    /    16 bit    ·    "+(selected==Link.MIC?Lang.t("单声道"):selected==Link.SPEAKER?Lang.t("立体声"):Lang.t("单声道录音 + 立体声播放")));
    }
    private void command(String action) {
        startService(new Intent(this,MicService.class).setAction(action));
    }
    private void selectPath(boolean useDirect) {
        direct=useDirect;
        getPreferences(MODE_PRIVATE).edit().putBoolean("direct",direct).apply();
        for(int i=0;i<routes.length;i++) {
            boolean active=direct==(i==1);
            routes[i].setSelected(active);
            routes[i].setBackground(shape(active?BLUE:LIGHT,11));
            routes[i].setTextColor(active?Color.WHITE:BLUE);
        }
        network.setVisibility(direct?View.GONE:View.VISIBLE);
        usb.setVisibility(direct?View.VISIBLE:View.GONE);
        seen.clear();renderList();
        if (visible) beginSearch();
    }
    private void openUsbSettings(boolean debugging) {
        try {
            Intent settings=new Intent(Settings.ACTION_APPLICATION_DEVELOPMENT_SETTINGS);
            if(!debugging)
                settings=new Intent().setClassName("com.android.settings","com.android.settings.TetherSettings");
            startActivity(settings);
        } catch (ActivityNotFoundException | SecurityException unsupported) {
            try { startActivity(new Intent(Settings.ACTION_SETTINGS)); }
            catch (ActivityNotFoundException | SecurityException ignored) {}
        }
    }
    private void connectManual(String ip) {
        if (MicService.running) return;
        if (!android.util.Patterns.IP_ADDRESS.matcher(ip).matches() || ip.contains(":") ||
                ip.startsWith("0.") || ip.startsWith("127.") || Integer.parseInt(ip.split("\\.")[0])>=224) {
            Toast.makeText(this,Lang.t("请输入有效的电脑 IPv4 地址"),Toast.LENGTH_SHORT).show();return;
        }
        try {
            requestConnection(ip,Transport.network(java.net.InetAddress.getByName(ip)));
        } catch(java.io.IOException | SecurityException ex) {
            Toast.makeText(this,Lang.t("连接失败，请检查网络和电脑防火墙"),Toast.LENGTH_SHORT).show();
        }
    }
    private void requestConnection(String ip,Transport path) {
        if(MicService.running) return;
        target=ip;
        targetTransport=path;
        ArrayList<String> ask=new ArrayList<>();
        if (mode!=Link.SPEAKER && checkSelfPermission(Manifest.permission.RECORD_AUDIO)!=PackageManager.PERMISSION_GRANTED)
            ask.add(Manifest.permission.RECORD_AUDIO);
        if (Build.VERSION.SDK_INT>=33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)!=PackageManager.PERMISSION_GRANTED)
            ask.add(Manifest.permission.POST_NOTIFICATIONS);
        if (!ask.isEmpty()) requestPermissions(ask.toArray(new String[0]),7);
        else launch();
    }
    @Override public void onRequestPermissionsResult(int req,String[] names,int[] result) {
        super.onRequestPermissionsResult(req,names,result);
        if (req!=7) return;
        if (mode==Link.SPEAKER || checkSelfPermission(Manifest.permission.RECORD_AUDIO)==PackageManager.PERMISSION_GRANTED) launch();
        else new AlertDialog.Builder(this).setMessage(Lang.t("需要麦克风权限才能传音。"))
                .setPositiveButton(Lang.t("去设置"),(dialog,id)->appSettings()).setNegativeButton(Lang.t("取消"),null).show();
    }
    private void launch() {
        if (target.isEmpty() || targetTransport==null) return;
        if(targetTransport!=Transport.DIRECT) {
            getPreferences(MODE_PRIVATE).edit().putString("last",target).apply();
            manual.setText(target);
        }
        startForegroundService(new Intent(this,MicService.class).putExtra("address",target)
                .putExtra("mode",mode).putExtra("voice",voice.isChecked()).putExtra("transport",targetTransport));
    }
    private void beginSearch() {
        if (scan!=null) scan.shutdown();
        updateMulticast();
        if(direct || !visible) return;
        scan=new Discovery(peer->handler.post(()->{
            if (!visible || direct) return;
            Discovery.Peer old=seen.put(peer.ip,peer);
            if (old==null || peer.transport!=old.transport || !peer.name.equals(old.name)) renderList();
        }));
        scan.start();
    }
    private void renderList() {
        list.removeAllViews();
        hint.setText(Lang.t(seen.isEmpty()?"正在搜索，请打开电脑端 AudioLink。":"点选电脑，在电脑弹窗确认后自动传音。"));
        for (Discovery.Peer peer:seen.values()) {
            Button b=button(list,peer.name+"   ·   "+Lang.t(peer.transport.label)+"\n"+peer.ip,true,
                    v->requestConnection(peer.ip,peer.transport));
            b.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        }
    }
    private final Runnable tick=new Runnable() {
        public void run() {
            boolean active=MicService.running,live=MicService.live;
            String shown=MicService.code;
            status.setText(shown.isEmpty()?MicService.displayTitle():Lang.t("配对码   ")+shown);
            detail.setText(!active?Lang.t(direct?"USB 直连":"网络连接"):!shown.isEmpty()?
                    Lang.t("请核对配对码，在电脑上点「允许连接」。"):MicService.destination()+Lang.t("   ·   TLS 加密连接"));
            meters(active?MicService.mode:mode);
            meter.invalidate();playMeter.invalidate();
            idle.setVisibility(active?View.GONE:View.VISIBLE);
            processing.setVisibility(live?View.VISIBLE:View.GONE);
            processing.setText((MicService.microphone()?Lang.t("当前模式 · "):"")+MicService.description());
            stop.setVisibility(active?View.VISIBLE:View.GONE);
            mute.setVisibility(live && MicService.microphone()?View.VISIBLE:View.GONE);
            mute.setText(MicService.muted?Lang.t("开启麦克风"):Lang.t("麦克风静音"));
            silence.setVisibility(live && MicService.speaker()?View.VISIBLE:View.GONE);
            silence.setText(MicService.silenced?Lang.t("恢复播放"):Lang.t("播放静音"));
            if (seen.values().removeIf(peer->SystemClock.elapsedRealtime()-peer.lastSeen>10000)) renderList();
            handler.postDelayed(this,live?70:250);
        }
    };
    @Override protected void onResume() {
        super.onResume();visible=true;
        PowerManager pm=getSystemService(PowerManager.class);
        battery.setText(pm.isIgnoringBatteryOptimizations(getPackageName())?Lang.t("已忽略电池优化  ·  查看设置"):Lang.t("打开电池优化设置"));
        beginSearch();tick.run();
    }
    private void updateMulticast() {
        if (multicast!=null && multicast.isHeld()) multicast.release();
        multicast=null;
        if (!visible || direct) return;
        try {
            WifiManager manager=getApplicationContext().getSystemService(WifiManager.class);
            if (manager!=null) {
                multicast=manager.createMulticastLock("AudioLink:search");
                multicast.acquire();
            }
        } catch (SecurityException ignored) {}
    }
    @Override protected void onPause() {
        visible=false;
        if (scan!=null) scan.shutdown();
        updateMulticast();
        handler.removeCallbacks(tick);
        super.onPause();
    }
}
