"""Exercise a running WestTaihuQA Android room as host with a Windows test
client. Run Tests/SquadTest.ps1 once to build the peer. Start at the lobby
with only the host in the room. Use --record to encode the emulator display.
"""
import runpy
import subprocess
import sys
import time
from device import call, root, logs, capture, shell, package
from battle import guard, tap, fire, FIRE, SWAP, RELOAD, jump_run

ACTION = (1066,570)
TEAM = (1266,63)

def run(pin, record=False, cloud=False):
    guard()
    if len(pin)!=6 or not pin.isdigit():
        raise ValueError("Expected six digits")
    if not cloud and ':31687' not in shell('ss -lnt'):
        raise RuntimeError('Open a room on the emulator first')
    peer=None
    path=root/'Logs'/'squad-device.txt'
    raw=root/'Logs'/('squad-'+str(time.time_ns())+'.webm')
    recording=False
    def stop():
        nonlocal recording
        if recording:
            print(call('emu','screenrecord','stop'),raw,flush=True)
            recording=False
    def wait(marker,timeout):
        t=time.monotonic()
        while time.monotonic()-t<timeout:
            data=path.read_text(errors='replace')
            if marker in data:
                print(data.splitlines()[-1],flush=True)
                return
            if peer.poll() is not None:break
            time.sleep(.15)
        raise RuntimeError('Expected '+marker+'\n'+data[-1000:])
    if not cloud:call('forward','--no-rebind','tcp:31687','tcp:31687')
    try:
        with open(path,'w') as output:
            peer=subprocess.Popen([root/'Logs'/'SquadPeer.exe',pin]+(['--cloud'] if cloud else []),cwd=root,stdout=output,stderr=output)
            wait('READY',10)
            if record:
                result=call('emu','screenrecord','start','--fps','30','--bit-rate','10M','--time-limit','55',raw)
                if 'OK' not in result:raise RuntimeError(result)
                recording=True
                time.sleep(.5)
            tap((910,477),.64)
            capture('squad-lobby')
            time.sleep(.8)
            tap(ACTION,.16)
            wait('START',6)
            fire(FIRE,920,'squad-fire',.5)
            tap(RELOAD,.42)
            capture('squad-ally')
            time.sleep(1)
            jump_run('squad-jump')
            fire((1446,518),890)
            tap(SWAP,.72)
            capture('squad-fight')
            fire(FIRE,775)
            tap(TEAM,.5)
            tap((1055,476),.6)
            capture('squad-chat')
            time.sleep(.6)
            tap(ACTION,.5)
            tap(SWAP,.68)
            fire(FIRE,1210,'squad-wave',.48)
            wait('VICTORY',105)
            time.sleep(.65)
            capture('squad-victory')
            time.sleep(1.4)
            tap(ACTION,.72)
            wait('RETURN',8)
            capture('squad-return')
            stop()
            if peer.wait(4)!=0:raise RuntimeError(path.read_text(errors='replace'))
            logs()
    finally:
        if peer and peer.poll() is None:
            peer.terminate()
            peer.wait()
        if not cloud:call('forward','--remove','tcp:31687')
        stop()
    if record:
        time.sleep(.8)
        runpy.run_path(str(root/'Tests'/'record-battle.py'))['encode'](raw,'Squad.mp4')

if __name__=='__main__':
    run(sys.argv[1],'--record' in sys.argv,cloud='--cloud' in sys.argv)
