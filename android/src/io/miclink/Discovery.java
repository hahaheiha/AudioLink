package io.miclink;

import android.os.Build;
import android.os.SystemClock;
import java.net.*;
import java.io.IOException;
import java.util.*;
import static java.nio.charset.StandardCharsets.UTF_8;

final class Discovery extends Thread {
    interface Listener { void found(String ip,String name,boolean usb); }
    private final Listener listener;
    private final boolean usbOnly;
    private volatile boolean done;
    private volatile DatagramSocket socket;
    private volatile long next;

    Discovery(boolean usbOnly,Listener callback) {
        super("miclink-lan");this.usbOnly=usbOnly;listener=callback;
    }
    void refresh() { next=0; }
    void shutdown() {
        done=true;
        DatagramSocket s=socket;
        if (s!=null) s.close();
    }
    private void send(InetAddress address) {
        byte[] query=(Link.PROTOCOL+" FIND "+Build.MODEL).getBytes(UTF_8);
        try { socket.send(new DatagramPacket(query,query.length,address,Link.PORT)); }
        catch (IOException ignored) {}
    }
    private void search() throws IOException {
        if (!usbOnly) send(InetAddress.getByName("255.255.255.255"));
        Enumeration<NetworkInterface> networks=NetworkInterface.getNetworkInterfaces();
        if (networks==null) return;
        while (networks.hasMoreElements()) {
            NetworkInterface net=networks.nextElement();
            if (usbOnly && !UsbTether.isUsb(net.getName())) continue;
            if (!net.isUp() || net.isLoopback()) continue;
            for (InterfaceAddress entry:net.getInterfaceAddresses())
                if (entry.getBroadcast()!=null) send(entry.getBroadcast());
        }
    }
    public void run() {
        try {
            try { socket=new DatagramSocket(Link.PORT+1); }
            catch (BindException e) { socket=new DatagramSocket(); }
            socket.setBroadcast(true);
            socket.setSoTimeout(450);
            byte[] buffer=new byte[200];
            while (!done) {
                if (SystemClock.elapsedRealtime()>=next) {
                    next=SystemClock.elapsedRealtime()+3000;
                    try { search(); } catch (IOException ignored) {}
                }
                DatagramPacket packet=new DatagramPacket(buffer,buffer.length);
                try { socket.receive(packet); } catch (SocketTimeoutException wait) { continue; }
                if (packet.getPort()!=Link.PORT || !(packet.getAddress() instanceof Inet4Address)) continue;
                String data=new String(buffer,0,packet.getLength(),UTF_8);
                boolean usb=UsbTether.localFor(packet.getAddress())!=null;
                if (usbOnly && !usb) continue;
                if (data.equals(Link.PROTOCOL+" SEARCH")) send(packet.getAddress());
                else if (data.startsWith(Link.PROTOCOL+" PC ") && data.length()<80)
                    listener.found(packet.getAddress().getHostAddress(),data.substring(Link.PROTOCOL.length()+4).replaceAll("[^\\p{L}\\p{N} ._-]",""),usb);
            }
        } catch (IOException | SecurityException ignored) {
            // Manual IP entry is available even on access points that block broadcast.
        } finally { if (socket!=null) socket.close(); }
    }
}
