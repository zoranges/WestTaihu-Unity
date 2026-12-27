'use strict';

// Joint-local centimetres. A common cut on either side of the knee and
// elbow gives the vertex shader identical rings on the rotation bisector.
module.exports=function wardrobe({THREE,part,side,original,finish,pos,norm,dye,base,assets}){
  const {sin,cos,PI,exp,abs,sign,pow}=Math;
  const tau=PI*2, V=THREE.Vector3, c=new THREE.Color();
  const cotton=0xf0eadc,shadow=0xd4cbbb,evergreen=0x1c5151,ink=0x19393e,
    jade=0x326762,honey=0xe9a04c,ivory=0xfff0cc,denim=0x334155,welt=0x1e2c3d;
  const bell=t=>exp(-t*t);
  const smooth=t=>{t=Math.max(0,Math.min(t,1));return t*t*(3-2*t)};
  const unit=(t,p)=>sign(t)*pow(abs(t),p);
  function remove(a,b){
    let count=0;
    for(let i=0;i<original.length;i+=3){
      if(original[i]>=a&&original[i]<b)continue;
      original[count++]=original[i];original[count++]=original[i+1];original[count++]=original[i+2];
    }
    original.length=count;
  }
  function scaleDye(i,k){for(let j=0;j<3;j++)dye[i*4+j]*=k}
  function paint(i,tone,k=1){
    c.setHex(tone);
    dye[i*4]=c.r*k;dye[i*4+1]=c.g*k;dye[i*4+2]=c.b*k;
  }
  // A row describes height, lateral radius, sagittal radius, back shift,
  // lateral shift, albedo, occlusion. Sharp colour breaks share the surface.
  function cut(rows,cloth,shape,fit,capBottom,capTop,steps=32){
    const coords=[],ix=[],colors=[];
    for(let j=0;j<rows.length;j++){
      const [y,w,d,z=0,x=0,tone=cloth,k=1]=rows[j];
      const power = ((!j && !capBottom) || (j===rows.length-1 && !capTop)) ? .92 : shape;
      for(let i=0;i<steps;i++){
        const a=tau*i/steps;
        const v={x:x+w*unit(cos(a),power),y,z:z+d*unit(sin(a),power),k,tone};
        if(fit)fit(v,a,j);
        coords.push(v.x,v.y,v.z);
        c.setHex(v.tone).multiplyScalar(v.k);
        colors.push(c.r,c.g,c.b,.05);
        if(j){
          const r=(j-1)*steps+i,s=(j-1)*steps+(i+1)%steps;
          ix.push(r,r+steps,s,s,r+steps,s+steps);
        }
      }
    }
    const last=(rows.length-1)*steps;
    for(let i=1;i<steps-1;i++){
      if(capBottom)ix.push(0,i,i+1);
      if(capTop)ix.push(last,last+i+1,last+i);
    }
    const geom=new THREE.BufferGeometry();
    geom.setAttribute('position',new THREE.Float32BufferAttribute(coords,3));
    geom.setIndex(ix);geom.computeVertexNormals();
    const n=geom.attributes.normal;
    // The outside open ends have a common radial normal and tint.
    for(let i=0;i<steps;i++){
      for(const j of [0,last]){
        if(j===0?capBottom:capTop)continue;
        const k=j+i,p=new V(coords[k*3],0,coords[k*3+2]).normalize();
        n.setXYZ(k,p.x,0,p.z);
      }
    }
    const offset=pos.length/3;
    pos.push(...coords);norm.push(...n.array);dye.push(...colors);
    for(let i=0;i<coords.length/3;i++)finish.push(25);
    for(const i of ix)original.push(offset+i);
    geom.dispose();
    return (row,i)=>new V().fromArray(coords,3*(row*steps+(i+steps)%steps));
  }
  function pipe(tone,r,points,mat=25){
    const curve=new THREE.CatmullRomCurve3(points);
    assets.unshift({shape:new THREE.TubeGeometry(curve,(points.length-1)*3,r,6,false),tone,material:mat});
  }
  const sideIndex=side>0?0:16;
  function seam(at,rows,col,tone,r){
    pipe(tone,r,rows.map(j=>at(j,col).add(new V(side*.045,0,0))));
  }
  function gather(v,a,weight,phase=0){
    const angle=a*3+v.y*.66+phase;
    const roll=weight*(.21*sin(angle)+.114*cos(a*5-v.y*.47));
    v.x+=roll*cos(a);v.z+=roll*sin(a);
    v.y+=weight*(.48*sin(2*a+phase+v.y*.17)+.26*cos(a*3-.26*v.y));
    v.k*=1+roll*.32-.048*weight;
  }
  switch(part){
    case 'Chest':{
      // Identify the two matching groups from the exported drawstrings to
      // the adjusters, then the embroidered patch and old ribbing.
      const first=562+2*19*13, perSide=817, badge=first+2*perSide;
      if(base!==badge+187+35+29*35)throw Error('Chest layout changed: '+base);
      remove(badge+187+35,base);
      // The embroidered badge sits just above the new cotton surface.
      for(let i=badge;i<badge+187+35;i++){
        const x=pos[3*i]-8.4;
        pos[3*i+2]-=.79-.027*x+.023*x*x;
      }
      for(const s of [-1,1]){
        const k=first+(s>0?perSide:0);
        remove(k+200,k+235); // old pocket edge
        remove(k+372,k+407); // old top stitch
        remove(k+589,k+638); // end of old harness
        // Lead the load-bearing strap into the side of the pack above
        // its reinforced base, leaving room for both bob and torso twist.
        const web=[[15.5,26,-8.3],[18.35,21.8,-4.3],[19.04,19,.45],
          [18.38,16.83,6.47],[16.48,15.1,10.9],[13.38,14.41,14.71],[10.3,15.18,17.15]];
        pipe(0x423434,1.18,web.map(([x,y,z])=>new V(s*x,y,z)),37);
        pipe(0x95694d,.127,web.map(([x,y,z],i)=>new V(s*(x+.97-i*.09),y-.63,z+.1*i)),37);
        for(let i=k+63;i<k+200;i++)pos[3*i+2]-=.48;
      }
      remove(0,376);
      cut([[-2.25,17.52,11.75,0,0,ink],[-1.8,18.13,12.1,0,0,evergreen],
        [-.9,18.26,12.18,0,0,evergreen],[-.83,18.26,12.18,0,0,jade],
        [-.36,18.31,12.21,0,0,jade],[-.29,18.31,12.22,0,0,evergreen],
        [3.61,18.53,12.43,0,0,evergreen],[4.14,18.37,12.33,0,0,ink]],evergreen,.85,
        (v,a)=>{v.y+=.47*sin(a+.12);v.k*=.94+.06*cos(a*32)},true,true,64);
      const body=cut([[2.7,17.83,11.87,0,0,shadow,.7],[3.6,18.94,12.41,0,0,shadow,.86],
        [4.56,19.41,12.77],[5.8,19.51,12.84,.14],[7.25,19.12,12.58,.24],
        [8.1,18.68,12.24,.21,0,cotton,.9],[9.15,18.9,12.39,.16],[10.9,18.76,12.35,.25],
        [13.1,18.41,11.95,.39],[16,18.11,11.54,.48],[18.3,17.92,11.45,.38],
        [21.5,17.71,11.25,.32],[25,17.86,11.43,.18],[29.2,18.48,11.79,.15],
        [32.6,19.08,12.24],[36,19.68,12.66,-.32],[39.7,19.8,12.24,-.3],
        [43.2,19.67,11.76,-.16],[46,19.5,10.89,0,0,cotton,.92],
        [48.2,18.82,10.02,0,0,cotton,.89],[49.9,16.77,9.31,0,0,cotton,.81],
        [51.45,12.7,8.55,0,0,cotton,.72],[52.5,8,7,0,0,shadow,.71]],cotton,.87,
        (v,a)=>{
          const ax=abs(v.x),front=Math.max(0,-sin(a)),back=Math.max(0,sin(a));
          const hem=bell((v.y-6.8)/5.8),under=bell((v.y-31)/9);
          gather(v,a,(hem+under*.77)*(.27+.73*abs(cos(a))),.32);
          v.y+=.49*sin(a+.12)*hem;
          v.k*=1-.24*back-.21*under*abs(cos(a))-.24*front*bell((ax-13.7)/2.9)*smooth((v.y-21)/6);
          v.k*=1-.12*front*bell((v.y-45)/4);
        },true,true,40);
      // Project the kangaroo pocket onto the actual front panels. The
      // border follows the same folds and pose deformation as the sweatshirt.
      function front(y,x){
        const slice=j=>{
          let i=30,step=x>=0?1:-1,p=body(j,i),q;
          do{
            q=body(j,i+=step);
            if(abs(q.x)>=abs(x))break;
            p=q;
          }while(abs(i-30)<10);
          return p.lerp(q,(x-p.x)/(q.x-p.x));
        };
        let lo=slice(2);
        for(let j=3;j<13;j++){
          const hi=slice(j);
          if(hi.y>=y)return lo.lerp(hi,(y-lo.y)/(hi.y-lo.y));
          lo=hi;
        }
        throw Error('Pocket outside panel');
      }
      const pw=20,ph=12;
      const pocket=new THREE.PlaneGeometry(1,1,pw,ph);
      const edge=(j,i)=>new V().fromBufferAttribute(pocket.attributes.position,j*(pw+1)+i);
      for(let j=0;j<=ph;j++)for(let i=0;i<=pw;i++){
        const t=j/ph,u=i*2/pw-1;
        const x=u*(7.54+5.66*smooth(t*1.13));
        const y=20.86-13.0*t-.48*u*u+.22*sin(PI*u)*sin(PI*t);
        const v=front(y,x);
        v.z-=.24+.52*sin(PI*t)*(1-u*u)+.16*abs(u);
        pocket.attributes.position.setXYZ(j*(pw+1)+i,x,y,v.z);
      }
      // PlaneGeometry's front faces +Z. Garment fronts are -Z.
      const index=pocket.index.array;
      for(let i=0;i<index.length;i+=3)[index[i],index[i+1]]=[index[i+1],index[i]];
      pocket.computeVertexNormals();
      assets.unshift({shape:pocket,tone:0xeee5d4,material:25});
      for(const col of [0,pw]){
        pipe(0xb3a795,.245,Array.from({length:ph+1},(_,j)=>edge(j,col)));
        pipe(0xfff1da,.145,Array.from({length:ph+1},(_,j)=>edge(j,col).add(new V(col?-.23:.23,0,-.15))));
      }
      pipe(0xc6b9a3,.21,Array.from({length:pw+1},(_,i)=>edge(0,i)));
      for(let i=376;i<466;i++){
        const y=pos[i*3+1];
        pos[i*3]*=.972;
        scaleDye(i,.96-.15*bell((y-60)/2.85));
      }
      // Give the double hood a curved opening and an inward centre fold.
      // The collar below uses the same ring indices as the base garment.
      for(let i=466;i<562;i++){
        const x=pos[i*3],z=pos[i*3+2];
        pos[i*3+1]+=.43+.87*Math.max(0,z/10)-.65*bell(x/3.4);
        if(i>=530)paint(i,ink,.81);
      }
      for(let i=562;i<562+2*19*13;i++){
        const x=pos[i*3],y=pos[i*3+1],z=pos[i*3+2];
        const fold=bell(x/2.2)*smooth((z-10)/4);
        pos[i*3+1]=49+(y-49)*.84-.79*fold;
        pos[i*3+2]=10+(z-10)*.95-.56*fold;
        scaleDye(i,(.96-.24*fold)*(.74+.26*smooth((y-46)/6)));
      }
      break;
    }
    case 'shoulder':{
      remove(0,base);
      const at=cut([[-30.9,5.94,6.47],[-29.6,5.94,6.52,.06],
        [-28.1,6.06,6.56,.11],[-26.81,5.98,6.41,-.13,0,cotton,.87],
        [-25.6,6.31,6.78,.1],[-24.51,6.37,6.69,.16],[-22.8,6.23,6.57,.08],
        [-19.7,6.46,6.69],[-17.46,6.58,6.77],[-17.39,6.6,6.78,0,0,evergreen],
        [-16.63,6.66,6.83,0,0,evergreen],[-16.56,6.68,6.84,0,0,ivory],
        [-15.73,6.7,6.86,0,0,ivory],[-15.66,6.71,6.87,0,0,evergreen],
        [-14.4,6.76,6.92,0,0,evergreen],[-14.33,6.77,6.93,0,0,honey],
        [-13.77,6.78,6.94,0,0,honey],[-13.7,6.79,6.95,0,0,evergreen],
        [-10.9,6.98,7.21,0,0,evergreen],[-7.9,7.1,7.49,.06,0,evergreen],
        [-5.4,7.18,7.64,.03,0,evergreen],[-2.56,7.16,7.74,0,-side*.27,evergreen],
        [-.44,6.94,7.58,0,-side*.61,evergreen],[1.46,6.29,7.15,0,-side*1.18,evergreen],
        [3.31,5.52,6.31,0,-side*1.84,evergreen],[4.85,4.41,4.96,0,-side*2.48,evergreen],
        [5.94,2.95,3.43,0,-side*3.17,evergreen],[6.51,1.32,1.52,0,-side*3.71,evergreen]],cotton,.94,
        (v,a)=>{
          const f=smooth((v.y+30.9)/4),inside=Math.max(0,-side*cos(a));
          gather(v,a,f*(bell((v.y+25.9)/3.5)+.67*bell((v.y+7.5)/4)),side*.6);
          v.y+=f*(.37*cos(2*a+.35)+side*.45*cos(a))*bell((v.y+15)/7);
          v.k*=1-f*(.22*inside+.17*inside*bell((v.y+5)/7));
        },false,true);
      seam(at,[17,18,19,20,21,22,23,24,25],sideIndex+side*3,0x48817a,.105);
      seam(at,[17,18,19,20,21,22,23,24,25],sideIndex-side*3,ink,.105);
      break;
    }
    case 'elbow':{
      remove(0,262);
      cut([[-23.3,4.47,4.88],[-22.28,5.04,5.43],[-21.1,5.49,5.72],
        [-20,5.36,5.61,-.09,0,cotton,.86],[-18.71,5.66,5.8,.27],
        [-17.4,5.69,5.95,.06],[-15,5.62,5.96,-.03],[-11.8,5.88,6.14,.17],
        [-8.7,6.19,6.44,.2],[-6.61,6.29,6.52,.21],[-5.29,6.1,6.35,.14,0,cotton,.91],
        [-4.11,6.27,6.64,.23],[-2.97,6.17,6.54,.08],[-1.6,6.04,6.48],[0,5.94,6.47]],cotton,.935,
        (v,a)=>{
          const f=smooth(-v.y/4);
          gather(v,a,f*(.9*bell((v.y+19)/4.3)+.9*bell((v.y+5)/3.3)),side*.4);
          v.k*=1-.12*f*Math.max(0,-cos(a)*side);
        },true,false);
      cut([[-25.31,4.17,4.57,0,0,ink],[-24.97,4.36,4.84],[-23.84,4.54,5.04],
        [-23.77,4.54,5.06,0,0,ivory],[-23.17,4.65,5.12,0,0,ivory],[-23.1,4.66,5.14],
        [-21.98,4.94,5.26],[-21.5,4.82,5.15]],evergreen,.9,(v,a)=>v.k*=.93+.07*cos(24*a),true,true,48);
      break;
    }
    case 'Pelvis':{
      remove(0,base);
      cut([[-7.7,1.7,2.17,.16],[-7.3,4.78,4.92,.45],[-6.4,8.98,7.03,.76],[-5.15,13.68,8.97,1.02],
        [-1.4,16.62,10.65,.79],[2.7,16.3,10.26,.54],[5.1,15.28,9.39,.32]],
        denim,.87,(v,a)=>v.k*=.78+.16*bell((v.y+4)/2.3),true,true);
      break;
    }
    case 'hip':{
      remove(0,base);
      const at=cut([[-44.8,6.28,7.18],[-43.1,6.34,7.41,-.07],[-41.7,6.35,7.53,-.21],
        [-40.43,6.51,7.58,-.42,0,denim,.86],[-39.13,6.84,7.96,-.35],
        [-37.82,6.72,7.85,-.39],[-36.32,6.91,8.16,-.35],[-33.2,7.29,8.47,-.47],
        [-29.5,7.71,9.07,-.57],[-24.5,8.06,9.49,-.47],[-20,8.3,9.92,-.46],
        [-16,8.62,10.03,-.28],[-13.13,8.91,10.41,-.06],[-10.62,8.97,10.54,.14],
        [-8.4,9.08,10.76,.26],[-6.7,8.87,10.52,.18,0,denim,.92],
        [-4.21,8.79,10.39,.19],[-1.11,8.5,10.18,.36,0,denim,.85],[4.5,7.4,8.43,.04,0,welt]],
        denim,.915,(v,a)=>{
          const f=smooth((v.y+44.8)/4),inner=Math.max(0,-side*cos(a));
          gather(v,a,f*(.95*bell((v.y+39)/3.9)+.75*bell((v.y+11)/5.1)),.58*side);
          v.x+=f*side*inner*inner*(.36*bell((v.y+14)/9)-.47*bell((v.y+3)/5));
          v.k*=1-.26*f*inner-.13*bell((v.y+3)/4);
        },false,true);
      seam(at,[5,6,7,8,9,10,11,12,13,14,15,16],sideIndex,welt,.16);
      seam(at,[6,7,8,9,10,11,12],sideIndex+side,0x46566a,.095);
      pipe(welt,.37,[at(16,sideIndex-side*4),at(14,sideIndex-side*3),
        at(12,sideIndex-side*2),at(10,sideIndex-side)]);
      break;
    }
    case 'knee':{
      remove(0,base);
      const at=cut([[-41.52,5.02,5.48],[-40.1,5.64,5.91,.11],[-39,5.9,6.09,.1],
        [-37.81,5.62,5.97,-.12,0,denim,.88],[-36.7,5.96,6.3,-.03],
        [-35.32,6.02,6.59,.06],[-33.2,5.87,6.21,.18],[-30.31,5.77,6.25,.29],
        [-27,5.94,6.63,.48],[-23,6.14,6.97,.71],[-19.72,6.39,7.46,.96],
        [-16.42,6.62,7.79,1.13],[-13,6.71,7.84,1.17],[-10.43,6.58,7.67,.89],
        [-8,6.4,7.39,.51],[-6.21,6.23,7.04,.24,0,denim,.94],
        [-4.51,6.53,7.42,.16],[-3.34,6.34,7.26,.08],[-1.57,6.31,7.22],[0,6.28,7.18]],
        denim,.935,(v,a)=>{
          const f=smooth(-v.y/5);
          gather(v,a,f*(.87*bell((v.y+37)/4.1)+.7*bell((v.y+6)/3.4)),.52*side);
          v.k*=1-f*.22*Math.max(0,-side*cos(a));
        },true,false);
      seam(at,[3,4,5,6,7,8,9,10,11,12,13,14,15,16],sideIndex,welt,.14);
      cut([[-43.6,5.1,5.49,0,0,welt],[-43,5.36,5.77],[-40.3,5.64,5.97],[-39.9,5.6,5.9]],
          0x263142,.91,(v,a)=>v.k*=.94+.06*cos(20*a),true,true,40);
      break;
    }
    case 'ankle':{
      // The sole, heel and toe remain fixed to the footprint used by the IK.
      for(let i=80;i<160;i++)scaleDye(i,.89+.09*smooth((pos[3*i+1]+4)/3));
      const s=side;
      pipe(evergreen,.18,[[s*3.1,-4.63,-16.2],[s*4.55,-4.62,-13.88],[s*5.42,-4.33,-8.1],
        [s*5.51,-4.31,-3.25],[s*5.39,-4.08,2.7],[s*4.38,-3.77,5.38]].map(p=>new V(...p)),37);
      break;
    }
    case 'hand':{
      for(let i=0;i<base;i++){
        const y=pos[i*3+1];
        scaleDye(i,.98-.19*bell((y+.23)/1.61)-.095*bell((y+7.4)/1.1));
      }
      break;
    }
    case 'Daypack':{
      // Reference the top yoke, not the centre, so the webbing still meets
      // both shoulder straps after reducing the pack depth.
      for(let i=0;i<base;i++){
        const x=pos[i*3],y=pos[i*3+1],z=pos[i*3+2];
        scaleDye(i,1-.18*bell((y-16)/2.1)*smooth(z/10)-.17*bell((abs(x)-13.5)/3.2));
      }
      for(const s of [-1,1]){
        pipe(0x79422e,.16,[[1,3.14,20.49],[6.8,3.18,20.5],[10.6,3.71,20.43],
          [11.64,5,20.32],[11.66,9.5,20.37],[11.64,12.26,20.28]].map(([x,y,z])=>new V(x*s,y,z)),37);
        pipe(0xffc47d,.106,[[1,3.56,20.52],[6,3.57,20.52],[10.3,4.03,20.5],
          [11.16,5.26,20.49],[11.18,10.9,20.5]].map(([x,y,z])=>new V(x*s,y,z)));
      }
      break;
    }
  }
};
