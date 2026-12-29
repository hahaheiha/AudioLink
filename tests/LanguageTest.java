package io.miclink;

import java.util.Locale;

public final class LanguageTest {
    static void expect(String key,String value) {
        if (!Lang.t(key).equals(value)) throw new AssertionError(key+" -> "+Lang.t(key));
    }
    public static void main(String[] args) throws Exception {
        java.net.InetAddress local=java.net.InetAddress.getByName("192.168.42.1");
        java.net.InetAddress peer=java.net.InetAddress.getByName("192.168.42.200");
        if(!UsbTether.isUsb("rndis0") || !UsbTether.isUsb("ncm0") || UsbTether.isUsb("wlan0")
                || !UsbTether.sameSubnet(local,peer,24) || UsbTether.sameSubnet(local,peer,25)
                || UsbTether.sameSubnet(local,local,24)) throw new AssertionError("USB subnet");
        try {
            new Link(Link.MIC,Transport.DIRECT).run("192.168.42.1","Phone",null);
            throw new AssertionError("ADB must stay on loopback");
        } catch(Link.End expected) {}
        try {
            new Link(Link.MIC,Transport.TETHER).run("127.0.0.1","Phone",null);
            throw new AssertionError("No USB fallback");
        } catch(java.net.SocketException expected) {}
        if (Transport.network(java.net.InetAddress.getLoopbackAddress())!=Transport.LAN ||
                Transport.DIRECT.port!=43963 || Transport.TETHER.port!=Transport.LAN.port)
            throw new AssertionError("Route selection");
        System.out.println("USB subnet and transport restrictions OK");
        Lang.select(Lang.AUTO,Locale.CHINA);
        expect("等待连接","等待连接");
        Lang.select(Lang.AUTO,Locale.UK);
        expect("等待连接","Ready to connect");
        Lang.select(Lang.EN,Locale.CHINA);
        expect("通话语音","Voice call");
        expect("USB 直连","USB direct");
        expect("网络连接","Network");
        expect("USB 共享","USB tether");
        expect("配对码   ","Code   ");
        expect("播放静音","Mute playback");
        expect("手机播放设备不可用","Playback device unavailable");
        expect("Android Phone","Android Phone");
        Lang.select(Lang.ZH,Locale.US);
        expect("通话语音","通话语音");
        System.out.println("Android system language, overrides and status strings OK");
    }
}
