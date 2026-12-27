'use strict';

// South and east forecourts share the 4.26 x 0.80 m seat modules. Existing
// concrete plinths, collision proxies and the 319 mm lawns stay in place.
module.exports=function plaza({group}){
  let seed=384698;
  const rand=()=>((seed=(Math.imul(seed,1664525)+1013904223)>>>0)/4294967296);
  const {sin,cos,PI}=Math;
  const timber=[0x976241,0xae7951,0xa8734c,0xb78158,0x955f42,0xa96f48];
  for(const east of [false,true]){
    const area='Library '+(east?'east':'south');
    const seats=group(area+' - seats',95);
    const hardware=group(area+' - seat fasteners',28);
    const grass=group(area+' - turf',39);
    const flowers=group(area+' - clover',30);
    const [cx,cz,hx,hz]=east?[467,610,11.445,3.955]:[388,689,5.735,11.445];

    function bench(x,z){
      const pt=(u,y,v)=>east?[x+v,y,z-u]:[x+u,y,z+v];
      const board=(u,y,v,w,h,d,c,material='wood')=>
        seats.box(...pt(u,y,v),w,h,d,c,material,east?PI/2:0);
      // The inset support shadow and steel channels sit proud of the stone.
      board(0,.37,0,.714,.111,4.114,0x595b56,'stone');
      board(0,.905,0,.723,.058,4.125,0x4d4540,'metal');
      board(0,1.052,0,.805,.01,4.266,0x382c28,'trim');
      for(const s of [-1,1]){
        board(s*.403,.994,0,.014,.123,4.26,0x85553a);
        board(0,.994,s*2.139,.82,.124,.018,0x584943,'metal');
        for(const v of [-1.928,1.928]){
          board(s*.356,.625,v,.018,.514,.093,0x73685d,'metal');
          board(s*.364,.839,v,.015,.043,.045,0xa9a59b,'metal');
        }
      }
      for(let j=0;j<6;j++){
        const u=(j-2.5)*.1335,col=timber[Math.floor(rand()*timber.length)];
        board(u,1.066,0,.123,.025,4.251,col);
        // Rounded-over edges and lighter cut ends make the joints legible.
        for(const s of [-1,1]){
          const end=(a,y)=>pt(u+s*a,y,0);
          const A=end(.0615,1.0785),B=end(.055,1.085);
          const along=(p,v)=>east?[p[0]+v,p[1],p[2]]:[p[0],p[1],p[2]+v];
          seats.face(along(A,-s*2.125),along(B,-s*2.125),along(B,s*2.125),along(A,s*2.125),0xc18b60,'wood');
        }
        seats.face(pt(u-.055,1.085,-2.125),pt(u-.055,1.085,2.125),
                   pt(u+.055,1.085,2.125),pt(u+.055,1.085,-2.125),col,'wood');
        for(const v of [-1.928,-.649,.649,1.928]){
          // A countersunk six-sided head uses two quads at close range.
          const p=k=>pt(u+.013*cos(k*PI/3),1.087,v-.013*sin(k*PI/3));
          hardware.face(p(0),p(1),p(2),p(3),0x4d4d48,'metal');
          hardware.face(p(0),p(3),p(4),p(5),0x797466,'metal');
        }
      }
    }
    for(const side of [-1,1])for(let i=0;i<4;i++){
      if(east)bench(440+9*i,610+7.7*side);
      else bench(388+10.2*side,662+9*i);
    }

    // Flush granite garden edging. The small offset avoids coplanar strips
    // over the raised grass mesh without creating a curb on a walking route.
    for(const side of [-1,1]){
      for(const alongX of [true,false]){
        const half=alongX?hx:hz+.114,n=Math.round(2*half/1.35);
        const size=2*half/n;
        for(let i=0;i<n;i++){
          const u=-half+(i+.5)*size,t=side*((alongX?hz:hx)+.057);
          seats.box(cx+(alongX?u:t),.321,cz+(alongX?t:u),
            alongX?size-.009:.114,.031,alongX?.114:size-.009,
            [0xaaa799,0xbdb8a9,0xa29f90][Math.floor(rand()*3)],'stone');
        }
      }
    }
    const greens=[0x5f813f,0x79984c,0x5f8435,0x466727,0x7b9749,0x688b38,0x889d48];
    const y=.319;
    // Scatter short, bent blades with a coherent local tint. Small tufts at
    // the perimeter are a little higher than the closely cut central strip.
    const count=Math.round(hx*hz*4*7.6);
    for(let i=0;i<count;i++){
      const a=(2*rand()-1)*(hx-.115),b=(2*rand()-1)*(hz-.115);
      const x=cx+a,z=cz+b;
      const wave=sin(a*1.48+.58*sin(b*1.54))+cos(b*1.16+sin(a*2.25));
      const fringe=Math.min(hx-Math.abs(a),hz-Math.abs(b))<.46;
      const size=(.041+.054*rand()+.01*wave)*(fringe?1.3:1);
      const base=Math.floor((wave+2)*.91);
      const theta=rand()*PI*2;
      for(let j=0;j<4;j++){
        const r=theta+j*1.67,u=sin(r),v=cos(r),w=.009+rand()*.012;
        const h=size*(.54+.48*rand()),x0=x+u*.018,z0=z+v*.018;
        const tip=[x0+h*(.173+u*.40),y+h,z0+h*(v*.43-.09)];
        const tint=greens[base+Math.floor(rand()*3)];
        grass.face([x0+v*w,y-.002,z0-u*w],[x0-v*w,y-.002,z0+u*w],tip,tip,tint,'grass');
      }
    }

    // A few clover blossoms in irregular, low clusters along the lawn edges.
    for(let i=0;i<22;i++){
      const dx=hx>hz?rand()*(hx-.36):hx-.33-rand()*.44;
      const dz=hx>hz?hz-.33-rand()*.44:rand()*(hz-.36);
      const x0=cx+dx*(rand()<.5?-1:1),z0=cz+dz*(rand()<.5?-1:1);
      for(let j=0;j<3;j++){
        const x=x0+.37*(rand()-.5),z=z0+.37*(rand()-.5),top=y+.097+.063*rand();
        const c=rand()<.17?0xd9b352:0xeee3c5;
        flowers.face([x-.013,y-.003,z],[x-.004,y-.003,z],[x+.003,top,z],[x-.004,top,z],0x698532,'grass');
        for(let k=0;k<5;k++){
          const a=k*2*PI/5+i;
          const petal=(r,u,h)=>[x+sin(a)*r+cos(a)*u,top+h,z+cos(a)*r-sin(a)*u];
          flowers.face(petal(.004,0,0),petal(.019,-.012,.003),petal(.031,0,.009),petal(.019,.012,.003),c,'leaf');
        }
        flowers.face([x-.009,top+.005,z],[x,top+.005,z+.009],[x+.009,top+.005,z],[x,top+.005,z-.009],0xd4a737,'leaf');
      }
    }
  }
};

