// One instance per microphone session, called only on the capture thread.
// C ABI exported by the pinned SoundFlow WebRTC APM build.
#include <jni.h>
#include <stdint.h>

extern void *webrtc_apm_create(void);
extern void webrtc_apm_destroy(void *);
extern void *webrtc_apm_config_create(void);
extern void webrtc_apm_config_destroy(void *);
extern void webrtc_apm_config_set_echo_canceller(void *, int, int);
extern void webrtc_apm_config_set_noise_suppression(void *, int, int);
extern void webrtc_apm_config_set_gain_controller1(void *, int, int, int, int, int);
extern int webrtc_apm_apply_config(void *, void *);
extern int webrtc_apm_initialize(void *);
extern void *webrtc_apm_stream_config_create(int, size_t);
extern void webrtc_apm_stream_config_destroy(void *);
extern void webrtc_apm_set_stream_delay_ms(void *, int);
extern int webrtc_apm_process_reverse_stream(void *, const float **, void *, void *, float **);
extern int webrtc_apm_process_stream(void *, const float **, void *, void *, float **);

JNIEXPORT jboolean JNICALL Java_io_miclink_PhoneEcho_open(JNIEnv *env, jclass cls, jlongArray result) {
    (void)cls;
    void *apm = webrtc_apm_create();
    void *config = webrtc_apm_config_create();
    void *stream = webrtc_apm_stream_config_create(48000, 1);
    if (config && apm && stream) {
        webrtc_apm_config_set_noise_suppression(config, 0, 1);
        webrtc_apm_config_set_gain_controller1(config, 0, 1, 6, 9, 1);
        webrtc_apm_config_set_echo_canceller(config, 1, 0);
        if (!webrtc_apm_apply_config(apm, config) && !webrtc_apm_initialize(apm)) {
            jlong ptrs[2] = {(jlong)(intptr_t)apm, (jlong)(intptr_t)stream};
            webrtc_apm_config_destroy(config);
            (*env)->SetLongArrayRegion(env, result, 0, 2, ptrs);
            return JNI_TRUE;
        }
    }
    if (config) webrtc_apm_config_destroy(config);
    if (apm) webrtc_apm_destroy(apm);
    if (stream) webrtc_apm_stream_config_destroy(stream);
    return JNI_FALSE;
}

JNIEXPORT void JNICALL Java_io_miclink_PhoneEcho_release(JNIEnv *env, jclass cls, jlong a, jlong s) {
    (void)env; (void)cls;
    webrtc_apm_destroy((void *)(intptr_t)a);
    webrtc_apm_stream_config_destroy((void *)(intptr_t)s);
}

enum { FRAME = 480 };
JNIEXPORT jboolean JNICALL Java_io_miclink_PhoneEcho_process(JNIEnv *env, jclass cls,
        jlong a, jlong s, jshortArray render, jshortArray mic, jint delay) {
    (void)cls;
    void *apm = (void *)(intptr_t)a, *stream = (void *)(intptr_t)s;
    jshort pcm[FRAME];
    float samples[FRAME], *out = samples;
    const float *in = samples;
    (*env)->GetShortArrayRegion(env, render, 0, FRAME, pcm);
    for (int i=0; i<FRAME; ++i) samples[i] = pcm[i] / 32768.f;
    if (webrtc_apm_process_reverse_stream(apm, &in, stream, stream, &out)) return JNI_FALSE;
    (*env)->GetShortArrayRegion(env, mic, 0, FRAME, pcm);
    for (int i=0; i<FRAME; ++i) samples[i] = pcm[i] / 32768.f;
    webrtc_apm_set_stream_delay_ms(apm, delay);
    if (webrtc_apm_process_stream(apm, &in, stream, stream, &out)) return JNI_FALSE;
    for (int i=0; i<FRAME; ++i) {
        float value = samples[i] * 32768.f;
        pcm[i] = value > 32767 ? 32767 : value < -32768 ? -32768 : (jshort)value;
    }
    (*env)->SetShortArrayRegion(env, mic, 0, FRAME, pcm);
    return JNI_TRUE;
}
