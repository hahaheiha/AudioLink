package io.miclink;

import android.media.*;
import android.media.audiofx.*;
import java.util.ArrayList;

/** The recorder and optional Android preprocessors share a single session. */
final class Capture implements AutoCloseable {
    final AudioRecord recorder;
    private final ArrayList<AudioEffect> effects=new ArrayList<>();
    private final ArrayList<String> names=new ArrayList<>();
    final boolean voice;

    static Capture open(boolean preferVoice,int bufferSize) {
        if (preferVoice) {
            try { return new Capture(true,bufferSize); }
            catch (IllegalArgumentException | IllegalStateException | UnsupportedOperationException unsupported) {
                // Some devices accept MIC at 48 kHz but reject VOICE_COMMUNICATION.
            }
        }
        return new Capture(false,bufferSize);
    }

    private Capture(boolean communication,int bufferSize) {
        voice=communication;
        recorder=new AudioRecord(voice?MediaRecorder.AudioSource.VOICE_COMMUNICATION:MediaRecorder.AudioSource.MIC,
                48000,AudioFormat.CHANNEL_IN_MONO,AudioFormat.ENCODING_PCM_16BIT,bufferSize);
        try {
            if (recorder.getState()!=AudioRecord.STATE_INITIALIZED)
                throw new IllegalStateException("Audio source unavailable");
            if (voice) {
                enable("降噪",NoiseSuppressor::create);
                enable("回声消除",AcousticEchoCanceler::create);
                enable("自动增益",AutomaticGainControl::create);
            }
            recorder.startRecording();
            if (recorder.getRecordingState()!=AudioRecord.RECORDSTATE_RECORDING)
                throw new IllegalStateException("Cannot start recording");
        } catch (RuntimeException e) {
            close();
            throw e;
        }
    }

    private interface Factory { AudioEffect create(int session); }

    private void enable(String label,Factory factory) {
        try {
            AudioEffect effect=factory.create(recorder.getAudioSessionId());
            if (effect==null) return;
            effects.add(effect);
            names.add(label);
            if (!effect.getEnabled() && effect.hasControl()) effect.setEnabled(true);
        } catch (RuntimeException unavailable) {
            // A vendor may advertise an effect without allowing third-party control.
        }
    }

    String profile(boolean requested) {
        return voice?"通话语音":requested?"普通麦克风（通话音源不可用）":"普通麦克风";
    }

    String describe(boolean requested) {
        if (!voice) return profile(requested);
        ArrayList<String> enabled=new ArrayList<>();
        for (int i=0;i<effects.size();i++) {
            try { if (effects.get(i).getEnabled()) enabled.add(names.get(i)); }
            catch (RuntimeException ignored) {}
        }
        return "通话语音  ·  "+(enabled.isEmpty()?"未检测到已启用的系统音效":"已开启"+String.join("、",enabled));
    }

    @Override public void close() {
        for (AudioEffect effect:effects) {
            try { effect.release(); } catch (RuntimeException ignored) {}
        }
        recorder.release();
    }
}
