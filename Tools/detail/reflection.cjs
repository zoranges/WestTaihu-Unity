// Bake the real skyline south of the Information Centre. Three rectilinear faces
// cover the two wings and the entrance without a real-time second camera.
const {createCanvas}=require('@napi-rs/canvas');
module.exports=function reflection(scene,trees){
  const side=640,h=320,width=side*3;
  const canvas=createCanvas(width,h),ctx=canvas.getContext('2d'),out=ctx.createImageData(width,h);
  const colors=out.data,depth=new Float32Array(width*h);
  const foliage=trees.getContext('2d').getImageData(0,0,trees.width,trees.height).data;
  let off=0;
  function int(){const num=scene.readInt32LE(off);off+=4;return num}
  function decode(pos,index){
    const p=pos+40*index;
    return [scene.readFloatLE(p)-388,scene.readFloatLE(p+4)-3.6,-scene.readFloatLE(p+8)-657,
      scene.readFloatLE(p+24),scene.readFloatLE(p+28),p];
  }
  function project([x,y,z,s,t],face){
    const forward=face===1?z:face===0?-x:x;
    const lateral=face===1?x:face===0?z:-z;
    if(forward<1.5)return;
    return [side*.5*(1+lateral/forward),h*.5-side*.5*y/forward,1/forward,s,t];
  }
  function render(a,b,c,face,leaf,gain,r,g,blue){
    const u=project(a,face),v=project(b,face),w=project(c,face);
    if(!u||!v||!w)return;
    const x0=Math.max(0,Math.floor(Math.min(u[0],v[0],w[0]))),x1=Math.min(side-1,Math.ceil(Math.max(u[0],v[0],w[0])));
    const y0=Math.max(0,Math.floor(Math.min(u[1],v[1],w[1]))),y1=Math.min(h-1,Math.ceil(Math.max(u[1],v[1],w[1])));
    if(x0>x1||y0>y1)return;
    const ax=v[0]-u[0],ay=v[1]-u[1],bx=w[0]-u[0],by=w[1]-u[1],det=ax*by-ay*bx;
    if(Math.abs(det)<.001)return;
    for(let y=y0;y<=y1;y++)for(let x=x0;x<=x1;x++){
      const dx=x+.5-u[0],dy=y+.5-u[1];
      const j=(dx*by-dy*bx)/det,k=(dy*ax-dx*ay)/det,i=1-j-k;
      if(i<0||j<0||k<0)continue;
      const d=i*u[2]+j*v[2]+k*w[2],id=x+face*side+y*width;
      if(d<=depth[id])continue;
      let red=r,green=g,b=blue;
      if(leaf){
        const uv=n=>(i*u[2]*u[n]+j*v[2]*v[n]+k*w[2]*w[n])/d;
        const t=4*(Math.floor(uv(3)*trees.width)+trees.width*Math.floor((1-uv(4))*trees.height));
        if(foliage[t+3]<100)continue;
        red*=foliage[t]/255;green*=foliage[t+1]/255;b*=foliage[t+2]/255;
      }
      depth[id]=d;
      const fog=Math.min(.78,1/d*.00084);
      colors[4*id]=red*gain*(1-fog)+fog*183;
      colors[4*id+1]=green*gain*(1-fog)+fog*211;
      colors[4*id+2]=b*gain*(1-fog)+fog*228;
      colors[4*id+3]=255;
    }
  }
  while(off<scene.length){
    const length=int(),name=scene.toString('utf8',off,off+length);off+=length;
    const bone=int(),n=int(),len=int(),pos=off;
    off+=n*40;
    const base=off;off+=len*4;
    if(bone>=0||name.startsWith('Visitor ')||name==='Scale figures'||name.startsWith('Boya')||
       name.startsWith('Library south -')||name.startsWith('Information Centre | podium'))continue;
    for(let j=0;j<len;j+=3){
      const a=decode(pos,scene.readInt32LE(base+j*4));
      if(a[2]<-5||a[2]>455||Math.abs(a[0])>390)continue;
      const p=a[5],tag=scene[p+39],kind=scene.readFloatLE(p+32);
      if(tag===22||tag===25)continue;
      const b=decode(pos,scene.readInt32LE(base+j*4+4)),c=decode(pos,scene.readInt32LE(base+j*4+8));
      const gain=tag===23?.90:kind===1?.76:.81+.19*Math.abs(scene.readFloatLE(p+16));
      for(let face=0;face<3;face++)
        render(a,b,c,face,tag===23,gain,scene[p+36],scene[p+37],scene[p+38]);
    }
  }
  ctx.putImageData(out,0,0);return canvas;
};
