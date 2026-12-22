package io.miclink;

import java.util.Arrays;

/** Per-connection WebRTC echo canceller. The recorder owns all native calls. */
final class PhoneEcho implements AutoCloseable {
    interface Loader { void load() throws Exception; }
    interface Head { int playbackHead(); }
    private static native boolean open(long[] handles);
    private static native void release(long apm,long stream);
    private static native boolean process(long apm,long stream,short[] reference,short[] mic,int delay);

    private final Loader loader;
    private final long[] handles=new long[2];
    private final Reference history=new Reference();
    private final short[] reference=new short[480];
    private volatile boolean requested;
    private volatile int loaded;
    private int status=Link.ECHO_OFF;

    PhoneEcho(Loader loader) { this.loader=loader; }

    // The downlink owns requests. Do not unpack native libraries on an audio thread.
    void request(boolean enable) {
        requested=enable;
        if (enable && loaded==0) {
            loaded=1;
            new Thread(()->{
                try { loader.load(); loaded=2; }
                catch (Exception | LinkageError unavailable) { loaded=-1; }
            },"miclink-echo-load").start();
        }
    }
    void accepted(byte[] pcm,int count) { history.append(pcm,count); }

    // A status change is sent in-band immediately before the first affected frame.
    int filter(short[] pcm,Head player,boolean muted) {
        if (!requested) {
            if (status!=Link.ECHO_OFF) close();
            return status=Link.ECHO_OFF;
        }
        if (loaded==-1 || status==Link.ECHO_FAILED) return status=Link.ECHO_FAILED;
        if (loaded!=2) return status;
        if (muted) {
            close();
            return status;
        }
        try {
            if (handles[0]==0 && !open(handles)) return status=Link.ECHO_FAILED;
            int delay=history.read(reference,player.playbackHead());
            if (process(handles[0],handles[1],reference,pcm,delay)) return status=Link.ECHO_ON;
        } catch (RuntimeException | LinkageError unavailable) {
            // Preserve the ordinary mic path even when this ABI cannot load APM.
        }
        close();
        return status=Link.ECHO_FAILED;
    }
    @Override public void close() {
        if (handles[0]!=0) {
            release(handles[0],handles[1]);
            handles[0]=handles[1]=0;
        }
        history.resetCursor();
    }

    // Keep accepted PCM in playback-frame coordinates, independent of Wi-Fi bursts.
    // read() follows AudioTrack's wrapping 32-bit head with a short look-ahead.
    static final class Reference {
        private final short[] ring=new short[480*64];
        private long written,next=-1;
        synchronized void append(byte[] stereo,int bytes) {
            for (int i=0;i+3<bytes;i+=4) {
                int left=(stereo[i+1]<<8)|(stereo[i]&255);
                int right=(stereo[i+3]<<8)|(stereo[i+2]&255);
                ring[(int)(written++%ring.length)]=(short)((left+right)/2);
            }
        }
        synchronized void resetCursor() { next=-1; }
        synchronized int read(short[] output,int rawHead) {
            long head=written-(int)(written-rawHead);
            head=Math.max(0,Math.min(head,written));
            // Smooth small head jitter, resync after a stall or a long mute.
            if (next<0 || next<head-960)
                next=Math.max(0,Math.min(head,written-480));
            // A stalled output must not replay the same reference or run ahead.
            if (next>head+1920) {
                Arrays.fill(output,(short)0);
                return 0;
            }
            next=Math.max(next,written-ring.length);
            int delay=(int)Math.max(0,Math.min(500,(next-head)/48));
            int n=(int)Math.min(output.length,written-next);
            for (int i=0;i<n;i++) output[i]=ring[(int)(next++%ring.length)];
            Arrays.fill(output,n,output.length,(short)0);
            return delay;
        }
    }
}
