"""Inspect the actual camera, without moving the character or faking poses.
Start and finish in an idle match at the south plaza on WestTaihuQA.
"""
from battle import guard, tap, swipe, PAUSE
from device import capture, time, logs
from pinch import frame


def zoom_out():
    try:
        frame(540, True)
        time.sleep(.2)
        for i in range(1, 21):
            frame(540 - i * 22)
            time.sleep(.04)
    finally:
        frame(0, end=True)


def turn(pixels, name):
    swipe((960, 369), (960 - pixels, 369), max(240, abs(pixels)*2))
    time.sleep(.38)
    capture('hero-' + name)


def run():
    guard()
    tap(PAUSE)
    tap((1064, 516), .65)
    capture('hero-campus')
    tap((1419, 61), .7)
    capture('hero-portrait')
    zoom_out()
    time.sleep(.4)
    turn(46, 'front')
    turn(180, 'angle')
    turn(275, 'side')
    turn(455, 'back')
    tap((1419, 61), .65)
    # Keep the normal chase camera fixed. Include the original campus light.
    swipe((245, 563), (215, 563), 1650)
    time.sleep(.85)
    capture('hero-west')
    swipe((319, 637), (319, 665), 860)
    time.sleep(.85)
    capture('hero-lawn')
    tap((1310, 61))
    tap((449, 245))
    tap((1280, 580), .72)
    tap((1438, 145), .7)
    capture('hero-restored')
    logs()


if __name__ == '__main__':
    run()
