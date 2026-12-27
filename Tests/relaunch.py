"""Cold-start and focus recovery on the dedicated QA emulator.
Run from an idle round. This restarts only the installed test player.
"""
from battle import guard, tap, fire, FIRE, RESTART
from device import capture, time, shell, package, logs


def run():
    guard()
    entry = shell('cmd', 'package', 'resolve-activity', '--brief', package).splitlines()[-1]
    if not entry.startswith(package + '/'):
        raise RuntimeError(entry)

    for iteration in range(2):
        previous = shell('pidof', package)
        print(shell('am', 'start', '-S', '-W', '-n', entry), flush=True)
        time.sleep(10)
        guard()
        if previous == shell('pidof', package):
            raise RuntimeError('Player did not restart')
        capture(f'battle-cold-{iteration+1}')
        logs()

    active = shell('pidof', package)
    fire(FIRE, 605)
    shell('input', 'keyevent', 'KEYCODE_HOME')
    time.sleep(2.3)
    home = shell('dumpsys window | grep mCurrentFocus')
    if package in home or 'Not Responding' in home:
        raise RuntimeError(home)
    print(home, flush=True)
    print(shell('am', 'start', '-W', '-n', entry), flush=True)
    time.sleep(2.5)
    guard()
    if shell('pidof', package) != active:
        raise RuntimeError('Game process changed while backgrounded')
    capture('battle-return-focus')
    tap(RESTART, .9)
    capture('battle-final')
    logs()


if __name__ == '__main__':
    run()
