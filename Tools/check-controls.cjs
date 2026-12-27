// Check captured game states after Tests/portrait.py on WestTaihuQA.
const {loadImage,createCanvas}=require('@napi-rs/canvas');
const assert=require('node:assert/strict'), path=require('node:path');
const ctx=createCanvas(1560,720).getContext('2d');
const base=path.resolve(__dirname,'..',process.argv[2]||'Builds/QA');
async function read(name){
 const img=await loadImage(path.join(base,name+'.png'));
 assert(img.width===1560&&img.height===720,name);
 ctx.drawImage(img,0,0);
 const data=ctx.getImageData(0,0,1560,720).data;
 return (x,y)=>{
  const p=4*(x+1560*y);
  return [data[p],data[p+1],data[p+2]];
 };
}
function count(img,[x0,y0,x1,y1],test){
 let n=0;
 for(let y=y0;y<y1;y++)for(let x=x0;x<x1;x++)if(test(...img(x,y),x,y))n++;
 return n;
}
function change(a,b,bounds){
 const [x0,y0,x1,y1]=bounds;
 return count(a,bounds,(r,g,c,x,y)=>{
  const [R,G,C]=b(x,y);
  return Math.abs(r-R)+Math.abs(g-G)+Math.abs(c-C)>84;
 })/((x1-x0)*(y1-y0));
}
async function main(){
 const [campus,portrait,profile,muted,returned,book,roam]=await Promise.all(
  ['campus','portrait','profile','muted','returned','book','roam'].map(read));
 const icon=[1479,41,1519,82],head=[606,193,955,521],facade=[435,0,1200,234];
 const white=(r,g,b)=>Math.min(r,g,b)>206,amber=(r,g,b)=>r>220&&r-b>65&&g>150;
 for(const img of [campus,portrait,profile,returned,roam])
  assert(count(img,icon,white)>100&&count(img,icon,amber)<10,'Speaker should be on');
 assert(count(muted,icon,amber)>65&&count(muted,icon,white)<10,'Muted icon');
 const orbit=change(portrait,profile,head);
 assert(orbit>.13,'Portrait should have rotated');
 for(const img of [portrait,profile,muted]){
  assert(count(img,head,(r,g,b)=>r>115&&r-g>23&&r>b+25)>16300,'Skin');
  assert(count(img,head,(r,g,b)=>Math.max(r,g,b)<83)>16500,'Hair');
  assert(change(campus,img,facade)>.45,'Background should have changed');
 }
 assert(count(book,[1185,560,1350,600],(r,g,b)=>b>218&&g>179&&r<166)>3000,'Open handbook');
 for(const img of [returned,roam]){
  assert(change(campus,img,facade)<.035,'Camera should have returned');
  assert(change(campus,img,[179,32,369,228])<.025,'Map should have returned');
  assert(change(campus,img,[1250,490,1510,681])<.025,'Action buttons should have returned');
 }
 console.log('Portrait, orbit, mute, restore audio icon, camera, map, handbook and movement controls OK. Head region change:',orbit.toFixed(3));
}
main().catch(err=>{console.error(err);process.exitCode=1});
