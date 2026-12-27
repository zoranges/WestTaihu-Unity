'use strict';
// Verify the indexed outer garment, separately from the closed hinge liners.
// The input is the reflected, packed geometry that CampusBuild imports.
const assert=require('node:assert/strict');
const fs=require('node:fs');
const source=file=>fs.readFileSync(file,'utf8').replace(/\s+/g,'');
const distance=(a,b)=>Math.hypot(a[0]-b[0],a[1]-b[1],a[2]-b[2]);
const normalize=a=>{const r=Math.hypot(...a);return a.map(x=>x/r)};
const inverse=([x,y,z,w])=>[-x,-y,-z,w];
function multiply([x,y,z,w],[a,b,c,d]){
  return [w*a+x*d+y*c-z*b,w*b+y*d+z*a-x*c,w*c+z*d+x*b-y*a,w*d-x*a-y*b-z*c];
}
function rotate([x,y,z,w],[a,b,c]){
  const u=y*c-z*b+w*a,v=z*a-x*c+w*b,t=x*b-y*a+w*c;
  return [a+2*(y*t-z*v),b+2*(z*u-x*t),c+2*(x*v-y*u)];
}

function rim(data,{name,offset,n,len},pivot){
  const get=(i,k)=>data.readFloatLE(offset+40*i+4*k);
  const index=i=>data.readInt32LE(offset+40*n+4*i);
  // The final 9 x 20 vertices of each lower piece are the separate liner
  // checked by check-hinges.cjs. Its pole duplicates are not cut edges.
  const limit=pivot===0?n-9*20:n;
  const onCut=i=>i<limit&&Math.abs(get(i,1)-pivot)<1e-4;
  const edges=new Map();
  for(let j=0;j<len;j+=3)for(let k=0;k<3;k++){
    const a=index(j+k),b=index(j+(k+1)%3);
    if(!onCut(a)||!onCut(b))continue;
    const key=Math.min(a,b)*n+Math.max(a,b);
    assert(!edges.has(key),name+' cut edge is capped or duplicated');
    edges.set(key,[a,b]);
  }
  assert.equal(edges.size,32,name+' rim edges');
  const next=new Map(edges.values());
  assert.equal(next.size,32,name+' rim winding');
  // Walk the indices, starting at +X. Opposite halves must be wound oppositely.
  const start=[...next.keys()].reduce((a,b)=>get(a,0)>get(b,0)?a:b);
  const seen=new Set(),points=[];
  let i=start;
  while(next.has(i)&&!seen.has(i)){
    seen.add(i);
    const p=[get(i,0),get(i,1),get(i,2)],normal=[get(i,3),get(i,4),get(i,5)];
    const radius=Math.hypot(p[0],p[2]);
    assert(radius>5.7&&radius<7.6,name+' cut radius at '+i);
    assert(distance(normal,[p[0]/radius,0,p[2]/radius])<1e-5,name+' radial normal at '+i);
    assert.equal(get(i,8),25,name+' cloth material');
    points.push({p,normal,paint:data.readUInt32LE(offset+40*i+36)});
    i=next.get(i);
  }
  assert(i===start&&points.length===32,name+' must form a single closed loop');
  return points;
}

module.exports=function checkCloth(data,meshes,motion){
  const shader=source('Assets/Shaders/Campus.shader');
  const editor=source('Assets/Editor/CampusBuild.cs');
  const runtime=source('Assets/Scripts/CampusGame.cs');
  // Fail closed if the shader's signed channel or half-angle contract changes.
  const pivots=shader.match(/floatpivot=slot>0\?\(channel<2\?(-[\d.]+):(-[\d.]+)\):0;/);
  assert(pivots&&shader.includes('channel=(int)abs(slot)-1')&&shader.includes('bendFabric(pos,n,v.kind.y)'),'Cloth channels');
  assert(shader.includes('p+2*cross(q.xyz,cross(q.xyz,p)+q.w*p)')&&
    shader.includes('.5*(1-smoothstep(.1,13,abs(p.y-pivot)))')&&
    shader.includes('normalize(float4(joint.xyz*(slot>0?t:-t),lerp(1,joint.w,t)))')&&
    shader.includes('p.y-=pivot;p=rotateCloth(p,q);p.y+=pivot;n=rotateCloth(n,q);'),'Cloth bend changed: update CPU check');
  const assignment=editor.match(/intbend=boneswitch\{([^}]+)\}/);
  assert(assignment&&editor.includes('type[j].y=bend;')&&editor.includes('mesh.uv2=type;'),'Cloth UV2 assignment');
  const slots=new Map([...assignment[1].matchAll(/(\d+)=>(-?\d+)/g)].map(m=>[+m[2],+m[1]]));
  const pairs=runtime.match(/upper=\{([\d,]+)\},lower=\{([\d,]+)\}/);
  assert(pairs&&runtime.includes('Quaternion.Inverse(joints[upper[i]].localRotation)*joints[lower[i]].localRotation'),
    'Cloth relative rotations');
  const upper=pairs[1].split(',').map(Number),lower=pairs[2].split(',').map(Number);
  const bones=motion.readInt32LE(0),frames=4*motion.readInt32LE(4);
  function pose(frame,bone){
    const f=k=>motion.readFloatLE(8+40*(frame*bones+bone)+4*k);
    assert(f(7)===f(8)&&f(8)===f(9),'Cloth requires uniform scale');
    return {p:[f(0),f(1),f(2)],q:normalize([f(3),f(4),f(5),f(6)]),scale:f(7)};
  }
  let gap=0,error=0;
  for(let j=0;j<4;j++){
    const label=(j%2?'Right ':'Left ')+(j<2?'elbow':'knee');
    const pivot=Math.fround(+pivots[j<2?1:2]),u=upper[j],l=lower[j];
    assert.equal(slots.get(j+1),u,label+' upper shader slot');
    assert.equal(slots.get(-j-1),l,label+' lower shader slot');
    assert.equal(meshes.get(l).name,label);
    assert.equal(meshes.get(u).name,label.replace('elbow','shoulder').replace('knee','hip'));
    const top=rim(data,meshes.get(u),pivot),bottom=rim(data,meshes.get(l),0);
    bottom.reverse();bottom.unshift(bottom.pop());
    for(let k=0;k<32;k++){
      const a=top[k],b=bottom[k];
      assert(distance([a.p[0],a.p[1]-pivot,a.p[2]],b.p)<1e-5,label+' point '+k);
      assert(distance(a.normal,b.normal)<1e-5,label+' normal '+k);
      assert.equal(a.paint,b.paint,label+' tint '+k);
    }
    // At the rim smoothstep is zero, so each side gets exactly half the
    // relative rotation. Compare results in metres after each bone transform.
    for(let frame=0;frame<frames;frame++){
      const a=pose(frame,u),b=pose(frame,l);
      let q=multiply(inverse(a.q),b.q);
      if(q[3]<0)q=q.map(x=>-x);
      const half=normalize([q[0],q[1],q[2],1+q[3]]);
      const qa=multiply(a.q,half),qb=multiply(b.q,inverse(half));
      const pivotShift=rotate(a.q,[0,pivot*a.scale,0]);
      for(let k=0;k<32;k++){
        const x=top[k],y=bottom[k];
        const pa=rotate(qa,[x.p[0],x.p[1]-pivot,x.p[2]]).map((v,i)=>a.p[i]+pivotShift[i]+a.scale*v);
        const pb=rotate(qb,y.p).map((v,i)=>b.p[i]+b.scale*v);
        gap=Math.max(gap,distance(pa,pb));
        error=Math.max(error,distance(rotate(qa,x.normal),rotate(qb,y.normal)));
        assert(gap<1e-6&&error<1e-5,label+' frame '+frame+' point '+k+' gap='+gap+' normal error='+error);
      }
    }
  }
  console.log('Cloth: 4 x 32 rim pairs, '+frames+' poses, max gap '+(gap*1000).toFixed(6)+' mm, normal delta '+error.toExponential(2));
};
