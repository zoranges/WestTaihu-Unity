using System;

namespace WestTaihu
{
    // Frame times include the wait for the next display interval. Size the
    // budget for the real cadence of 60, 90 and 120 Hz Android displays.
    internal sealed class FrameBudget
    {
        public int Level { get; private set; }
        public int Cadence { get; private set; }
        int displayCadence;
        float interval;
        float elapsed,warmup,headroom,probeDelay;
        int frames,slow,lateWindows;
        public FrameBudget(double refreshHz){RefreshDisplay(refreshHz);}
        public void RefreshDisplay(double refreshHz)
        {
            if(!(refreshHz>=30&&refreshHz<=480))refreshHz=60;
            int divisor=(int)Math.Ceiling(refreshHz/60.0-.01);
            int next=(int)Math.Round(refreshHz/Math.Max(1,divisor));
            // A persistent startup override must not undo the observed rate.
            if(next==displayCadence)return;
            displayCadence=Cadence=next;
            interval=1f/Cadence;
            Restart();
        }
        public void Restart()
        {
            warmup=1.4f;elapsed=headroom=0;frames=slow=lateWindows=0;
        }
        public float Scale(int shortSide)
        {
            // Limit high-DPI fill, but preserve native UI and avoid needlessly
            // scaling very small panels. RT sizes change only between tiers.
            float baseScale=Math.Min(1f,1080f/Math.Max(1,shortSide));
            float floor=Math.Min(1f,510f/Math.Max(1,shortSide));
            float factor=Level==0?1f:Level==1?.86f:.73f;
            return Math.Max(floor,Math.Max(.4f,baseScale*factor));
        }
        public bool Sample(float dt)
        {
            if(!(dt>0)||dt>.25f)return false;
            if(warmup>0){warmup-=dt;return false;}
            probeDelay=Math.Max(0,probeDelay-dt);
            // Bound outliers, and require repeated slow frames. One slow asset
            // upload, route change or hitch should not lower image quality.
            elapsed+=Math.Min(dt,3*interval);
            ++frames;
            if(dt>interval*1.25f)++slow;
            if(elapsed<.9f)return false;
            float ratio=elapsed/(frames*interval);
            // Android can report the splash screen's 30 Hz override after
            // switching to 60. A full window above 37.5 fps rules out 30 Hz.
            if(Cadence==30&&ratio<.80f){
                Cadence=60;interval=1f/Cadence;
                Restart();
                return false;
            }
            bool under=ratio>1.18f&&slow*5>=frames;
            bool stable=ratio<1.055f&&slow*12<=frames;
            lateWindows=under?lateWindows+1:0;
            headroom=stable?headroom+elapsed:0;
            elapsed=0;frames=slow=0;
            if(lateWindows>=2&&Level<2){
                Level++;
                // A failed recovery must not cause constant target reallocations.
                if(probeDelay>0)probeDelay=40;
            }else if(headroom>=9&&probeDelay<=0&&Level>0){
                Level--;
                probeDelay=15;
            }else return false;
            Restart();
            return true;
        }
    }
}
