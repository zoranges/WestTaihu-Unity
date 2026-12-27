"""Bundle paired, unmodified Android screen captures into one offline comparison."""
from pathlib import Path
from base64 import b64encode
import json
out=Path(__file__).resolve().parents[1]/'Builds'
def screen(release,name):
    blob=(out/release/'QA'/(name+'.png')).read_bytes()
    assert blob.startswith(b'\x89PNG') and tuple(int.from_bytes(blob[i:i+4],'big') for i in (16,20))==(1560,720)
    return 'data:image/png;base64,'+b64encode(blob).decode()
pairs=[]
for slug,name,caption in [
    ('campus','南广场','拖到画面两端，查看小地图、摇杆和跑跳键的变化。留意日光下的草坪与外墙。'),
    ('spot-02','文思桥','对比桥面投影、树冠透光与远景的层次。'),
    ('spot-07','东大门','观察校门石材、铺装和人物的明暗变化。')]:
    pairs.append([name,caption,screen('v0.3.0',slug),screen('',slug)])
page="""<!doctype html>
<html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>西太湖 · 人像与校园漫游</title>
<style>
*{box-sizing:border-box}body{background:#0d182c;color:#f4f7f6;font:16px system-ui,"Microsoft YaHei",sans-serif;margin:0 auto;width:min(94%,1560px);padding:4vh 0}header{display:flex;align-items:baseline;justify-content:space-between;gap:6px;flex-wrap:wrap}h1{font-size:clamp(21px,3.1vw,35px);margin:0}p,small{color:#b4c9e6}nav{display:flex;gap:10px;flex-wrap:wrap;margin:22px 0 14px}button{border:1px solid #455b7c;border-radius:7px;padding:.55em .9em;font:inherit;background:transparent;color:inherit;cursor:pointer}button[aria-pressed=true]{color:#132741;background:#a2dfef;border-color:#a2dfef}
figure{margin:0;position:relative;aspect-ratio:13/6;border-radius:10px;overflow:hidden;--split:42%;background:#1a2e34}
img,input,.rail{position:absolute;inset:0;width:100%;height:100%;margin:0;user-select:none}
#before{clip-path:inset(0 calc(100% - var(--split)) 0 0)}input{opacity:0;cursor:ew-resize;touch-action:pan-y}
.rail{width:2px;background:white;left:var(--split);box-shadow:0 0 6px #2336}.rail:after{content:"‹  ›";white-space:pre;position:absolute;top:20%;transform:translate(-50%,-50%);color:#15242c;font:700 20px system-ui;background:white;border-radius:50%;padding:4px;width:32px;height:32px;line-height:30px;text-align:center}figure:focus-within{outline:2px solid #a2dfef;outline-offset:4px}
footer{display:flex;justify-content:space-between;font-size:14px;color:#a2dfef;margin-top:10px;gap:5px}footer span{color:#b4c9e6}
@media(max-width:680px){nav,footer{font-size:12px}p{font-size:14px}.rail:after{scale:.75}nav{gap:6px}footer span{display:none}}
#zoom{order:1;margin-left:auto}
#frame.zoom img{object-fit:cover;object-position:50% 55%;height:160%;top:-34%}
#frame.zoom{aspect-ratio:2/1}
@media(max-width:700px){#frame.zoom{aspect-ratio:1/1.15}#zoom{margin-left:0}}
section{margin-top:2.2rem;padding-top:1.3rem;border-top:1px solid #455b7c}h2{font-size:clamp(17px,2vw,22px);margin:0}
.portraits{display:grid;grid-template-columns:1fr 1fr;gap:12px;margin:1rem 0}.portraits img{position:static;display:block;border-radius:10px;height:auto}
.sound{display:flex;align-items:center;gap:16px;justify-content:space-between;flex-wrap:wrap}.sound p{margin:.5em 0;line-height:1.6}
audio{width:min(100%,480px)}
@media(max-width:800px){.portraits{grid-template-columns:1fr}}
</style>
<header><h1>西太湖 · 人像与校园漫游</h1><small>Android 模拟器实测 &nbsp; 1560 × 720</small></header>
<nav id="places" aria-label="切换视角"><button id="zoom" aria-pressed="false">放大人物</button></nav>
<figure id="frame"><img alt="新版" id="after"><img alt="旧版" id="before"><div class="rail"></div>
<input type="range" min="0" max="100" value="42" id="slider" aria-label="旧版画面占比"></figure>
<footer>左侧 0.3.0<span>拖动分隔线对比，或选中后用方向键调节</span>右侧 0.4.0</footer>
<p id="caption" aria-live="polite"></p>
<small>两版均为原始游戏截图。行人沿路线移动，位置会随截图时间变化。</small>
<section><h2>0.4.0 · 人像模式</h2><div class="portraits"><img src="PORTRAIT_SHOT" alt="主角近景"><img src="PROFILE_SHOT" alt="拖动镜头后的侧面"></div>
<small>游戏实时画面。点工具栏的人像图标，拖动旋转，双指缩放。</small></section>
<section class="sound"><div><h2>游戏音效试听</h2><p>铺装、草坪、桥面，最后是手册与打卡声。</p><small>按游戏合成代码离线混音，时长约 22 秒。</small></div>
<audio controls preload="none" src="SOUND_WAV"></audio></section>
<script>
const views=PAIRS;
const el=id=>document.getElementById(id);
function show(i){
 const [name,note,oldShot,newShot]=views[i];
 el('before').src=oldShot;el('after').src=newShot;
 el('caption').textContent=note;
 Array.from(el('places').querySelectorAll('button:not(#zoom)')).forEach((b,k)=>b.setAttribute('aria-pressed',k===i));
}
views.forEach(([name],i)=>{const b=document.createElement('button');b.textContent=name;b.onclick=()=>show(i);el('places').append(b)});
el('slider').oninput=e=>el('frame').style.setProperty('--split',e.target.value+'%');
el('zoom').onclick=()=>el('zoom').setAttribute('aria-pressed',el('frame').classList.toggle('zoom'));
show(0)
</script></html>"""
target=out/'Compare.html'
wav=(out/"CampusSound.wav").read_bytes()
assert wav.startswith(b"RIFF") and wav[8:12]==b"WAVE"
page=page.replace("PORTRAIT_SHOT",screen("","portrait")).replace("PROFILE_SHOT",screen("","profile"))
page=page.replace("SOUND_WAV","data:audio/wav;base64,"+b64encode(wav).decode())
target.write_text(page.replace('PAIRS',json.dumps(pairs,ensure_ascii=False)),encoding='utf-8')
print('Packaged',len(pairs),'pairs at',target)
