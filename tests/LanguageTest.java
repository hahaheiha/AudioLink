package io.miclink;

import java.util.Locale;

public final class LanguageTest {
    static void expect(String key,String value) {
        if (!Lang.t(key).equals(value)) throw new AssertionError(key+" -> "+Lang.t(key));
    }
    public static void main(String[] args) {
        Lang.select(Lang.AUTO,Locale.CHINA);
        expect("等待连接","等待连接");
        Lang.select(Lang.AUTO,Locale.UK);
        expect("等待连接","Ready to connect");
        Lang.select(Lang.EN,Locale.CHINA);
        expect("通话语音","Voice call");
        expect("配对码   ","Code   ");
        expect("播放静音","Mute playback");
        expect("手机播放设备不可用","Playback device unavailable");
        expect("Android Phone","Android Phone");
        Lang.select(Lang.ZH,Locale.US);
        expect("通话语音","通话语音");
        System.out.println("Android system language, overrides and status strings OK");
    }
}
