"""Compare identical touch sequences on the dedicated QA emulator.
Start with the south plaza game focused, sound enabled and no wm override.
SurfaceFlinger reports presentation intervals, not Unity CPU or GPU times.
"""
from argparse import ArgumentParser
from concurrent.futures import ThreadPoolExecutor
import json
import re
import statistics
import subprocess
import time

from battle import guard, tap, swipe, PAUSE, RESTART, FIRE
from device import root, call, shell, package, logs, capture


def summary(ns):
    ms = [delta / 1e6 for delta in ns]
    if len(ms) < 5:
        raise RuntimeError('No stable stream of presentations')
    return dict(intervals=len(ms), seconds=round(sum(ms)/1000, 3),
                presents_per_s=round(1000/statistics.mean(ms), 2),
                median_ms=round(statistics.median(ms), 2),
                p95_ms=round(statistics.quantiles(ms, n=100, method='inclusive')[94], 2),
                over_2_vsync_pct=round(100*sum(d > 1000/30 for d in ms)/len(ms), 2))


def read_times(layer):
    raw = shell("dumpsys SurfaceFlinger --latency '" + layer + "'")
    stamps = [int(row.split()[1]) for row in raw.splitlines() if len(row.split()) == 3]
    return [t for t in stamps if 0 < t < 2**63-1]


def record(layer, seconds, gesture=None):
    # Start after touch-down. Only keep consecutive presentations which were
    # seen together. Never infer a long frame between non-overlapping polls.
    with ThreadPoolExecutor(max_workers=1) as pool:
        if gesture:
            held = pool.submit(swipe, *gesture, round((seconds + .65)*1000))
            time.sleep(.34)
        first = read_times(layer)[-1]
        pairs = set()
        end = time.monotonic() + seconds
        while time.monotonic() < end:
            time.sleep(min(.40, max(0., end-time.monotonic())))
            ts = read_times(layer)
            pairs.update((a,b) for a,b in zip(ts, ts[1:]) if first <= a < b)
        if gesture:
            held.result()
    pairs = sorted(pairs)
    if not pairs or pairs[0][0] != first or any(u[1] != v[0] for u,v in zip(pairs,pairs[1:])):
        raise RuntimeError('Surface history lost. Repeat the run.')
    deltas = [b-a for a,b in pairs]
    if sum(deltas)/1e9 < seconds*.80:
        raise RuntimeError('Not enough presentations during input')
    return deltas


def host_gpu():
    try:
        return subprocess.check_output(['nvidia-smi', '--query-gpu=utilization.gpu,temperature.gpu',
                                        '--format=csv,noheader,nounits'], text=True, timeout=4).strip()
    except (OSError, subprocess.SubprocessError):
        return None


def benchmark(name, scale, repeats):
    from present import surface
    guard()
    if len(read_times(surface)) < 5:
        raise RuntimeError('No game surface history')
    def at(p):
        return (p[0]*scale, p[1]*scale)
    def press(p, wait=.33):
        tap(at(p), wait)

    cumulative = {}
    info = {'display': shell('wm', 'size'), 'rounds': [], 'version':
            shell("dumpsys package "+package+" | grep versionName | head -1"),
            'apk_sha256': shell('sha256sum $(pm path '+package+' | cut -d: -f2)').split()[0],
            'host_gpu_pct_degC': [host_gpu()]}
    pid = shell('pidof', package)
    for i in range(repeats):
        def measure(label, duration, gesture=None):
            ns = record(surface, duration, gesture)
            row[label] = ns
            cumulative.setdefault(label, []).extend(ns)
            print(name, i+1, label, summary(ns), flush=True)
        row = {}
        guard()
        time.sleep(1.3)
        measure('idle', 3.8)
        measure('fire', 1.95, (at(FIRE), at(FIRE)))
        if i == 0:
            capture(name+'-fired')
        press(PAUSE)
        press(RESTART, 1.25)
        measure('run', 2.5, (at((319,486)), at((319,466))))
        if i == 0:
            capture(name+'-ran')
        press(PAUSE)
        if i == 0:
            time.sleep(.9)
            measure('pause', 2.5)
        press((1064,516), 3.8)
        measure('roam', 3.8)
        if i == 0:
            capture(name+'-roam')
        press((1438,145), 1.1)
        guard()
        if shell('pidof', package) != pid:
            raise RuntimeError('Player restarted')
        info['rounds'].append(row)
        info['host_gpu_pct_degC'].append(host_gpu())
    memory = shell('dumpsys', 'meminfo', package)
    info['pss_kib'] = int(re.search(r'TOTAL PSS:\s*(\d+)', memory)[1])
    info['frame_log'] = [s for s in call('logcat','-d','--pid='+pid).splitlines()
                         if 'WESTTAIHU_FRAME' in s]
    info['overall'] = {k: summary(v) for k,v in cumulative.items()}
    logs()
    path = root/'Logs'/('performance-'+name+'.json')
    path.write_text(json.dumps(info, ensure_ascii=False, indent=1), encoding='utf8')
    print({k:v for k,v in info.items() if k!='rounds'}, flush=True)


def run():
    parser = ArgumentParser(description=__doc__)
    parser.add_argument('label', choices=['before','after'])
    parser.add_argument('--large', action='store_true', help='Temporarily double the QA display dimensions')
    parser.add_argument('--rounds', type=int, default=3, choices=range(1,11))
    args = parser.parse_args()
    guard()
    if 'Override' in shell('wm', 'size') or 'Override' in shell('wm','density'):
        raise RuntimeError('Expected unmodified WestTaihuQA')
    if not args.large:
        benchmark(args.label+'-720', 1, args.rounds)
        return

    # Only on the dedicated test emulator. Start a fresh game surface at each size.
    entry = shell('cmd', 'package', 'resolve-activity', '--brief', package).splitlines()[-1]
    if not entry.startswith(package + '/'):
        raise RuntimeError(entry)
    def launch():
        print(shell('am','start','-W','-n',entry), flush=True)
        time.sleep(22)
        guard()
    try:
        shell('am', 'force-stop', package)
        # Preserve the phone's 411dp width. Otherwise Android 17 applies
        # tablet letterboxing in portrait and invalidates touch coordinates.
        shell('wm', 'density', '560')
        shell('wm', 'size', '1440x3120')
        time.sleep(2)
        launch()
        capture(args.label+'-1440-start')
        header = (root/'Builds'/'QA'/(args.label+'-1440-start.png')).read_bytes()[:24]
        if tuple(int.from_bytes(header[i:i+4], 'big') for i in (16,20)) != (3120,1440):
            raise RuntimeError('Expected the full landscape game surface')
        benchmark(args.label+'-1440', 2, args.rounds)
    finally:
        if 'WestTaihuQA' in call('emu','avd','name').splitlines():
            shell('am','force-stop',package)
            shell('wm','size','reset')
            shell('wm','density','reset')
            time.sleep(2)
            launch()


if __name__ == '__main__':
    run()
