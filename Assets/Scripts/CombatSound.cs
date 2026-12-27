using System;
using UnityEngine;

namespace WestTaihu
{
    // One-shot effects only. CampusSound owns the environmental soundscape.
    public sealed class CombatSound
    {
        const int Rate=24000, Block=Rate/100;
        readonly struct Cue
        {
            public readonly int first,count,variants;
            public readonly float gap,gain;
            public Cue(int first,int count,float gap,float gain,int variants=1)
            {this.first=first;this.count=count;this.gap=gap;this.gain=gain;this.variants=variants;}
        }
        // Reserve four channels for full-auto fire. Collapse simultaneous pellet
        // contacts, but never let a hit marker steal a warning or a shot tail.
        static readonly Cue[] Cues={
            new Cue(0,4,.028f,.281f,4), // 0 pulse rifle
            new Cue(4,2,.18f,.15f),     // 1 remove cell
            new Cue(4,2,.085f,.18f),    // 2 seated
            new Cue(4,2,.095f,.14f),    // 3 draw
            new Cue(4,2,.135f,.122f),   // 4 empty
            new Cue(6,2,.054f,.142f,3), // 5 armour contact
            new Cue(8,2,.084f,.217f,2), // 6 drone breaks
            new Cue(10,1,.11f,.222f,2), // 7 shield damage
            new Cue(11,2,.106f,.115f),  // 8 target lock
            new Cue(13,2,.069f,.153f,2),// 9 enemy fire
            new Cue(15,2,.35f,.147f),   // 10 wave
            new Cue(15,2,.50f,.185f),   // 11 clear
            new Cue(15,2,.50f,.17f),    // 12 failed
            new Cue(0,4,.08f,.354f,3),  // 13 scattergun
            new Cue(4,2,.18f,.18f),
            new Cue(4,2,.085f,.201f),
            new Cue(4,2,.095f,.16f),
            new Cue(4,2,.135f,.136f)
        };
        sealed class Sample
        {
            public readonly AudioClip clip;
            public readonly float[] peaks;
            public Sample(string name,float[] data)
            {
                clip=AudioClip.Create(name,data.Length,1,Rate,false);
                if(!clip.SetData(data,0))throw new InvalidOperationException(name);
                // Conservative peak of everything left in the clip, in 10 ms
                // blocks. A quiet tail shouldn't suppress the next attack.
                peaks=new float[(data.Length+Block-1)/Block];
                float peak=0;
                for(int i=data.Length-1;i>=0;i--){
                    peak=Math.Max(peak,Math.Abs(data[i]));
                    if(i%Block==0)peaks[i/Block]=peak;
                }
            }
        }
        struct Voice
        {
            public AudioSource source;
            public Sample sample;
            public float time,rate,gain;
        }
        readonly Voice[] voices=new Voice[17];
        readonly Sample[][] bank=new Sample[Cues.Length][];
        readonly float[] cooldown=new float[Cues.Length];
        readonly int[] previous=new int[Cues.Length];
        readonly System.Random random=new System.Random(95013);
        bool silent,disposed;

        public CombatSound(GameObject owner)
        {
            for(int i=0;i<voices.Length;i++){
                var s=voices[i].source=owner.AddComponent<AudioSource>();
                s.playOnAwake=false;s.spatialBlend=0;s.dopplerLevel=0;s.loop=false;
            }
            var fx=new Synth();
            for(int i=0;i<bank.Length;i++){
                previous[i]=-1;
                bank[i]=new Sample[Cues[i].variants];
                for(int j=0;j<bank[i].Length;j++)
                    bank[i][j]=new Sample("Campus defence "+i+"."+j,fx.Build(i));
            }
        }
        public void Tick(float dt,bool muted,bool paused)
        {
            if(disposed)return;
            if(muted||paused){
                if(!silent){
                    for(int i=0;i<voices.Length;i++){
                        voices[i].source.Stop();voices[i].sample=null;
                    }
                    Array.Clear(cooldown,0,cooldown.Length);
                }
                silent=true;
                return;
            }
            silent=false;
            if(dt<=0)return;
            for(int i=0;i<cooldown.Length;i++)if(cooldown[i]>0)cooldown[i]-=dt;
            for(int i=0;i<voices.Length;i++)if(voices[i].sample!=null)
                voices[i].time+=dt*voices[i].rate;
        }
        public void Play(int evt,int weapon=0,float pan=0f)
        {
            if(silent||disposed||evt<0||evt>12)return;
            int id=weapon==1&&evt<=4?13+evt:evt;
            if(cooldown[id]>0)return;
            var cue=Cues[id];
            int free=-1;
            float room=evt==0?.84f:evt>=10?.80f:.64f;
            for(int i=0;i<voices.Length;i++){
                ref Voice v=ref voices[i];
                // The mixer may not have consumed a Play request made in this frame.
                if(v.sample!=null&&v.time>0&&!v.source.isPlaying)v.sample=null;
                if(v.sample==null){
                    if(free<0&&i>=cue.first&&i<cue.first+cue.count)free=i;
                }else{
                    // Allow for the output buffer and small game-clock jitter.
                    int index=Math.Max(0,Math.Min(v.sample.peaks.Length-1,(int)(100*v.time)-3));
                    room-=v.gain*v.sample.peaks[index];
                }
            }
            if(free<0||room<.012f)return;
            int j=cue.variants==1?0:previous[id]<0?random.Next(cue.variants):
                (previous[id]+1+random.Next(cue.variants-1))%cue.variants;
            previous[id]=j;
            cooldown[id]=cue.gap;
            ref Voice next=ref voices[free];
            next.sample=bank[id][j];next.time=0;
            next.rate=evt>=10?1:.975f+.05f*(float)random.NextDouble();
            next.gain=Math.Min(room,cue.gain*(.937f+.063f*(float)random.NextDouble()));
            var s=next.source;
            s.pitch=next.rate;s.volume=next.gain;
            s.panStereo=Math.Max(-1,Math.Min(1,pan))*.81f;
            s.clip=next.sample.clip;s.Play();
        }
        public void Dispose()
        {
            if(disposed)return;
            disposed=true;
            foreach(var v in voices)if(v.source){v.source.Stop();UnityEngine.Object.Destroy(v.source);}
            foreach(var row in bank)foreach(var item in row)UnityEngine.Object.Destroy(item.clip);
        }

        // Original synthetic impacts, servos and electrical discharges. Built
        // once, with no generation or managed buffers allocated during play.
        sealed class Synth
        {
            const double Tau=2*Math.PI;
            static readonly int[] DurationMs={230,390,351,229,98,138,462,306,316,255,508,935,880};
            readonly System.Random random=new System.Random(240609);
            float[] data;
            float R(float a,float b)=>a+(b-a)*(float)random.NextDouble();
            static float Pole(float hz)=>(float)(1-Math.Exp(-Tau*hz/Rate));
            // Frequency and envelope decay independently. A small, rapidly
            // decaying phase modulation gives the energy arcs a rough edge.
            void Arc(float at,float from,float to,float sweep,float decay,float level,float grit=0)
            {
                int first=(int)(Rate*at),end=Math.Min(data.Length,first+(int)(6*Rate*decay));
                float amp=1,freq=1,drop=(float)Math.Exp(-1/(Rate*sweep)),fade=(float)Math.Exp(-1/(Rate*decay));
                double phase=0;
                for(int i=first;i<end;i++){
                    phase+=Tau*(to+(from-to)*freq)/Rate;
                    double p=phase+(grit>0?grit*amp*Math.Sin(1.713*phase):0);
                    data[i]+=level*amp*(float)Math.Sin(p)*Math.Min(1,(i-first)/22f);
                    amp*=fade;freq*=drop;
                }
            }
            void Air(float at,float rise,float decay,float lo,float hi,float level)
            {
                int first=(int)(Rate*at),end=Math.Min(data.Length,first+(int)(Rate*(rise+6*decay)));
                float a=Pole(hi),b=Pole(lo),fast=0,slow=0,amp=1;
                float attack=Math.Max(1,rise*Rate),fade=(float)Math.Exp(-1/(Rate*decay));
                for(int i=first;i<end;i++){
                    fast+=a*(R(-1,1)-fast);slow+=b*(fast-slow);
                    data[i]+=(fast-slow)*amp*level*Math.Min(1,(i-first)/attack);
                    if(i-first>=attack)amp*=fade;
                }
            }
            void Clack(float t,float body,float gain)
            {
                Air(t,.0004f,.008f,560,6800,.77f*gain);
                Arc(t,body*1.45f,body,.002f,.008f,.33f*gain);
                Arc(t+.002f,3.65f*body,3.53f*body,.003f,.009f,.13f*gain);
                Air(t+.009f,.0004f,.005f,930,5300,.29f*gain);
            }
            void Flakes(float t,float span,int n,float gain)
            {
                for(int i=0;i<n;i++){
                    float u=R(0,1),time=t+u*span,h=R(860,3530),g=gain*(1-u*.72f);
                    Air(time,.0003f,.006f,980,6750,g);
                    Arc(time,h,h*.81f,.003f,R(.004f,.018f),g*.24f,.55f);
                }
            }
            void Bounce(float ms,float gain)
            {
                int lag=(int)(Rate*ms/1000);
                for(int i=data.Length-1;i>lag;i--)
                    data[i]+=gain*(data[i-lag]+data[i-lag-1])*.5f;
            }
            void Fire(bool scatter)
            {
                float detune=R(.945f,1.063f);
                Air(0,.00055f,.007f,780,7900,.97f);
                if(!scatter){
                    Arc(0,1890*detune,212,.012f,.035f,.53f,.53f);
                    Arc(.001f,280*detune,104,.007f,.028f,.62f);
                    Air(.001f,.0014f,.022f,125,2630,1.16f);
                    Air(.013f,.006f,.021f,1220,5840,.26f);
                    Clack(R(.041f,.049f),529,.44f);
                    Bounce(28,.13f);Bounce(66,.085f);
                }else{
                    Arc(0,442*detune,67,.009f,.078f,.92f,.23f);
                    Arc(.004f,164,46,.029f,.09f,.58f);
                    Air(.001f,.001f,.075f,64,1080,2.47f);
                    for(int i=0;i<4;i++){
                        float t=.003f+i*R(.004f,.008f);
                        Air(t,.001f,.028f,420,R(3230,6730),.86f);
                        Arc(t,R(680,1250),R(85,175),.018f,.031f,.25f,1.21f);
                    }
                    Air(.164f,.04f,.048f,360,3930,.54f);
                    Clack(.271f,231,.86f);Clack(.322f,350,.55f);
                    Bounce(48,.25f);Bounce(119,.12f);
                }
            }
            void Hardware(int evt,bool heavy)
            {
                float f=heavy?231:411;
                if(evt==1){
                    Clack(0,f,1);Clack(.045f,f*1.5f,.56f);
                    Air(.046f,.062f,.082f,320,4030,.67f);
                    Arc(.059f,f*2.2f,97,.064f,.066f,.17f,.98f);
                    if(heavy){
                        Clack(.131f,158,.58f);
                        Air(.142f,.035f,.057f,110,810,.76f);
                    }
                    Clack(heavy?.243f:.18f,f*.65f,.71f);
                }else if(evt==2){
                    Air(0,.011f,.023f,140,2050,1.6f);
                    Clack(.018f,f*.65f,1.41f);
                    Clack(heavy?.115f:.081f,f,1.01f);
                    Arc(.086f,143,heavy?710:1340,.092f,.071f,.2f,.63f);
                    Air(.113f,.018f,.058f,1020,6000,.27f);
                    if(heavy){Clack(.188f,298,.71f);Arc(.189f,207,75,.02f,.032f,.38f);}
                }else if(evt==3){
                    Air(0,.032f,.046f,230,2860,.84f);
                    Clack(.032f,f,.43f);Clack(.115f,f*.77f,.87f);
                    Arc(.126f,f*1.7f,f,.009f,.024f,.15f,.33f);
                }else{
                    Clack(0,f*1.64f,.81f);Clack(.036f,f*.82f,.46f);
                }
            }
            public float[] Build(int id)
            {
                bool heavy=id>=13;
                int evt=heavy?id-13:id;
                data=new float[(id==13?620:DurationMs[evt])*(Rate/1000)];
                if(evt==0)Fire(heavy);
                else if(evt<=4)Hardware(evt,heavy);
                else switch(evt){
                    case 5: // high, compact armour fleck
                        Clack(0,R(780,910),.95f);
                        Arc(.001f,3390,1530,.008f,.026f,.34f,.36f);
                        Flakes(.009f,.042f,5,.31f);
                        break;
                    case 6: // brittle shield collapse, scattering fragments
                        Air(0,.001f,.044f,250,4680,1.1f);
                        Arc(.001f,2650,183,.051f,.083f,.35f,.91f);
                        Arc(.018f,219,70,.018f,.059f,.53f);
                        Flakes(.01f,.316f,22,.54f);Bounce(68,.14f);
                        break;
                    case 7:
                        Air(0,.001f,.038f,65,1050,1.74f);
                        Arc(0,313,68,.014f,.058f,.65f,.69f);
                        Arc(.023f,624,127,.066f,.051f,.32f,1.7f);
                        Air(.042f,.025f,.043f,440,2950,.32f);
                        break;
                    case 8: // rough double pulse below the ambient bird calls
                        for(int i=0;i<2;i++){
                            float t=i*.126f;
                            Arc(t,675,1040,.013f,.043f,.41f,1.28f);
                            Arc(t+.003f,1290,1160,.012f,.039f,.18f,.75f);
                            Air(t,.001f,.018f,1290,4780,.33f);
                        }
                        break;
                    case 9:
                        Air(0,.001f,.022f,580,4760,.81f);
                        Arc(0,R(3140,3490),560,.037f,.047f,.39f,.4f);
                        Arc(.009f,550,185,.022f,.037f,.22f,.18f);
                        Bounce(39,.12f);
                        break;
                    case 10: // arena scanner
                        Air(0,.027f,.118f,180,2390,.86f);
                        Arc(.014f,129,1330,.188f,.113f,.22f,.78f);
                        Clack(.195f,374,.72f);Bounce(63,.16f);
                        break;
                    case 11: // unlock and vent
                        Clack(0,380,1);Clack(.068f,536,.79f);
                        Air(.025f,.072f,.18f,540,5450,.68f);
                        Arc(.039f,157,3430,.29f,.162f,.29f,.54f);
                        Flakes(.091f,.55f,23,.29f);Bounce(81,.19f);
                        break;
                    case 12: // drive spins down
                        Arc(0,655,35,.173f,.26f,.38f,1.27f);
                        Air(0,.022f,.19f,94,1680,1.12f);
                        Clack(.286f,197,.83f);
                        Arc(.289f,122,54,.05f,.095f,.49f);
                        break;
                }
                float peak=.00001f;
                for(int i=0;i<data.Length;i++){
                    data[i]*=Math.Min(1,Math.Min(i/9f,(data.Length-1-i)/288f));
                    peak=Math.Max(peak,Math.Abs(data[i]));
                }
                for(int i=0;i<data.Length;i++){
                    float x=data[i]/peak;
                    data[i]=x*(1.37f-.41f*x*x);
                }
                return data;
            }
        }
    }
}
