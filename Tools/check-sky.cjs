// A longitude discontinuity in atan2 used to cause the sampler to pick
// the coarsest mip along a thin dashed line high over the gate.
const {loadImage,createCanvas}=require('@napi-rs/canvas');
const path=require('node:path'),assert=require('node:assert/strict');
const base=path.resolve(__dirname,'..',process.argv[2]||'Builds/QA');
async function check(name){
 const image=await loadImage(path.join(base,name+'.png'));
 const ctx=createCanvas(1560,720).getContext('2d');
 assert(image.width===1560&&image.height===720);
 ctx.drawImage(image,0,0);
 const data=ctx.getImageData(0,0,1560,720).data;
 let bad=0,cloud=0;
 for(let y=109;y<249;y++){
  let hit=false;
  for(let x=873;x<1082;x++){
   const p=4*(y*1560+x);
   const g=data[p+1];
   if(g>148&&data[p+2]>156)cloud++;
   if(Math.min(data[p+1-12],data[p+1+12])-g>28)hit=true;
  }
  if(hit)bad++;
 }
 console.log(name,'sky pixels',cloud,'of 29260, rows with thin vertical band:',bad,'of 140');
 assert(cloud>26900,'West-facing sky not found');
 return bad;
}
(async()=>{
 const rows=[await check('sunlight'),await check('light2')];
 assert(Math.max(...rows)<8,'Unexpected sky texture seam');
})().catch(e=>{console.error(e);process.exitCode=1});
