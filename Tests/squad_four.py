"""Optional full-room test. Place the Android host alone in the southern
plaza lobby. Three local automated players join using independent clients.
"""
from contextlib import ExitStack
import json
import re
import runpy
import subprocess
import sys
import time
from battle import guard, tap, FIRE, fire, RELOAD, JUMP, SWAP, swipe
from device import root, logs, shell, call, capture, package
from performance import record, summary
from present import surface

def run(pin, film=False, cloud=False):
    guard()
    if len(pin)!=6 or not pin.isdigit():raise ValueError('Expected six digits')
    if not cloud and ':31687' not in shell('ss -lnt'):raise RuntimeError('Host lobby required')
    paths=[root/'Logs'/f'four-{i}.txt' for i in (1,2,3)]
    peers=[]
    def wait(marker,timeout):
        deadline=time.monotonic()+timeout
        while time.monotonic()<deadline:
            data=[p.read_text(errors='replace') for p in paths]
            if all(marker in text for text in data):return data
            if any(p.poll() is not None for p in peers) and marker!='RETURN':break
            time.sleep(.12)
        raise RuntimeError('Missing '+marker+' '+str([s[-300:] for s in data]))
    raw=root/'Logs'/('squad-four-'+str(time.time_ns())+'.webm')
    recording=False
    with ExitStack() as stack:
        if not cloud:call('forward','--no-rebind','tcp:31687','tcp:31687')
        try:
            for i,path in enumerate(paths):
                out=stack.enter_context(path.open('w'))
                peers.append(subprocess.Popen([root/'Logs'/'SquadPeer.exe',pin,str(i+1)]+(['--cloud'] if cloud else []),
                             cwd=root,stdout=out,stderr=out))
                time.sleep(.3)
            wait('READY',12)
            if film:
                if 'OK' not in call('emu','screenrecord','start','--fps','30','--bit-rate','10M','--time-limit','55',raw):
                    raise RuntimeError('Could not start screen recording')
                recording=True
                time.sleep(.7)
            tap((910,477),.7)
            if not film:capture('squad-four-lobby')
            else:time.sleep(1.1)
            tap((1066,570),.1)
            wait('START',5)
            if film:
                time.sleep(1.6)
                fire(FIRE,850)
                tap(RELOAD,.72)
                swipe((392,565),(418,565),460)
                tap(JUMP,.24)
                fire((1447,521),1250)
                tap(SWAP,.68)
                fire((1355,553),1250)
                tap(SWAP,.66)
                fire(FIRE,1200,'squad-four-push',.52)
            else:
                time.sleep(1.9)
                capture('squad-four-line')
                fire(FIRE,1130,'squad-four-fire',.34)
                tap(RELOAD,.47)
                capture('squad-four-load')
                time.sleep(.86)
                capture('squad-four-battle')
                time.sleep(.52)
                frames=record(surface,2.4,(FIRE,FIRE))
                pss=int(re.search(r'TOTAL PSS:\s*(\d+)',shell('dumpsys','meminfo',package))[1])
                capture('squad-four-wave')
            data=wait('VICTORY',100)
            scores=[re.search(r'SCORE ([0-9 ]+)',text)[1] for text in data]
            if len(set(scores))!=1 or sum(map(int,scores[0].split()))!=12:raise ValueError(scores)
            time.sleep(.65)
            if film:
                time.sleep(2.3)
                print(call('emu','screenrecord','stop'),raw,flush=True)
                recording=False
            else:
                capture('squad-four-win')
                report=dict(score=scores[0],pss_kib=pss,fire=frames,summary=summary(frames),
                    apk_sha256=shell('sha256sum $(pm path '+package+'|cut -d: -f2)').split()[0])
                print(report['score'],report['summary'],pss,flush=True)
                (root/'Logs'/'performance-four.json').write_text(json.dumps(report,indent=1),encoding='utf8')
            tap((1066,570),.83)
            wait('RETURN',6)
            for peer in peers:
                if peer.wait(4)!=0:raise RuntimeError('Peer failed')
            logs()
        finally:
            for peer in peers:
                if peer.poll() is None:
                    peer.terminate()
                    peer.wait()
            if not cloud:call('forward','--remove','tcp:31687')

            if recording:call('emu','screenrecord','stop')
    if film:
        time.sleep(.7)
        runpy.run_path(str(root/'Tests'/'record-battle.py'))['encode'](raw,'Squad4.mp4')

if __name__=='__main__':
    run(sys.argv[1],'--record' in sys.argv,cloud='--cloud' in sys.argv)
