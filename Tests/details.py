"""Close-up views on the isolated Android test device, starting on the first page."""
from device import shell,call,capture,logs,time,package,root

def tap(x,y):
    shell('input','tap',x,y)
    time.sleep(.40)

def swipe(x,y,u,v,ms):
    shell('input','swipe',x,y,u,v,ms)
    time.sleep(.54)

def shot(name):
    capture(name)
    logs()

def travel(x,y):
    tap(1310,61)
    tap(x,y)
    tap(1280,580)
    time.sleep(.8)

def memory(name):
    info=shell('dumpsys','meminfo',package)
    (root/'Logs'/('memory-'+name+'.txt')).write_text(info,encoding='utf-8')
    print(next((s for s in info.splitlines() if 'TOTAL PSS' in s),'No PSS sample'))

if __name__=='__main__':
    if 'WestTaihuQA' not in call('emu','avd','name').splitlines():raise RuntimeError('Wrong emulator')
    assert '720x1560' in shell('wm','size') and shell('pidof',package)
    travel(449,245)
    tap(1298,623)
    swipe(319,499,319,474,3150)
    shot('walk')
    swipe(319,499,319,474,5100)
    swipe(1080,450,1080,320,600)
    shot('porch')
    swipe(319,499,319,474,1930)
    shot('entrance')
    memory('doors')
    travel(659,245)
    shot('bridge')
    swipe(1080,450,1080,320,600)
    shot('panorama')
    swipe(319,499,319,474,2800)
    swipe(705,379,1145,379,970)
    shot('river')
    memory('bridge')
    travel(449,483)
    swipe(319,499,319,474,1810)
    swipe(1080,450,1080,395,410)
    shot('inscription')
    travel(449,245)
    tap(1298,623)
    shot('restart-view')
