// Seamless linear data, packed for a single mip-filtered texture read.
// R: fine aggregate, G: coarse aggregate, B: fractal coverage.
const {createCanvas}=require('@napi-rs/canvas');
module.exports=function grain(){
  const size=512,c=createCanvas(size,size),ctx=c.getContext('2d');
  const pixels=ctx.createImageData(size,size),data=pixels.data;
  let state=427701;
  function rand(){return (state=(Math.imul(1664525,state)+1013904223)>>>0)/4294967296}
  function field(n){
    const grid=Float32Array.from({length:n*n},rand),mask=n-1;
    const at=(x,y)=>grid[(y&mask)*n+(x&mask)];
    const ease=t=>t*t*(3-2*t);
    return (x,y)=>{
      const u=x*n/size,v=y*n/size,i=Math.floor(u),j=Math.floor(v);
      const s=ease(u-i),t=ease(v-j);
      return (1-t)*((1-s)*at(i,j)+s*at(i+1,j))+t*((1-s)*at(i,j+1)+s*at(i+1,j+1));
    };
  }
  const [a,b,d,e,f,g]=[8,16,32,64,128,256].map(field);
  for(let y=0;y<size;y++)for(let x=0;x<size;x++){
    const i=4*(x+y*size);
    data[i]=255*rand();
    data[i+1]=255*(g(x,y)*.64+f(x,y)*.36);
    data[i+2]=255*(.39*a(x,y)+.25*b(x,y)+.18*d(x,y)+.11*e(x,y)+.07*f(x,y));
    data[i+3]=255;
  }
  ctx.putImageData(pixels,0,0);return c;
};
