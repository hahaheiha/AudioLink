package io.miclink;

import java.util.Locale;

public final class LanguageTest {
    static void expect(String key,String value) {
        if (!Lang.t(key).equals(value)) throw new AssertionError(key+" -> "+Lang.t(key));
    }
    public static void main(String[] args) throws Exception {
        java.net.InetAddress local=java.net.InetAddress.getByName("192.168.42.1");
        java.net.InetAddress peer=java.net.InetAddress.getByName("192.168.42.200");
        if(LocalNetworks.type("rndis0")!=Transport.TETHER || LocalNetworks.type("ncm0")!=Transport.TETHER
                || !LocalNetworks.sameSubnet(local,peer,24) || LocalNetworks.sameSubnet(local,peer,25)
                || LocalNetworks.sameSubnet(local,local,24)) throw new AssertionError("USB subnet");
        try {
            new Link(Link.MIC,Transport.DIRECT).run("192.168.42.1","Phone",null);
            throw new AssertionError("ADB must stay on loopback");
        } catch(Link.End expected) {}
        try {
            new Link(Link.MIC,Transport.TETHER).run("127.0.0.1","Phone",null);
            throw new AssertionError("No USB fallback");
        } catch(java.net.SocketException expected) {}
        LocalNetworks nets=new LocalNetworks();
        nets.add("wlan0",java.net.InetAddress.getByName("192.168.1.9"),24);
        nets.add("usb0",java.net.InetAddress.getByName("169.254.1.2"),16);
        if(nets.sharing || !nets.wifi) throw new AssertionError("False tether warning");
        nets.add("rndis0",local,24);
        if(!nets.sharing || nets.route(peer)!=Transport.TETHER || !local.equals(nets.tetherAddress(peer))
                || nets.route(java.net.InetAddress.getByName("192.168.1.28"))!=Transport.WIFI
                || nets.route(java.net.InetAddress.getByName("10.8.0.2"))!=Transport.LAN)
            throw new AssertionError("Concurrent Wi-Fi and USB");
        nets.add("wlan0",java.net.InetAddress.getByName("192.168.42.2"),24);
        if(nets.route(peer)!=Transport.LAN || nets.tetherAddress(peer)!=null)
            throw new AssertionError("Ambiguous subnet");
        if (nets.route(java.net.InetAddress.getLoopbackAddress())!=Transport.LAN ||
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
        expect("局域网连接","LAN");
        expect("支持 Wi-Fi 和 USB 网络共享。","Supports Wi-Fi and USB tethering.");
        expect("传音","Audio");
        expect("设置","Settings");
        if (!Lang.t("如果无法识别手机，请尝试将 USB 用途切换为「传输文件」。").contains("File transfer")
                || !Lang.t("当前处于 USB 共享网络，电脑上网可能消耗手机流量。").contains("mobile data"))
            throw new AssertionError("USB guidance");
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
