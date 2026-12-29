package io.miclink;

import java.net.*;
import java.util.*;

/** A snapshot of local IPv4 subnets. Android's default network may be the upstream mobile network. */
final class LocalNetworks {
    private static final class Subnet {
        final Transport type;
        final InetAddress local;
        final int bits;
        Subnet(Transport type,InetAddress local,int bits) {
            this.type=type;this.local=local;this.bits=bits;
        }
    }

    private final List<Subnet> subnets=new ArrayList<>();
    final List<InetAddress> broadcasts=new ArrayList<>();
    boolean sharing,wifi;

    static LocalNetworks read() throws SocketException {
        LocalNetworks result=new LocalNetworks();
        Enumeration<NetworkInterface> all=NetworkInterface.getNetworkInterfaces();
        while (all!=null && all.hasMoreElements()) {
            NetworkInterface net=all.nextElement();
            if (!net.isUp() || net.isLoopback()) continue;
            for (InterfaceAddress addr:net.getInterfaceAddresses()) {
                result.add(net.getName(),addr.getAddress(),addr.getNetworkPrefixLength());
                if (addr.getBroadcast()!=null) result.broadcasts.add(addr.getBroadcast());
            }
        }
        return result;
    }

    static Transport type(String name) {
        String n=name==null?"":name.toLowerCase(Locale.ROOT);
        if (n.startsWith("rndis") || n.startsWith("usb") || n.startsWith("ncm")
                || n.startsWith("ecm") || n.startsWith("tether")) return Transport.TETHER;
        if (n.startsWith("wlan") || n.startsWith("wifi") || n.startsWith("swlan")) return Transport.WIFI;
        return Transport.LAN;
    }

    void add(String name,InetAddress address,int bits) {
        if (!(address instanceof Inet4Address) || address.isLoopbackAddress()
                || address.isLinkLocalAddress() || address.isAnyLocalAddress() || bits<1 || bits>31) return;
        Transport kind=type(name);
        if (kind==Transport.TETHER) sharing=true;
        if (kind==Transport.WIFI) wifi=true;
        subnets.add(new Subnet(kind,address,bits));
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

    private Subnet match(InetAddress peer) {
        Subnet best=null;
        boolean ambiguous=false;
        for (Subnet subnet:subnets) {
            if (!sameSubnet(subnet.local,peer,subnet.bits)) continue;
            if (best==null || subnet.bits>best.bits) {best=subnet;ambiguous=false;}
            else if (subnet.bits==best.bits && subnet.type!=best.type) ambiguous=true;
        }
        return ambiguous?null:best;
    }
    Transport route(InetAddress peer) {
        Subnet best=match(peer);
        return best==null?Transport.LAN:best.type;
    }
    InetAddress tetherAddress(InetAddress peer) {
        Subnet best=match(peer);
        return best!=null && best.type==Transport.TETHER?best.local:null;
    }
}
