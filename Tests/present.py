"""Short samples of SurfaceFlinger presentation timing. Launch with page 1
active, running off and the handbook closed. Not a Unity FPS benchmark.
"""
from device import call,shell,package,root,time
import re,statistics
if 'WestTaihuQA' not in call('emu','avd','name').splitlines():raise RuntimeError('Expected WestTaihuQA')
layers=shell('dumpsys','SurfaceFlinger','--list')
layer=re.search(r'\{([a-f0-9]+ SurfaceView\['+re.escape(package)+r'/[a-zA-Z0-9.]+\]\(BLAST\)#\d+) ',layers)
if not layer:raise RuntimeError('Missing game surface')
surface=layer[1]
def sample(label):
    data=shell("dumpsys SurfaceFlinger --latency '"+surface+"'")
    (root/'Logs'/('sf-'+label+'.txt')).write_text(data.replace('\r',''),encoding='utf8')
    times=[int(s.split()[1]) for s in data.splitlines()[1:] if len(s.split())==3 and 0<int(s.split()[1])<2**63-1]
    times=[t for t in times if times[-1]-t<=2_300_000_000]
    if len(times)<3:raise RuntimeError('Too few presented frames in '+label)
    d=[(b-a)/1e6 for a,b in zip(times,times[1:])]
    print(label,'intervals',len(d),'seconds',round(sum(d)/1000,3),'present/s',round(1000/statistics.mean(d),2),'median ms',round(statistics.median(d),2),'p95 ms',round(statistics.quantiles(d,n=100,method='inclusive')[94],2),flush=True)
def origin():
    for x,y in [(1310,61),(449,245),(1280,580)]:
        shell('input','tap',x,y)
        time.sleep(.45)
if __name__=='__main__':
    origin()
    time.sleep(5)
    sample('idle')
    shell('input','swipe',319,499,319,468,3650)
    sample('walk')
    shell('input','tap',1298,623)
    time.sleep(.4)
    shell('input','swipe',319,631,319,661,3350)
    sample('run')
    shell('input','tap',1298,623)
    time.sleep(.35)
    origin()
