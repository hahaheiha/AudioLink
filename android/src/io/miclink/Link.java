package io.miclink;

import java.io.*;
import java.net.*;
import java.security.*;
import java.security.cert.X509Certificate;
import java.util.Locale;
import javax.net.ssl.*;
import static java.nio.charset.StandardCharsets.UTF_8;

/** Wire protocol shared by the foreground service and the JVM integration test. */
final class Link {
    static final String PROTOCOL="AL2";
    static final int PORT = 43961, ADB_PORT = 43963;
    static final int LAN = 0, USB_NET = 4, USB_ADB = 8;
    static final String LOOPBACK="127.0.0.1";
    static final int FRAME = 960;
    static final int MIC = 1, SPEAKER = 2, BOTH = 3;
    static final int STEREO_BYTES = FRAME * 2;
    static final int AUDIO = 1, STOP = 0;

    interface Listener {
        void pairing(String code);
        void ready(OutputStream out) throws IOException;
        default void echo(boolean enabled) {}
        default void play(byte[] pcm) throws IOException { throw new End("未启用扬声器"); }
    }

    static final class End extends IOException {
        End(String reason) { super(reason); }
    }

    private final byte[] token = new byte[32];
    private byte[] pinned;
    private volatile Socket active;
    private volatile boolean stopped;
    private volatile String failure;

    static final int ECHO_OFF=8, ECHO_ON=9, ECHO_FAILED=10;
    void reportProfile(OutputStream stream,boolean voice,boolean requested) throws IOException {
        stream.write(voice?1:requested?2:0);
    }

    private final int mode,transport;
    Link() { this(MIC); }
    Link(int mode) { this(mode,LAN); }
    Link(int mode,int transport) {
        if (transport!=LAN && transport!=USB_NET && transport!=USB_ADB) throw new IllegalArgumentException("unknown transport");
        this.transport=transport;
        if (mode<MIC || mode>BOTH) throw new IllegalArgumentException("unknown mode");
        this.mode=mode;
        new SecureRandom().nextBytes(token);
    }

    void close() {
        stopped = true;
        abort(active);
    }
    static void abort(Socket socket) {
        try { if (socket != null) socket.close(); } catch (IOException ignored) {}
    }
    private static int control(InputStream in) throws IOException {
        int value = in.read();
        if (value == 3) throw new End("电脑已断开或配对超时");
        if (value == 4) throw new IOException("电脑正忙");
        if (value == 6) throw new End("电脑音频设备不可用，请刷新后重连");
        if (value == 11) throw new End("音频协议不匹配");
        if (value < 0) throw new EOFException();
        return value;
    }

    // The phone initiates. The user compares the displayed code and approves on
    // Windows. Pin the first peer for this session, including network retries.
    void run(String address, String model, Listener listener) throws Exception {
        run(address, transport==USB_ADB?ADB_PORT:PORT, model, listener);
    }
    void run(String address, int port, String model, Listener listener) throws Exception {
        Socket raw = new Socket();
        active = raw;
        failure = null;
        try {
            if (stopped) throw new End("已停止");
            raw.setTcpNoDelay(true);
            raw.setSendBufferSize(8192);
            if (transport==USB_ADB && !LOOPBACK.equals(address)) throw new End("USB 调试连接失败，请检查电脑端 USB 设置");
            InetAddress peer=InetAddress.getByName(address);
            if (transport==USB_NET) {
                // Re-resolve on every attempt. Never retry a lost USB link over Wi-Fi.
                InetAddress local=UsbTether.localFor(peer);
                if (local==null) throw new SocketException("USB tethering unavailable");
                raw.bind(new InetSocketAddress(local,0));
            }
            raw.connect(new InetSocketAddress(peer, port), 3500);
            raw.setSoTimeout(5000);
            SSLContext context = SSLContext.getInstance("TLSv1.2");
            context.init(null, new TrustManager[]{new X509TrustManager() {
                public X509Certificate[] getAcceptedIssuers() { return new X509Certificate[0]; }
                public void checkClientTrusted(X509Certificate[] chain, String type) throws java.security.cert.CertificateException {
                    throw new java.security.cert.CertificateException();
                }
                public void checkServerTrusted(X509Certificate[] chain, String type) throws java.security.cert.CertificateException {
                    if (chain == null || chain.length == 0)
                        throw new java.security.cert.CertificateException();
                }
            }}, null);
            SSLSocket tls = (SSLSocket)context.getSocketFactory().createSocket(raw, address, port, true);
            tls.setEnabledProtocols(new String[]{"TLSv1.2"});
            tls.startHandshake();
            byte[] cert = tls.getSession().getPeerCertificates()[0].getEncoded();
            if (pinned != null && !MessageDigest.isEqual(pinned, cert))
                throw new End("电脑身份已变化，请重新配对");
            OutputStream output = tls.getOutputStream();
            InputStream input = tls.getInputStream();
            byte[] label=model.getBytes(UTF_8);
            if (label.length==0 || label.length>128) label="Android".getBytes(UTF_8);
            ByteArrayOutputStream hello = new ByteArrayOutputStream();
            hello.write(PROTOCOL.getBytes(UTF_8));
            hello.write(mode|transport); hello.write(token); hello.write(label.length); hello.write(label);
            output.write(hello.toByteArray());
            int reply=control(input);
            if (reply == 1) {
                MessageDigest sha = MessageDigest.getInstance("SHA-256");
                sha.update(cert);
                sha.update((byte)(mode|transport));
                byte[] hash = sha.digest(token);
                int number = ((hash[0]&255)<<16) | ((hash[1]&255)<<8) | (hash[2]&255);
                listener.pairing(String.format(Locale.ROOT,"%06d",number%1000000));
                if (stopped) throw new End("已停止");
                pinned = cert;
                output.write(1);
                tls.setSoTimeout(46000);
                try { reply = control(input); }
                catch (SocketTimeoutException expired) { throw new End("电脑确认超时"); }
            }
            if (reply != 2) throw new End("音频协议不匹配");
            if (pinned == null) throw new End("请在电脑上重新配对");
            if (stopped) throw new End("已停止");
            tls.setSoTimeout(4500);
            // One reader handles all downlink packets and heartbeats. Closing raw
            // also interrupts a blocked upload if the Wi-Fi connection goes away.
            Thread watchdog = new Thread(() -> {
                try {
                    DataInputStream down=new DataInputStream(input);
                    byte[] pcm=new byte[STEREO_BYTES];
                    while (!stopped && active==raw) {
                        int type=control(down);
                        if (type==2) continue;
                        if (mode==BOTH && (type==ECHO_ON || type==ECHO_OFF)) {
                            if (!stopped && active==raw) listener.echo(type==ECHO_ON);
                            continue;
                        }
                        if (type!=5 || (mode&SPEAKER)==0) throw new End("音频协议不匹配");
                        down.readFully(pcm);
                        if (!stopped && active==raw) listener.play(pcm);
                    }
                } catch (End e) {
                    if (active == raw) failure = e.getMessage();
                } catch (RuntimeException failed) {
                    if (active == raw) failure = "手机播放设备不可用";
                } catch (IOException ignored) {
                } finally { abort(raw); }
            }, "miclink-downlink");
            watchdog.setDaemon(true);
            watchdog.start();
            try { listener.ready(output); }
            catch (IOException e) {
                if (failure != null) throw new End(failure);
                throw e;
            }
        } finally {
            active = null;
            abort(raw);
        }
    }
}
