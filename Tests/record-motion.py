"""Record the player on WestTaihuQA at 1560x720. Start in a fresh south
plaza battle, with sound on and the campus running toggle off.
"""
from runpy import run_path
import time

from battle import guard, swipe, tap, fire, jump_run, AIM, RELOAD, SWAP, PAUSE
from device import root, call, capture, logs

encode = run_path(str(root/'Tests'/'record-battle.py'))['encode']
RUN, JUMP = (1298, 623), (1427, 565)
LEFT, RIGHT = ((245, 563), (215, 563)), ((393, 563), (423, 563))
FORWARD, BACK = ((319, 489), (319, 460)), ((319, 637), (319, 665))


def run():
    guard()
    raw = root/'Logs'/('character-'+str(time.time_ns())+'.webm')
    reply = call('emu', 'screenrecord', 'start', '--fps', '30', '--bit-rate', '10M',
                 '--time-limit', '45', raw)
    if 'OK' not in reply:
        raise RuntimeError(reply)
    start = time.monotonic()
    print(raw, flush=True)
    try:
        time.sleep(.85)
        tap(AIM, .2)
        fire((1454, 525), 740)
        tap(AIM, .14)
        tap(RELOAD, 1.54)
        tap(SWAP, .66)
        fire((1512, 510), 940)
        swipe(*LEFT, 830)
        swipe(*RIGHT, 960)
        swipe(*BACK, 850)
        jump_run()  # Two contacts on the QA emulator, no frame grabs.
        time.sleep(.27)
        tap(PAUSE, .37)
        tap((1064, 516), .2)
        print('Campus at', round(time.monotonic()-start, 2), flush=True)

        # Fixed camera. Walk west onto the paved strip, then face the camera.
        time.sleep(2.05)
        swipe(*LEFT, 1650)
        time.sleep(2.4)
        swipe(*BACK, 860)
        time.sleep(2.4)
        swipe(*FORWARD, 2080)
        tap(RUN, .21)
        swipe(*FORWARD, 2040)
        tap(JUMP, .02)
        swipe(*FORWARD, 1140)
        tap(RUN, .17)
        swipe(*RIGHT, 1060)
        swipe(*BACK, 770)
        # Absorb host input latency in the closing hold, not the action speed.
        time.sleep(max(1.1, 33.6-(time.monotonic()-start)))
    finally:
        print(call('emu', 'screenrecord', 'stop'), round(time.monotonic()-start, 2), flush=True)

    # Restore the original south plaza spawn and heading outside the recording.
    time.sleep(.8)
    tap((1310, 61))
    tap((449, 245))
    tap((1280, 580), .67)
    tap((1438, 145), .75)
    capture('character-restored')
    logs()
    encode(raw, 'Character.mp4')


if __name__ == '__main__':
    run()
