#include "Mixer.hpp"
#include <aaudio/AAudio.h>

namespace {
struct Audio : Mixer {
    AAudioStream* stream{};
    ~Audio() { if (stream) AAudioStream_close(stream); }

    static aaudio_data_callback_result_t render(AAudioStream*, void* user, void* data, int32_t count) {
        static_cast<Audio*>(user)->mix(static_cast<float*>(data),count);
        return AAUDIO_CALLBACK_RESULT_CONTINUE;
    }
};
}
extern "C" Audio* music_create(float* samples,int length,int rate,int channels) {
    auto* a=new Audio;
    a->pcm.assign(samples,samples+length);
    a->rate=rate;
    a->channels=channels;
    AAudioStreamBuilder* b=nullptr;
    if (AAudio_createStreamBuilder(&b)!=AAUDIO_OK) { delete a; return nullptr; }
    AAudioStreamBuilder_setPerformanceMode(b,AAUDIO_PERFORMANCE_MODE_LOW_LATENCY);
    AAudioStreamBuilder_setUsage(b,AAUDIO_USAGE_GAME);
    AAudioStreamBuilder_setFormat(b,AAUDIO_FORMAT_PCM_FLOAT);
    AAudioStreamBuilder_setChannelCount(b,2);
    AAudioStreamBuilder_setDataCallback(b,Audio::render,a);
    AAudioStreamBuilder_setErrorCallback(b,[](AAudioStream*,void* user,aaudio_result_t) {
        static_cast<Audio*>(user)->failed=true;
    },a);
    auto status=AAudioStreamBuilder_openStream(b,&a->stream);
    AAudioStreamBuilder_delete(b);
    if (status!=AAUDIO_OK) { delete a; return nullptr; }
    a->outputRate=AAudioStream_getSampleRate(a->stream);
    AAudioStream_setBufferSizeInFrames(a->stream,2*AAudioStream_getFramesPerBurst(a->stream));
    if (AAudioStream_requestStart(a->stream)!=AAUDIO_OK) { delete a; return nullptr; }
    return a;
}
extern "C" void music_seek(Audio* a,double start,float speed,double elapsed,int preview) {
    a->seek(start,speed,elapsed,preview!=0);
}
extern "C" void music_stop(Audio* a) { if (a) a->playing=false; }
extern "C" double music_time(Audio* a) { return a->failed ? NAN : a->time(); }
extern "C" void music_destroy(Audio* a) { delete a; }
