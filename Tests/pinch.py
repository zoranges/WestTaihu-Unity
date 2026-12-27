"""Test two-finger zoom on the WestTaihuQA multi-touch emulator. Start
in roam with no menu up. Raw contact values assume its 720 x 1560 panel."""
from device import call,package,capture,time,shell,logs

def frame(offset,first=False,end=False):
    inputs=[]
    for finger,sign in [(0,-1),(1,1)]:
        inputs.append('3:47:'+str(finger))
        if first: inputs.append('3:57:'+str(41+finger))
        if end: inputs.append('3:57:-1')
        else:
            inputs+=['3:53:16384','3:54:'+str(round((780+sign*offset)*32767/1559)),'3:58:410','3:48:12','3:49:9']
    result=call('emu','event','send',*inputs,'0:0:0')
    if 'KO' in result:raise RuntimeError(result)

if __name__=='__main__':
    assert 'WestTaihuQA' in call('emu','avd','name').splitlines()
    assert '720x1560' in shell('wm','size')
    assert package in shell('dumpsys window | grep mCurrentFocus')
    shell('input','swipe',1419,61,1419,61,95)
    time.sleep(.7)
    capture("before-pinch")
    try:
        frame(86,True)
        time.sleep(.2)
        for k in range(1,9):
            frame(86+7*k)
            time.sleep(.055)
    finally:
        frame(0,end=True)
    time.sleep(.6)
    capture("closer")
    logs()
    shell('input','swipe',1419,61,1419,61,95)
    time.sleep(.8)
    capture('after-pinch')
