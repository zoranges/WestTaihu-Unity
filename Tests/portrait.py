"""From roam mode with sound on, check portrait controls on WestTaihuQA.
Leaves sound on, the handbook closed and the avatar in the same place.
"""
from device import call,shell,package,capture,logs,time
def guard():
    if package not in shell('dumpsys window | grep mCurrentFocus'):
        raise RuntimeError('Game must have focus')
def tap(x,y):
    guard()
    shell('input','swipe',x,y,x,y,95)
    time.sleep(.8)
def run():
    if 'WestTaihuQA' not in call('emu','avd','name').splitlines():
        raise RuntimeError('Expected WestTaihuQA')
    if '720x1560' not in shell('wm','size'):
        raise RuntimeError('Expected 1560 x 720 landscape')
    tap(1419,61)
    capture('portrait')
    shell('input','swipe',680,360,836,360,800)
    time.sleep(.6)
    capture('profile')
    tap(1499,61)
    capture('muted')
    tap(1499,61)
    tap(1419,61)
    capture('returned')
    tap(1310,61)
    capture('book')
    tap(1291,119)
    capture('roam')
    logs()
if __name__=='__main__':run()
