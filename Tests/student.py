"""Exercise the Android build with the regular joystick, without a debug camera.
Start on the south lawn after a cold launch with the running toggle off.
"""
import sys,subprocess,time
from device import adb,device,root,out,call,shell,capture,logs,package

def run():
    if 'WestTaihuQA' not in call('emu','avd','name').splitlines():raise RuntimeError('Expected WestTaihuQA')
    if '720x1560' not in shell('wm','size') or not shell('pidof',package):raise RuntimeError('Check Android launch')
    # Record the OS compositor output, silent. Use a new filename on every run.
    remote='/sdcard/campus-'+str(time.time_ns())+'.mp4'
    recorder=subprocess.Popen([str(adb),'-s',device,'shell','screenrecord','--size','1456x672','--bit-rate','9000000','--time-limit','24',remote],
                              stdout=subprocess.PIPE,stderr=subprocess.STDOUT)
    t0=time.monotonic()
    def action(label,command):
        print(label,round(time.monotonic()-t0,2),flush=True)
        shell(*command.split())
    time.sleep(1.2)
    if recorder.poll() is not None:raise RuntimeError(recorder.stdout.read().decode('utf8','replace'))
    action('walk','input swipe 319 499 319 468 2700')
    action('side','input swipe 379 563 412 563 1270')
    action('face','input swipe 319 631 319 661 850')
    time.sleep(.62)
    action('jump','input tap 1427 565')
    time.sleep(.86)
    action('run','input tap 1298 623')
    time.sleep(.28)
    action('run ahead','input swipe 319 499 319 468 3700')
    action('turn','input swipe 257 563 227 563 1320')
    action('jump','input tap 1427 565')
    time.sleep(.88)
    action('run back','input swipe 319 631 319 661 1980')
    time.sleep(.7)
    action('stand','input tap 1298 623')
    status=recorder.communicate(timeout=45)[0].decode('utf8','replace')
    if recorder.returncode:raise RuntimeError(status)
    print(status,flush=True)
    target=root/'Builds'/'Student-android.mp4'
    print(call('pull',remote,target),flush=True)
    if target.stat().st_size<50000:raise RuntimeError('Recording empty')
    shell('rm',remote)
    capture('front')
    logs()
if __name__=='__main__':run()
