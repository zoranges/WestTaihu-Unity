"""Look west from the east gate on WestTaihuQA. Start on handbook page 1
with the menu closed. See Tools/check-sky.cjs for the seam regression test."""
from device import call,shell,package,time,capture,logs
assert 'WestTaihuQA' in call('emu','avd','name').splitlines() and package in shell('dumpsys window | grep mCurrentFocus')
assert '720x1560' in shell('wm','size')
def tap(x,y):
    shell('input','tap',x,y)
    time.sleep(.5)
tap(1310,61)
tap(449,483)
tap(1280,580)
time.sleep(.7)
for x,y,name in [(747,314,'entrance'),(658,264,'sunlight'),(823,429,'light2')]:
    shell('input','swipe',780,380,x,y,560)
    time.sleep(.65)
    capture(name)
logs()
