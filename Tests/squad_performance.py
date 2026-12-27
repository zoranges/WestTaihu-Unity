"""Replay a second match in a WestTaihuQA lobby with only the host.
The test client and measurement run without video or screenshots.
"""
import json
import re
import subprocess
import sys
import time
from device import call, root, shell, package, logs
from battle import guard, tap, FIRE
from performance import record, summary
from present import surface

def run(pin, cloud=False):
    guard()
    if len(pin)!=6 or not pin.isdigit():raise ValueError('Expected six digits')
    path=root/'Logs'/'squad-benchmark.txt'
    report={'apk_sha256':shell('sha256sum $(pm path '+package+'|cut -d: -f2)').split()[0],
            'display':shell('wm','size')}
    peer=None
    def wait(text,seconds):
        deadline=time.monotonic()+seconds
        while time.monotonic()<deadline:
            if text in path.read_text(errors='replace'):return
            if peer.poll() is not None:break
            time.sleep(.1)
        raise RuntimeError('Missing '+text+'\n'+path.read_text(errors='replace'))
    if not cloud:call('forward','--no-rebind','tcp:31687','tcp:31687')
    try:
        with path.open('w') as output:
            peer=subprocess.Popen([root/'Logs'/'SquadPeer.exe',pin]+(['--cloud'] if cloud else []),cwd=root,stdout=output,stderr=output)
            wait('READY',8)
            time.sleep(.7)
            tap((1066,570),.25)
            wait('START',6)
            time.sleep(.3)
            report['fire']=record(surface,2.1,(FIRE,FIRE))
            report['move']=record(surface,2.3,((319,486),(319,466)))
            memory=shell('dumpsys','meminfo',package)
            report['pss_kib']=int(re.search(r'TOTAL PSS:\s*(\d+)',memory)[1])
            report['defend']=record(surface,4.2)
            if 'VICTORY' in path.read_text(errors='replace'):raise RuntimeError('Sample included results')
            report['summary']={k:summary(report[k]) for k in ('fire','move','defend')}
            print(report['summary'],report['pss_kib'],flush=True)
            wait('VICTORY',108)
            time.sleep(.7)
            tap((1066,570),.75)
            wait('RETURN',6)
            if peer.wait(5)!=0:raise RuntimeError('QA client failed')
            logs()
            (root/'Logs'/'performance-squad.json').write_text(json.dumps(report,indent=1),encoding='utf8')
    finally:
        if peer and peer.poll() is None:
            peer.terminate()
            peer.wait()
        if not cloud:call('forward','--remove','tcp:31687')

if __name__=='__main__':
    run(sys.argv[1],cloud='--cloud' in sys.argv)
