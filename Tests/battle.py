"""Combat controls on the 1560x720 WestTaihuQA emulator. Start in a fresh
training round, with sound on. Finish at the next round's idle starting pose.
"""
from concurrent.futures import ThreadPoolExecutor
import re
import time
from device import call, shell, package, capture, logs

FIRE = (1400, 542)
AIM = (1488, 411)
RELOAD = (1267, 602)
SWAP = (987, 656)
JUMP = (1490, 649)
SOUND = (1413, 62)
PAUSE = (1498, 62)
RESUME = (640, 516)
RESTART = (852, 516)


def guard():
    if 'WestTaihuQA' not in call('emu', 'avd', 'name').splitlines():
        raise RuntimeError('Expected WestTaihuQA')
    if '720x1560' not in shell('wm', 'size') or not shell('pidof', package):
        raise RuntimeError('Check Android launch and display')
    if package not in shell('dumpsys window | grep mCurrentFocus'):
        raise RuntimeError('Game must have focus')


def swipe(start, end, milliseconds):
    shell('input', 'swipe', *start, *end, milliseconds)


def tap(at, settle=.22):
    swipe(at, at, 95)
    time.sleep(settle)


def fire(end, milliseconds, shot=None, delay=.42):
    if not shot:
        swipe(FIRE, end, milliseconds)
        return
    # Take the screenshot while the trigger contact is still down.
    with ThreadPoolExecutor(max_workers=1) as pool:
        contact = pool.submit(swipe, FIRE, end, milliseconds)
        time.sleep(delay)
        capture(shot)
        contact.result()


def jump_run(shot=None):
    """Hold the left stick while a second finger taps jump. Coordinates in
    the emulator event console are relative to its portrait hardware panel.
    """
    match = re.search(r'SurfaceOrientation:\s*([13])\b', shell('dumpsys', 'input'))
    if not match:
        match = re.search(r'\bmRotation=([13])\b', shell('dumpsys', 'window', 'displays'))
    if not match:
        # Older emulator builds may not expose the raw screen rotation.
        print('No raw orientation, using sequential jump and movement', flush=True)
        tap(JUMP, .02)
        if shot:
            capture(shot)
        swipe((319, 488), (319, 463), 1000)
        return

    def contact(slot, point=None):
        data = ['3:47:'+str(slot)]
        if point is None:
            data.append('3:57:-1')
        else:
            x, y = point
            u, v = (719-y, x) if match[1] == '1' else (y, 1559-x)
            data += ['3:57:'+str(51+slot), '3:53:'+str(round(u*32767/719)),
                     '3:54:'+str(round(v*32767/1559)), '3:58:410', '3:48:12', '3:49:9']
        reply = call('emu', 'event', 'send', *data, '0:0:0')
        if 'KO' in reply:
            raise RuntimeError(reply)

    try:
        contact(0, (319, 468))
        time.sleep(.43)
        try:
            contact(1, JUMP)
            time.sleep(.11)
        finally:
            contact(1)
        time.sleep(.13)
        if shot:
            capture(shot)
        time.sleep(.48)
    finally:
        contact(0)


def run():
    guard()
    capture('battle-start')
    tap(SOUND)
    try:
        capture('battle-muted')
    finally:
        tap(SOUND)
    capture('battle-sound')
    fire(FIRE, 820, 'battle-fire', .46)
    tap(AIM)
    fire((1548, 505), 1080, 'battle-aim', .77)
    tap(RELOAD, .36)
    capture('battle-reload')
    time.sleep(1.18)
    tap(AIM)
    tap(SWAP, .68)
    fire(FIRE, 1050, 'battle-scatter', .085)
    jump_run('battle-jump')
    swipe((246, 563), (213, 563), 680)
    tap(PAUSE)
    capture('battle-pause')
    tap(RESUME)
    capture('battle-resume')
    tap(PAUSE)
    tap(RESTART, .72)
    capture('battle-restart')
    logs()


if __name__ == '__main__':
    run()
