using System;
using WestTaihu;

// Drive the player controller with synthetic frame times, without Unity or a display.
static class FrameBudgetTest
{
    // Exact binary steps make the 60 Hz controller's 0.9 s windows reproducible.
    const float Heavy=1f/32,Light=1f/64;
    const int HeavyWindow=29,LightWindow=58;
    static int checks;

    static void Check(bool ok,string label)
    {
        if(!ok)throw new Exception(label);
        ++checks;
    }
    static int Feed(FrameBudget budget,float dt,int count)
    {
        int changes=0;
        for(int i=0;i<count;i++){
            int before=budget.Level;
            bool changed=budget.Sample(dt);
            int delta=Math.Abs(budget.Level-before);
            if(delta!=(changed?1:0)||budget.Level<0||budget.Level>2)
                throw new Exception($"Invalid Sample signal at frame {i}, {before} -> {budget.Level}, changed={changed}");
            if(changed)++changes;
        }
        return changes;
    }
    static void Expect(FrameBudget budget,float dt,int count,int level,string label)
    {
        int before=budget.Level,changes=Feed(budget,dt,count);
        Check(budget.Level==level&&changes==Math.Abs(level-before),
            $"{label}, expected tier {level}, got {budget.Level} after {changes} changes");
    }
    static void HoldPattern(FrameBudget b,float hitch,int normalFrames,int repeats,string label)
    {
        int changes=0;
        for(int i=0;i<repeats;i++)changes+=Feed(b,hitch,1)+Feed(b,1f/60,normalFrames);
        Check(changes==0,label);
    }
    static void Cadence(double hz,int expected)
    {
        var b=new FrameBudget(hz);
        Check(b.Cadence==expected,$"{hz} Hz expected {expected} fps, got {b.Cadence}");
        Expect(b,1f/expected,expected*15,0,$"{hz} Hz at native cadence");
        Expect(b,2f/expected,expected*2,1,$"{hz} Hz at half cadence");
    }
    static void Displays()
    {
        var startup=new FrameBudget(30);
        Expect(startup,1f/30,100,0,"true 30 Hz panel");
        Expect(startup,1f/60,5,0,"brief fast timestamps");
        Check(startup.Cadence==30,"ignore brief jitter");
        Expect(startup,1f/50,120,0,"outgrow Android launch override");
        startup.RefreshDisplay(30);
        Check(startup.Cadence==60,"ignore stale 30 Hz after correction");
        Expect(startup,Heavy,135,1,"corrected cadence detects sustained pressure");
        startup.RefreshDisplay(90);
        Check(startup.Cadence==45&&startup.Level==1,"live switch keeps the active quality tier");
        Expect(startup,1f/45,180,1,"new screen refresh budget");
        Cadence(30,30);Cadence(48,48);Cadence(59.94,60);Cadence(60.01,60);
        Cadence(72,36);Cadence(89.99,45);Cadence(90,45);Cadence(119.88,60);
        Cadence(120,60);Cadence(144,48);Cadence(165,55);Cadence(240,60);Cadence(480,60);
        foreach(double invalid in new[]{-1d,0,29.9,481,double.PositiveInfinity,double.NegativeInfinity,double.NaN})
            Cadence(invalid,60);
    }
    static void Noise()
    {
        var b=new FrameBudget(60);
        var invalidTimes=new[]{0f,-1f,.2501f,1f,float.NaN,float.NegativeInfinity,float.PositiveInfinity};
        foreach(float invalid in invalidTimes)
            Expect(b,invalid,250,0,"invalid time must not advance warmup");
        Expect(b,Heavy,45+2*HeavyWindow-1,0,"warmup and first late window");
        foreach(float invalid in invalidTimes)
            Expect(b,invalid,250,0,"invalid time must not advance a pending window");
        Expect(b,Heavy,1,1,"second late window");
        Expect(b,.25f,36,1,"outliers count for at most three frame intervals");
        Expect(b,.25f,20,2,"250 ms still counts as a slow frame");
        Expect(b,Heavy,500,2,"minimum tier held");
        b.Restart();
        Expect(b,1.07f/60,1200,2,"near-target pacing has insufficient recovery margin");
        b.Restart();
        HoldPattern(b,1.30f/60,7,160,"good average but too many late frames for recovery");

        b=new FrameBudget(60);
        Expect(b,Light,128,0,"normal start");
        Expect(b,1.21f/60,1000,0,"high average alone");
        HoldPattern(b,.25f,9,100,"isolated hitches");
        HoldPattern(b,1.33f/60,2,200,"slow-frame count alone");
    }
    static void Hysteresis()
    {
        var b=new FrameBudget(60);
        Expect(b,Heavy,45+HeavyWindow,0,"one late window");
        Expect(b,Light,LightWindow,0,"normal window breaks late streak");
        Expect(b,Heavy,HeavyWindow,0,"non-consecutive late windows");
        b.Restart();
        Expect(b,Heavy,45+HeavyWindow,0,"restart discards late window");
        Expect(b,Heavy,HeavyWindow,1,"sustained load");
        Expect(b,Heavy,45+HeavyWindow,1,"new tier also warms up");
        Expect(b,Heavy,HeavyWindow,2,"sustained load at second tier");
        b.Restart();
        Expect(b,Heavy,45,2,"restart preserves quality tier");
        Expect(b,Light,9*LightWindow,2,"less than nine stable seconds");
        Expect(b,Heavy,HeavyWindow,2,"late window resets headroom");
        Expect(b,Light,9*LightWindow,2,"recovery needs continuous headroom");
        Expect(b,Light,LightWindow,1,"first recovery");
        Expect(b,Heavy,45,1,"recovery warmup");
        Expect(b,Light,16*LightWindow,1,"15 s recovery cooldown");
        Expect(b,Light,LightWindow,0,"second recovery");
        Expect(b,Heavy,45+2*HeavyWindow,1,"failed recovery promptly lowers quality");
        b.Restart();
        Expect(b,Heavy,45,1,"restart after failed probe");
        Expect(b,Light,44*LightWindow,1,"40 s cooldown survives restart");
        Expect(b,Light,LightWindow,0,"retry after extended cooldown");
    }
    static void Scale(FrameBudget b,int side,float expected)
    {
        float actual=b.Scale(side);
        Check(Math.Abs(actual-expected)<.00001f,$"tier {b.Level}, side {side}, expected {expected}, got {actual}");
    }
    static void Screens()
    {
        var b=new FrameBudget(60);
        foreach(float factor in new[]{1f,.86f,.73f}){
            if(factor<1)Expect(b,Heavy,45+2*HeavyWindow,b.Level+1,"next scale tier");
            foreach(int side in new[]{-1,0,1,320,480,510})Scale(b,side,1);
            Scale(b,540,b.Level==0?1:510f/540);
            Scale(b,600,b.Level==2?.85f:factor);
            Scale(b,720,factor);Scale(b,1080,factor);
            Scale(b,1440,.75f*factor);Scale(b,2160,b.Level==2?.4f:.5f*factor);
            Scale(b,4096,.4f);
        }
    }
    static int Main()
    {
        try{
            Noise();Hysteresis();Screens();Displays();
            Console.WriteLine($"Frame budget passed {checks} checks for cadence, hitches, recovery and scale.");
            return 0;
        }catch(Exception ex){
            Console.Error.WriteLine($"Frame budget failed after {checks} checks: {ex.Message}");
            return 1;
        }
    }
}
