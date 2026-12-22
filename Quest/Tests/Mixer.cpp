#include "../src/Mixer.hpp"
#include <cassert>

int main() {
    Mixer song;
    song.channels=1;
    song.rate=song.outputRate=4;
    song.pcm={0,.25f,.5f,.75f,1,0,0,0};
    float out[32];
    song.seek(0,1,-1,false);
    song.mix(out,6);
    for (int i=0;i<10;++i) assert(out[i]==0);
    assert(out[10]==.25f && out[11]==.25f && song.time()==.5);
    song.playing=false;
    song.mix(out,4);
    assert(out[0]==0 && song.time()==.5);
    song.seek(.25,.5,0,true);
    assert(song.time()==0);
    song.mix(out,4);
    assert(out[0]==.25f && out[2]==.375f && out[6]==.625f);
    song.channels=2;
    song.pcm.assign(64,1.f);
    song.pcm[3]=.1f;
    song.seek(0,1,0,true);
    song.mix(out,16);
    assert(out[3]==.1f && out[23]==1 && out[24]==0);
    song.seek(0,1.5,0,false);
    song.mix(out,4);
    assert(out[3]>.54f && out[3]<.56f);
}
