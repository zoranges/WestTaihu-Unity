"""Record a live round on WestTaihuQA using the host encoder. Start with
the initial drone centred, sound on and the training clock waiting at 2:00.
"""
import re
import shutil
import subprocess
import time
from device import root, call, capture, logs
from battle import guard, swipe, tap, fire, jump_run, AIM, FIRE, RELOAD, SWAP, PAUSE


def encode(raw, filename='Battle.mp4'):
    ffmpeg = shutil.which('ffmpeg')
    if not ffmpeg:
        import imageio_ffmpeg
        ffmpeg = imageio_ffmpeg.get_ffmpeg_exe()
    # Apply the same measured, file-only gain as the campus recorder.
    probe = subprocess.run([ffmpeg, '-hide_banner', '-i', str(raw), '-vn', '-af',
                            'volumedetect', '-f', 'null', '-'], capture_output=True)
    peak = re.search(rb'max_volume: ([-.0-9]+) dB', probe.stderr)
    gain = []
    if peak and -80 < float(peak[1]) < -10:
        db = min(42, int(-5-float(peak[1])))
        gain = ['-af', f'volume={db}dB']
        print('Recorded peak', float(peak[1]), 'dBFS. Applying', db, 'dB to video audio only.')
    target = root/'Builds'/filename
    subprocess.run([ffmpeg, '-v', 'error', '-i', str(raw), '-vf', 'transpose=cclock',
                    '-map', '0:v', '-map', '0:a?', *gain, '-c:a', 'aac', '-b:a', '160k',
                    '-vcodec', 'libx264', '-pix_fmt', 'yuv420p', '-crf', '16', '-preset',
                    'veryfast', '-movflags', '+faststart', '-y', str(target)], check=True)
    print(target, target.stat().st_size, flush=True)


def run():
    guard()
    raw = root/'Logs'/('battle-'+str(time.time_ns())+'.webm')
    result = call('emu', 'screenrecord', 'start', '--fps', '30', '--bit-rate', '10M',
                  '--time-limit', '55', raw)
    if 'OK' not in result:
        raise RuntimeError(result)
    print(raw, flush=True)
    t0 = time.monotonic()
    try:
        time.sleep(1.5)
        tap(AIM, .14)
        fire((1454, 525), 690)
        tap(AIM, .18)
        swipe((800, 350), (891, 322), 350)
        fire((1450, 518), 900)
        tap(RELOAD, 1.54)
        jump_run()
        tap(SWAP, .68)
        tap(AIM, .18)
        fire((1347, 552), 930)
        tap(AIM, .19)
        swipe((800, 350), (554, 363), 520)
        fire((1435, 521), 1150)
        tap(RELOAD, 2.04)
        swipe((245, 563), (214, 563), 670)
        tap(PAUSE, .93)
        tap((1064, 516), .95)
        tap((1310, 61), .36)
        tap((659, 245), .46)
        tap((1280, 580), .97)
        tap((1438, 145), .85)
        fire((1437, 535), 720)
        jump_run()
        tap(AIM, .42)
        fire((1520, 508), 1260)
        time.sleep(.46)
    finally:
        print(call('emu', 'screenrecord', 'stop'), round(time.monotonic()-t0, 2), flush=True)
    time.sleep(1)
    capture('battle-record-end')
    tap(PAUSE)
    tap((1064, 516), .47)
    tap((1310, 61))
    tap((449, 245))
    tap((1280, 580), .63)
    tap((1438, 145), .64)
    capture('battle-restored')
    logs()
    encode(raw)


if __name__ == '__main__':
    run()
