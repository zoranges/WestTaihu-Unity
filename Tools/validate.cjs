const fs=require('node:fs'),path=require('node:path'),z=require('node:zlib'),assert=require('node:assert/strict');
process.chdir(path.resolve(__dirname,'..'));
const read=f=>fs.readFileSync(f), json=f=>JSON.parse(read(f));
const {entries,joints,trees,visitors}=json('Sources/manifest.json');
const {people,bind}=json('Sources/visitors.json');
assert.equal(bind.length,joints);
assert.deepEqual(bind.map(b=>b.name),entries.filter(r=>r.mode==='student').map(r=>r.name));
for(const b of bind){
 assert(Object.values(b.position).every(Number.isFinite));
 assert(Math.abs(Math.hypot(...Object.values(b.rotation))-1)<1e-5);
 assert(Object.values(b.scale).every(s=>s>0&&s<.1));
}
const walking=people.filter(p=>p.path?.length).length;
assert(walking>0&&walking<visitors);
assert.equal(visitors,91);assert(Array.isArray(people));assert.equal(people.length,visitors);
const segments=[];
const outfits=new Set(),templates={close:new Map(),distant:new Map()};
for(const [j,{x,y,z,yaw,scale,look}] of people.entries()){
 const id='Visitor '+j;
 assert([x,y,z,yaw,scale].every(Number.isFinite),id);
 assert(x>=0&&x<=1024&&z>=0&&z<=1024&&y>=-5&&y<=20,id+' position');
 assert(Math.abs(yaw)<=180&&scale>=.5&&scale<=1.5,id+' transform');
 assert(Number.isInteger(look)&&look>=0&&look<8,id+' look');
 if(people[j].path){
   const lane=people[j].path;
   assert(lane.length>=8);
   for(const [n,p] of lane.entries()){
     const prev=n?lane[n-1]:people[j];
     assert([p.x,p.y,p.z].every(Number.isFinite)&&Math.abs(p.y-prev.y)<=.023);
     assert(Math.abs(Math.hypot(p.x-prev.x,p.z-prev.z)-(n?.72:0))<.0001,id+' step');
     if(n)segments.push([prev.x,prev.y,prev.z,p.x,p.y,p.z].join(' '));
   }
 }
 outfits.add(look);
}
assert.equal(outfits.size,8);
fs.mkdirSync('Logs',{recursive:true});
fs.writeFileSync('Logs/visitor-segments.txt',segments.join('\n')+'\n');
assert.equal(entries.filter(row=>row.name==='Scale figures').length,1);
const data=z.gunzipSync(read('Sources/campus.bin.gz'));
const playerMeshes=new Map();
let i=0;
function int(){const v=data.readInt32LE(i);i+=4;return v}
function str(){const n=int();i+=n;return data.toString('utf8',i-n,i)}
assert.equal(str(),'WTU1');assert.equal(int(),entries.length);
let bones=0,count=0,plants=0,gussets=0;
for(const row of entries){
 assert.equal(str(),row.name);
 const bone=int(),n=int(),len=int();
 const detail=row.mode==='detail',visitor=row.mode==='visitor';
 if(detail)assert(Number.isInteger(row.range)&&row.range>0,row.name+' range');
 if(row.range)assert((detail||row.mode==='court')&&Number.isInteger(row.range)&&row.range>0);
 assert.equal(bone,row.range?-1-row.range:row.mode==='student'?bones++:-1,row.name);
 assert.equal(n,row.vertices);assert.equal(len,row.triangles*3);
 assert(n>0&&len>0&&len%3===0,row.name);
 if(visitor||row.name.startsWith('Visitor ')){
  const match=/^Visitor (close|distant) ([0-7])$/.exec(row.name);
  assert(match,row.name);
  const [,lod,id]=match;
  assert.equal(row.mode,lod==='close'?'visitor':'detail',row.name);
  assert(!templates[lod].has(+id),row.name+' duplicate');
  templates[lod].set(+id,row.triangles);
 }
 if(row.mode==='tree')plants+=n/24;
 count+=len/3;
 if(row.mode==='student')playerMeshes.set(bone,{name:row.name,offset:i,n,len});
 if(row.mode==='student'||visitor)gussets+=require('./check-hinges.cjs')(data,i,n,len,row,bind);
 const skin=row.name.startsWith("Visitor ")?new Uint8Array(n):null;
 for(let v=0;v<n;v++){
  for(let k=0;k<9;k++)assert(Number.isFinite(data.readFloatLE(i+4*k)));
  if(row.mode==='court'||row.mode==='rail'){
   const code=data.readFloatLE(i+32);
   assert(row.mode==='rail'?code===33||code===34:code!==33&&code!==34,row.name+' pane grouping');
 }
 if(detail||visitor||row.mode==='student'||row.mode==='portrait'){
   const normal=Math.hypot(data.readFloatLE(i+12),data.readFloatLE(i+16),data.readFloatLE(i+20));
   const kind=data.readFloatLE(i+32),tag=data[i+39];
   assert(Math.abs(normal-1)<.001,row.name+' normal');
   if(row.name.startsWith('Visitor ')){
     const joint=data.readFloatLE(i+24);
     assert(Number.isInteger(joint)&&joint>=0&&joint<joints,row.name+' skin');
     skin[v]=joint;
   }
   if(visitor||row.mode==='student'||row.mode==='portrait')assert([25,35,36,37,38,39,40,41,42,43,44].includes(kind),row.name+' finish');
   else assert(Number.isInteger(kind)&&(kind===1||kind>=15&&kind<=29),row.name+' material');
   assert((row.mode==='student'||row.mode==='portrait')?tag===20:tag===24||tag===25,row.name+' tag');
   if(tag===25){
    const u=data.readFloatLE(i+24),vCoord=data.readFloatLE(i+28);
    assert(u>=0&&u<=1&&vCoord>=0&&vCoord<=1,row.name+' sign UV');
   }
  }
  i+=40;
 }
 let owner;
 for(let k=0;k<len;k++){
   const index=int();assert(index>=0&&index<n);
   if(skin){
     if(k%3===0)owner=skin[index];
     else assert.equal(skin[index],owner,row.name+' split triangle');
   }
 }
 if(skin)assert(new Set(skin).size>=(visitor?20:13),row.name+' articulation');
}
for(const part of ['Head','Eyes']){
 const hi=entries.find(r=>r.name==='Portrait '+part),lo=entries.find(r=>r.name===part);
 assert(hi.mode==='portrait'&&lo.mode==='student'&&hi.triangles>2*lo.triangles&&hi.vertices<65536,part);
}
assert.equal(gussets,36,'Four sealed hinges on the player and every close outfit');
assert.equal(entries.filter(e=>e.mode==='court').length,27);
assert.equal(entries.filter(e=>e.mode==='rail').length,11);
assert.equal(i,data.length);assert.equal(bones,joints);assert.equal(plants,trees);
for(const id of outfits){
 assert(templates.close.has(id)&&templates.distant.has(id),'Missing visitor template '+id);
 assert(templates.close.get(id)>templates.distant.get(id),'Visitor LOD '+id);
}
const a=read('Assets/Campus/motion.bytes'),frames=a.readInt32LE(4);
assert.equal(a.readInt32LE(),bones);assert.equal(frames,80);
assert.equal(a.length,8+40*bones*frames*4);
require('./check-cloth.cjs')(data,playerMeshes,a);
for(let k=8;k<a.length;k+=40){
 const sample=Array.from({length:10},(_,j)=>a.readFloatLE(k+4*j));
 assert(sample.every(Number.isFinite));
 assert(Math.abs(Math.hypot(...sample.slice(3,7))-1)<.0001);
 assert(sample.slice(7).every(s=>s>0&&s<.1));
}
const {stops,mapX,mapZ,mapSpan}=json('Assets/Campus/places.json');
function withinPlan(x,z){
 const u=x-mapX,v=z-mapZ;
 assert(Math.min(u,v,mapSpan-u,mapSpan-v)>=100,'Locator edge clipped at '+[x,z]);
}
const walkBounds=read('Assets/Campus/terrain.bytes');
for(let k=0;k<walkBounds.readInt32LE(9)*2;k++)
 withinPlan(walkBounds.readFloatLE(13+8*k),walkBounds.readFloatLE(17+8*k));
for(const p of stops){ withinPlan(p.startX,p.startZ);withinPlan(p.x,p.z) }
assert.equal(stops.length,27);
assert.equal(new Set(stops.map(p=>p.id)).size,27);
assert(stops.every(p=>p.detail&&p.name&&[p.startX,p.startY,p.startZ,p.x,p.y,p.z,p.yaw].every(Number.isFinite)));
assert.equal(stops[0].startX,384);assert.equal(stops[0].startZ,698);
console.log({meshes:entries.length,triangles:count,bones,frames,trees,visitors,walking,gussets,stops:stops.length});

