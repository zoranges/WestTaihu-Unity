'use strict';
const {Vector3}=require('three');

// Plan out-and-back walks in the original, right-handed campus coordinates.
// Reserve the entire corridor, so any playback speed or starting phase is safe.
module.exports=function paths({terrain,people}){
  const step=.72, spacing=1.08, rad=Math.PI/180;
  const contact={normal:new Vector3()};
  function ground({x,y,z}){
    // Pick the actual deck at foot height, even above the canal or another path.
    contact.kind=-1;
    terrain.clip(x,y+.05,z,x,y-.05,z,contact);
    return contact.kind;
  }
  const near=(a,b)=>(a.x-b.x)**2+(a.z-b.z)**2<spacing**2;
  const occupied=people.slice();
  const lane=({x,y,z})=>({x,y,z});
  function trial(p,angle,bend,count){
    const path=[lane(p)];
    let last=p;
    for(let i=0;i<count;i++){
      const a=angle+bend*Math.sin(i*Math.PI/count);
      const dx=step*Math.sin(a),dz=-step*Math.cos(a);
      // Use the same collision solver as the player. Reject sliding, stairs,
      // unsupported terrain, and any point where straight interpolation floats.
      let q=last;
      for(let j=1;j<=12;j++){
        q=terrain.move(q.x,q.z,q.y,dx/12,dz/12);
        if(q.falling||Math.abs(q.y-last.y)>.022||
           Math.hypot(q.x-last.x-dx*j/12,q.z-last.z-dz*j/12)>.0001||
           occupied.some(other=>other!==p&&near(other,q)))return path;
      }
      const surface=ground(q);
      if(surface<0||surface===3||surface===4)break;
      path.push(lane(q));
      last=q;
    }
    return path;
  }
  // Interleave the source's geographically sorted groups. Avoid moving pairs
  // already standing together, people on lawns, and the figures on stair treads.
  const candidates=people.map((p,i)=>({p,i,order:(i*.61803398875)%1}));
  candidates.sort((a,b)=>a.order-b.order);
  let left=Math.round(people.length/2);
  for(const {p,i} of candidates){
    if(!left)break;
    const surface=ground(p);
    if(surface<=0||surface===3||surface===4||people.some(o=>p!==o&&near(p,o)))continue;
    const count=14+(i*7)%12, bend=((i*13)%17-8)*rad;
    // Keep bridge traffic roughly parallel to the parapets. Elsewhere,
    // prefer the authored facing, then try the other end of the same lane.
    const bridge=contact.name.startsWith('Canal |');
    const offsets=bridge?[0,8,-8,180,172,188]:[0,12,-12,26,-26,180,165,195,42,-42,145,215];
    let best=[];
    for(const offset of offsets){
      const path=trial(p,(p.yaw+offset)*rad,bend,count);
      if(path.length>best.length)best=path;
      if(best.length>=Math.max(10,.75*count))break;
    }
    if(best.length<8)continue;
    p.path=best;
    p.yaw=Math.atan2(best[1].x-p.x,p.z-best[1].z)/rad;
    occupied.push(...best.slice(1));
    left--;
  }
};
