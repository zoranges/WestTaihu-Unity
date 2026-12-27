"""Record WestTaihuQA's native display at 30 Hz with the emulator host encoder.
Start after a cold launch on the south lawn with the running toggle off.
The Android shell encoder is available in student.py for other AVD versions.
"""
from device import adb,device,root,call,shell,capture,logs,package,time
import subprocess,shutil,re
def run():
    if 'WestTaihuQA' not in call('emu','avd','name').splitlines():raise RuntimeError('Expected WestTaihuQA')
    if '720x1560' not in shell('wm','size') or not shell('pidof',package):raise RuntimeError('Check Android launch')
    if package not in shell('dumpsys window | grep mCurrentFocus'):raise RuntimeError('Check focus')
    ffmpeg=shutil.which('ffmpeg')
    if not ffmpeg:
        import imageio_ffmpeg
        ffmpeg=imageio_ffmpeg.get_ffmpeg_exe()
    (root/'Logs').mkdir(exist_ok=True)
    raw=root/'Logs'/('campus-'+str(time.time_ns())+'.webm')
    start=call('emu','screenrecord','start','--fps','30','--bit-rate','10M','--time-limit','40',raw)
    if 'OK' not in start:raise RuntimeError(start)
    print(raw,flush=True)
    t0=time.monotonic()
    def action(label,command):
        print(label,round(time.monotonic()-t0,2),flush=True)
        shell('input',*command.split())
    try:
        time.sleep(1.3)
        action('portrait','swipe 1419 61 1419 61 95')
        time.sleep(1.6)
        action('orbit','swipe 705 362 855 362 1160')
        time.sleep(1.2)
        action('exit portrait','swipe 1419 61 1419 61 95')
        time.sleep(.67)
        action('walk','swipe 319 499 319 468 2300')
        action('side','swipe 252 563 223 563 2000')
        action('face','swipe 319 631 319 661 1100')
        time.sleep(.52)
        action('jump','swipe 1427 565 1427 565 95')
        time.sleep(.98)
        action('run','swipe 1298 623 1298 623 95')
        time.sleep(.28)
        action('run ahead','swipe 319 499 319 468 2040')
        action('turn','swipe 257 563 227 563 1420')
        action('jump','swipe 1427 565 1427 565 95')
        time.sleep(.96)
        action('run back','swipe 319 631 319 661 2020')
        time.sleep(.42)
        action('stand','swipe 1298 623 1298 623 95')
        time.sleep(1.7)
    finally:
        print(call('emu','screenrecord','stop'),round(time.monotonic()-t0,2))
    time.sleep(1)
    capture('front-host')
    logs()
    # Measure the emulator recording alone. Some emulator builds output a
    # quiet track. Apply constant gain when transcoding, never change Android
    # or desktop volume. Leave silent or missing tracks alone.
    probe=subprocess.run([ffmpeg,'-hide_banner','-i',str(raw),'-vn','-af','volumedetect','-f','null','-'],capture_output=True)
    peak=re.search(rb'max_volume: ([-.0-9]+) dB',probe.stderr)
    gain=[]
    if peak and -80<float(peak[1])<-10:
        db=min(42,int(-5-float(peak[1])))
        gain=['-af',f'volume={db}dB']
        print('Recorded peak',float(peak[1]),'dBFS. Applying',db,'dB to video audio only.')
    target=root/'Builds'/'Campus.mp4'
    subprocess.run([ffmpeg,'-v','error','-i',str(raw),'-vf','transpose=cclock','-map','0:v','-map','0:a?',*gain,'-c:a','aac','-b:a','160k','-vcodec','libx264','-pix_fmt','yuv420p','-crf','16','-preset','veryfast','-movflags','+faststart','-y',str(target)],check=True)
    print(target,target.stat().st_size,flush=True)
if __name__=='__main__':run()
