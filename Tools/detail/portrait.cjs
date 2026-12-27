'use strict';

// Local centimetres, facing -Z. The eye child collapses vertically to y=10.79
// during a blink; all exposed layers of the eye must share its local origin.
module.exports=function portrait({THREE,g,part,compact=false}){
  const eye=part==='Eyes',pivot=10.79;
  const V=THREE.Vector3,C=THREE.Color;
  const {PI,sqrt,exp,sin,cos,abs,max,min,pow,sign}=Math,tau=2*PI;
  const mix=(x,y,t)=>x+(y-x)*t,unit=x=>min(1,max(0,x));
  const ease=x=>unit(x)**2*(3-2*unit(x)),bell=x=>exp(-x*x);
  const skin=35,hair=36,white=40,iris=41,spark=42,lip=43,brow=44;
  const pos=[],ix=[],paint=[],finish=[],uv=[],seams=[];
  const tint=(a,b,k)=>new C(a).lerp(new C(b),unit(k));
  function vertex(x,y,z,tone,mat,shade=1,u=0,v=0){
    const c=tone.isColor?tone:new C(tone);
    pos.push(x,eye?y-pivot:y,z);
    paint.push(c.r*shade,c.g*shade,c.b*shade,.1);
    finish.push(mat);
    uv.push(u,v);
  }
  // Surface parameter u spans left to right, v runs bottom to top.
  function grid(cols,rows,mat,sample,wrap=false){
    // Open patches (eyes, lips, eyebrows and nostrils) share identical
    // landmarks at either distance. Retain centre samples on narrow details.
    if(compact&&!wrap){
      cols=max(6,2*Math.round(cols/4));
      rows=max(2,Math.round(rows/2));
    }
    // Duplicate the UV seam on swept strands, then weld its shading normals.
    const split=wrap&&mat===hair;
    const base=finish.length,stride=wrap&&!split?cols:cols+1;
    for(let j=0;j<=rows;j++)for(let i=0;i<stride;i++){
      const col=split&&i===cols?0:i;
      const [x,y,z,tone,k,across=i/cols]=sample(col/cols,j/rows,col,j);
      if(split&&i===cols)seams.push([finish.length-cols,finish.length]);
      vertex(x,y,z,tone,mat,k,mat===hair?across:0,mat===hair?j/rows:0);
      if(j&&i<cols){
        const a=base+(j-1)*stride+i,b=base+(j-1)*stride+(i+1)%stride;
        ix.push(a,a+stride,b,b,a+stride,b+stride);
      }
    }
  }
  // Horizontal skull sections: elevation, radius, front, rear, nasal
  // projection and nasal width. Cubic interpolation keeps the profile
  // continuous under the eyes, across the lips and below the chin.
  const sections=[
    [-.35,.021,7.44,-7.4,0,1],[-.19,1.62,8.73,-5.41,0,1],
    [.25,2.58,9.34,-2.6,0,1],[1.14,3.96,9.63,1,0,1],
    [2.35,5.07,9.51,3.78,0,1],[3.32,5.66,9.46,5.13,0,1],
    [4.52,6.14,9.75,6.28,0,1],[5.15,6.37,9.81,7.15,0,1],
    [6.36,6.8,9.79,8.1,.04,.66],[6.77,6.94,9.77,8.34,.39,.72],
    [7.12,7.06,9.75,8.61,1.57,.94],[7.6,7.22,9.72,8.94,2.13,1.12],
    [8.02,7.35,9.69,9.15,2.17,1.04],[8.69,7.55,9.64,9.46,1.96,.88],
    [10.4,7.85,9.54,9.94,1.3,.86],[11.36,7.87,9.49,10.15,.95,.91],
    [12.48,7.79,9.62,10.36,.49,1.14],[13.3,7.74,9.75,10.57,.18,1.52],
    [15.78,7.84,9.91,10.77,0,1],[18.28,7.8,9.38,10.38,0,1],
    [20.65,7.24,8.3,9.32,0,1],[22.84,5.21,6.02,6.79,0,1],
    [24.44,2.9,3.25,3.91,0,1],[24.98,.01,.01,.01,0,1]
  ];
  function section(y){
    let j=1;while(j<sections.length-1&&sections[j][0]<y)j++;
    const p=sections[max(0,j-2)],a=sections[j-1],b=sections[j],c=sections[min(j+1,sections.length-1)];
    const h=b[0]-a[0],t=unit((y-a[0])/h);
    return a.map((q,k)=>mix(q,b[k],ease(t))+h*t*(1-t)*((1-t)*(b[k]-p[k])/(b[0]-p[0])-t*(c[k]-q)/(c[0]-a[0])));
  }
  function surface(x,y,row=section(y),cosine=sqrt(max(0,1-(x/row[1])**2))){
    const [,,front,rear,nose,breadth]=row,r=abs(x);
    const f=mix(front,9.71,ease((r-2)/3)*ease((y-2.7)/2)*(1-ease((y-11)/3)));
    const z=(rear-f)*.5-(rear+f)*.5*sign(cosine)*pow(abs(cosine),.79);
    if(cosine<=0)return z;
    return z-nose*bell(x/breadth)
      +.38*bell((r-3.32)/2.22)*bell((y-11.62)/1.17)
      -.28*bell((r-3.5)/2.6)*bell((y-12.98)/.76)
      -.33*bell((r-4.25)/2.3)*bell((y-9.4)/1.61)
      -.68*bell((r-1.07)/.57)*bell((y-7.42)/.52)
      +.14*bell((r-.89)/.39)*bell((y-7.09)/.19)
      -.11*bell((r-.39)/.28)*bell((y-5.98)/.59)
      -.19*bell(x/2.75)*bell((y-4.76)/.78);
  }
  let skullCount=0;
  const skullStride=compact?64:112;
  if(!eye){
    const heights=[];
    for(let k=0;k<sections.length-1;k++){
      const y=sections[k][0],h=sections[k+1][0]-y;
      const spacing=y>14?.9:y>=6&&y<9?.14:.29;
      const n=Math.ceil(h/(compact?spacing*2.25:spacing));
      for(let i=0;i<n;i++)heights.push(y+i*h/n);
    }
    heights.push(24.98);
    const contours=heights.map(section);
    grid(skullStride,heights.length-1,skin,(u,v,i,j)=>{
      const t=2*u-1,a=PI*t*(.32+.68*t*t),row=contours[j];
      const y=heights[j],x=sin(a)*row[1],r=abs(x),c=cos(a);
      const spot=(cx,cy,w,h)=>bell((r-cx)/w)*bell((y-cy)/h)*ease(c*2);
      const cheeks=spot(4.61,9.15,2.35,1.73),socket=spot(3.32,11.75,2.41,1.13);
      const wing=spot(1.17,7.15,.68,.47);
      const tone=tint(0xf7ceba,0xd57770,.26*cheeks+.23*wing+.2*spot(0,7.8,1.43,.78)+.12*spot(0,4.72,2.55,1.14));
      // The fringe shades the outer eye sockets, leaving a lit channel
      // under the off-centre part. Keep this separate from sun direction.
      const partLight=bell((x+2.03)/1.58);
      const fringe=ease((y-9.32-3.42*partLight-.53*cos(1.51*x))/4.62)*ease(c*2.3);
      const lid=spot(3.54,11.99,1.89,.41)+.51*spot(3.67,10.66,1.75,.37);
      tone.lerp(new C(0x81413f),unit(.51*socket+.24*lid+.17*spot(3.8,10.56,2.06,.51)+.12*spot(1.56,7.14,.47,.34)));
      tone.lerp(new C(0x75473d),.32*fringe+.19*spot(3.38,12.75,1.96,.62));
      const ao=1-.29*spot(0,3.57,1.82,.37)-.12*spot(2.61,4.63,.38,.38)
        -.18*spot(0,6.81,1.52,.42)-.23*fringe-.34*ease((y-13.54)/3.5)-.13*socket-.21*ease((1.5-y)/2);
      return [x,y,surface(x,y,row,c),tone,ao];
    },true);
    skullCount=finish.length;
    // Keep the source ears, already aligned with the jaw hinge.
    const {position:p}=g.attributes;
    for(const start of [1334,1334+488]){
      const shift=finish.length-start;
      for(let i=start;i<start+327;i++){
        const c=i-start>=88&&i-start<176?0xcb826e:0xf0b69e;
        vertex(p.getX(i)*.99,p.getY(i)-.49,p.getZ(i),c,skin);
      }
      for(let i=0;i<g.index.count;i+=3){
        const [x,y,z]=g.index.array.subarray(i,i+3);
        if(x>=start&&x<start+327)ix.push(x+shift,y+shift,z+shift);
      }
    }
    for(const s of [-1,1]){
      grid(22,5,skin,(u,v)=>{
        const t=(2*u-1)*s,x=s*(.91+t*.358),w=pow(max(0,1-t*t),.78);
        const y=7.06+.088*t+.063*w+.185*w*(v-.58);
        return [x,y,surface(x,y)-.06,tint(0xa35a50,0x6c3533,sin(v*PI)*w)];
      });
    }
    // Soft cupid's bow and two convex lip pads over a narrow mouth seam.
    for(const upper of [false,true]){
      grid(42,8,lip,(u,v)=>{
        const t=2*u-1,x=2.68*t,r=abs(t),w=1-t*t;
        const seam=4.62+.081*t*t+.028*bell((r-.31)/.19)-.015*bell(r/.19);
        const h=upper?.582+.103*bell((r-.275)/.19)-.043*bell(r/.15):.564;
        const a=upper?v:1-v,y=seam+(upper?1:-1)*a*h*w;
        const c=tint(0x914843,upper?0xd77d70:0xefa295,ease(a/.39));
        c.lerp(new C(0xf2b7a4),ease((a-.52)/.48)*.83);
        return [x,y,surface(x,y)-.044-(.16*(1-a)+.151*sin(a*PI))*w,c,.82+.18*w];
      });
    }
  }
  for(const s of [-1,1]){
    const centre=3.41,width=1.72;
    function aperture(q){
      const w=pow(max(0,1-q*q),.88);
      const lo=11.22+.179*q-.366*w;
      return [lo,lo+.947*w*(1-.095*q)];
    }
    function cornea(x,y){
      const q=(abs(x)-centre)/width;
      return surface(x,11.31)-.135-.356*(1-q*q)+.167*(y-11.32)**2;
    }
    if(eye){
      grid(40,8,white,(u,v)=>{
        const q=s*(2*u-1),x=s*(centre+width*q),[a,b]=aperture(q),y=mix(a,b,v);
        return [x,y,cornea(x,y),tint(0xe9dde0,0x986968,pow(abs(q),3)*.76),(.95-.64*v**2)*(.91-.39*q*q)];
      });
      // Each coloured layer meets the same almond boundary. No part of
      // the iris is visible beyond the lids, even during a fast blink.
      const cx=s*(centre-.109),cy=11.462;
      function disk(x0,y0,r,offset,mat,paint,cols=36,rows=16){
        grid(cols,rows,mat,(u,v)=>{
          const dx=2*u-1,x=x0+dx*r,h=sqrt(max(0,1-dx*dx))*r;
          const [a,b]=aperture((abs(x)-centre)/width);
          const y=mix(max(a,y0-h),min(b,y0+h),v),dy=(y-y0)/r;
          const [tone,k]=paint(dx,dy,sqrt(dx*dx+dy*dy));
          return [x,y,cornea(x,y)-offset,tone,k];
        });
      }
      disk(cx,cy,.721,.028,iris,(x,y,r)=>{
        const a=Math.atan2(y,x);
        const fleck=.127*sin(33*a+2*r)+.108*cos(a*23-5*r);
        const c=tint(0x351f18,0xd89847,unit(-y*1.28)*(.72+fleck));
        c.lerp(new C(0x24191d),ease((r-.72)/.24));
        c.lerp(new C(0x180e12),ease((.54-r)/.14));
        return [c,.97-.57*ease(y/.51)];
      },50,28);
      disk(cx+.169,cy+.114,.118,.052,spark,(x,y,r)=>[0xfff9ea,1-.72*r*r],14,6);
      disk(cx-.286,cy-.196,.067,.053,spark,()=>[0xefd6aa,.78],10,4);
    }
    if(!eye){
      grid(34,6,brow,(u,v)=>{
        const t=s<0?1-u:u,x=s*(1.33+4.65*t),w=.021+.68*(1-.94*ease((t-.47)/.53))*(.13+.87*ease(t/.14));
        const y=12.84+.36*sin(t*PI)-.18*t+w*(v-.51);
        return [x,y,surface(x,y)-.044-.057*sin(v*PI),tint(0x2b191b,0xa4685a,.43*abs(v*2-1)+.08*cos(93*t-v*3)+.32*(1-ease(t/.21)))];
      });
      // Upper lid crease and tear trough fade into the skin at both ends.
      for(const top of [false,true])grid(36,4,skin,(u,v)=>{
        const q=s*(2*u-1),w=1-q*q,x=s*(centre+width*q),[a,b]=aperture(q);
        const y=(top?b+.281*w:a-.19*w)+(v-.5)*w*(top?.239:.21);
        return [x,y,surface(x,y)-.044,tint(top?0xb78070:0xda9f89,top?0x6b3937:0xb47264,w*sin(PI*v)*.89)];
      });
    }
    for(const top of [false,true]){
      if(!eye)continue;
      grid(42,4,brow,(u,v)=>{
        const q=s*(2*u-1),w=pow(max(0,1-q*q),.62),x=s*(centre+width*q),[a,b]=aperture(q);
        const base=top?b:a;
        const y=base+(top?(v-.31)*(.022+.218*w+.051*w*q):(v-.66)*.103*w);
        return [x,y,cornea(x,base)-.071,top?0x211419:0x92564f];
      });
    }
  }
  if(!eye)coiffure();
  function coiffure(){
    // Dense swept underlayer. Raise the part on the right, turn the
    // temples behind the ears and taper the nape into the collar.
    const dark=0x20191c;
    grid(compact?56:96,compact?14:26,hair,(u,v)=>{
      const a=tau*u,c=cos(a),back=ease((.12-c)/.92);
      const arc=bell((sin(a)+.25)/.235)*ease(c);
      const edge=12.33+3.45*ease((c-.31)/.52)+2.78*arc-6.69*back+.137*sin(a*17)+.091*cos(a*7);
      const y=mix(edge,26.32,1-(1-v)**1.39);
      const t=(y-16.5)/9.85;
      const fringe=sin(39*a+v*5.2+sin(a*7+v));
      const r=(t<0?1-.167*t*t:sqrt(max(.0001,1-t*t)))*(1+.009*fringe-.108*(1-ease(v/.16))-.061*ease(c));
      return [9.25*r*sin(a)+.54*v*v,y,.45-(c>0?11.42:11.18)*r*c,dark,.8+.18*fringe];
    },true);
    // A lock follows its own centreline. A rotating frame follows the
    // curvature of the skull from the crown to the tips. Secondary ridges
    // use the same surface, keeping them embedded along their entire length.
    let id=0;
    function lock(rows,thickness=.41,tone=0x2b2224,fine=false){
      const points=rows.map(([x,y,z])=>new V(x,y,z));
      const path=new THREE.CatmullRomCurve3(points),layers=rows.length-1;
      const n=compact?(fine?6:10):(fine?8:16);
      const m=layers*(compact?(fine?2:3):(fine?5:6)),seed=++id;
      const frames=[];
      for(let j=0;j<=m;j++){
        const v=j/m,p=path.getPoint(v),t=path.getTangent(v);
        const radial=new V(p.x*.13,(p.y-16)*.084,(p.z-.9)*.092).normalize();
        const across=new V().crossVectors(radial,t).normalize();
        const out=new V().crossVectors(t,across).normalize();
        const a=min(layers-1,Math.floor(v*layers)),b=v*layers-a;
        const radius=mix(rows[a][3],rows[a+1][3],mix(b,ease(b),.45));
        // Let each tuft bend away from its neighbour before tapering.
        p.addScaledVector(across,min(rows[1][3]*.37,fine?.184:.27)*sin(v*7.3+seed*.74)*sin(v*PI));
        frames.push({p,across,out,radius});
      }
      grid(n,m,hair,(u,v,i,j)=>{
        const {p,across,out,radius:r}=frames[j];
        const theta=tau*(u-.5),stripe=sin(2.43*i+seed+v*.6);
        const q=p.clone().addScaledVector(across,r*sin(theta))
          .addScaledVector(out,r*thickness*cos(theta)*(1+.057*stripe));
        const k=(.88+.12*cos(theta))*(.91+.19*stripe+.13*sin(PI*v));
        return [q.x,q.y,q.z,tone,k];
      },true);
      if(fine||compact)return;
      // Slim raised ribbons converge at the tip, catching a few warm
      // highlights without turning the entire lock into a glossy tube.
      for(let k=-3;k<=3;k++){
        const t0=.26*k+.072*sin(seed*11+k),lit=(k+seed)%3===0;
        grid(2,m,hair,(u,v,i,j)=>{
          const {p,across,out,radius:r}=frames[j];
          const theta=t0+.132*sin(PI*v*1.56+seed)+.028*(2*u-1);
          const ridge=r*(.013+.022*sin(u*PI))*sin(PI*v);
          const q=p.clone().addScaledVector(across,r*sin(theta))
            .addScaledVector(out,(r*thickness+ridge)*cos(theta));
          return [q.x,q.y,q.z,lit?0x403035:0x1d171a,.64+.36*sin(PI*v),.5+theta/tau];
        });
      }
    }
    // Rear layers travel diagonally from the part to the nape.
    for(let i=-6;i<=6;i++){
      const a=i*.212,x=sin(a),z=cos(a);
      lock([[-2.1+4*x,24.48,3.37*z,.27],[7.1*x,22.47,8.92*z+.61,1.65],
        [9.32*x,17.24,11.66*z+.51,1.68],[9.07*x,12.27,11.17*z+.61,1.28],
        [7.52*x+.42,5.58+4.09*x*x+.63*sin(i*4),9.15*z+.39,.016]],.39,
        i%2?0x281f22:0x241d20,true);
    }
    // The larger half of the part lifts over the crown and falls in
    // overlapping arcs, with a longer wisp near the inner corner.
    for(let i=0;i<10;i++){
      const t=i/9;
      lock([[-2.63,22.09,5.48-12*t,.42],
        [-.8,26.21-3.11*t*t,4.5-12.5*t,1.53],
        [5.11-4.1*t,25.22-4.81*t*t,3.86-14.36*t,1.81],
        [8.4-7.1*t**2,21.16-4.22*t,2.86-14.08*t,1.64],
        [9.16-8.25*t**2,15.19-.58*t,2.06-13.36*t,1.08],
        [8.37-9.23*t**2,9.39+4.4*sin(t*PI)+1.86*t,1.07-11.57*t,.018]],
        .4,i%2?0x2a2225:0x2d2426);
    }
    for(let i=0;i<6;i++){
      const t=i/5;
      lock([[-1.32,23.12,4.43-10.95*t,.2],[-4.31,25.22-3*t,4.17-12.49*t,1.45],
        [-7.56+2.14*t,22.99-3.57*t,3.61-13.05*t,1.74],
        [-9.26+3.86*t*t,18.92-2.78*t,2.26-12.25*t,1.4],
        [-8.96+3.92*t*t,13.96+.79*t,.24-10.04*t,.83],
        [-8.18+4.1*t*t,9.34+3.42*t+.32*sin(i*4.74),-1.68-8.06*t,.023]],
        .43,i%2?0x241c20:0x2f2426);
    }
    for(const s of [-1,1]){
      for(let k=0;k<7;k++){
        const x=8.27-.31*k;
        lock([[s*(x-1.31),21.4,-3.5-.66*k,.24],[s*(x+.63),17.5,-3.11-.97*k,1.16],
          [s*(x+.29),13.14,-3.13-.93*k,.87],[s*(x-.42),9.21+k*.51+.47*sin(k*3.8),-2.96-1.12*k,.026]],
          .45,k%2?0x292123:0x231c1d,true);
      }
    }
    // Keep the complete silhouette and main part, thinning only flyaways.
    const wispStep=compact?2:1;
    // Fine, embedded roots sweep off the part to break up the forehead
    // edge. Sample their depth from the actual frontal bone.
    for(let i=0;i<44;i+=compact?4:1){
      const u=i/43,x=-5.33+6.72*u;
      const y=15.91+1.85*bell((x+2.35)/1.98)+.19*sin(i*4.14)+.13*cos(2*x);
      const z=surface(x,y),spread=x+2.38;
      lock([[-2.42+.46*spread,21.03,-8.46,.069],
        [x-.18*spread,y+1.23,z-.43,.199],
        [x+.036*sin(i*.61),y,z-.106,.102],[x+.049*spread,y-.39-.12*sin(i*7.1),z-.052,.005]],
        .38,i%3?0x21191c:0x372a2c,true);
    }
    for(const s of [-1,1])for(let i=0;i<14;i+=wispStep){
      const t=i/13,offset=.19*cos(i*5.31+s),x=s*(9.1-3.67*t);
      lock([[s*5.89,22.09,-4.23,.11],[s*(9.32-3.45*t),17.6,-3.26-5.98*t,.34],
        [x+offset,13.36+.7*t,-3.87-5.17*t,.19],
        [x*.82+offset,8.88+3.38*t+.69*sin(i*2.91),-4.16-5.03*t,.01]],
        .52,i%2?0x34262a:0x1f181c,true);
    }
    for(let i=0;i<8;i+=wispStep){
      const x=(i-3.5)*.33;
      lock([[-2.88,22.47,-7.06,.15],[-3.89+x*.39,19.37,-10.39,.26],
        [-4.84+x*.68,15.63,-10.59+.36*x,.24],
        [-4.29+x,12.91+.75*sin(i*2.42),-9.69+.41*x,.01]],
        .48,i%2?0x2e2223:0x1d171b,true);
    }
    // Fine crossing wisps soften the fringe and break up the part.
    for(let i=0;i<23;i+=wispStep){
      const t=i/22,x=7.68*t;
      lock([[-2.63,22.15,-6.14,.1],[-1.71+.39*x,22.12+.29*x,-9.08+.28*x,.32],
        [.08+.82*x,18.67+.21*x,-11.41+.069*x*x,.41],
        [.42+x+.25*cos(i*2.1),15.23,-11.86+.093*x*x,.308],
        [-.83+x*1.14,11.09+2.14*sin(PI*t)+.72*sin(i*4.46),-10.68+.092*x*x,.012]],
        .53,i%2?0x34282a:0x271e20,true);
    }
  }
  const triangles=[],a=new V(),b=new V(),c=new V();
  for(let j=0;j<ix.length;j+=3){
    const i=ix[j],k=ix[j+1],l=ix[j+2];
    a.fromArray(pos,i*3);b.fromArray(pos,k*3);c.fromArray(pos,l*3);
    if(b.sub(a).cross(c.sub(a)).lengthSq()>1e-14)triangles.push(i,k,l);
  }
  for(const [key,data,size] of [['position',pos,3],['uv',uv,2],['dye',paint,4],['finish',finish,1],['fold',new Float32Array(pos.length),3]])
    g.setAttribute(key,new THREE.Float32BufferAttribute(data,size));
  g.setIndex(triangles);
  g.deleteAttribute('normal');g.computeVertexNormals();
  const n=g.attributes.normal;
  for(const [left,right] of seams){
    a.fromBufferAttribute(n,left).add(b.fromBufferAttribute(n,right)).normalize();
    for(const i of [left,right])n.setXYZ(i,a.x,a.y,a.z);
  }
  // Even out the changing section density on the cheeks and along the
  // jaw, preserving the sharper folds of the nose and the orbital rim.
  if(skullCount){
    const src=n.array.slice(0,3*skullCount);
    for(let i=skullStride;i<skullCount-skullStride;i++){
      const x=abs(pos[i*3]),y=pos[i*3+1];
      const k=.28*ease((x-1.56)/2.49)*ease((10.67-y)/1.54);
      if(!k)continue;
      a.fromArray(src,3*i).multiplyScalar(1-2*k)
        .addScaledVector(b.fromArray(src,3*(i-skullStride)),k)
        .addScaledVector(c.fromArray(src,3*(i+skullStride)),k).normalize();
      n.setXYZ(i,a.x,a.y,a.z);
    }
  }
  // Blend the transverse cylinder normals into the volume of the haircut.
  // Keep enough of the individual lock's normal for grazing light.
  for(let i=0;i<n.count;i++)if(finish[i]===hair){
    const radial=a.fromArray(pos,3*i).sub(b.set(0,16,.7));
    radial.x*=1.15;
    if(radial.y<0)radial.y*=.28;
    radial.normalize();
    const normal=c.fromBufferAttribute(n,i);
    normal.lerp(radial,.78).normalize();
    n.setXYZ(i,normal.x,normal.y,normal.z);
  }
  for(let i=0;i<n.count;i++)if(a.fromBufferAttribute(n,i).lengthSq()<.9)n.setXYZ(i,0,0,-1);
  g.computeBoundingBox();g.computeBoundingSphere();
};
