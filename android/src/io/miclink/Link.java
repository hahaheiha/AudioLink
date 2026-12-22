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
    static final int PORT = 43961;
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

    // The suffix is ignored by legacy receivers. Only a negotiated READY_PROFILE
    // reply allows the extra byte before the first microphone frame.
    private static final String PROFILE_V1="\0\1";
    // Keep the profile suffix last so a 1.3–1.5 receiver can still read it.
    private static final String DUPLEX_V2="\0\2"+PROFILE_V1;
    private static final int READY_PROFILE=7, READY_ECHO=8;
    static final int ECHO_OFF=8, ECHO_ON=9, ECHO_FAILED=10;
    private boolean sendProfile;
    void reportProfile(OutputStream stream,boolean voice,boolean requested) throws IOException {
        if (sendProfile) stream.write(voice?1:requested?2:0);
    }

    private final int mode;
    Link() { this(MIC); }
    Link(int mode) {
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
        if (value < 0) throw new EOFException();
        return value;
    }

    // The phone initiates. The user compares the displayed code and approves on
    // Windows. Pin the first peer for this session, including network retries.
    void run(String address, String model, Listener listener) throws Exception {
        run(address, PORT, model, listener);
    }
    void run(String address, int port, String model, Listener listener) throws Exception {
        Socket raw = new Socket();
        active = raw;
        failure = null;
        try {
            if (stopped) throw new End("已停止");
            raw.setTcpNoDelay(true);
            raw.setSendBufferSize(8192);
            raw.connect(new InetSocketAddress(address, port), 3500);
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
            String suffix=mode==BOTH?DUPLEX_V2:(mode&MIC)!=0?PROFILE_V1:"";
            byte[] label = (model+suffix).getBytes(UTF_8);
            if (model.isEmpty() || label.length > 128) label = ("Android"+suffix).getBytes(UTF_8);
            ByteArrayOutputStream hello = new ByteArrayOutputStream();
            hello.write(mode); hello.write(token); hello.write(label.length); hello.write(label);
            output.write(hello.toByteArray());
            int reply;
            try { reply=control(input); }
            catch (EOFException e) {
                if (mode!=MIC && pinned==null) throw new End("请确认电脑端已更新到 1.2");
                throw e;
            }
            if (reply == 1) {
                MessageDigest sha = MessageDigest.getInstance("SHA-256");
                sha.update(cert);
                if (mode!=MIC) sha.update((byte)mode);
                byte[] hash = sha.digest(token);
                int number = ((hash[0]&255)<<16) | ((hash[1]&255)<<8) | (hash[2]&255);
                listener.pairing(String.format(Locale.ROOT,"%06d",number%1000000));
                if (stopped) throw new End("已停止");
                pinned = cert;
                // The initial tap is the phone's consent. Retain the 1.0 wire format.
                output.write(1);
                tls.setSoTimeout(46000);
                try { reply = control(input); }
                catch (SocketTimeoutException expired) { throw new End("电脑确认超时"); }
            }
            final boolean echoControl = reply == READY_ECHO && mode == BOTH;
            sendProfile = echoControl || (reply == READY_PROFILE && (mode&MIC)!=0);
            if ((!sendProfile && reply != 2) || pinned == null) throw new End("请在电脑上重新配对");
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
                        if (echoControl && (type==ECHO_ON || type==ECHO_OFF)) {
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
