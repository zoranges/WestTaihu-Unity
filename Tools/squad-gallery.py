"""Make an offline guide from original emulator captures."""
from base64 import b64encode
from pathlib import Path
out=Path(__file__).resolve().parents[1]/'Builds'
page="""<!doctype html><html lang="zh-CN"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>西太湖 · 联合防卫</title>
<style>*{box-sizing:border-box}body{margin:0;background:#091320;color:#f4f8ff;font:16px/1.65 "Microsoft Yahei",sans-serif}main{width:min(92%,1100px);margin:40px auto 80px}header{color:#80f2dc;display:flex;justify-content:space-between;border-bottom:1px solid #27425b;padding-bottom:12px}b{color:#ffd086}h1{margin:28px 0 0;font-size:clamp(27px,4vw,40px)}p{color:#b7cce1;margin:6px 0 23px}section{display:grid;grid-template-columns:1fr 1fr;gap:20px}figure{margin:0}button{border:0;padding:0;background:none;color:inherit;cursor:zoom-in}img{display:block;width:100%;border-radius:10px}figcaption{color:#c7d7e9;padding:6px 0 10px}dialog{max-width:99vw;background:none;border:0;padding:0}dialog img{max-height:94vh;object-fit:contain;cursor:zoom-out}dialog::backdrop{background:#020910e8}@media(max-width:720px){section{grid-template-columns:1fr}main{margin-top:22px}header{font-size:14px}}</style>
<main><header>西太湖　/　校园联合防卫<b>Android　0.8.1</b></header><h1>和好友一起守住校园</h1><p>2～4 人合作，120 秒内击破三波无人机。点图可查看原始画面。</p>"""
def shot(name,title):
    raw=(out/'QA'/('squad-'+name+'.png')).read_bytes()
    assert raw.startswith(b'\x89PNG')
    return '<figure><button><img src="data:image/png;base64,'+b64encode(raw).decode()+'" alt="'+title+'"></button><figcaption>'+title+'</figcaption></figure>'
page+=shot('bridge-ally','文思桥　·　两个安卓模拟器通过公网组队')
for heading,desc,items in [
    ('01　创建或加入房间','双方点「组队联机」，选择「公网组队」。房主创建房间，好友填入房主给的六位数字。截图中的房间已关闭。',[('setup','选择模式与昵称'),('code','输入房间码并加入')]),
    ('02　集结与开战','队长可以在南广场和文思桥之间切换。队友全部准备后即可开战。换图后需要重新准备。',[('bridge-lobby','选择文思桥，双方已就绪'),('guest-fire','队员视角与实时战况')]),
    ('03　协作与结算','点击右上角的小队按钮发消息。队友还在战斗时，护盾耗尽后等待 5 秒即可复活。结算后队长可以带大家回房。',[('four-lobby','四人满房'),('four-push','南广场合力防卫'),('chat','小队通讯，战斗继续计时'),('four-win','三波共 12 架，查看个人战绩')]),
    ('04　局域网备用模式','同一 Wi-Fi 或手机热点下，所有人改选「局域网」。找不到房间时还可填房主 IP。只在可信的网络中使用。',[('lan','选择局域网模式'),('lan-host','在房主屏幕查看地址')])]:
    page+='<h2>'+heading+'</h2><p>'+desc+'</p><section>'+''.join(shot(*i) for i in items)+'</section>'
page+="""<p>以上为不同场次的安卓模拟器截图。四人局由一个安卓客户端和三个电脑测试客户端完成。</p></main>
<dialog aria-label="原始截图，点击关闭"><img alt=""></dialog><script>const dlg=document.querySelector('dialog');document.querySelectorAll('figure button').forEach(b=>b.onclick=()=>{dlg.firstChild.src=b.firstChild.src;dlg.firstChild.alt=b.firstChild.alt;dlg.showModal()});dlg.onclick=()=>dlg.close()</script></html>"""
(out/'Squad.html').write_text(page,encoding='utf8')
print('Squad.html',page.count('<figure>'),'images')
