package io.miclink;

import java.net.*;
import java.util.Enumeration;
import java.util.Locale;

/** Tethering is a downstream network, not necessarily Android's default network. */
final class UsbTether {
    static boolean isUsb(String name) {
        if (name==null) return false;
        String n=name.toLowerCase(Locale.ROOT);
        return n.startsWith("rndis") || n.startsWith("usb") || n.startsWith("ncm")
                || n.startsWith("ecm") || n.startsWith("tether");
    }

    static boolean sameSubnet(InetAddress local,InetAddress peer,int bits) {
        if (!(local instanceof Inet4Address) || !(peer instanceof Inet4Address)
                || bits<1 || bits>31 || local.equals(peer) || peer.isLoopbackAddress()
                || peer.isMulticastAddress() || peer.isAnyLocalAddress()) return false;
        byte[] a=local.getAddress(),b=peer.getAddress();
        for (int i=0;i<4 && bits>0;i++,bits-=8) {
            int mask=255<<(8-Math.min(bits,8));
            if (((a[i]^b[i])&mask&255)!=0) return false;
        }
        return true;
    }

    static InetAddress localFor(InetAddress peer) throws SocketException {
        Enumeration<NetworkInterface> all=NetworkInterface.getNetworkInterfaces();
        while (all!=null && all.hasMoreElements()) {
            NetworkInterface net=all.nextElement();
            if (!isUsb(net.getName()) || !net.isUp()) continue;
            for (InterfaceAddress addr:net.getInterfaceAddresses())
                if (sameSubnet(addr.getAddress(),peer,addr.getNetworkPrefixLength())) return addr.getAddress();
        }
        return null;
    }
}
