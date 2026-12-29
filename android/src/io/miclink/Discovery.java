package io.miclink;

import android.os.Build;
import android.os.SystemClock;
import java.net.*;
import java.io.IOException;
import java.util.function.Consumer;
import static java.nio.charset.StandardCharsets.UTF_8;

final class Discovery extends Thread {
    static final class Peer {
        final String ip,name;
        final Transport transport;
        final long lastSeen=SystemClock.elapsedRealtime();
        Peer(InetAddress address,String name,LocalNetworks networks) {
            ip=address.getHostAddress();this.name=name;transport=networks.route(address);
        }
    }
    private final Consumer<Peer> listener;
    private final Consumer<LocalNetworks> onNetworks;
    private LocalNetworks networks=new LocalNetworks();
    final boolean search;
    private volatile boolean done;
    private volatile DatagramSocket socket;
    private volatile long next;

    Discovery(boolean search,Consumer<LocalNetworks> onNetworks,Consumer<Peer> callback) {
        super("miclink-lan");
        this.search=search;this.onNetworks=onNetworks;listener=callback;
    }
    void refresh() { next=0; }
    void shutdown() {
        done=true;interrupt();
        DatagramSocket s=socket;
        if (s!=null) s.close();
    }
    private void send(InetAddress address) {
        byte[] query=(Link.PROTOCOL+" FIND "+Build.MODEL).getBytes(UTF_8);
        try { socket.send(new DatagramPacket(query,query.length,address,Transport.LAN.port)); }
        catch (IOException ignored) {}
    }
    private void refreshNetworks() {
        try { networks=LocalNetworks.read(); }
        catch (SocketException | SecurityException error) { networks=new LocalNetworks(); }
        onNetworks.accept(networks);
    }
    public void run() {
        try {
            if (!search) {
                // Direct USB and active sessions only need the tether warning. Never broadcast here.
                while (!done) {
                    refreshNetworks();
                    try { Thread.sleep(3000); } catch (InterruptedException stop) { return; }
                }
                return;
            }
            if (done) return;
            try { socket=new DatagramSocket(Transport.LAN.port+1); }
            catch (BindException e) { socket=new DatagramSocket(); }
            socket.setBroadcast(true);
            socket.setSoTimeout(450);
            byte[] buffer=new byte[200];
            while (!done) {
                if (SystemClock.elapsedRealtime()>=next) {
                    next=SystemClock.elapsedRealtime()+3000;
                    refreshNetworks();
                    send(InetAddress.getByName("255.255.255.255"));
                    for (InetAddress broadcast:networks.broadcasts) send(broadcast);
                }
                DatagramPacket packet=new DatagramPacket(buffer,buffer.length);
                try { socket.receive(packet); } catch (SocketTimeoutException wait) { continue; }
                if (packet.getPort()!=Transport.LAN.port || !(packet.getAddress() instanceof Inet4Address)) continue;
                String data=new String(buffer,0,packet.getLength(),UTF_8);
                if (data.equals(Link.PROTOCOL+" SEARCH")) send(packet.getAddress());
                else if (data.startsWith(Link.PROTOCOL+" PC ") && data.length()<80)
                    listener.accept(new Peer(packet.getAddress(),data.substring(Link.PROTOCOL.length()+4).replaceAll("[^\\p{L}\\p{N} ._-]",""),networks));
            }
        } catch (IOException | SecurityException ignored) {
            // Manual IP entry is available even on access points that block broadcast.
        } finally { if (socket!=null) socket.close(); }
    }
}
