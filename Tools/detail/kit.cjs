// Build static geometry in the same right-handed, centimetre-accurate frame as the campus bake.
const assert=require('node:assert/strict');
const {createCanvas}=require('@napi-rs/canvas');
const materials={stone:15,metal:16,darkGlass:17,wood:18,asphalt:19,leaf:20,light:21,trim:22,glass:1,
    grass:23,bark:24,cloth:25,ceramic:26,shadow:27,plaster:28,gravel:29};
module.exports=function kit(THREE){
  const groups=[], glyphs=new Map(),labels=[];
  const UNIT=new THREE.BoxGeometry(), Y=new THREE.Vector3(0,1,0);
  const P=new THREE.Vector3(),N=new THREE.Vector3(),nm=new THREE.Matrix3(),matrix=new THREE.Matrix4();
  const vec=([a,b,c])=>new THREE.Vector3(a,b,c);
  const axial=new Map();
  function group(name,range){
    assert(typeof name==='string'&&name.length>0&&Number.isFinite(range)&&range>0,name);
    const pos=[],normal=[],uv=[],paint=[],kind=[],index=[];
    let joint=null;
    function add(x,y,z,nx,ny,nz,color,material,s=0,t=0,tag=24){
      if(typeof color!=='number'||!Number.isFinite(color)||!(material in materials))throw Error(name+' invalid surface '+color+' '+material);
      pos.push(x,y,z);normal.push(nx,ny,nz);uv.push(joint??s,t);
      paint.push((color>>16)&255,(color>>8)&255,color&255,tag);kind.push(materials[material]);
    }
    function emit(shape,center,q,scale,col,mat){
      const base=pos.length/3;
      matrix.compose(center,q,scale);
      nm.getNormalMatrix(matrix);
      const {position:p,normal:n}=shape.attributes;
      for(let i=0;i<p.count;i++){
        P.fromBufferAttribute(p,i).applyMatrix4(matrix);
        N.fromBufferAttribute(n,i).applyNormalMatrix(nm);
        add(P.x,P.y,P.z,N.x,N.y,N.z,col,mat);
      }
      for(let i=0;i<shape.index.count;i++)index.push(base+shape.index.getX(i));
    }
    function box(x,y,z,w,h,d,col,mat='stone',yaw=0){
      assert(w>0&&h>0&&d>0,name+' invalid box');
      emit(UNIT,new THREE.Vector3(x,y,z),new THREE.Quaternion().setFromAxisAngle(Y,yaw),new THREE.Vector3(w,h,d),col,mat);
    }
    function span(shape,a,b,w,d,col,mat){
      const p=vec(a),q=vec(b),dir=q.clone().sub(p),h=dir.length();
      if(h<.00001)return;
      emit(shape,p.lerp(q,.5),new THREE.Quaternion().setFromUnitVectors(Y,dir.normalize()),new THREE.Vector3(w,h,d),col,mat);
    }
    function beam(a,b,w,d,col,mat='metal'){span(UNIT,a,b,w,d,col,mat)}
    function rod(a,b,r,col,mat='metal',sides=10){
      if(!axial.has(sides))axial.set(sides,new THREE.CylinderGeometry(1,1,1,sides));
      span(axial.get(sides),a,b,r,r,col,mat);
    }
    function face(a,b,c,d,col,mat='stone',region=null){
      const v=vec(b).sub(vec(a)).cross(vec(c).sub(vec(a)));
      if(v.lengthSq()<1e-18)v.copy(vec(c).sub(vec(a))).cross(vec(d).sub(vec(a)));
      if(v.lengthSq()<1e-18)return;
      v.normalize();
      const base=pos.length/3;
      const [l,bt,r,t]=region||[0,0,1,1];
      for(const [point,s,u] of [[a,l,bt],[b,r,bt],[c,r,t],[d,l,t]])
        add(...point,v.x,v.y,v.z,col,mat,s,u,region?25:24);
      index.push(base,base+1,base+2);
      if(d.some((x,k)=>x!==c[k]))index.push(base,base+2,base+3);
    }
    function label(text,x,y,z,w,h,col,yaw=0){
      const str=String(text);
      if(!glyphs.has(str))glyphs.set(str,{text:str,ratio:w/h});
      labels.push(()=>{
        const p=(u,v)=>[x+u*w*Math.cos(yaw),y+v*h,z-u*w*Math.sin(yaw)];
        face(p(-.5,-.5),p(.5,-.5),p(.5,.5),p(-.5,.5),col,'trim',glyphs.get(str).region);
      });
    }
    const item={name,range,box,beam,rod,face,label,emit,bind(index){joint=index},geometry(){
      if(!pos.length)return null;
      const geo=new THREE.BufferGeometry();
      geo.setAttribute('position',new THREE.Float32BufferAttribute(pos,3));
      geo.setAttribute('normal',new THREE.Float32BufferAttribute(normal,3));
      geo.setAttribute('paint',new THREE.Uint8BufferAttribute(paint,4,true));
      geo.setAttribute('kind',new THREE.Uint8BufferAttribute(kind,1));
      geo.setAttribute('uv',new THREE.Float32BufferAttribute(uv,2));
      geo.setIndex(index);geo.computeBoundingBox();
      return geo;
    }};
    groups.push(item);
    return item;
  }
  function finish(){
    const width=2048,height=2048,c=createCanvas(width,height),ctx=c.getContext('2d');
    const cols=2,rows=Math.max(8,Math.ceil(glyphs.size/cols));
    const step=width/cols,line=Math.floor(height/rows);
    assert(line>=48,'Sign atlas full');
    ctx.fillStyle='#fff';ctx.textAlign='center';ctx.textBaseline='alphabetic';
    ctx.font='600 128px "Microsoft YaHei","Noto Sans SC",Arial,sans-serif';
    let i=0;
    for(const row of glyphs.values()){
      const x=i%cols*step,y=Math.floor(i/cols)*line;
      const m=ctx.measureText(row.text),ascent=m.actualBoundingBoxAscent,descent=m.actualBoundingBoxDescent;
      // Preserve the sign's world aspect. A short English line previously took
      // the entire row height, forcing mip selection to blur adjacent letters.
      const rw=Math.floor(Math.min(step-40,(line-26)*row.ratio)),rh=Math.floor(rw/row.ratio);
      const mx=x+step/2,my=y+line/2;
      ctx.save();ctx.translate(mx,my);
      ctx.scale((rw-8)/Math.max(1,m.width),(rh-6)/Math.max(1,ascent+descent));
      ctx.fillText(row.text,0,(ascent-descent)/2);ctx.restore();
      row.region=[(mx-rw/2)/width,1-(my+rh/2)/height,(mx+rw/2)/width,1-(my-rh/2)/height];
      i++;
    }
    for(const place of labels)place();
    console.log('Building signs:',labels.length,'instances,',glyphs.size,'unique inscriptions');
    return {groups,canvas:c};
  }
  return {group,finish};
};
