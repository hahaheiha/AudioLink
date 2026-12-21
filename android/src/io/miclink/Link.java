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
    static final int AUDIO = 1, STOP = 0;

    interface Listener {
        void pairing(String code);
        void ready(OutputStream out) throws IOException;
    }

    static final class End extends IOException {
        End(String reason) { super(reason); }
    }

    private final byte[] token = new byte[32];
    private byte[] pinned;
    private volatile Socket active;
    private volatile boolean stopped;
    private volatile String failure;

    Link() { new SecureRandom().nextBytes(token); }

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
            byte[] label = model.getBytes(UTF_8);
            if (label.length == 0 || label.length > 128) label = "Android".getBytes(UTF_8);
            ByteArrayOutputStream hello = new ByteArrayOutputStream();
            hello.write(1); hello.write(token); hello.write(label.length); hello.write(label);
            output.write(hello.toByteArray());
            int reply = control(input);
            if (reply == 1) {
                MessageDigest sha = MessageDigest.getInstance("SHA-256");
                sha.update(cert);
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
            if (reply != 2 || pinned == null) throw new End("请在电脑上重新配对");
            if (stopped) throw new End("已停止");
            tls.setSoTimeout(4500);
            // A missing ACK also interrupts a blocked audio write when Wi-Fi disappears.
            Thread watchdog = new Thread(() -> {
                try {
                    while (!stopped && control(input) == 2) {}
                } catch (End e) {
                    if (active == raw) failure = e.getMessage();
                } catch (IOException ignored) {
                } finally { abort(raw); }
            }, "miclink-ack");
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
