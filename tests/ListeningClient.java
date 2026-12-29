package io.miclink;
import java.io.*;
import java.net.SocketException;
import java.util.concurrent.atomic.AtomicInteger;

public final class ListeningClient {
    public static void main(String[] args) throws Exception {
        int mode=Integer.parseInt(args[1]);
        Link link=new Link(mode,Transport.DIRECT);
        AtomicInteger hits=new AtomicInteger(), silent=new AtomicInteger(), pairs=new AtomicInteger(), runs=new AtomicInteger();
        Link.Listener peer=new Link.Listener() {
            public void pairing(String code) {
                if (pairs.incrementAndGet()!=1) throw new AssertionError("Unnecessary reapproval");
                System.out.println(code);
            }
            private volatile boolean echoWanted;
            public void echo(boolean enabled) { echoWanted=enabled; }
            public void play(byte[] pcm) {
                double x=0,y=0;
                int peak=0;
                for (int k=0;k<480;k++) {
                    int v=(pcm[k*4+1]<<8)|(pcm[k*4]&255);
                    peak=Math.max(peak,Math.abs(v));
                    x+=v*Math.cos(k*Math.PI/24);
                    y+=v*Math.sin(k*Math.PI/24);
                }
                if (Math.hypot(x,y)/240>100) hits.incrementAndGet();
                if (hits.get()>10 && peak==0) silent.incrementAndGet();
            }
            public void ready(OutputStream output) throws IOException {
                if (mode==Link.BOTH) link.reportProfile(output,false,false);
                if (mode==Link.SPEAKER && runs.incrementAndGet()==1) {
                    output.write(2);
                    try { Thread.sleep(350); } catch(InterruptedException e) { throw new IOException(e); }
                    throw new SocketException("simulated speaker drop");
                }
                byte[] frame=new byte[Link.FRAME+1];
                frame[0]=1;frame[1]=90;frame[2]=5;
                int echo=Link.ECHO_OFF,starts=0;
                for (int i=0;i<1100;i++) {
                    if (echoWanted && echo==Link.ECHO_OFF) {
                        echo=(++starts==2)?Link.ECHO_FAILED:Link.ECHO_ON;
                        output.write(echo);
                    } else if (!echoWanted && echo!=Link.ECHO_OFF) {
                        echo=Link.ECHO_OFF;
                        output.write(echo);
                    }
                    if (mode==Link.SPEAKER) output.write(2);
                    else output.write(frame);
                    try { Thread.sleep(10); } catch (InterruptedException e) { throw new IOException(e); }
                }
                throw new AssertionError("PC did not disconnect");
            }
        };
        if (mode==Link.SPEAKER) {
            try {link.run("127.0.0.1",Integer.parseInt(args[0]),"ListeningPhone",peer);}
            catch (SocketException e) {if (!"simulated speaker drop".equals(e.getMessage())) throw e;}
            Thread.sleep(750);
        }
        try { link.run("127.0.0.1",Integer.parseInt(args[0]),"ListeningPhone",peer); }
        catch (Link.End stopped) {
            System.out.println("mode="+mode+" 1kHz="+hits+" silence="+silent);
            if(hits.get()<20 || silent.get()<10 || pairs.get()!=1) throw new AssertionError("Audio test failed");
            return;
        }
        throw new AssertionError("Missing stop");
    }
}
