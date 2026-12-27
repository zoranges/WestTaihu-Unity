// Check the actual binary passed to Unity, including the eight shared outfits.
// A bend exposes the open end of both pieces. Weld coincident pole vertices
// before checking the gusset encloses its hinge with no unpaired edge.
const assert=require('node:assert/strict');
module.exports=function checkGussets(data,offset,count,indexCount,row,bind){
  const player=row.mode==='student',steps=player?20:12;
  let tested=0;
  for(const [bone,b] of bind.entries()){
    if(!/ (knee|elbow)$/.test(b.name)||player&&row.name!==b.name)continue;
    const label=row.name+' '+b.name;
    const start=player?[0,0,0]:[b.position.x,b.position.y,b.position.z];
    const unit=player?1:b.scale.x;
    const read=(i,k)=>data.readFloatLE(offset+i*40+4*k);
    const index=k=>data.readInt32LE(offset+count*40+k*4);
    let end=count;
    if(!player)while(end>0&&read(end-1,6)!==bone)end--;
    const first=end-steps*9;
    assert(first>0,label);
    const positions=[],key=[];
    for(let j=first;j<end;j++){
      if(!player)assert.equal(read(j,6),bone,label);
      const p=start.map((v,k)=>(read(j,k)-v)/unit);
      positions.push(p);
      const r=Math.hypot(...p);
      assert(r>5.7&&r<7.5,label+' radius '+r);
      key.push(p.map(v=>Math.round(v*1000)).join(','));
    }
    const edges=new Map();
    let faces=0;
    for(let k=0;k<indexCount;k+=3){
      const x=index(k)-first;
      if(x<0||x>=key.length)continue;
      const y=index(k+1)-first,z=index(k+2)-first;
      assert(key[y]&&key[z],label);
      const [a,b,c]=positions[x],[d,e,f]=positions[y],[g,h,i]=positions[z];
      const determinant=a*(e*i-f*h)+b*(f*g-d*i)+c*(d*h-e*g);
      assert(determinant>.01,label+' inverted face');
      for(const [u,v] of [[x,y],[y,z],[z,x]]){
        const id=key[u]+'|'+key[v];
        assert(!edges.has(id),label+' duplicate edge');
        edges.set(id,key[v]+'|'+key[u]);
      }
      faces++;
    }
    assert.equal(faces,14*steps,label);
    for(const other of edges.values())assert(edges.has(other),label+' open seam');
    tested++;
  }
  return tested;
};
