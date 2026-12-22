#pragma once
#include <algorithm>
#include <atomic>
#include <cmath>
#include <cstdint>
#include <vector>

// One immutable song buffer per stream. The game thread writes commands.
// Only the callback publishes progress, tagged so a seek cannot be overwritten
// by an in-flight buffer from an earlier preview. No locks in the callback.
struct Mixer {
    std::vector<float> pcm;
    int rate{}, channels{}, outputRate{};
    std::atomic<int64_t> cursor{0};
    std::atomic<double> start{0};
    std::atomic<float> speed{1};
    std::atomic<bool> preview{false}, playing{false}, failed{false};
    std::atomic<unsigned> generation{0};
    int64_t rendered=0;
    unsigned seen=0;

    std::atomic<int64_t> progress{0};
    std::atomic<unsigned> published{0};

    void seek(double seconds, float pitch, double elapsed, bool sample) {
        ++generation;
        start=seconds;
        speed=pitch;
        preview=sample;
        cursor=std::llround(elapsed*outputRate);
        playing=true;
        ++generation;
    }

    double time() const {
        const auto frames=published.load()==generation.load() ? progress.load() : cursor.load();
        return double(frames)/outputRate;
    }

    void mix(float* output, int count) {
        std::fill_n(output,count*2,0.f);
        unsigned token=generation.load();
        if (token%2 || !playing.load()) return;
        if (token!=seen) { rendered=cursor.load(); seen=token; }
        const double step=double(rate)*speed.load()/outputRate;
        const double first=start.load()*rate;
        const bool sample=preview.load();
        if (token!=generation.load()) return;
        const int frames=int(pcm.size())/channels;
        for (int i=0;i<count;++i,++rendered) {
            if (rendered<0 || (sample && rendered>=3*outputRate)) continue;
            double p=first+rendered*step;
            if (p>=frames) continue;
            int j=int(p), next=std::min(j+1,frames-1);
            for (int side=0;side<2;++side) {
                int c=channels==1 ? 0 : side;
                float v=pcm[j*channels+c];
                output[2*i+side]=v+float(p-j)*(pcm[next*channels+c]-v);
            }
        }
        progress=rendered;
        published=token;
    }
};
