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
    private final Map<String,Long> seen=new LinkedHashMap<>();
    private final Map<String,String> names=new LinkedHashMap<>();
    private Discovery scan;
    private WifiManager.MulticastLock multicast;
    private TextView status,detail,hint,processing;
    private Button mute,stop,battery;
    private Switch voice;
    private LinearLayout list,idle;
    private EditText manual;
    private String target="";
    private Meter meter;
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
        Meter() { super(MainActivity.this); }
        @Override protected void onDraw(Canvas canvas) {
            double db=20*Math.log10(Math.max(1,MicService.peak)/32768.0);
            value=MicService.live && !MicService.muted?Math.max(value*.78f,(float)(1+db/54)):0;
            float width=getWidth()/35f;
            for (int i=0;i<35;i++) {
                paint.setColor(i<value*35?GREEN:0xff32465e);
                canvas.drawRoundRect(i*width,dp(8),i*width+width*.62f,getHeight()-dp(7),dp(2),dp(2),paint);
            }
        }
    }
    @Override public void onCreate(Bundle saved) {
        super.onCreate(saved);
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
        text(page,"MicLink",29,INK,true);
        text(page,"无线麦克风   /   Android 发送端",14,GRAY,false).setPadding(0,0,0,dp(20));
        LinearLayout hero=box(page);hero.setBackground(shape(INK,20));
        hero.setPadding(dp(19),dp(16),dp(19),dp(16));
        status=text(hero,"等待连接",23,Color.WHITE,true);
        detail=text(hero,"",14,0xffc0cfe6,false);
        meter=new Meter();hero.addView(meter,-1,dp(42));
        text(hero,"48 kHz    /    16 bit    /    单声道",13,GREEN,false);
        processing=text(page,"",14,GRAY,false);
        mute=button(page,"静音",true,v->command(MicService.MUTE));
        stop=button(page,"停止连接",false,v->command(MicService.STOP));
        idle=box(page);idle.setPadding(0,dp(16),0,0);
        voice=new Switch(this);
        voice.setText("通话语音");
        voice.setTextSize(17);voice.setTextColor(INK);
        voice.setTypeface(Typeface.DEFAULT_BOLD);
        voice.setChecked(getPreferences(MODE_PRIVATE).getBoolean("voice",false));
        idle.addView(voice,-1,dp(48));
        TextView modeNote=text(idle,"",14,GRAY,false);
        modeNote.setPadding(0,0,0,dp(14));
        voice.setOnCheckedChangeListener((view,enabled)->{
            getPreferences(MODE_PRIVATE).edit().putBoolean("voice",enabled).apply();
            modeNote.setText(modeDescription(enabled));
        });
        modeNote.setText(modeDescription(voice.isChecked()));
        text(idle,"局域网电脑",18,INK,true);
        hint=text(idle,"正在搜索，请打开电脑端 MicLink。",14,GRAY,false);
        list=box(idle);
        button(idle,"重新搜索",false,v->{
            if (scan!=null && scan.isAlive()) scan.refresh(); else beginSearch();
            Toast.makeText(this,"正在搜索局域网",Toast.LENGTH_SHORT).show();
        });
        text(idle,"手动连接",17,INK,true).setPadding(0,dp(22),0,dp(5));
        manual=new EditText(this);
        manual.setSingleLine();manual.setTextSize(16);
        manual.setHint("输入电脑 IPv4 地址");
        manual.setText(getPreferences(MODE_PRIVATE).getString("last",""));
        manual.setInputType(InputType.TYPE_CLASS_PHONE);
        manual.setKeyListener(android.text.method.DigitsKeyListener.getInstance("0123456789."));
        idle.addView(manual,-1,dp(50));
        button(idle,"连接此地址",true,v->connect(manual.getText().toString().trim()));
        text(page,"锁屏传音",17,INK,true).setPadding(0,dp(24),0,dp(4));
        text(page,"请允许后台运行，并将 MicLink 的电池用量设为「无限制」。接通后即可锁屏，通知栏可静音或停止。",14,GRAY,false);
        battery=button(page,"打开电池设置",false,v->{
            try { startActivity(new Intent(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS)); }
            catch (ActivityNotFoundException ex) { appSettings(); }
        });
        setContentView(scroll);
        if (saved!=null) target=saved.getString("target","");
    }

    @Override protected void onSaveInstanceState(Bundle state) {
        super.onSaveInstanceState(state);state.putString("target",target);
    }
    private void appSettings() {
        startActivity(new Intent(Settings.ACTION_APPLICATION_DETAILS_SETTINGS,
                android.net.Uri.parse("package:"+getPackageName())));
    }
    private String modeDescription(boolean enabled) {
        return enabled?"优先使用系统通话麦克风，尝试开启降噪、回声消除和自动增益。":"普通麦克风，沿用手机默认的录音处理。";
    }
    private void command(String action) {
        startService(new Intent(this,MicService.class).setAction(action));
    }
    private void connect(String ip) {
        if (MicService.running) return;
        if (!android.util.Patterns.IP_ADDRESS.matcher(ip).matches() || ip.contains(":") ||
                ip.startsWith("0.") || ip.startsWith("127.") || Integer.parseInt(ip.split("\\.")[0])>=224) {
            Toast.makeText(this,"请输入有效的电脑 IPv4 地址",Toast.LENGTH_SHORT).show();return;
        }
        target=ip;
        ArrayList<String> ask=new ArrayList<>();
        if (checkSelfPermission(Manifest.permission.RECORD_AUDIO)!=PackageManager.PERMISSION_GRANTED)
            ask.add(Manifest.permission.RECORD_AUDIO);
        if (Build.VERSION.SDK_INT>=33 && checkSelfPermission(Manifest.permission.POST_NOTIFICATIONS)!=PackageManager.PERMISSION_GRANTED)
            ask.add(Manifest.permission.POST_NOTIFICATIONS);
        if (!ask.isEmpty()) requestPermissions(ask.toArray(new String[0]),7);
        else launch();
    }
    @Override public void onRequestPermissionsResult(int req,String[] names,int[] result) {
        super.onRequestPermissionsResult(req,names,result);
        if (req!=7) return;
        if (checkSelfPermission(Manifest.permission.RECORD_AUDIO)==PackageManager.PERMISSION_GRANTED) launch();
        else new AlertDialog.Builder(this).setMessage("需要麦克风权限才能传音。")
                .setPositiveButton("去设置",(dialog,id)->appSettings()).setNegativeButton("取消",null).show();
    }
    private void launch() {
        if (target.isEmpty()) return;
        getPreferences(MODE_PRIVATE).edit().putString("last",target).apply();
        manual.setText(target);
        startForegroundService(new Intent(this,MicService.class).putExtra("address",target)
                .putExtra("voice",voice.isChecked()));
    }
    private void beginSearch() {
        if (scan!=null) scan.shutdown();
        scan=new Discovery((ip,name)->handler.post(()->{
            if (!visible) return;
            seen.put(ip,SystemClock.elapsedRealtime());
            if (!name.equals(names.put(ip,name))) renderList();
        }));
        scan.start();
    }
    private void renderList() {
        list.removeAllViews();
        hint.setText(seen.isEmpty()?"正在搜索，请打开电脑端 MicLink。":"点选电脑，在电脑弹窗确认后自动传音。");
        for (String ip:seen.keySet()) {
            Button b=button(list,names.get(ip)+"   ·   "+ip,true,v->connect(ip));
            b.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        }
    }
    private final Runnable tick=new Runnable() {
        public void run() {
            boolean active=MicService.running,live=MicService.live;
            String shown=MicService.code;
            status.setText(shown.isEmpty()?MicService.title:"配对码   "+shown);
            detail.setText(!active?"手机与电脑请连接同一局域网":!shown.isEmpty()?
                    "请核对配对码，在电脑上点「允许连接」。":MicService.host+"   ·   TLS 加密连接");
            meter.invalidate();
            idle.setVisibility(active?View.GONE:View.VISIBLE);
            processing.setVisibility(live?View.VISIBLE:View.GONE);
            processing.setText(MicService.processing);
            stop.setVisibility(active?View.VISIBLE:View.GONE);
            mute.setVisibility(live?View.VISIBLE:View.GONE);
            mute.setText(MicService.muted?"取消静音":"静音");
            if (seen.keySet().removeIf(ip->SystemClock.elapsedRealtime()-seen.get(ip)>10000)) {
                names.keySet().retainAll(seen.keySet());renderList();
            }
            handler.postDelayed(this,live?70:250);
        }
    };
    @Override protected void onResume() {
        super.onResume();visible=true;
        PowerManager pm=getSystemService(PowerManager.class);
        battery.setText(pm.isIgnoringBatteryOptimizations(getPackageName())?"已忽略电池优化  ·  查看设置":"打开电池优化设置");
        try {
            WifiManager manager=getApplicationContext().getSystemService(WifiManager.class);
            if (manager!=null) {
                multicast=manager.createMulticastLock("MicLink:search");
                multicast.acquire();
            }
        } catch (SecurityException ignored) {}
        beginSearch();tick.run();
    }
    @Override protected void onPause() {
        visible=false;
        if (scan!=null) scan.shutdown();
        if (multicast!=null && multicast.isHeld()) multicast.release();
        handler.removeCallbacks(tick);
        super.onPause();
    }
}
