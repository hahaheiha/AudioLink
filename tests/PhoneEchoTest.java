package io.miclink;

import java.io.File;
import java.util.Arrays;
import java.util.Random;

public final class PhoneEchoTest {
    static void check(boolean condition,String name) {
        if (!condition) throw new AssertionError(name);
    }
    static void stereo(byte[] data,int i,int l,int r) {
        int k=4*i;
        data[k]=(byte)l; data[k+1]=(byte)(l>>8);
        data[k+2]=(byte)r; data[k+3]=(byte)(r>>8);
    }
    static int waitFor(PhoneEcho echo,int expected) throws InterruptedException {
        for (int i=0;i<500;i++) {
            int state=echo.filter(new short[480],()->0,false);
            if (state==expected) return state;
            Thread.sleep(5);
        }
        throw new AssertionError("No echo status "+expected);
    }
    public static void main(String[] args) throws Exception {
        short[] mic=new short[480];
        byte[] pcm=new byte[1920];
        for (int i=0;i<480;i++) stereo(pcm,i,3800,-200);
        PhoneEcho.Reference ref=new PhoneEcho.Reference();
        ref.append(pcm,0);
        ref.append(pcm,960);
        ref.read(mic,0);
        check(mic[239]==1800 && mic[240]==0,"Partial write or stereo downmix");
        ref.read(mic,240);
        check(Arrays.equals(mic,new short[480]),"Underrun repeated playback");
        ref=new PhoneEcho.Reference();
        for (int n=1;n<=12;n++) {
            for (int i=0;i<480;i++) stereo(pcm,i,n,n);
            ref.append(pcm,pcm.length);
        }
        for (int n=1;n<=12;n++) {
            ref.read(mic,(n-1)*480);
            check(mic[0]==n && mic[479]==n,"Burst playback order");
        }
        ref.read(mic,12*480);
        check(Arrays.equals(mic,new short[480]),"No queued audio");
        try (PhoneEcho failed=new PhoneEcho(()->{throw new UnsatisfiedLinkError();})) {
            failed.request(true);
            waitFor(failed,Link.ECHO_FAILED);
            mic[17]=301;
            check(failed.filter(mic,()->0,false)==Link.ECHO_FAILED && mic[17]==301,"Raw fallback");
        }
        System.load(new File("build/test/webrtc-apm.dll").getAbsolutePath());
        System.load(new File("build/test/phoneecho.dll").getAbsolutePath());
        try (PhoneEcho echo=new PhoneEcho(()->{})) {
            check(echo.filter(mic,()->0,false)==Link.ECHO_OFF && mic[17]==301,"Default off");
            echo.request(true);
            waitFor(echo,Link.ECHO_ON);
            Random rng=new Random(316);
            short[][] frames=new short[8][480];
            double before=0,after=0;
            int[] head={0};
            PhoneEcho.Head player=()->head[0];
            for (int n=0;n<700;n++) {
                for (int i=0;i<480;i++) {
                    int sample=rng.nextInt(6001)-3000;
                    stereo(pcm,i,sample,sample);
                    mic[i]=frames[n%8][i];
                    frames[n%8][i]=(short)(sample/2);
                    if (n>=400) before+=mic[i]*mic[i];
                }
                echo.accepted(pcm,pcm.length);
                check(echo.filter(mic,player,false)==Link.ECHO_ON,"Enabled state");
                head[0]+=480;
                if (n>=400) for (int v:mic) after+=v*v;
            }
            double db=10*Math.log10(after/before);
            System.out.printf("Phone Java/JNI 80 ms simulated echo %.1f dB%n",db);
            check(db<-6,"Echo attenuation");
            echo.filter(mic,player,true);
            Arrays.fill(mic,(short)0);
            echo.filter(mic,player,false);
            for (short v:mic) check(Math.abs(v)<4,"Stale mic tail");
            echo.request(false);
            mic[3]=42;
            check(echo.filter(mic,player,false)==Link.ECHO_OFF && mic[3]==42,"Live disable");
        }
        System.out.println("Downmix, partial writes, underrun, unavailable ABI, mute and live bypass OK");
    }
}
