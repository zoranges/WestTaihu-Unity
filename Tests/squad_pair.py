"""Two WestTaihuQA emulators in read-only mode. Start the host in a south
plaza lobby and the guest on a blank Join panel. Supply the displayed PIN.
The temporary adb forward bridges isolated emulator networks. Real players
on the same LAN use the host address or automatic discovery instead.
"""
import hashlib
import sys
import time
import device as d
from battle import guard,tap,swipe,fire,FIRE,SWAP,RELOAD
HOST,GUEST=5582,5584
ACTION=(1066,570)
TEAM=(1266,63)

def use(port):
    d.device='emulator-'+str(port)
    guard()

def address(pin,cloud):
    for c in pin:
        k=10 if c=='0' else int(c)-1
        tap((round(375.5+1.0588*(522+139*(k%3))),round(80.5+1.0588*(175.5+92*(k//3)))),.13)
    if cloud:
        d.capture('squad-code')
        return
    tap((612,430),1.1)
    d.shell('input','text','10.0.2.2')
    time.sleep(.6)
    d.capture('squad-keyboard')
    d.shell('input','keyevent','66')
    time.sleep(.94)
    d.capture('squad-code')

def run(pin,cloud=False):
    if len(pin)!=6 or not pin.isdigit():raise ValueError('Expected six digits')
    digest=hashlib.sha256((d.root/'Builds'/'WestTaihu.apk').read_bytes()).hexdigest()
    for port in (GUEST,HOST):
        use(port)
        actual=d.shell('sha256sum $(pm path '+d.package+'|cut -d: -f2)').split()[0]
        print(port,actual,flush=True)
        if actual!=digest:raise RuntimeError('Installed APK differs')
    if not cloud and ':31687' not in d.shell('ss -lnt'):raise RuntimeError('Host lobby required')
    if not cloud:d.call('forward','--no-rebind','tcp:31687','tcp:31687')
    try:
        tap((750,225),.62)
        use(GUEST)
        address(pin,cloud)
        tap((611,570),2.55)
        d.capture('squad-joined')
        expected='8.155.137.222:443' if cloud else ':31687'
        if expected not in d.shell('ss -nt'):raise RuntimeError('Check guest connection')
        if cloud:
            print("Guest public WSS",expected in d.shell('ss -nt'))
            tap((1212,478),2.4)
            d.shell('input','text','Ready')
            time.sleep(.68)
            d.capture('squad-keyboard')
            tap((1242,177),1.2)
            d.capture('squad-typed')
        tap((1058,478),.95)
        tap(ACTION,1.1)
        d.capture('squad-guest-ready')
        use(HOST)
        if cloud:print('Captain public WSS',expected in d.shell('ss -nt'))
        tap((910,478),.9)
        d.capture('squad-bridge-lobby')
        tap(ACTION,1.1)
        fire(FIRE,870)
        use(GUEST)
        fire(FIRE,810,'squad-guest-fire')
        tap(SWAP,.58)
        swipe((319,486),(319,464),1170)
        tap((1490,649),.16)
        d.capture('squad-guest-jump')
        use(HOST)
        d.capture('squad-bridge-ally')
        tap(TEAM,.6)
        tap((910,478),.55)
        d.capture('squad-bridge-host')
        use(GUEST)
        d.capture('squad-bridge-guest')
        tap(TEAM,.62)
        d.capture('squad-bridge-score')
        d.logs()
        use(HOST)
        d.logs()
        tap((1190,135),.55)
        d.capture('squad-confirm')
        tap((1070,524),1.4)
        d.capture('squad-solo')
        use(GUEST)
        d.capture('squad-disband')
        d.logs()
    finally:
        d.device='emulator-'+str(HOST)
        if not cloud:d.call('forward','--remove','tcp:31687')

if __name__=='__main__':
    run(sys.argv[1],cloud='--cloud' in sys.argv)
