package io.miclink;

import java.io.IOException;
import java.net.*;

/** Two UI choices. Network discovery and manual IP entry resolve the same physical route. */
enum Transport {
    LAN(0,43961,3,"局域网","连接失败，请检查网络和电脑防火墙"),
    // Wi-Fi is a LAN path on the wire. The extra label is local to the phone.
    WIFI(0,43961,3,"Wi-Fi","连接失败，请检查网络和电脑防火墙"),
    TETHER(4,43961,3,"USB 共享","请检查 USB 网络共享、电脑 USB 地址和防火墙"),
    DIRECT(8,43963,8,"USB 直连","USB 直连失败，请检查电脑端开关和手机调试授权");

    static final String LOOPBACK="127.0.0.1";
    final int flag,port,initialRetries;
    final String label,error;

    Transport(int flag,int port,int retries,String label,String error) {
        this.flag=flag;this.port=port;initialRetries=retries;this.label=label;this.error=error;
    }
    boolean usesLan() {return this==LAN || this==WIFI;}

    Transport connect(Socket socket,String address,int port) throws IOException {
        if (this==DIRECT && !LOOPBACK.equals(address)) throw new Link.End(error);
        InetAddress peer=InetAddress.getByName(address);
        if (this==TETHER) {
            // Recheck the USB interface on each attempt. Never resume over Wi-Fi.
            InetAddress local=LocalNetworks.read().tetherAddress(peer);
            if (local==null) throw new SocketException("USB tethering unavailable");
            socket.bind(new InetSocketAddress(local,0));
        }
        socket.connect(new InetSocketAddress(peer,port),3500);
        if (usesLan()) {
            // Once connected, use the actual socket instead of the pre-connection subnet estimate.
            try {
                NetworkInterface nic=NetworkInterface.getByInetAddress(socket.getLocalAddress());
                if (nic!=null) return LocalNetworks.type(nic.getName());
            } catch (SocketException | SecurityException ignored) {}
        }
        return this;
    }
}
