using System;
using System.Collections.Generic;
using UnityEngine;

namespace WestTaihu
{
    // Mono sources keep their own pitch and pan until the tail finishes.
    // All clips are created once. Footfall timing comes from StudentMotion.
    public sealed class CampusSound
    {
        const int Jump=2,Land=3,Stamp=4,Button=5,Bird=8,Wind=9,Leaves=10;
        readonly AudioSource[] voices=new AudioSource[11];
        readonly AudioClip[,] shoes=new AudioClip[3,7],landings=new AudioClip[3,2];
        readonly AudioClip[] leaps=new AudioClip[3],calls=new AudioClip[3],paper=new AudioClip[4];
        readonly List<AudioClip> clips=new List<AudioClip>(39);
        readonly System.Random random=new System.Random(384698);
        bool muted,paused,menu,disposed,started;
        int surface,side,lastStep=-1,lastRun=-1,lastBird=-1;
        float pace,footDelay,buttonDelay,birdDelay=6.7f;

        public CampusSound(GameObject owner)
        {
            for(int i=0;i<voices.Length;i++){
                AudioSource v=voices[i]=owner.AddComponent<AudioSource>();
                v.playOnAwake=false;v.spatialBlend=0;v.dopplerLevel=0;
                v.loop=i>=Wind;v.volume=0;
            }
            var synth=new CampusFoley();
            for(int s=0;s<3;s++){
                for(int j=0;j<4;j++)shoes[s,j]=Clip("Step "+s+"."+j,synth.Contact(s,false));
                for(int j=0;j<2;j++)landings[s,j]=Clip("Land "+s+"."+j,synth.Contact(s,true));
                leaps[s]=Clip("Push off "+s,synth.PushOff(s));
                calls[s]=Clip("Bird "+s,synth.BirdCall(s));
            }
            for(int i=0;i<4;i++)paper[i]=Clip("Handbook "+i,synth.Handbook(i));
            voices[Wind].clip=Clip("Lakeside breeze",synth.Air(false));
            voices[Leaves].clip=Clip("Leaves",synth.Air(true));
            voices[Wind].panStereo=-.23f;voices[Leaves].panStereo=.27f;
            for(int s=0;s<3;s++)for(int j=0;j<3;j++)
                shoes[s,4+j]=Clip("Run "+s+"."+j,synth.Contact(s,false,true));
        }
        AudioClip Clip(string label,float[] data)
        {
            AudioClip c=AudioClip.Create(label,data.Length,1,CampusFoley.Rate,false);
            clips.Add(c);
            if(!c.SetData(data,0))throw new InvalidOperationException("Could not load "+label);
            return c;
        }
        float Range(float min,float max)=>min+(max-min)*(float)random.NextDouble();
        int Different(int count,int last)=>last<0?random.Next(count):(last+1+random.Next(count-1))%count;
        void Shot(int id,AudioClip clip,float level,float pitch,float pan=0)
        {
            var v=voices[id];
            if(v.isPlaying||level<=0)return;
            // Each clip peaks at .98. Reserve both wind channels, then cap
            // only the new event so rapid taps never pump an existing tail.
            float room=.91f;
            for(int i=0;i<Wind;i++)if(voices[i].isPlaying)room-=voices[i].volume;
            if(room<.005f)return;
            level=Math.Min(room,level);
            v.clip=clip;v.volume=level;v.pitch=pitch;v.panStereo=pan;v.Play();
        }
        public void Play(int index,float volume=1)
        {
            if(disposed||muted||paused||volume<=0||menu&&index!=3)return;
            float gain=Mathf.Clamp01(volume);
            switch(index){
                case 0:
                    if(footDelay>0)return;
                    footDelay=.106f;
                    side^=1;
                    int variation;
                    if(pace>.52f){lastRun=Different(3,lastRun);variation=4+lastRun;}
                    else{lastStep=Different(4,lastStep);variation=lastStep;}
                    Shot(side,shoes[surface,variation],(surface==1?.185f:.235f)*Mathf.Clamp01(volume*.86f)*Range(.92f,1),
                        Range(.958f,1.01f)+pace*.058f+(side==1?.012f:-.012f),side==1?.095f:-.095f);
                    break;
                case 1:
                    footDelay=.13f;
                    Shot(Jump,leaps[surface],.176f*gain,Range(.95f,1.06f));
                    break;
                case 2:
                    footDelay=.115f;
                    Shot(Land,landings[surface,random.Next(2)],.33f*gain,Range(.94f,1.03f));
                    break;
                case 3:
                    Shot(Stamp,paper[0],.238f*gain,Range(.976f,1.038f));
                    break;
            }
        }
        public void Ui(int evt)
        {
            if(disposed||muted||paused||evt<1||evt>3||evt==1&&buttonDelay>0)return;
            buttonDelay=.065f;
            Shot(Button+evt-1,paper[evt],evt==1?.121f:.135f,Range(.955f,1.05f));
        }
        void Silence()
        {
            for(int i=0;i<Wind;i++)voices[i].Stop();
            if(started)for(int i=Wind;i<=Leaves;i++){voices[i].volume=0;voices[i].Pause();}
            footDelay=buttonDelay=0;
        }
        public void SetPaused(bool value)
        {
            if(disposed||paused==value)return;
            paused=value;
            if(paused)Silence();
        }
        public void Tick(float dt,int ground,float speed,bool muted,bool menuOpen)
        {
            if(disposed)return;
            if(muted&&!this.muted)Silence();
            this.muted=muted;menu=menuOpen;
            if(muted||paused||dt<=0)return;
            surface=ground==1||ground==2?ground:0;
            pace=Mathf.Clamp01((speed-1.6f)/3.6f);
            footDelay-=dt;buttonDelay-=dt;
            for(int i=Wind;i<=Leaves;i++){
                var v=voices[i];
                if(!started)v.Play();
                else if(!v.isPlaying)v.UnPause();
                float level=i==Wind?(surface==2?.025f:.019f):(surface==1?.015f:.009f);
                if(menu)level*=.28f;
                v.volume+=(level-v.volume)*(1-Mathf.Exp(-dt*3.3f));
            }
            started=true;
            if(menu)return;
            birdDelay-=dt;
            if(birdDelay<=0){
                lastBird=Different(3,lastBird);
                Shot(Bird,calls[lastBird],Range(.018f,.038f),Range(.88f,1.085f),Range(-.73f,.73f));
                birdDelay=Range(11.5f,27.3f);
            }
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            foreach(var v in voices)if(v){v.Stop();UnityEngine.Object.Destroy(v);}
            foreach(var c in clips)UnityEngine.Object.Destroy(c);
        }
    }

    // Original non-musical foley. All DSP is offline at scene creation;
    // no sample callbacks, scene queries or allocations on the audio thread.
    sealed class CampusFoley
    {
        public const int Rate=24000;
        const double Tau=Math.PI*2;
        readonly System.Random rng=new System.Random(668225);
        float[] data;
        float Range(float lo,float hi)=>lo+(hi-lo)*(float)rng.NextDouble();
        void Begin(float seconds)=>data=new float[(int)(Rate*seconds)];
        static float Pole(float hz)=>(float)(1-Math.Exp(-Tau*hz/Rate));

        // Band-limited surface noise with independent rise and decay times.
        void Brush(float start,float rise,float decay,float lo,float hi,float gain)
        {
            int first=(int)(start*Rate),end=Math.Min(data.Length,first+(int)(Rate*(rise+6*decay)));
            float a=Pole(hi),b=Pole(lo),fast=0,slow=0,tail=1;
            float fall=(float)Math.Exp(-1/(Rate*decay)),attack=Math.Max(1,Rate*rise);
            for(int i=first;i<end;i++){
                fast+=a*(Range(-1,1)-fast);slow+=b*(fast-slow);
                if(i-first>=attack)tail*=fall;
                data[i]+=gain*(fast-slow)*tail*Math.Min(1,(i-first)/attack);
            }
        }
        // A short damped impact drops in pitch as the shoe or casing flexes.
        void Knock(float start,float hz,float decay,float gain)
        {
            int first=(int)(Rate*start),end=Math.Min(data.Length,first+(int)(6*Rate*decay));
            double phase=0;
            float envelope=1,fall=(float)Math.Exp(-1/(Rate*decay));
            for(int i=first;i<end;i++){
                phase+=Tau*hz*(.82+.46*envelope*envelope)/Rate;
                data[i]+=(float)Math.Sin(phase)*gain*envelope*Math.Min(1,(i-first)/51f);
                envelope*=fall;
            }
        }
        void Flecks(float start,float width,int count,float gain)
        {
            for(int j=0;j<count;j++)
                Brush(start+width*Range(0,1),Range(.0004f,.003f),Range(.0015f,.0085f),
                    Range(930,2600),Range(3800,8000),gain*Range(.28f,1));
        }
        float[] Finish(bool loop=false)
        {
            float peak=.00001f;
            for(int i=0;i<data.Length;i++){
                if(!loop)data[i]*=Math.Min(1,Math.Min(i/12f,(data.Length-1-i)/310f));
                peak=Math.Max(peak,Math.Abs(data[i]));
            }
            for(int i=0;i<data.Length;i++){
                float x=data[i]/peak;
                data[i]=loop?.98f*x:1.38f*x-.4f*x*x*x;
            }
            return data;
        }
        public float[] Contact(int surface,bool landing,bool running=false)
        {
            Begin(landing?.42f:running?.235f:.31f);
            bool grass=surface==1,bridge=surface==2;
            float toe=running?Range(.011f,.029f):Range(.036f,.072f),hard=grass?.41f:1;
            Knock(.002f,Range(93,121)*(landing?.82f:1),landing?.034f:.021f,grass?.18f:.31f);
            Brush(0,.002f,.023f,76,610,running?1.22f:1.53f);
            Brush(.002f,.001f,.009f,510,4300,(running?.42f:.62f)*hard);
            Brush(toe,.006f,running?.017f:.026f,240,1720,running?1.42f:1.13f);
            Knock(toe,Range(151,198),.015f,(running?.28f:.12f)*hard);
            Brush(toe+.012f,.014f,.022f,1020,6100,.19f*hard);
            if(running){
                Brush(.036f,.016f,.028f,520,2220,.38f);
                Flecks(.054f,.041f,5,.15f);
            }
            if(grass){
                Brush(.001f,.021f,.06f,840,6300,.51f);
                Flecks(.005f,.144f,31,.35f);
            }else if(bridge){
                Knock(.006f,Range(173,198),.049f,.292f);
                Knock(.011f,Range(339,381),.028f,.14f);
                // Short opposing reflections off the stone balustrades.
                for(int i=data.Length-1;i>=875;i--)
                    data[i]+=.22f*data[i-523]+.11f*data[i-875];
            }else Flecks(.005f,.085f,8,.14f);
            if(landing){
                float second=Range(.046f,.074f);
                Knock(second,Range(79,93),.04f,.44f);
                Brush(second,.002f,.032f,78,760,1.64f);
                Brush(.118f,.029f,.056f,560,3950,.32f);
            }
            return Finish();
        }
        public float[] PushOff(int surface)
        {
            Begin(.37f);
            Brush(0,.002f,.025f,110,1350,.88f);
            Knock(.002f,142,.017f,.16f);
            if(surface==1)Flecks(0,.076f,17,.19f);
            if(surface==2)Knock(.014f,207,.034f,.123f);
            Brush(.013f,.027f,.027f,960,4380,.27f);
            Brush(.034f,.081f,.075f,165,970,1.24f);
            Brush(.105f,.032f,.043f,690,3250,.29f);
            return Finish();
        }
        public float[] Handbook(int evt)
        {
            Begin(evt==1?.105f:.32f);
            if(evt==0){ // rubber stamp, spring return, paper settling
                Brush(0,.002f,.011f,270,4900,.76f);
                Knock(.001f,181,.026f,.52f);Knock(.002f,408,.013f,.18f);
                Brush(.068f,.001f,.012f,860,5300,.48f);
                Knock(.069f,512,.013f,.23f);
                Flecks(.078f,.047f,9,.11f);
                Brush(.112f,.021f,.034f,740,3400,.20f);
            }else if(evt==1){
                Brush(0,.0006f,.006f,620,4700,.52f);
                Knock(0,531,.008f,.24f);Knock(.012f,293,.009f,.12f);
            }else if(evt==2){
                Brush(0,.037f,.048f,960,4900,.29f);
                Brush(.032f,.05f,.034f,340,1700,.63f);
                Flecks(.026f,.09f,13,.13f);
                Brush(.11f,.003f,.022f,590,5200,.41f);
                Knock(.111f,252,.013f,.16f);
            }else{
                Brush(0,.008f,.014f,520,3550,.44f);
                Brush(.025f,.002f,.017f,98,1340,1.33f);
                Knock(.026f,136,.025f,.34f);
                Flecks(.033f,.024f,6,.12f);
            }
            return Finish();
        }
        public float[] Air(bool leaves)
        {
            // Unequal lengths and a crossfaded overlap avoid audible restarts.
            int n=leaves?Rate*7+7345:Rate*9+11653,blend=Rate/2;
            data=new float[n+blend];
            float noise=0,hi=0,lo=0,gust=0,next=0;
            float a=Pole(leaves?2690:510),b=Pole(leaves?610:83),c=Pole(leaves?.82f:.37f);
            for(int i=0;i<data.Length;i++){
                if(i%(leaves?11700:22800)==0)next=Range(.08f,1);
                gust+=(next-gust)*c;
                noise+=a*(Range(-1,1)-noise);hi+=a*(noise-hi);lo+=b*(hi-lo);
                data[i]=(hi-lo)*(.16f+gust);
            }
            if(leaves)for(int i=0;i<42;i++){
                float t=Range(.1f,6.9f);
                Brush(t,.053f,.101f,1800,6740,.23f);
                Flecks(t,.14f,7,.22f);
            }
            for(int i=0;i<blend;i++){
                float t=(float)i/blend;t=t*t*(3-2*t);
                data[i]=data[i+n]*(1-t)+data[i]*t;
            }
            Array.Resize(ref data,n);
            return Finish(true);
        }
        public float[] BirdCall(int kind)
        {
            Begin(.83f);
            float start=.009f;
            for(int j=0;j<(kind==0?2:kind==1?1:3);j++){
                int first=(int)(start*Rate),len=(int)(Rate*Range(.085f,.154f));
                float baseHz=Range(2120,3140),arc=Range(580,1480),drop=Range(180,850);
                double phase=0;
                for(int k=0;k<len;k++){
                    double u=(double)k/len;
                    double hz=baseHz+arc*4*u*(1-u)-drop*u+90*Math.Sin(33*u);
                    phase+=Tau*hz/Rate;
                    double amp=Math.Sin(Math.PI*u)*(.79+.13*Math.Sin(27*u)+Range(-.08f,.08f));
                    data[first+k]=(float)(amp*(Math.Sin(phase)+.10*Math.Sin(2*phase)));
                }
                start+=len/(float)Rate+Range(.032f,.103f);
            }
            return Finish();
        }
    }
}
