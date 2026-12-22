package io.miclink;

import android.media.*;
import android.os.Process;

/** One playback session per connection. The network thread must never block on a full mixer. */
final class Playback implements AutoCloseable,PhoneEcho.Head {
    private final AudioManager manager;
    private AudioFocusRequest focus;
    private AudioTrack track;
    private volatile boolean focused=true;
    private boolean closed;

    private final PhoneEcho echo;
    Playback(AudioManager manager,PhoneEcho echo) { this.manager=manager; this.echo=echo; }
    @Override public synchronized int playbackHead() { return track.getPlaybackHeadPosition(); }

    synchronized void start() throws Link.End {
        if (closed) throw new Link.End("播放已结束");
        int minimum=AudioTrack.getMinBufferSize(48000,AudioFormat.CHANNEL_OUT_STEREO,AudioFormat.ENCODING_PCM_16BIT);
        if (minimum<=0) throw new Link.End("手机不支持 48 kHz 立体声");
        AudioAttributes attrs=new AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_MEDIA)
                .setContentType(AudioAttributes.CONTENT_TYPE_MUSIC).build();
        focus=new AudioFocusRequest.Builder(AudioManager.AUDIOFOCUS_GAIN)
                .setAudioAttributes(attrs).setOnAudioFocusChangeListener(change->focused=change>0).build();
        try {
            if (manager.requestAudioFocus(focus)!=AudioManager.AUDIOFOCUS_REQUEST_GRANTED)
                throw new Link.End("暂时无法播放，请结束其他通话后重试");
            track=new AudioTrack.Builder().setAudioAttributes(attrs)
                    .setAudioFormat(new AudioFormat.Builder().setSampleRate(48000)
                        .setEncoding(AudioFormat.ENCODING_PCM_16BIT).setChannelMask(AudioFormat.CHANNEL_OUT_STEREO).build())
                    .setBufferSizeInBytes(Math.max(minimum,Link.STEREO_BYTES*6))
                    .setTransferMode(AudioTrack.MODE_STREAM).build();
            track.play();
        } catch (RuntimeException e) { throw new Link.End("无法启动手机扬声器"); }
    }

    private boolean scheduled;
    synchronized void write(byte[] pcm,boolean muted) throws Link.End {
        if (closed || track==null) return;
        if (!scheduled) {
            Process.setThreadPriority(Process.THREAD_PRIORITY_AUDIO);
            scheduled=true;
        }
        if (muted || !focused) java.util.Arrays.fill(pcm,(byte)0);
        int count=track.write(pcm,0,pcm.length,AudioTrack.WRITE_NON_BLOCKING);
        if (count<0) throw new Link.End("播放已中断，请重新连接");
        if (echo!=null && count>0) echo.accepted(pcm,count);
    }

    @Override public synchronized void close() {
        closed=true;
        if (track!=null) {
            try {track.pause();track.flush();} catch (IllegalStateException ignored) {}
            track.release();
            track=null;
        }
        if (focus!=null) manager.abandonAudioFocusRequest(focus);
    }
}
