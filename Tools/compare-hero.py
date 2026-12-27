"""Make a standalone gallery of unmodified Android captures, with an optional
previous release for the same south-plaza camera. Run after the QA passes."""
from pathlib import Path
from base64 import b64encode
import json

builds = Path(__file__).resolve().parents[1] / 'Builds'
captures = builds / 'QA'


def embed(path):
    return 'data:image/png;base64,' + b64encode(path.read_bytes()).decode('ascii')


def figure(path, label, wide=False):
    kind = 'wide' if wide else 'body'
    return (f'<figure class="{kind}"><button title="查看完整截图" aria-label="{label}">'
            f'<img src="{embed(path)}" alt="{label}"></button><figcaption>{label}</figcaption></figure>')


html = """<!doctype html>
<html lang="zh-CN"><head><meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>西太湖　流畅度实测与角色图鉴　/　0.7.0</title>
<style>
*{box-sizing:border-box}
body{background:#091322;color:#edf2f2;font:16px/1.6 "Microsoft YaHei",sans-serif;margin:0}
main{max-width:1160px;margin:auto;padding:3vw 4vw 6vw}
header{display:flex;align-items:center;justify-content:space-between;border-bottom:1px solid #334256;padding-bottom:1.1em;color:#a4c7c7}
small{color:#f4af67;letter-spacing:.13em}
h1{font-size:clamp(25px,4vw,40px);margin:1em 0 .22em;line-height:1.24}
h2{font-size:22px;margin:1.65em 0 .55em}
p{color:#b6c7dc;margin:.25em 0 1.35em}
.grid{display:grid;grid-template-columns:repeat(4,minmax(0,1fr));gap:12px}
figure{margin:0}
table{font-variant-numeric:tabular-nums;text-align:right;width:100%;border-collapse:collapse}
th,td{padding:.48em .15em;border-bottom:1px solid #273a53}
th:first-child,td:first-child{text-align:left}
th{font-weight:500;color:#b2c7d9}
td b{color:#84e4cf}
caption{text-align:left;font-weight:600;margin:1.2em 0 .38em;color:#f4af67}
details{padding:0 0 1.35em;border-bottom:1px solid #334256}
summary{cursor:pointer;color:#bbd9ec}
details p{margin:1em 0 0;font-size:.93em}
button{display:block;width:100%;padding:0;margin:0;border:0;cursor:zoom-in;background:transparent;overflow:hidden;border-radius:12px}
button:is(:focus-visible,:hover){outline:2px solid #95d7cc;outline-offset:2px}
img{display:block;width:100%}
.body img{aspect-ratio: .53;object-fit:cover}
.wide{grid-column:span 2}
figcaption{padding:.55em 0;color:#cfdeec;font-size:14px}
dialog{background:transparent;border:none;max-width:100vw;max-height:100dvh;margin:auto;padding:0;color:white}
dialog::backdrop{background:#030710ea}
dialog img{width:auto;max-height:92dvh;max-width:100vw;cursor:zoom-out}
dialog form{display:flex;justify-content:space-between;padding:4px 12px}
dialog button{width:auto;color:inherit;cursor:pointer;padding:4px}
@media(max-width:670px){.grid{grid-template-columns:repeat(2,minmax(0,1fr))}body{font-size:14px}main{padding-top:5vw}}
</style></head><body><main>
<header><strong>西太湖　/　校园防卫</strong><small>ANDROID　0.7.0</small></header>
"""
report = builds.parent / 'Tests' / 'performance-0.7.0.json'
if report.exists():
    data = json.loads(report.read_text(encoding='utf8'))
    html += """<h1>南广场流畅度实测</h1>
<p>同一台安卓模拟器，四种操作各重复三轮。每格从 0.6.0 到 <b style="color:#84e4cf">0.7.0</b>，帧率越高越好，长帧越少越好。</p>"""
    for size, screen in [(720, '1560 × 720'), (1440, '3120 × 1440')]:
        html += f'<table><caption>{screen}</caption><thead><tr><th>场景</th><th>平均帧/秒</th><th>长帧占比</th></tr></thead><tbody>'
        for key, label in [('idle','持枪待机'),('fire','流光连发'),('run','向前冲刺'),('roam','校园漫游')]:
            old, new = [data[f'{stage}-{size}']['overall'][key] for stage in ('before','after')]
            html += f'<tr><td>{label}</td>'
            for field, unit in [('presents_per_s',''),('over_2_vsync_pct','%')]:
                html += f'<td>{old[field]:.2f}{unit} → <b>{new[field]:.2f}{unit}</b></td>'
            html += '</tr>'
        html += '</tbody></table>'
    html += """<p>长帧指相邻两次呈现间隔超过 33.33 毫秒。高分屏下，3D 渲染会自动缩放，按键与文字保持原分辨率。</p>
<details><summary>测试条件与局限</summary><p>Windows 主机配备 16 GB 内存及 RTX 3070 Ti Laptop 显卡。Android 17 模拟器分配 4 GB 和两颗虚拟核心，高分辨率为临时窗口设置。新版测试时主机显卡温度较低。三轮数据取自 SurfaceFlinger，受散热、其他程序和虚拟化影响。新版高分档漫游三轮为 55.33、55.83 和 39.14 帧/秒。尚未在 ARM64 手机上验证。</p></details>"""
html += """<h2>主角全身与动作</h2><p>在漫游里打开人像，双指收拢可看到全身。下方均为安卓模拟器截图，点图查看原画面。</p>
<section class="grid">"""
for pose, title in [('front', '正面'), ('angle', '斜侧面'), ('side', '侧面'), ('back', '背面')]:
    html += figure(captures / f'hero-{pose}.png', title)
html += '</section><h2>校园光照</h2><section class="grid">'
for pose, title in [('lawn', '图文信息中心 · 正面'), ('campus', '南广场 · 背面')]:
    html += figure(captures / f'hero-{pose}.png', title, True)
html += '</section><h2>南广场同机位对照</h2><section class="grid">'
previous = builds / 'v0.6.0' / 'QA' / 'battle-start.png'
if previous.is_file():
    html += figure(previous, '0.6.0　原版', True)
html += figure(captures / 'battle-start.png', '0.7.0　新版', True)
html += '</section><h2>战斗动作</h2><section class="grid">'
for pose, title in [('aim', '肩射瞄准'), ('reload', '换弹'), ('scatter', '切换赤曜'), ('jump', '跑动起跳')]:
    html += figure(captures / f'battle-{pose}.png', title, True)
html += """</section></main><dialog><img alt=""><form method="dialog"><span></span>
<button aria-label="关闭预览">关闭　×</button></form></dialog>
<script>
const modal=document.querySelector('dialog'),large=modal.querySelector('img')
for(const button of document.querySelectorAll('figure button'))button.onclick=()=>{
 const image=button.querySelector('img')
 large.src=image.src
 modal.querySelector('span').textContent=large.alt=image.alt
 modal.showModal()
}
modal.onclick=()=>modal.close()
</script></body></html>"""
target = builds / 'Character.html'
target.write_text(html, encoding='utf8')
print(target, target.stat().st_size)
