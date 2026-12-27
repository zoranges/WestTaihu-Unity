'use strict';

// All dimensions here are centimetres in the individual joint frames.
// Keep the source rig, including the separate eyelids, hands and bag charm.
module.exports=function refine({a,THREE,look}){
  const {sin,cos,PI,abs,exp}=Math;
  const me=look<0, pony=[1,4,7].includes(look), cap=look===0||look===6;
  const cloth=25,skin=35,hair=36,hide=37,rubber=38,metal=39;
  const thread=0xe8c9a1,web=me?0x59372e:0x413839,brass=0xd8ae71;
  const V=THREE.Vector3, tau=PI*2;
  const bell=q=>exp(-q*q);
  a.root.traverseVisible(o=>{
    if(!o.isMesh||!o.geometry.attributes.dye)return;
    const name=o.parent.name, side=name.startsWith('Left')?-1:1;
    const part=name.replace(/^(Left|Right) /,'');
    const g=o.geometry,{position:p,normal:n,dye:d,fold:f}=g.attributes;
    if(me&&(part==='Head'||part==='Eyes')){
      require('./portrait.cjs')({THREE,g,part,compact:true});
      return;
    }
    const finish=Array(p.count).fill(cloth);
    const color=new THREE.Color();
    const kind=(start,end,m)=>finish.fill(m,start,end);
    const shade=(i,k)=>d.setXYZ(i,d.getX(i)*k,d.getY(i)*k,d.getZ(i)*k);
    const original=Array.from(g.index.array);
    const assets=[];
    function add(shape,tone,material){
      assets.push({shape,tone,material});
    }
    function cord(tone,r,pts,mat=cloth,closed=false){
      const path=new THREE.CatmullRomCurve3(pts.map(v=>new V(...v)),closed);
      add(new THREE.TubeGeometry(path,(pts.length-(closed?0:1))*(me?3:2),r,me?6:5,closed),tone,mat);
    }
    function stud(tone,x,y,z,w,h,depth,mat=metal){
      add(new THREE.SphereGeometry(1,me?10:7,5).scale(w,h,depth).translate(x,y,z),tone,mat);
    }
    function ring(tone,x,y,z,r,h,mat){
      add(new THREE.CylinderGeometry(r,r,h,me?18:12).translate(x,y,z),tone,mat);
    }
    // Smooth swept bands, with a variable elliptical cross section. The
    // ends sink into their support, leaving no open ends above the fabric.
    function welt(tone,mat,rows,out=[0,0,1]){
      const pos=[],ix=[],count=me?8:6,guide=new V(...out);
      const path=new THREE.CatmullRomCurve3(rows.map(([x,y,z])=>new V(x,y,z)));
      const len=(rows.length-1)*2;
      for(let j=0;j<=len;j++){
        const f=j/len,t=path.getTangent(f),center=path.getPoint(f);
        const across=new V().crossVectors(guide,t).normalize();
        const up=new V().crossVectors(t,across);
        const dim=k=>(rows[Math.floor(j/2)][k]+rows[Math.ceil(j/2)][k])*.5;
        const w=dim(3),h=dim(4);
        for(let l=0;l<count;l++){
          const b=tau*l/count;
          pos.push(...center.clone().addScaledVector(across,w*cos(b)).addScaledVector(up,h*sin(b)).toArray());
          if(j){
            const i=(j-1)*count+l,k=(j-1)*count+(l+1)%count;
            ix.push(i,k,i+count,k,k+count,i+count);
          }
        }
      }
      for(let j=1;j<count-1;j++){
        const top=len*count;
        ix.push(0,j+1,j,top,top+j,top+j+1);
      }
      const mesh=new THREE.BufferGeometry();
      mesh.setAttribute('position',new THREE.Float32BufferAttribute(pos,3));
      mesh.setIndex(ix);mesh.computeVertexNormals();
      add(mesh,tone,mat);
    }
    // Tailor the existing rings rather than overlaying disconnected folds.
    // Lock the joint rims, the cuff stripes and the hoodie pocket.
    function tailor(start,cols,rows,wrinkles){
      for(let row=1;row<rows-1;row++)for(let col=0;col<cols;col++){
        const i=start+row*cols+col,x=p.getX(i),y=p.getY(i),z=p.getZ(i);
        const t=tau*col/cols, phase=.23*look+side*.65;
        const free=part==='Chest'?(.25+.75*abs(cos(t))):1;
        let dr=0,dy=0;
        for(const [level,width,height] of wrinkles){
          const weight=bell((y-level)/width)*free;
          const sweep=sin(2*t+phase+.12*y)+.33*cos(3*t+.32*y);
          dy+=height*weight*sweep;
          dr+=weight*(.34*cos(3*t+.57*y+phase)+.16*sin(5*t-.86*y));
        }
        p.setXYZ(i,x+dr*cos(t),y+dy,z+dr*sin(t));
        shade(i,1+.23*dr-.045*free*(1+sin(4*t+y*.61)));
      }
      const old=n.array.slice();
      g.computeVertexNormals();
      for(let i=0;i<p.count;i++){
        if(i<start+cols||i>=start+cols*(rows-1))n.setXYZ(i,...old.subarray(i*3,i*3+3));
      }
    }
    // The source mesh leaves both hinge rims open for a vertex shader.
    // Unity's rigid pieces instead share a round fabric gusset. Revolve the
    // actual cuff profile about the flexion axis so the outer edge stays
    // covered even at the most acute knee and elbow angles.
    function gusset(first){
      const width=p.getX(first),depth=p.getZ(first+4),steps=me?20:12;
      const profile=[],index=[],normals=[];
      if(!(width>5&&depth>6&&Math.abs(p.getY(first))<.01))throw Error('Unexpected hinge rim');
      for(let j=0;j<=8;j++){
        const x=p.getX(first+j)*(me?.975:1.012),r=p.getZ(first+j)*(me?.975:1.014);
        for(let k=0;k<steps;k++){
          const t=k*tau/steps;
          profile.push(x,r*sin(t),r*cos(t));
          normals.push(...new V(x/(width*width),r*sin(t)/(depth*depth),r*cos(t)/(depth*depth)).normalize().toArray());
          if(j){
            const prev=(j-1)*steps+k,next=(j-1)*steps+(k+1)%steps;
            if(j>1)index.push(prev,next,prev+steps);
            if(j<8)index.push(next,next+steps,prev+steps);
          }
        }
      }
      const clothCap=new THREE.BufferGeometry();
      clothCap.setAttribute('position',new THREE.Float32BufferAttribute(profile,3));
      clothCap.setAttribute('normal',new THREE.Float32BufferAttribute(normals,3));
      clothCap.setIndex(index);
      // Preserve the dye marker for independently recoloured visitor sleeves.
      assets.push({shape:clothCap,from:first,material:cloth});
    }
    function tuck(first,offset){
      for(let j=first;j<first+16;j++)
        p.setXYZ(j,p.getX(j)*.977,p.getY(j)+offset,p.getZ(j)*.977);
    }
    switch(part){
      case 'Chest':
        kind(376,466,skin);
        tailor(96,20,14,[[7.4,3.8,.56],[18,9,1.17],[40,6,1.15]]);
        // The hood has a folded centre seam above the carry handle.
        if(me){
          for(const s of [-1,1])cord(0xb5a897,.097,[[.43*s,55.68,11],[.4*s,54.72,14.33],[.36*s,52.46,16.09],[.32*s,49.2,16.17]]);
        }else cord(0xc1b4a2,.14,[[0,56,11],[0,56.2,14.7],[0,54.8,16.55],[0,52,17.2],[0,49,16.4]]);
        break;
      case 'shoulder':
        tailor(0,16,13,[[-26.7,3.4,.64],[-7,5,1.01]]);
        tuck(0,-.53);
        break;
      case 'elbow':
        tailor(0,16,12,[[-18,3.8,.59],[-5,3,.5]]);
        gusset(11*16);tuck(11*16,.53);
        if(side<0)kind(262,p.count,metal);
        break;
      case 'hip':
        tailor(0,16,11,[[-39.5,4.1,.78],[-17,10,1.46]]);
        tuck(0,-.55);
        break;
      case 'knee':
        tailor(0,16,13,[[-37,3.8,.61],[-20,7,1.32],[-5,4,.56]]);
        gusset(12*16);tuck(12*16,.55);
        break;
      case 'hand':
      case 'knuckles':kind(0,p.count,skin);break;
      case 'Eyes':kind(0,p.count,skin);break;
      case 'Head':{
        // Identify the continuous 56 x 12 scalp surface, shared by all
        // styles. Interpolate from its actual rings so locks fit short
        // hair, the tie of a ponytail and the cut beneath a cap.
        const scalp=1334+2*(88*4+63+39+34)+84*3;
        const last=scalp+56*12+(cap?10*80:10*80+7*104);
        if(p.count<last)throw Error('Unexpected student hair topology');
        kind(0,scalp,skin);kind(scalp,last,hair);
        if(pony){kind(last+150,last+150+88,metal);kind(last+238,last+342,hair);
          kind(last+342,last+430,metal);kind(last+430,last+534,hair)}
        for(let i=0;i<1334;i++){
          const x=p.getX(i),y=p.getY(i),z=p.getZ(i);
          if(z>=-3)continue;
          const cheek=bell((abs(x)-4.4)/2.2)*bell((y-8.7)/1.57);
          d.setXYZ(i,d.getX(i)*(1+.047*cheek),d.getY(i)*(1-.143*cheek),d.getZ(i)*(1-.074*cheek));
        }
        const at=(col,row)=>new V().fromBufferAttribute(p,scalp+row*56+Math.floor(col))
          .lerp(new V().fromBufferAttribute(p,scalp+row*56+Math.ceil(col)),col%1);
        for(let k=-6;k<=6;k++){
          const col=28+k*2.04;
          if(pony&&abs(k)<2)continue;
          const rows=[],top=cap?5:9;
          for(let j=top;j>=0;j--){
            const f=j/top,u=col+sin(f*PI)*1.08+f*(pony?-k*.92:-1.2);
            const q=at(u,j),w=sin(PI*f)**.65;
            const out=new V(q.x,0,q.z-1).normalize();
            q.addScaledVector(out,.09*w-.13);
            if(!j)q.y+=.7*sin(k*3.75);
            rows.push([...q.toArray(),.063+w*(.93+.14*sin(k*4)),.045+w*(.42+.17*cos(k*3))]);
          }
          color.fromBufferAttribute(d,scalp+6*56+Math.round(col)).multiplyScalar(1.35+.37*cos(3.65*k));
          welt(color.getHex(),hair,rows,[k*-.136,0,1]);
        }
        break;
      }
      case 'Ponytail':kind(0,p.count,hair);break;
      case 'ankle':{
        kind(0,80,rubber);kind(80,304,hide);kind(409,p.count,hide);
        const accent=[0x34514d,0x4b6478,0x89443e,0x38515c,0x966e50,0x475052,0x655348,0x344759,0x45685b][look+1];
        // Rolled collar, contrasting heel pull, heel counter and outsole.
        const edge=[];
        for(let i=0;i<16;i++)edge.push(new V().fromBufferAttribute(p,144+i).toArray());
        cord(accent,.32,edge,cloth,true);
        welt(accent,cloth,[[0,1.32,7.62,.18,.71],[0,3.86,7.74,.3,.82],
          [0,5.2,7.1,.31,.76],[0,4.77,6.28,.21,.71],[0,3.31,6.1,.17,.59]],[1,0,0]);
        cord(0xc29665,.15,[[-3.3,-2.71,8.14],[-1.7,-2.89,8.29],[1.7,-2.89,8.29],[3.3,-2.71,8.14]],hide);
        const stripe=[];
        for(let i=0;i<16;i++)stripe.push(new V().fromBufferAttribute(p,48+i).toArray());
        cord(0xc8b99e,.15,stripe,rubber,true);
        for(const s of [-1,1]){
          welt(accent,hide,[[s*2.8,-3.8,7.39,1.11,.13],[s*4.58,-3.65,5.31,1.56,.22],
            [s*5.11,-2.32,1.72,1.17,.25],[s*4.97,.12,-1.87,.52,.13]], [s,0,0]);
          cord(0xf6f0dc,.185,[[s*2.94,-2.33,-11.4],[0,-.52,-10.21],[-s*2.63,-.96,-8.08],
            [0,.84,-7.23],[s*2.18,.86,-6.6]]);
        }
        if(me)for(let i=0;i<7;i++){
          const z=-14.55+i*3.25,w=i===0||i===6?3.1:4.16;
          for(const s of [-1,1])
            welt(0x394043,rubber,[[s*.18,-9.32,z,.59,.12],[s*2,-9.34,z+.35,.59,.19],
              [s*w,-9.21,z-.09,.51,.18]],[0,-1,0]);
        }
        break;
      }
      case 'Daypack':{
        kind(63+64+240,63+64+240+110,hide);
        for(let i=0;i<p.count;i++){
          const x=p.getX(i),y=p.getY(i),z=p.getZ(i);
          if(d.getW(i)>.43)finish[i]=metal;
          else if(z>4&&x< -13&&y>13.55)finish[i]=metal;
          if(i>=127&&i<367){
            const below=bell((y-14)/6)*bell(x/12);
            shade(i,.91+.09*cos(y*.33+x*.22)-.24*below+.07*cos(x*1.41+y*.46));
          }
        }
        // Woven reinforcement runs up both sides of the badge into the
        // main zip. The two straps duck under the existing adjusters.
        for(const s of [-1,1]){
          welt(web,cloth,[[12*s,18,16.45,.94,.33],[11.44*s,21.17,15.91,1.13,.4],
            [10.48*s,25.45,16.04,1.13,.38],[9.3*s,28.7,15.53,1.14,.36],
            [7.76*s,31.19,14.45,1.04,.33],[7.3*s,32.26,12.34,.97,.22]]);
          cord(0xb39578,.083,[[11.38*s,20,16.34],[10.54*s,24,16.43],[9.53*s,28,16.09],[8.2*s,30.6,15.05]]);
          stud(brass,s*11.01,23.11,16.38,.39,.39,.19);
          stud(brass,s*9,1.85,18.04,.29,.29,.14);
          // Segmented bar tacks along the lip of the zip pocket.
          if(me)for(let j=0;j<6;j++){
            const x=s*(.6+j*1.39);
            stud(thread,x,14.88,20.57,.42,.076,.096,cloth);
          }
        }
        cord(0xce9562,.13,[[-15.7,-.56,11],[-13.82,-.69,15.33],[-8,-.79,17.19],[0,-.85,17.4],
          [8,-.79,17.19],[13.82,-.69,15.33],[15.7,-.56,11]],hide);
        // A folded campus map in the otherwise empty elasticated side pocket.
        if(me||look%2===0){
          for(let j=0;j<3;j++){
            const map=new THREE.BoxGeometry(.31,10.4-j*.71,8.1-j*.32);
            map.rotateY(j%2?.088:-.084).rotateZ(-.09).translate(16.21+j*.49,16.33,9.33);
            add(map,[0xe9dbb8,0xffefc7,0x698f83][j],cloth);
          }
          for(let j=0;j<3;j++){
            const bar=new THREE.BoxGeometry(.11,j===0?.94:.27,j===0?5.1:3.15);
            bar.rotateY(-.084).rotateZ(-.09).translate(17.63-j*.09,18.84-j*1.03,9.45);
            add(bar,0xe4d8b0,cloth);
          }
        }
        ring(0xb7bfbc,-16,20.42,9.5,3.09,.46,metal);
        ring(0x345251,-16,19.77,9.5,3.16,.57,rubber);
        ring(0xb5b9ae,-16,23.34,9.5,2.53,.23,metal);
        cord(0x233538,.38,[[-17.7,23.52,9.5],[-17.28,25.73,9.5],[-16,26.18,9.5],
          [-14.72,25.73,9.5],[-14.3,23.52,9.5]],rubber);
        break;
      }
    }
    // Match the exposed neck and hands to the portrait's warm skin.
    if(me){
      const base=new THREE.Color(0xd29471),target=new THREE.Color(0xf2c6ac);
      for(let i=0;i<p.count;i++)if(finish[i]===skin){
        const k=d.getX(i)/base.r;
        d.setXYZ(i,target.r*k,target.g*k,target.b*k);
      }
    }
    // Reuse the same indexed mesh for every joint and keep auxiliary
    // bending attributes aligned with the expanded vertex stream.
    const pos=Array.from(p.array),norm=Array.from(n.array),dye=Array.from(d.array);
    if(me)require('./wardrobe.cjs')({THREE,part,side,original,finish,pos,norm,dye,base:p.count,assets});
    for(const {shape,tone,material,from} of assets){
      const start=pos.length/3;
      pos.push(...shape.attributes.position.array);
      norm.push(...shape.attributes.normal.array);
      if(from===undefined)color.setHex(tone);
      else color.fromBufferAttribute(d,from);
      for(let i=0;i<shape.attributes.position.count;i++){
        dye.push(color.r,color.g,color.b,material===metal?.52:.05);
        finish.push(material);
      }
      for(const i of shape.index.array)original.push(start+i);
      shape.dispose();
    }
    if(me&&(part==='Daypack'||part==='Lucky leaf')){
      // Transform the bag and its independently swinging charm around the
      // same yoke. Compensate for the charm's own local attachment frame.
      const [x,y,z]=part==='Daypack'?[0,0,0]:[-8.4,11.4,21.25];
      for(let i=0;i<pos.length;i+=3){
        pos[i]=(pos[i]+x)*.905-x;
        pos[i+1]=(pos[i+1]+y-32)*.941+32-y;
        pos[i+2]=(pos[i+2]+z)*.865-z;
        norm[i]/=.905;norm[i+1]/=.941;norm[i+2]/=.865;
      }
    }
    const ix=[],u=new V(),v=new V(),w=new V();
    for(let i=0;i<original.length;i+=3){
      const x=original[i],y=original[i+1],z=original[i+2];
      u.fromArray(pos,3*x);v.fromArray(pos,3*y);w.fromArray(pos,3*z);
      if(v.sub(u).cross(w.sub(u)).lengthSq()>1e-14)ix.push(x,y,z);
    }
    for(let i=0;i<norm.length;i+=3){
      u.fromArray(norm,i);
      if(u.lengthSq()<1e-10)u.set(0,1,0);
      u.normalize().toArray(norm,i);
    }
    if(me){
      // Drop vertices belonging to the replaced cuts. Preserve their ordering
      // for the cuff liner validation and do not retain unused source folds.
      const remap=new Int32Array(pos.length/3).fill(-1);
      for(const i of ix)remap[i]=1;
      let next=0;
      for(let i=0;i<remap.length;i++)if(remap[i]>=0){
        remap[i]=next;
        for(const [array,stride] of [[pos,3],[norm,3],[dye,4],[finish,1]])
          for(let k=0;k<stride;k++)array[next*stride+k]=array[i*stride+k];
        next++;
      }
      for(let i=0;i<ix.length;i++)ix[i]=remap[ix[i]];
      pos.length=norm.length=next*3;dye.length=next*4;finish.length=next;
    }
    g.setIndex(ix);
    for(const [key,data,size] of [['position',pos,3],['normal',norm,3],['dye',dye,4],['finish',finish,1]])
      g.setAttribute(key,new THREE.Float32BufferAttribute(data,size));
    if(me)g.setAttribute("fold",new THREE.BufferAttribute(new Float32Array(pos.length),3));
    else if(f&&assets.length){
      const folds=new Float32Array(pos.length);
      folds.set(f.array);
      g.setAttribute('fold',new THREE.BufferAttribute(folds,3));
    }
    g.computeBoundingBox();g.computeBoundingSphere();
  });
};
