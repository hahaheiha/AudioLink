package io.miclink;

import android.Manifest;
import android.app.*;
import android.content.*;
import android.content.pm.PackageManager;
import android.graphics.*;
import android.net.wifi.WifiManager;
import android.os.*;
import android.provider.Settings;
import android.text.InputType;
import android.view.*;
import android.view.inputmethod.InputMethodManager;
import android.widget.*;
import java.util.*;
import static io.miclink.AudioUi.*;

public final class MainActivity extends Activity {
    private final Handler handler=new Handler(Looper.getMainLooper());
    private final Map<String,Discovery.Peer> seen=new LinkedHashMap<>();
    private Discovery scan;
    private int scanId;
    private LocalNetworks networks=new LocalNetworks();
    private WifiManager.MulticastLock multicast;
    private AudioUi ui;
    private ScrollView audioPage,settingsPage;
    private Button audioTab,settingsTab,battery;
    private boolean visible,settings,direct,session;
    private Runnable clearBack;
    private Button[] routes,modes;
    private LinearLayout network,usb,list,manualBox;
    private TextView status,detail,hint,processing,modeHint,format,warning,voiceHint;
    private Button mute,stop,silence;
    private int mode;
    private Switch voice;
    private EditText manual;
    private String target="";
    private Transport targetTransport;
    private AudioUi.Meter meter,playMeter;

    @Override public void onCreate(Bundle saved) {
        super.onCreate(saved);
        MicService.loadLanguage(this);
        ui=new AudioUi(this);
        LinearLayout root=ui.box(null);
        root.setBackgroundColor(BG);
        getWindow().getDecorView().setSystemUiVisibility(View.SYSTEM_UI_FLAG_LIGHT_STATUS_BAR |
                View.SYSTEM_UI_FLAG_LIGHT_NAVIGATION_BAR);
        getWindow().setStatusBarColor(BG);
        getWindow().setNavigationBarColor(WHITE);
        root.setOnApplyWindowInsetsListener((v,insets)->{
            v.setPadding(insets.getSystemWindowInsetLeft(),insets.getSystemWindowInsetTop(),
                    insets.getSystemWindowInsetRight(),insets.getSystemWindowInsetBottom());
            return insets;
        });

        FrameLayout content=new FrameLayout(this);
        root.addView(content,new LinearLayout.LayoutParams(-1,0,1));
        audioPage=new ScrollView(this);
        settingsPage=new ScrollView(this);
        content.addView(audioPage,-1,-1);
        content.addView(settingsPage,-1,-1);
        buildAudio(page(audioPage));
        buildSettings(page(settingsPage));
        View line=new View(this);line.setBackgroundColor(0xffdfe6f1);root.addView(line,-1,ui.dp(1));
        LinearLayout nav=ui.row(root);
        nav.setBackgroundColor(WHITE);nav.setPadding(ui.dp(16),ui.dp(8),ui.dp(16),ui.dp(8));
        audioTab=ui.tab(nav,"传音",R.drawable.tab_audio,v->showSettings(false));
        settingsTab=ui.tab(nav,"设置",R.drawable.tab_settings,v->showSettings(true));
        if (saved!=null) {
            target=saved.getString("target","");
            targetTransport=(Transport)saved.getSerializable("targetTransport");
            manual.setText(saved.getString("manual",manual.getText().toString()));
            if (saved.getBoolean("expanded")) manualBox.setVisibility(View.VISIBLE);
        }
        showSettings(saved!=null && saved.getBoolean("settings"));
        setContentView(root);
    }

    private LinearLayout page(ScrollView scroll) {
        LinearLayout page=ui.box(null);
        page.setFocusableInTouchMode(true);
        page.setPadding(ui.dp(18),ui.dp(12),ui.dp(18),ui.dp(22));
        scroll.addView(page,-1,-2);
        return page;
    }
    private void buildAudio(LinearLayout page) {
        LinearLayout header=ui.row(page);
        header.setPadding(0,0,0,ui.dp(12));
        ImageView logo=new ImageView(this);logo.setImageResource(R.drawable.logo);
        header.addView(logo,ui.dp(32),ui.dp(32));
        ui.weighted(ui.text(header,"AudioLink",25,INK,true),10);
        LinearLayout hero=ui.box(page);
        hero.setBackground(ui.shape(INK,20));
        hero.setPadding(ui.dp(18),ui.dp(12),ui.dp(18),ui.dp(12));
        status=ui.text(hero,Lang.t("等待连接"),22,WHITE,true);
        status.setAccessibilityLiveRegion(View.ACCESSIBILITY_LIVE_REGION_POLITE);
        detail=ui.text(hero,"",14,0xffc0cfe6,false);
        meter=ui.new Meter(false);hero.addView(meter,-1,ui.dp(32));
        playMeter=ui.new Meter(true);hero.addView(playMeter,-1,ui.dp(32));
        format=ui.text(hero,"",13,0xffc0cfe6,false);
        processing=ui.text(hero,"",14,GREEN,false);
        warning=ui.text(page,"",14,0xff874400,false);
        warning.setBackground(ui.shape(0xffffefd5,12));
        warning.setPadding(ui.dp(14),ui.dp(11),ui.dp(14),ui.dp(11));
        ((LinearLayout.LayoutParams)warning.getLayoutParams()).topMargin=ui.dp(12);
        warning.setVisibility(View.GONE);
        mute=ui.button(page,"麦克风静音",true,v->command(MicService.MUTE));
        silence=ui.button(page,"播放静音",true,v->command(MicService.SILENCE));
        stop=ui.button(page,"停止连接",false,v->command(MicService.STOP));
        ui.style(stop,0xffffe7e8,0xffb02e36,12);

        LinearLayout role=ui.card(page);
        ui.heading(role,"手机用途");
        modes=ui.segments(role,new String[]{"麦克风","扬声器","双向"},index->choose(index+1));
        modeHint=ui.text(role,"",14,GRAY,false);
        voice=new Switch(this);
        voice.setText(Lang.t("通话语音"));
        voice.setTextSize(16);voice.setTextColor(INK);
        voice.setChecked(getPreferences(MODE_PRIVATE).getBoolean("voice",false));
        role.addView(voice,-1,ui.dp(48));
        voiceHint=ui.text(role,"",14,GRAY,false);
        voice.setOnCheckedChangeListener((view,enabled)->{
            getPreferences(MODE_PRIVATE).edit().putBoolean("voice",enabled).apply();
            voiceHint.setText(modeDescription(enabled));
        });
        voiceHint.setText(modeDescription(voice.isChecked()));
        choose(getPreferences(MODE_PRIVATE).getInt("mode",Link.MIC));

        LinearLayout connection=ui.card(page);
        ui.heading(connection,"连接方式");
        routes=ui.segments(connection,new String[]{"局域网连接","USB 直连"},index->selectPath(index==1));
        usb=ui.box(connection);
        ui.note(usb,"开启手机 USB 调试，授权可信电脑，并在电脑勾选「USB 直连」。");
        ui.button(usb,"连接电脑",true,v->requestConnection(Transport.LOOPBACK,Transport.DIRECT));
        ui.note(usb,"如果无法识别手机，请尝试将 USB 用途切换为「传输文件」。");

        network=ui.box(connection);
        ui.text(network,Lang.t("支持 Wi-Fi 和 USB 网络共享。"),13,GRAY,false);
        hint=ui.text(network,"",14,GRAY,false);
        list=ui.box(network);
        LinearLayout actions=ui.row(network);
        actions.setPadding(0,ui.dp(8),0,0);
        ui.weighted(ui.button(actions,"重新搜索",false,v->{
            if (scan!=null && scan.isAlive()) scan.refresh(); else syncDiscovery();
            Toast.makeText(this,Lang.t("正在搜索电脑"),Toast.LENGTH_SHORT).show();
        }),0);
        ui.weighted(ui.button(actions,"手动连接",false,v->{
            boolean open=manualBox.getVisibility()!=View.VISIBLE;
            manualBox.setVisibility(open?View.VISIBLE:View.GONE);
            if(open) {
                manual.requestFocus();
                manual.post(()->audioPage.fullScroll(View.FOCUS_DOWN));
            } else dismissKeyboard();
        }),8);
        manualBox=ui.box(network);manualBox.setVisibility(View.GONE);
        manual=new EditText(this);
        manual.setSingleLine();manual.setTextSize(16);
        manual.setHint(Lang.t("输入电脑 IPv4 地址"));
        manual.setText(getPreferences(MODE_PRIVATE).getString("last",""));
        manual.setInputType(InputType.TYPE_CLASS_PHONE);
        manual.setKeyListener(android.text.method.DigitsKeyListener.getInstance("0123456789."));
        manualBox.addView(manual,-1,ui.dp(50));
        ui.button(manualBox,"连接此地址",true,v->connectManual(manual.getText().toString().trim()));
        selectPath(getPreferences(MODE_PRIVATE).getBoolean("direct",false));
    }

    private void buildSettings(LinearLayout page) {
        ui.text(page,Lang.t("设置"),26,INK,true);
        LinearLayout general=ui.card(page);
        ui.heading(general,"语言");
        String choice=getSharedPreferences("interface",MODE_PRIVATE).getString("language",Lang.AUTO);
        String language=Lang.EN.equals(choice)?"English":Lang.ZH.equals(choice)?"简体中文":Lang.t("跟随系统");
        Button languageButton=ui.button(general,language+"   ▾",false,v->chooseLanguage());
        languageButton.setContentDescription("语言 / Language  "+language);
        LinearLayout power=ui.card(page);
        ui.heading(power,"锁屏传音");
        ui.note(power,"请允许后台运行，并将 AudioLink 的电池用量设为「无限制」。接通后即可锁屏，通知栏可静音或停止。");
        battery=ui.button(power,"打开电池设置",false,v->{
            try { startActivity(new Intent(Settings.ACTION_IGNORE_BATTERY_OPTIMIZATION_SETTINGS)); }
            catch (ActivityNotFoundException | SecurityException ex) { appSettings(); }
        });
        LinearLayout tools=ui.card(page);
        ui.heading(tools,"USB 设置");
        ui.note(tools,"使用 USB 网络共享时，在传音页选择「局域网连接」。");
        ui.button(tools,"打开网络共享设置",false,v->openUsbSettings(false));
        ui.note(tools,"USB 直连需要开启 USB 调试。仅授权可信电脑。");
        ui.button(tools,"打开开发者选项",false,v->openUsbSettings(true));
        ui.button(page,"应用信息与权限",false,v->appSettings());
    }

    private void dismissKeyboard() {
        if (!manual.hasFocus()) return;
        getSystemService(InputMethodManager.class).hideSoftInputFromWindow(manual.getWindowToken(),0);
        manual.clearFocus();
    }
    private void showSettings(boolean enabled) {
        dismissKeyboard();
        settings=enabled;
        audioPage.setVisibility(enabled?View.GONE:View.VISIBLE);
        settingsPage.setVisibility(enabled?View.VISIBLE:View.GONE);
        ui.selectTab(audioTab,!enabled);
        ui.selectTab(settingsTab,enabled);
        if (Build.VERSION.SDK_INT>=33) updateBackHandler();
        if(visible) {syncDiscovery();render();}
    }
    @android.annotation.TargetApi(33)
    private void updateBackHandler() {
        if(clearBack!=null) {clearBack.run();clearBack=null;}
        if(!settings) return;
        android.window.OnBackInvokedCallback back=()->showSettings(false);
        getOnBackInvokedDispatcher().registerOnBackInvokedCallback(android.window.OnBackInvokedDispatcher.PRIORITY_DEFAULT,back);
        clearBack=()->getOnBackInvokedDispatcher().unregisterOnBackInvokedCallback(back);
    }
    @Override public void onBackPressed() {
        if(settings) showSettings(false); else super.onBackPressed();
    }
    @Override protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        if (MicService.running) showSettings(false);
    }
    @Override protected void onSaveInstanceState(Bundle state) {
        super.onSaveInstanceState(state);state.putString("target",target);state.putSerializable("targetTransport",targetTransport);
        state.putString("manual",manual.getText().toString());
        state.putBoolean("expanded",manualBox.getVisibility()==View.VISIBLE);
        state.putBoolean("settings",settings);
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
        ui.select(modes,mode-1);
        voice.setVisibility(mode==Link.SPEAKER?View.GONE:View.VISIBLE);
        voiceHint.setVisibility(voice.getVisibility());
        modeHint.setText(mode==Link.SPEAKER?Lang.t("在手机上听电脑声音，无需麦克风权限。音量用手机媒体音量键调节。"):
            Lang.t("外放时可在电脑端开启回声消除。戴耳机时建议关闭。"));
        modeHint.setVisibility(mode==Link.MIC?View.GONE:View.VISIBLE);
        meters(mode);
    }
    private void meters(int selected) {
        meter.setVisibility((selected&Link.MIC)!=0?View.VISIBLE:View.GONE);
        playMeter.setVisibility((selected&Link.SPEAKER)!=0?View.VISIBLE:View.GONE);
        display(format,"48 kHz    /    16 bit    ·    "+(selected==Link.MIC?Lang.t("单声道"):selected==Link.SPEAKER?Lang.t("立体声"):Lang.t("单声道录音 + 立体声播放")));
    }
    private void command(String action) {
        startService(new Intent(this,MicService.class).setAction(action));
    }
    private void selectPath(boolean useDirect) {
        direct=useDirect;
        getPreferences(MODE_PRIVATE).edit().putBoolean("direct",direct).apply();
        ui.select(routes,direct?1:0);
        dismissKeyboard();
        seen.clear();renderList();
        if (visible) syncDiscovery();
        updatePanels();
    }
    private void updatePanels() {
        network.setVisibility(!session && !direct?View.VISIBLE:View.GONE);
        usb.setVisibility(!session && direct?View.VISIBLE:View.GONE);
        voice.setEnabled(!session);
        voiceHint.setVisibility(!session && mode!=Link.SPEAKER?View.VISIBLE:View.GONE);
        modeHint.setVisibility(!session && mode!=Link.MIC?View.VISIBLE:View.GONE);
        for(Button b:modes) b.setEnabled(!session);
        for(Button b:routes) b.setEnabled(!session);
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
            requestConnection(ip,networks.route(java.net.InetAddress.getByName(ip)));
        } catch(java.io.IOException | SecurityException ex) {
            Toast.makeText(this,Lang.t("连接失败，请检查网络和电脑防火墙"),Toast.LENGTH_SHORT).show();
        }
    }
    private void requestConnection(String ip,Transport path) {
        if(MicService.running) return;
        dismissKeyboard();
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
    private void syncDiscovery() {
        boolean watch=visible && !settings;
        boolean search=!direct && !MicService.running;
        if (watch && scan!=null && scan.search==search && scan.isAlive()) return;
        int id=++scanId;
        if (scan!=null) {scan.shutdown();scan=null;}
        if (multicast!=null && multicast.isHeld()) multicast.release();
        multicast=null;
        if (!watch) return;
        if (search) {
            try {
                WifiManager manager=getApplicationContext().getSystemService(WifiManager.class);
                if (manager!=null) {
                    multicast=manager.createMulticastLock("AudioLink:search");
                    multicast.acquire();
                }
            } catch (SecurityException ignored) {}
        }
        scan=new Discovery(search,snapshot->handler.post(()->{
            if (id!=scanId) return;
            networks=snapshot;
            updateNetworkInfo();
        }),peer->handler.post(()->{
            if (id!=scanId) return;
            Discovery.Peer old=seen.put(peer.ip,peer);
            if (old==null || peer.transport!=old.transport || !peer.name.equals(old.name)) renderList();
        }));
        scan.start();
    }
    private void renderList() {
        list.removeAllViews();
        hint.setText(Lang.t(seen.isEmpty()?"正在搜索，请打开电脑端 AudioLink。":"点选电脑，在电脑弹窗确认后自动传音。"));
        for (Discovery.Peer peer:seen.values()) {
            Button b=ui.button(list,peer.name+"   ·   "+Lang.t(peer.transport.label)+"\n"+peer.ip,true,
                    v->requestConnection(peer.ip,peer.transport));
            b.setGravity(Gravity.START|Gravity.CENTER_VERTICAL);
        }
    }

    // Avoid restarting layout or accessibility announcements just to animate the meters.
    private static void display(TextView label,String value) {
        if(!value.contentEquals(label.getText())) label.setText(value);
    }

    private void updateNetworkInfo() {
        boolean tether=MicService.live && MicService.route()==Transport.TETHER;
        warning.setVisibility(networks.sharing || tether?View.VISIBLE:View.GONE);
        if (tether) display(warning,Lang.t("当前处于 USB 共享网络，电脑上网可能消耗手机流量。"));
        else if(networks.sharing) display(warning,Lang.t("检测到 USB 网络共享，电脑上网可能消耗手机流量。"));
    }

    private void render() {
        if(settings) return;
        boolean active=MicService.running, live=MicService.live;
        if(session!=active) {
            session=active;
            updatePanels();
            seen.clear();renderList();
            syncDiscovery();
            if(active) audioPage.scrollTo(0,0);
        }
        String shown=MicService.code;
        display(status,shown.isEmpty()?MicService.displayTitle():Lang.t("配对码   ")+shown);
        if (!active) {
            String path=direct?Lang.t("USB 直连"):Lang.t("局域网连接");
            if(!direct && networks.wifi) path+="   ·   Wi-Fi";
            if(!direct && networks.sharing) path+="   ·   "+Lang.t("USB 共享");
            display(detail,path);
        } else if(!shown.isEmpty()) display(detail,Lang.t("请核对配对码，在电脑上点「允许连接」。"));
        else display(detail,MicService.destination()+(live?Lang.t("   ·   TLS 加密连接"):""));
        updateNetworkInfo();
        meters(active?MicService.mode:mode);
        processing.setVisibility(live?View.VISIBLE:View.GONE);
        if (live) display(processing,(MicService.microphone()?Lang.t("当前模式 · "):"")+MicService.description());
        stop.setVisibility(active?View.VISIBLE:View.GONE);
        mute.setVisibility(live && MicService.microphone()?View.VISIBLE:View.GONE);
        display(mute,MicService.muted?Lang.t("开启麦克风"):Lang.t("麦克风静音"));
        silence.setVisibility(live && MicService.speaker()?View.VISIBLE:View.GONE);
        display(silence,MicService.silenced?Lang.t("恢复播放"):Lang.t("播放静音"));
        if (seen.values().removeIf(peer->SystemClock.elapsedRealtime()-peer.lastSeen>10000)) renderList();
    }
    private long nextRender;
    private final Runnable tick=new Runnable() {
        public void run() {
            if(!visible) return;
            long now=SystemClock.elapsedRealtime();
            if (!settings) {
                if(now>=nextRender || session!=MicService.running) {
                    render();
                    nextRender=now+240;
                }
                meter.invalidate();playMeter.invalidate();
            }
            handler.postDelayed(this,!settings && MicService.live?70:250);
        }
    };
    @Override protected void onResume() {
        super.onResume();visible=true;
        PowerManager pm=getSystemService(PowerManager.class);
        battery.setText(pm.isIgnoringBatteryOptimizations(getPackageName())?Lang.t("已忽略电池优化  ·  查看设置"):Lang.t("打开电池优化设置"));
        nextRender=0;
        syncDiscovery();tick.run();
    }
    @Override protected void onPause() {
        visible=false;
        syncDiscovery();
        handler.removeCallbacks(tick);
        super.onPause();
    }
    @Override protected void onDestroy() {
        if(clearBack!=null) clearBack.run();
        super.onDestroy();
    }
}
