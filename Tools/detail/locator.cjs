// Bake a north-up campus survey from the exported triangle stream. Height
// testing keeps bridges above water and the roofs above their courtyards.
const {createCanvas}=require('@napi-rs/canvas');
const zlib=require('node:zlib'),fs=require('node:fs'),path=require('node:path');
function bake(data){
  const {mapX,mapZ,mapSpan}=require('../../Assets/Campus/places.json');
  const N=2048,scale=N/mapSpan;
  const col=x=>(x-mapX)*scale,row=z=>(z-mapZ)*scale;
  const height=new Float32Array(N*N).fill(-20),kind=new Uint8Array(N*N);
  let j=12;
  const count=data.readInt32LE(8);
  function plot(v0,v1,v2,roof){
    const mat=data.readFloatLE(v0+32),tag=data[v0+39];
    const ax=col(data.readFloatLE(v0)),ay=row(-data.readFloatLE(v0+8)),az=data.readFloatLE(v0+4),
          bx=col(data.readFloatLE(v1)),by=row(-data.readFloatLE(v1+8)),bz=data.readFloatLE(v1+4),
          cx=col(data.readFloatLE(v2)),cy=row(-data.readFloatLE(v2+8)),cz=data.readFloatLE(v2+4);
    const top=Math.max(az,bz,cz);
    const id=top>2.6?5:roof?0:mat===4?2:mat===3?1:mat===2?3:mat===6?6:mat===9?0:4;
    if(!id)return;
    const D=(bx-ax)*(cy-ay)-(by-ay)*(cx-ax);
    if(Math.abs(D)<.06)return;
    const l=Math.max(0,Math.floor(Math.min(ax,bx,cx))),r=Math.min(N-1,Math.ceil(Math.max(ax,bx,cx)));
    const t=Math.max(0,Math.floor(Math.min(ay,by,cy))),b=Math.min(N-1,Math.ceil(Math.max(ay,by,cy)));
    for(let y=t;y<=b;y++)for(let x=l;x<=r;x++){
      const u=((x+.5-ax)*(cy-ay)-(y+.5-ay)*(cx-ax))/D;
      const v=((y+.5-ay)*(bx-ax)-(x+.5-ax)*(by-ay))/D;
      if(u<0||v<0||u+v>1)continue;
      const idx=y*N+x,h=az+(bz-az)*u+(cz-az)*v;
      if(h>=height[idx]){height[idx]=h;kind[idx]=id;}
    }
  }
  for(let s=0;s<count;s++){
    const n=data.readInt32LE(j),name=data.toString('utf8',j+4,j+4+n);
    j+=n+8;
    const vertices=data.readInt32LE(j),indices=data.readInt32LE(j+4);
    j+=8;
    const ix=j+40*vertices,ptr=i=>j+40*data.readInt32LE(ix+4*i);
    if((s<39&&s!==35&&s!==36)||s===39||s===40)
      for(let i=0;i<indices;i+=3)plot(ptr(i),ptr(i+1),ptr(i+2),s>=39);
    j=ix+indices*4;
  }
  const canvas=createCanvas(N,N),ctx=canvas.getContext('2d'),img=ctx.createImageData(N,N);
  const pal=[[48,86,91],[69,122,105],[47,112,151],[150,165,181],[184,191,185],[64,86,121],[130,110,111]];
  for(let i=0;i<kind.length;i++){
    const k=kind[i],p=pal[k];
    const lit=k===5?(height[i]-height[i-N-1]>3?2.2:1+Math.min(.25,height[i]*.008)):
      (height[i-5*N-4]-height[i]>3?.68:1);
    for(let c=0;c<3;c++)img.data[i*4+c]=p[c]*lit;
    img.data[i*4+3]=255;
  }
  ctx.putImageData(img,0,0);
  const walk=fs.readFileSync(path.join(__dirname,'../../Assets/Campus/terrain.bytes'));
  let start=13+walk.readInt32LE(9)*16;
  const trees=walk.readInt32LE(start);
  for(let i=0;i<trees;i++){
    const p=start+4+i*16,x=col(walk.readFloatLE(p)),y=row(walk.readFloatLE(p+4));
    const r=Math.max(1.4,Math.min(6,walk.readFloatLE(p+12)*.52))*scale*.5;
    ctx.fillStyle=i%3===1?'#74a879bd':'#478463bf';
    ctx.beginPath();ctx.arc(x,y,r,0,Math.PI*2);ctx.fill();
  }
  return canvas;
}
module.exports=bake;
if(require.main===module){
  const base=path.join(__dirname,'../..');
  const canvas=bake(zlib.gunzipSync(fs.readFileSync(path.join(base,'Sources/campus.bin.gz'))));
  fs.writeFileSync(path.join(base,'Assets/Campus/Locator.png'),canvas.toBuffer('image/png'));
}
