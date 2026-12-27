"""Optional UI smoke test for the 1560x720 WestTaihuQA device after initial launch."""
from device import shell,call,capture,logs,time,package,root
import json
if 'WestTaihuQA' not in call('emu','avd','name').splitlines():raise RuntimeError('Expected WestTaihuQA')
assert '720x1560' in shell('wm','size') and shell('pidof',package)
def tap(x,y):
    shell('input','tap',x,y)
    time.sleep(.25)
def jump_to(i,change=False):
    tap(1310,61)
    if change:tap(891,586)
    tap(449+(i%3)*210,245+((i%9)//3)*119)
    tap(1280,580)
    time.sleep(.60)
places=json.loads((root/'Assets/Campus/places.json').read_text(encoding='utf8'))['stops']
for i,s in enumerate(places):
    jump_to(i,i>0 and i%9==0)
    capture('spot-'+str(i+1).zfill(2))
    print(i+1,s['name'],flush=True)
    logs()
tap(1310,61)
tap(891,586)
tap(662,246)
tap(1096,584)
capture('navigation')
logs()

