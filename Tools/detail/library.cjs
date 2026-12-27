'use strict';

// South entrance of the Information Centre. The mobile mesh keeps the baked
// structure and walk surfaces. Small fittings are visual details in metres.
module.exports=function library({parts,group}){
  const podium=parts.find(part=>part.name==='Information Centre | podium');
  if(!podium)throw Error('Missing Information Centre podium');
  const pos=podium.geo.attributes.position,kind=podium.geo.attributes.kind;
  const near=(a,b)=>Math.abs(a-b)<.002;
  if(!near(pos.getZ(3672),660.315)||!near(pos.getY(3906),1.075)||!near(pos.getY(10236),8.1))
    throw Error('South entrance bake changed; check stairs and canopy anchors');

  const X=388,floor=1.075,pitch=24/14;
  const steel=0xa9b6b6,shade=0x35414a,seal=0x202f39,brass=0xc2a477;
  const pale=0xe0ded0,white=0xf7f3e4,light=0xffebbd;
  const g=group('Library south - entrance',175);
  const fine=group('Library south - fittings',68);
  const canopy=group('Library south - canopy',225);
  const skin=group('Library south - curtain wall',180);
  const steps=group('Library south - stairs',115);
  // Thin inlays have no hidden side faces. Outer profiles are solid geometry.
  function inset(x,y,z,w,d,col){
    fine.face([x-w/2,y,z-d/2],[x-w/2,y,z+d/2],[x+w/2,y,z+d/2],[x+w/2,y,z-d/2],col,'trim');
  }

  // Retain the 1.714 m grid of the original fourteen glass bays. Four central
  // pairs have a 1.04 m door leaf, a narrow fixed sidelight and clerestory.
  for(let bay=-4;bay<4;bay++){
    const mid=X+pitch*(bay+.5),s=bay%2===0?-1:1;
    const jamb=mid-s*pitch*.5,leaf=jamb+s*.603;
    g.box(mid,4.824,645.627,pitch-.158,1.91,.057,bay%3?0x37525d:0x405e68,'glass');
    g.box(mid,4.985,645.72,pitch-.125,.052,.063,shade,'metal');
    g.box(mid,2.5,645.633,pitch-.146,2.47,.066,seal,'metal');
    g.box(leaf,2.506,645.702,1.045,2.472,.105,0x809295,'metal');
    g.box(leaf,2.525,645.768,.957,2.315,.046,0x20343e,'trim');
    g.box(leaf,2.53,645.795,.926,2.278,.028,bay%3?0x355261:0x405967,'glass');
    g.box(jamb+s*1.382,2.502,645.705,.44,2.403,.035,0x2a454e,'darkGlass');
    g.box(jamb+s*1.148,2.49,645.771,.077,2.52,.121,steel,'metal');
    // Frosted warning bands stop at each gasket.
    for(const [y,h] of [[2.293,.028],[2.39,.089]]){
      g.box(leaf,y,645.818,.925,h,.009,0xabc9c9,'trim');
      g.box(jamb+s*1.382,y,645.733,.44,h,.009,0xabc9c9,'trim');
    }
    g.box(leaf,1.345,645.797,1.024,.139,.055,0x59696d,'metal');
    const x=jamb+s*.226;
    fine.rod([x,1.846,645.93],[x,2.889,645.93],.021,white,'metal',10);
    for(const y of [1.946,2.794]){
      fine.rod([x,y,645.799],[x,y,645.93],.018,steel,'metal',8);
      fine.rod([x,y,645.804],[x,y,645.839],.043,brass,'metal',10);
    }
    for(const y of [1.54,2.32,3.48])
      fine.box(jamb+s*1.103,y,645.848,.082,.136,.045,0x596b71,'metal');
    fine.box(leaf+s*.338,3.678,645.826,.352,.081,.066,steel,'metal');
    fine.beam([leaf+s*.27,3.682,645.861],[leaf+s*.127,3.777,645.943],.023,.027,shade,'metal');
    if(s>0){
      // A shallow entrance mat is flush with the existing walk surface.
      g.box(jamb,floor+.009,646.711,2.648,.015,1.481,0x657577,'metal');
      g.box(jamb,floor+.019,646.711,2.565,.012,1.405,0x363e42,'asphalt');
      for(let j=0;j<14;j++)
        inset(jamb,floor+.031,646.082+j*.097,2.54,.014,0x657275);
    }
  }
  for(let j=-4;j<=4;j++){
    const x=X+j*pitch;
    g.box(x,3.51,645.747,.119,4.821,.09,shade,'metal');
    g.box(x,3.51,645.805,.063,4.821,.039,steel,'metal');
  }
  for(const [y,h,d,col] of [[1.183,.144,.147,steel],[3.812,.146,.224,shade],[3.923,.051,.203,brass],[5.877,.15,.186,steel]])
    g.box(X,y,645.818,8*pitch+.36,h,d,col,'metal');

  // Fascia mounted below the canopy. The two narrow returns and hanger tubes
  // attach it to the door frame and soffit instead of floating over the glass.
  const width=8*pitch+.54;
  g.box(X,6.618,645.879,width,1.436,.361,0x283942,'metal');
  g.box(X,6.624,646.079,width-.09,1.312,.052,0x15303e,'trim');
  for(const y of [5.983,7.264])g.box(X,y,646.133,width-.036,.036,.051,brass,'metal');
  for(const s of [-1,1]){
    g.box(X+s*(width*.5-.044),6.624,646.117,.057,1.304,.072,brass,'metal');
    for(let j=0;j<5;j++)g.box(X+s*(5.368+j*.211),6.62,646.143,.043,.871,.062,0x5a6a6c,'metal');
    for(const d of [2.45,6.7])g.box(X+s*d,7.672,645.91,.126,.803,.15,shade,'metal');
  }
  g.label('图文信息中心',X,6.837,646.172,5.18,.724,white);
  g.label('INFORMATION CENTRE',X,6.239,646.172,4.52,.309,0xe5c492);

  // The circular lid of the original entrance is a 48-sided ring around
  // (388,637). Match its chords so that drip edges never cross the old fascia.
  function arc(i,r,y){
    const a=i*Math.PI/24;
    return [X+Math.sin(a)*r,y,637+Math.cos(a)*r];
  }
  for(let j=-7;j<7;j++){
    const beam=(r,y,w,h,c,m='metal')=>{
      const [x,,z]=arc(j,r,y),[u,,v]=arc(j+1,r,y);
      canopy.box((x+u)*.5,y,(z+v)*.5,Math.hypot(u-x,v-z)+.005,h,w,c,m,Math.atan2(z-v,u-x));
    };
    beam(19.033,9.032,.125,.124,steel);
    beam(19.039,8.176,.162,.212,shade);
    beam(19.066,8.284,.054,.057,brass);
    beam(19.046,8.823,.039,.043,0x99928a);
    canopy.beam(arc(j,19.027,8.282),arc(j,19.027,9.017),.034,.036,0x736e64,'trim');
    canopy.face(arc(j,8.7,8.076),arc(j+1,8.7,8.076),arc(j+1,18.998,8.076),arc(j,18.998,8.076),
                j%2?0xb6a998:0xbcb3a3,'stone');
    canopy.beam(arc(j,8.64,8.012),arc(j,18.95,8.012),.088,.129,0x807870,'metal');
    beam(17.942,8.013,.271,.072,shade);
    beam(17.934,7.952,.114,.053,light,'light');
    if(Math.abs(j+.5)<4){
      beam(14.108,8.024,.144,.079,0x8e887f);
      const [x,,z]=arc(j+.5,15.48,7.97);
      fine.rod([x,7.947,z],[x,8.1,z],.201,shade,'metal',12);
      fine.rod([x,7.926,z],[x,7.957,z],.153,light,'light',12);
    }
  }
  for(const side of [-1,1]){
    // Decagonal capitals and stainless kick plates match the original columns.
    const x=X+side*6.65;
    const collar=(low,high,r,c,k='metal')=>{
      for(let j=0;j<10;j++){
        const p=(n,y)=>[x+r*Math.sin(n*Math.PI/5),y,654+r*Math.cos(n*Math.PI/5)];
        canopy.face(p(j,low),p(j+1,low),p(j+1,high),p(j,high),c,k);
        if(r>.59){
          const q=n=>[x+.554*Math.sin(n*Math.PI/5),high,654+.554*Math.cos(n*Math.PI/5)];
          canopy.face(p(j,high),p(j+1,high),q(j+1),q(j),c,k);
        }
      }
    };
    collar(floor,1.23,.678,shade);
    collar(1.23,1.709,.611,steel);
    collar(1.71,1.756,.62,brass);
    collar(7.71,7.85,.638,shade);
    collar(7.86,8.097,.76,pale,'stone');
    for(let i=0;i<4;i++)collar(2.822+i*1.308,2.843+i*1.308,.578,0x958e83,'trim');
  }

  // Six real stone treads already define collision. Inlaid contrasting noses
  // and joints follow their taper. The central approaches stay unobstructed.
  for(let i=0;i<6;i++){
    const z=660.315-.62*i,y=.405+.136*i,w=41-.34*i;
    steps.box(X,y+.006,z-.077,w-.04,.01,.087,i===0||i===5?0x6c706c:0x929188,'stone');
    steps.box(X,y-.032,z+.005,w-.032,.023,.009,0xe4dfd3,'stone');
    for(let j=-9;j<=9;j++){
      const x=X+j*2.08;
      inset(x,y+.006,z-.369,.011,.487,0x77776f);
      fine.face([x-.006,y-.124,z+.008],[x+.006,y-.124,z+.008],
        [x+.006,y-.027,z+.008],[x-.006,y-.027,z+.008],0x8b897e,'trim');
    }
  }
  for(const s of [-1,1]){
    const x=X+19.41*s;
    const rail=(a,b,r,c)=>steps.rod(a,b,r,c,'metal',8);
    for(let i=0;i<6;i++){
      const z=660.062-.62*i,h=.405+.136*i;
      steps.box(x,h+.026,z,.179,.047,.177,shade,'metal');
      rail([x,h+.038,z],[x,h+.935,z],.027,steel);
    }
    for(const h of [.26,.57,.936]){
      const radius=h>.9?.041:.022;
      const a=[x,.405+h,660.062],b=[x,1.085+h,656.962];
      rail(a,b,radius,steel);
      rail(a,[x,a[1],660.468],radius,steel);
      rail(b,[x,b[1],656.41],radius,steel);
    }
    for(const [z,h] of [[660.468,.405],[656.41,1.085]])
      rail([x,h+.26,z],[x,h+.94,z],.026,steel);
  }

  // Follow the two asymmetric glazed wings. Locate each bay by its actual
  // lower edge so every pressure plate and open sash stays on the curved skin.
  const entryStart=11166,entryEnd=20862;
  for(let i=entryStart;i<entryEnd;i+=3){
    if(kind.getX(i)!==1||!near(pos.getY(i),.26)||!near(pos.getY(i+1),.26)||pos.getY(i+2)<18)continue;
    let x=pos.getX(i),z=pos.getZ(i),u=pos.getX(i+1),v=pos.getZ(i+1);
    if(Math.min(z,v)<642||Math.min(x,u)<337||Math.max(x,u)>439)continue;
    if(x>u){[x,u]=[u,x];[z,v]=[v,z]}
    const length=Math.hypot(u-x,v-z),yaw=Math.atan2(z-v,u-x);
    if(length<2.5||length>4)continue;
    const ux=(u-x)/length,uz=(v-z)/length;
    const axis=(d,y,p)=>[x+d*ux-p*uz,y,z+d*uz+p*ux];
    const box=(d,y,p,w,h,b,c,k='metal')=>skin.box(...axis(d,y,p),w,h,b,c,k,yaw);
    const mid=.5*length,high=pos.getY(i+2)-.215;
    const base=(x<395&&u>375)?7.32:.43;
    box(mid,(base+high)*.5,.094,.073,high-base,.127,shade);
    box(mid,(base+high)*.5,.168,.038,high-base,.031,steel);
    box(.018,(base+high)*.5,.102,.087,high-base,.126,0x415059);
    for(const y of [4.6,9,13.5,18]){
      if(y-.71<base)continue;
      skin.face(axis(0,y-.584,.067),axis(length,y-.584,.067),
                axis(length,y-.011,.067),axis(0,y-.011,.067),0x223948,'darkGlass');
      box(mid,y-.613,.089,length,.065,.111,0x9aadb0);
      box(mid,y+.141,.112,length,.159,.112,0x495961);
      skin.face(axis(0,y+.198,.202),axis(length,y+.198,.202),
                axis(length,y+.239,.202),axis(0,y+.239,.202),pale,'trim');
      // Alternating projecting top-hung ventilation sashes.
      if((Math.round(x*7)+Math.round(y*2))%5!==0)continue;
      const a=mid+.109,b=length-.154,top=y+1.206,low=y+.279;
      const A=axis(a,top,.128),B=axis(b,top,.128),C=axis(b,low,.405),D=axis(a,low,.405);
      skin.face(A,B,C,D,0x394f60,'glass');
      for(const [p,q] of [[A,B],[B,C],[C,D],[D,A]])skin.beam(p,q,.049,.051,0x94a4ab,'metal');
      for(const d of [a,b])skin.beam(axis(d,low+.08,.068),axis(d,low+.08,.387),.027,.026,shade,'metal');
    }
  }
};

