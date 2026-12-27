"""Exercise the standalone concept in an isolated Edge session on Windows.
Run from the project root with Python Playwright installed. The fast-forward
checks target logic and transitions. They do not measure human difficulty.
"""
from pathlib import Path
from playwright.sync_api import sync_playwright
Path('Logs').mkdir(exist_ok=True)
file=Path('Design/BeforeBell.html').resolve().as_uri()
with sync_playwright() as p:
 browser=p.chromium.launch(channel="msedge",headless=True)
 page=browser.new_page(viewport={'width':1260,'height':839})
 errors=[]
 page.on('pageerror',lambda e:errors.append(str(e)))
 page.set_default_timeout(5000)
 page.goto(file)
 print('opened',page.title(),errors)
 page.screenshot(path="Logs/demo-home.png")
 for width,height in [(390,844),(844,390),(1280,800)]:
  page.set_viewport_size({'width':width,'height':height})
  page.reload()
  assert page.locator('.card').count()==3,errors
  page.screenshot(path='Logs/demo-'+str(width)+'.png')
  assert page.evaluate('document.documentElement.scrollWidth<=innerWidth')
  page.locator('.card').first.click()
  page.locator('.card').first.click()
  page.locator('#go').click()
  page.wait_for_timeout(300)
  assert page.locator('.bot').count()==4,errors
  page.screenshot(path='Logs/demo-live-'+str(width)+'.png')
  print(width,page.evaluate('document.documentElement.scrollHeight'),page.evaluate('document.documentElement.scrollWidth'))
  page.locator('#quit').click()
 assert not errors,errors
 print('combos',page.evaluate('''() => {
  let output=[];
  for(let i=0;i<3;i++)for(let j=0;j<3;j++){
   pick(0);
   document.querySelectorAll(".card")[i].click();document.querySelectorAll(".card")[j].click();
   $("go").click();
   for(let k=0;k<245&&phase==="battle";k++){
    if(reload>0&&a===2){reload=.5;skill()}
    if(a===1&&jump<=0)skill();
    if(delay<=0&&ammo>0)shoot(a===0?mark:bots.find(t=>t.hp).i);
    if(phase==="battle"){cancelAnimationFrame(loop);tick(prev+100)}
   }
   output.push([idx,phase,kills,procs,shots]);
   if(phase!=="done"||kills!==7||!procs)throw Error("Combo "+idx+" "+phase+" "+kills);
  }
  return output
 }'''))
 page.screenshot(path='Logs/demo-done.png')
 page.reload()
 assert '9 / 9' in page.locator('#count').inner_text()
 page.locator('.card').last.click();page.locator('.card').last.click();page.locator('#go').click()
 page.evaluate('remaining=.01')
 page.wait_for_selector('#again')
 assert '还差 7 架' in page.locator('h1').inner_text()
 page.locator('#again').click()
 page.locator('.bot').first.dispatch_event("click")
 assert page.evaluate('ammo')==3
 assert not errors,errors
 print('PASS')
 browser.close()
