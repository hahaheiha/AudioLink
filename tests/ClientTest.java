package io.miclink;

import java.io.*;
import java.net.SocketException;

public final class ClientTest {
    public static void main(String[] args) throws Exception {
        Link link=new Link(Link.MIC,Transport.valueOf(args[1]));
        for (int stage=0;stage<2;stage++) {
            final boolean first=stage==0;
            try {
                link.run("127.0.0.1",Integer.parseInt(args[0]),"JvmPhone",new Link.Listener() {
                    public void pairing(String code) {
                        if (!first) throw new AssertionError("Unnecessary pairing");
                        System.out.println(code);
                    }
                    public void ready(OutputStream stream) throws IOException {
                        link.reportProfile(stream,first,true);
                        byte[] frame=new byte[Link.FRAME+1];
                        frame[0]=Link.AUDIO; frame[1]=90; frame[2]=5;
                        for (int n=0;n<(first?100:600);n++) {
                            stream.write(frame);
                            try { Thread.sleep(10); } catch (InterruptedException e) { throw new IOException(e); }
                        }
                        if (first) throw new SocketException("simulated drop");
                        throw new AssertionError("No disconnect");
                    }
                });
            } catch (Link.End end) {
                if (first) throw end;
                return;
            } catch (IOException e) {
                if (!first || !"simulated drop".equals(e.getMessage())) throw e;
                Thread.sleep(500);
            }
        }
    }
}
