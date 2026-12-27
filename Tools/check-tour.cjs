// Use the 0.3 centre destination title as the reference. It uses the same
// 21-unit typeface as 0.4. The former top-left label now belongs to the map.
const {loadImage,createCanvas}=require('@napi-rs/canvas');
const {stops}=require('../Assets/Campus/places.json');
const assert=require('node:assert/strict'),path=require('node:path');
const width=1560,height=720;
const cols=153,rows=32;
const ctx=createCanvas(width,height).getContext('2d');
async function inspect(filename,checkPlayer=false){
  const img=await loadImage(filename);
  assert(img.width===width&&img.height===height,filename);
  ctx.drawImage(img,0,0);
  const raw=ctx.getImageData(0,0,width,height).data;
  // Back-facing player at the default camera distance.
  if(checkPlayer){
   let pack=0,left=0,right=0,navy=0,shoe=0;
   for(let y=332;y<583;y++)for(let x=726;x<835;x++){
     const j=4*(y*1560+x),r=raw[j],g=raw[j+1],b=raw[j+2];
     if(y>345&&y<415&&x>=750&&x<810&&r>100&&r>g*1.45&&g>b*1.2)pack++;
     // Warm sun and blue skylight can invert R and B on the same fabric.
     // Require both sleeves separately, excluding the pavement between them.
     if(y>=348&&y<431&&r>128&&r-b>=-15&&r-b<64&&Math.abs(g-(r+b)*.5)<13){
       if(x>=733&&x<749)left++;
       if(x>=813&&x<829)right++;
     }
     if(y>430&&y<549&&Math.abs(x-780)<27&&b>r*1.15&&r<95&&g<103&&b<137)navy++;
     if(y>549&&Math.abs(x-780)<32&&r>120&&Math.abs(r-g)<26&&Math.abs(r-b)<32)shoe++;
   }
   assert(pack>=1800&&left>=800&&right>=800&&navy>=3200&&shoe>=220,
     filename+' missing clothing region '+JSON.stringify({pack,left,right,navy,shoe}));
  }
  let pink=0;
  for(let i=0;i<raw.length;i+=4)if(raw[i]>225&&raw[i+1]<32&&raw[i+2]>225)pink++;
  assert(pink<400,filename+' possible shader fallback');
  // On WestTaihuQA the safe-area centre is x=852. The new title starts
  // 14 logical pixels farther right and one higher. Crop out the metres.
  const ox=checkPlayer?761:746,oy=checkPlayer?46:47;
  const mask=new Uint8Array(cols*rows),ink=[];
  for(let y=0;y<rows;y++)for(let x=0;x<cols;x++){
    const i=4*((y+oy)*width+x+ox);
    if(raw[i]>195&&raw[i+1]>195&&raw[i+2]>165){
      mask[y*cols+x]=1;
      ink.push(y*cols+x);
    }
  }
  assert(ink.length>250&&ink.length<1550,filename+' missing or obscured title');
  // Compare the surroundings before and after the walking-navigation tap.
  // Sample outside the avatar, map, toolbar, joystick and action buttons.
  const scene=[];
  for(let y=160;y<=490;y+=10)for(let x=410;x<=1150;x+=10){
    if(x>=690&&x<=870)continue;
    const i=4*(y*width+x);
    scene.push(raw[i],raw[i+1],raw[i+2]);
  }
  return {mask,ink,scene};
}
function score(a,b){
  // Compare only glyph pixels. A two-pixel search handles UI rounding,
  // while keeping different room numbers and near-identical names distinct.
  let best=0;
  for(let dy=-2;dy<=2;dy++)for(let dx=-2;dx<=2;dx++){
    let overlap=0;
    const shift=dy*cols+dx;
    for(const i of a.ink)if(b.mask[i+shift])overlap++;
    best=Math.max(best,overlap);
  }
  return 1-2*best/(a.ink.length+b.ink.length);
}
async function main(){
  const base=path.resolve(__dirname,'../Builds');
  const name=i=>'spot-'+String(i+1).padStart(2,'0')+'.png';
  assert.equal(stops.length,27);
  const reference=[];
  for(const i of stops.keys())reference.push(await inspect(path.join(base,'v0.3.0','QA',name(i))));
  const seen=new Set();
  function identify(current,i,label){
    const scores=reference.map(mask=>score(current,mask)),match=scores.indexOf(Math.min(...scores));
    console.log(label,stops[i].name,'title distance',scores[i].toFixed(4));
    assert(match===i&&scores[i]<.18,
      label+' expected '+stops[i].name+', closest '+stops[match].name+' at '+scores[match].toFixed(4));
    return match;
  }
  let last;
  for(const i of stops.keys()){
    last=await inspect(path.join(base,'QA',name(i)),true);
    seen.add(identify(last,i,name(i)));
  }
  assert.equal(seen.size,stops.length,'Repeated destination');
  const nav=await inspect(path.join(base,'QA','navigation.png'),true);
  identify(nav,stops.findIndex(s=>s.id==='bridge'),'navigation.png');
  const changed=nav.scene.filter((v,i)=>Math.abs(v-last.scene[i])>32).length/nav.scene.length;
  assert(changed<.25,'Navigation changed the scene: '+changed.toFixed(3));
  console.log('All 27 titles matched. Walking navigation kept the same scene. All clothing checks passed.');
}
main().catch(e=>{console.error(e);process.exitCode=1});
