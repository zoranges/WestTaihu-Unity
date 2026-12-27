"""Exercise the APK on the disposable WestTaihuQA Android virtual device."""
from pathlib import Path
import os,subprocess,time,sys,re
root=Path(__file__).resolve().parents[1]
(root/'Logs').mkdir(exist_ok=True)
out=root/'Builds'/'QA'
out.mkdir(exist_ok=True,parents=True)
adb=Path(os.environ['ANDROID_HOME'])/'platform-tools'/'adb.exe'
device='emulator-5582'
package='com.zoranges.westtaihu'
def call(*args,timeout=60,binary=False):
    result=subprocess.run([str(adb),'-s',device,*map(str,args)],capture_output=True,timeout=timeout)
    if result.returncode:raise RuntimeError(result.stderr.decode('utf8','replace')[-500:])
    return result.stdout if binary else result.stdout.decode('utf8','replace').strip()
def shell(*args):return call('shell',*args)
def capture(name):
    data=call('exec-out','screencap','-p',binary=True)
    if not data.startswith(b'\x89PNG'):raise RuntimeError('No screen data')
    (out/(name+'.png')).write_bytes(data)
    print(name,len(data),tuple(int.from_bytes(data[i:i+4],'big') for i in [16,20]),flush=True)
def await_focus(timeout=90):
    # The emulator may report boot_completed while its launcher is still
    # starting. Avoid launching Unity behind another system dialog.
    deadline=time.monotonic()+timeout
    stable=0
    while time.monotonic()<deadline:
        focus=shell('dumpsys window | grep mCurrentFocus || true')
        if 'Not Responding:' in focus or 'keep stopping' in focus:
            raise RuntimeError('Resolve the Android dialog before launch: '+focus)
        if 'NexusLauncherActivity' in focus or package in focus:
            stable+=1
            if stable>=3:return
        else:stable=0
        time.sleep(1.5)
    raise RuntimeError('Android not ready: '+focus)

def logs():
    pid=shell('pidof',package)
    if not re.fullmatch('[0-9]+',pid):raise RuntimeError('Game is not running')
    log=call('logcat','-d','--pid='+pid,'-t','500')
    (root/'Logs'/'android-player.log').write_text(log,encoding='utf8')
    errors=[s for s in log.splitlines() if 'Exception' in s or ' E Unity' in s or 'Shader error' in s
            or ' E CRASH ' in s or 'Fatal signal ' in s or 'FATAL EXCEPTION' in s]
    print('Unity errors:',len(errors),'\n'.join(errors[-6:]),flush=True)
    if errors:raise RuntimeError('Inspect android-player.log')
if __name__=='__main__':
    if 'WestTaihuQA' not in call('emu','avd','name').splitlines():raise RuntimeError('Expected WestTaihuQA')
    op=sys.argv[1] if len(sys.argv)>1 else 'start'
    if op=='start':
        if shell('getprop','sys.boot_completed')!='1':raise RuntimeError('AVD is starting')
        await_focus()
        print(call('install','-r',root/'Builds'/'WestTaihu.apk',timeout=180),flush=True)
        await_focus()
        activity=shell('cmd','package','resolve-activity','--brief',package).splitlines()[-1]
        if not activity.startswith(package+'/'):raise RuntimeError(activity)
        print(shell('am','start','-W','-n',activity),flush=True)
        time.sleep(20)
        capture('battle-launch')
        logs()
        if package not in shell('dumpsys window | grep mCurrentFocus'):
            raise RuntimeError('Game did not acquire focus during startup')
    elif op=='screen':
        capture(sys.argv[2]);logs()
    elif op=='walk':
        shell('input','swipe',*sys.argv[2:]);time.sleep(1.5)
        capture('walk');logs()
    elif op=='tap':
        shell('input','tap',*sys.argv[2:4]);time.sleep(2)
        capture(sys.argv[4]);logs()

