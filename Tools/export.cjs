// Offline conversion. Only run this on a trusted checkout of the original game.
const fs=require('node:fs'), path=require('node:path'), z=require('node:zlib');
const assert=require('node:assert/strict');
const compact=require('./compact.cjs');
const THREE=require('three'), {createCanvas,loadImage}=require('@napi-rs/canvas');
const root=path.resolve(__dirname,'..'), web=path.resolve(process.argv[2]||path.join(root,'../3dcczu'));
const input=p=>fs.readFileSync(path.join(web,p)), read=p=>input(p).toString('utf8');
const json=p=>JSON.parse(read(p)), source=p=>read(p+'.js');
const gzip=id=>new Uint8Array(z.gunzipSync(input('assets/'+id+'.gz')));
const document={createElement(tag){assert.equal(tag,'canvas');return createCanvas(1,1)}};
const save=(p,data)=>fs.writeFileSync(path.join(root,p),data);
const atlas=(name,c)=>save('Assets/Campus/'+name+'.png',c.toBuffer('image/png'));
const section=(s,a,b)=>{const i=s.indexOf(a),j=s.indexOf(b,i);assert(i>=0&&j>i,a);return s.slice(i,j)};
const sceneScript=source('scene');
const api=new Function('THREE','layout','readGzip','document','places',[
  "const {PI,cos,sin,abs,min,max}=Math,atmosphere='',skyGLSL='';",
  section(sceneScript,'async function parseGeometry','async function createCampus'),
  ...['materials','residences','tower','towerSign','towerPorch','aerial','aerialGate','aerialPodium',
     'aerialGym','aerialAcademic','entrances','liberty','avatar'].map(source),
  section(source('graduates'),'const graduationYaw','function graduationContact'),
  section(source('graduates'),'async function addGraduates','const metal=new THREE.ShaderMaterial')+'return levels[1]}',
  section(source('passport'),'const walks=','function createPassport'),
  source('terrain').replace('return {move,spawn,clip,airMove','return {grid,sources,edge,trees,move,spawn,clip,airMove'),
  'return {parseGeometry,repairRingRoad,prepareCanal,replaceTower,aerialModels,towerModel,towerPoint,graduationCollision,prepareResidences,buildWalkTerrain,walkStops,makeStudent,entranceLettering,modelEntrance,modelCourt,entranceBatch,aerialSigns,addGraduates,addLiberty}'
].join('\n'))(THREE,json('assets/layout.json'),gzip,document,json('places.json'));

class Writer {
  blocks=[];
  add(b){this.blocks.push(b)}
  int(n){const b=Buffer.alloc(4);b.writeInt32LE(n);this.add(b)}
  str(s){const b=Buffer.from(s);this.int(b.length);this.add(b)}
  floats(arr){assert(arr.every(Number.isFinite));this.add(Buffer.from(new Float32Array(arr).buffer))}
  bytes(){return Buffer.concat(this.blocks)}
}
const files=new Writer(), entries=[], stats={};
const byte=f=>Math.round(Math.max(0,Math.min(1,f))*255);
const color=new THREE.Color();
// Map each source shader's private codes onto the mobile material table.
const towerSurface=[0,15,16,22,22,8,20,21,22,1,17,1,16];
const aerialSurface=[0,15,8,1,17,16,22,21,22,20,28,19];
const doorSurface=[0,15,16,1,22,22,22,22,16,1,22,22,22,15,30,31,33,28,17,22,22,34,32];
function mesh(name,geo,mode='plain',bone=-1){
  if(!geo.attributes.normal)geo.computeVertexNormals();
  const {position:p,normal:n,uv,paint,kind,dye,alloy,tint}=geo.attributes;
  const count=p.count, len=geo.index?.count??count;
  assert(count>0&&len%3===0&&Number.isInteger(count));
  // Reflect Z and reverse triangle order. The source maps already use a bottom-left UV origin.
  const b=Buffer.alloc(count*40+len*4);
  for(let i=0;i<count;i++){
    const offset=40*i;
    let tag=20,k=0;
    if(paint){
      color.fromBufferAttribute(paint,i);
      const code=Math.round(paint.getW(i)*255);
      if(mode==='bake'||mode==='detail'){tag=code;k=kind.getX(i)}
      if(mode==='tower')k=towerSurface[code];
      if(mode==='aerial')k=aerialSurface[code];
      if(mode==='door'||mode==='court'){if(code===5)tag=21;k=doorSurface[code]}
      if(mode==='rail')k=code===16?33:34;
    }else if(dye)color.fromBufferAttribute(dye,i).convertLinearToSRGB();
    else if(alloy)color.fromBufferAttribute(alloy,i).multiplyScalar(.4+.6*alloy.getW(i));
    else if(tint)color.fromBufferAttribute(tint,i);
    else color.setRGB(1,1,1);
    if(mode==='sign')tag=22;
    if(mode==='tree')tag=23;
    if(mode==='visitor')tag=24;
    if(mode==='student'||mode==='visitor'||mode==='portrait')k=geo.attributes.finish.getX(i);
    const v=[p.getX(i),p.getY(i),-p.getZ(i),n.getX(i),n.getY(i),-n.getZ(i),uv?.getX(i)??0,uv?.getY(i)??0,k];
    // Collapsed pole triangles in the original character have no defined normal.
    if(v[3]===0&&v[4]===0&&v[5]===0)v[4]=1;
    assert(v.every(Number.isFinite),name);
    for(let j=0;j<9;j++)b.writeFloatLE(v[j],offset+j*4);
    b.set([byte(color.r),byte(color.g),byte(color.b),tag],offset+36);
  }
  for(let j=0;j<len;j++){
    const index=j%3===0?j:j%3===1?j+1:j-1;
    const v=geo.index?geo.index.getX(index):index;
    assert(v<count&&v>=0,name);
    b.writeInt32LE(v,count*40+4*j);
  }
  const packed=compact(b,name,mode,bone,count);
  files.str(name);files.int(bone);files.int(packed.count);files.int(len);files.add(packed.data);
  entries.push({name,mode,vertices:packed.count,triangles:len/3,...(bone<-1?{range:-1-bone}:{})});
  stats[mode]=(stats[mode]||0)+len/3;
}

function vegetation(data){
  const tiles=new Map();
  for(let i=0;i<data.length;i+=10){
    const x=data[i]/10,z=data[i+1]/10, angle=data[i+5]/1000;
    const key=Math.floor(x/128)+'_'+Math.floor(z/128);
    if(!tiles.has(key))tiles.set(key,{p:[],uv:[],tint:[],ix:[]});
    const {p,uv,tint,ix}=tiles.get(key);
    // Two intersecting sets of baked canopy slices, grouped for frustum culling.
    for(let axis=0;axis<2;axis++)for(let j=0;j<3;j++){
      const base=p.length/3,lo=j===1?0:.25;
      for(const [u,v] of [[.125,lo],[.875,lo],[.875,.95],[.125,.95]]){
        const a=16*(u-.5),b=(j-1)*2.55;
        const dx=(axis===0?a:b)*data[i+2]/500,dz=(axis===0?b:-a)*data[i+3]/500;
        p.push(x+dx*Math.cos(angle)+dz*Math.sin(angle),(6+16*(v-.5))*data[i+4]/1200,z+dz*Math.cos(angle)-dx*Math.sin(angle));
        uv.push((data[i+6]+u*.98+.01)/6,(1-axis+(2-j+.01+v*.98)/3)/2);
        tint.push(data[i+7]/100,data[i+8]/100,data[i+9]/100);
      }
      ix.push(base,base+1,base+2,base,base+2,base+3);
    }
  }
  for(const [key,t] of tiles){
    const g=new THREE.BufferGeometry();g.setIndex(t.ix);
    for(const [a,v,size] of [['position',t.p,3],['uv',t.uv,2],['tint',t.tint,3]])g.setAttribute(a,new THREE.Float32BufferAttribute(v,size));
    mesh('Canopy '+key,g,'tree');
  }
}
function actor(){
  const a=api.makeStudent({});
  const studio=[];
  a.root.traverseVisible(o=>{
    if(o.isMesh&&['Head','Eyes'].includes(o.parent.name)){
      const part=o.parent.name, g=o.geometry.clone();
      require('./detail/portrait.cjs')({THREE,g,part});
      studio.push({g,part});
    }
  });
  assert.equal(studio.length,2);
  require("./detail/student.cjs")({a,THREE,look:-1});
  a.animate(1/60,0,.01);
  const bones=[];
  a.root.traverseVisible(obj=>{
    if(obj.isMesh&&obj.geometry.attributes.dye){
      mesh(obj.parent.name,obj.geometry,'student',bones.length);
      bones.push(obj.parent);
    }
  });
  a.root.updateMatrixWorld(true);
  const bind=bones.map(joint=>{
    const p=new THREE.Vector3(),q=new THREE.Quaternion(),s=new THREE.Vector3();
    joint.matrixWorld.decompose(p,q,s);
    return {name:joint.name,position:{x:p.x,y:p.y,z:-p.z},rotation:{x:-q.x,y:-q.y,z:q.z,w:q.w},scale:{x:s.x,y:s.y,z:s.z}};
  });
  require('./detail/motion.cjs')({a,bones,Writer,save});
  return {bind,studio};
}
function collision(t){
  const w=new Writer();w.str('WALK1');
  w.int(t.edge.length);for(const a of t.edge)w.floats(a);
  w.int(t.trees.length);for(const a of t.trees)w.floats([a.x,a.z,a.trunk,a.h]);
  for(const bucket of ['floor','solid','high']){
    const ids=new Set();
    for(const cell of t.grid.values())for(const id of cell[bucket])ids.add(id);
    w.int(ids.size);
    for(const id of ids){
      const {a,kind}=t.sources[id>>>20],i=id&1048575;
      w.floats(a.subarray(i,i+9));w.int(kind[i/3]);
    }
  }
  save('Assets/Campus/terrain.bytes',w.bytes());
}
function routes(terrain){
  const stops=api.walkStops(terrain);
  assert.equal(stops.length,27);
  const lines=[];
  let contacts=0;
  for(const s of stops){
    assert(s.id&&s.name&&Math.hypot(s.start.x-s.x,s.start.z-s.z)<35);
    const p=s.start;
    assert(Math.abs(p.y-terrain.move(p.x,p.z,p.y,0,0).y)<.001);
    for(let k=0;k<12;k++){
      const dx=12*Math.sin(k*Math.PI/6),dz=12*Math.cos(k*Math.PI/6);
      const q=terrain.move(p.x,p.z,p.y,dx,dz);
      if(Math.hypot(q.x-p.x,q.z-p.z)<11.98)contacts++;
      lines.push([p.x,p.y,p.z,dx,dz,q.x,q.y,q.z].join(' '));
    }
  }
  assert(contacts>0);
  save('Tests/routes.txt',lines.join('\n')+'\n');
  save('Assets/Campus/places.json',JSON.stringify({mapX:-320,mapZ:-336,mapSpan:1536,stops:stops.map(s=>({id:s.id,name:s.name,type:s.type,detail:s.detail,
    x:s.x,y:s.y,z:s.z,startX:s.start.x,startY:s.start.y,startZ:s.start.z,yaw:s.yaw*180/Math.PI}))},null,2));
  console.log('Landmarks',stops.length,'routes',lines.length,'contacts',contacts);
}
async function convert(){
  const {parts,instances}=await api.parseGeometry();
  api.repairRingRoad(parts);api.prepareCanal(parts);api.replaceTower(parts);
  const aerial=api.aerialModels(parts),tower=api.towerModel();
  const {entries:doors,colliders}=api.prepareResidences(THREE,parts,instances);
  const kit=require('./detail/kit.cjs')(THREE);
  const detail={THREE,api,parts,instances,aerial,colliders,group:kit.group,kit,mesh,save};
  for(const layer of ['library','bridge','gate','plaza'])require('./detail/'+layer+'.cjs')(detail);
  const bull=new THREE.Scene();
  const hull=await api.addLiberty(bull,{});
  colliders.push(hull,api.graduationCollision(),...tower.colliders,...aerial.flatMap(m=>m.colliders));
  const terrain=api.buildWalkTerrain([...parts,...colliders],instances);
  routes(terrain);collision(terrain);

  for(const {name,geo} of parts)mesh(name,geo,'bake');
  mesh('Information Centre - north facade',tower.geo,'tower');
  for(const m of aerial)mesh(m.name,m.geo,'aerial');
  const signs=new THREE.Scene();
  api.aerialSigns(signs,aerial.flatMap(m=>m.labels));
  for(const m of signs.children){atlas('Rooftops',m.material.map.image);mesh(m.name,m.geometry,'sign')}
  const {texture,regions}=api.entranceLettering();atlas('Doors',texture.image);
  for(const site of doors){
    const b=api.entranceBatch(site),glass=api.entranceBatch(site);
    api.modelEntrance(site,b,glass,regions);
    mesh('Boya entrance '+site.n,b.geometry(),'door');
    if(site.court)require('./detail/court.cjs')(detail,site,glass);
    if(site.open)mesh('Boya rail '+site.n,glass.geometry(),'rail');
  }
  const cast=await api.addGraduates();
  cast.rotateY(Math.PI+.288);cast.translate(...api.towerPoint(0,0,0));
  mesh('Graduates',cast,'statue');
  bull.updateMatrixWorld(true);
  const {mergeGeometries}=await import('three/addons/utils/BufferGeometryUtils.js');
  const sculpture=[];
  bull.traverse(o=>{
    if(!o.isMesh)return;
    const g=o.geometry.clone().applyMatrix4(o.matrixWorld);
    const u=o.material.uniforms,tex=u.baseMap.value?.image;
    const pixels=tex?.getContext('2d').getImageData(0,0,tex.width,tex.height).data;
    const c=u.tint.value.clone().convertLinearToSRGB(),{uv,position}=g.attributes;
    const tint=[];
    for(let i=0;i<position.count;i++){
      const idx=tex?4*((Math.floor(uv.getX(i)*tex.width)%tex.width+tex.width)%tex.width+
        ((Math.floor((1-uv.getY(i))*tex.height)%tex.height+tex.height)%tex.height)*tex.width):0;
      for(const [k,v] of [c.r,c.g,c.b].entries())tint.push(v*(pixels?pixels[idx+k]/255:1));
    }
    g.setAttribute('tint',new THREE.Float32BufferAttribute(tint,3));
    sculpture.push(g.index?g.toNonIndexed():g);
  });
  mesh('Gehu - Big horned bull',mergeGeometries(sculpture),'statue');
  vegetation(instances);
  const {bind,studio}=actor(),joints=bind.length;
  const visitors=require('./detail/people.cjs')({...detail,terrain,bind});
  const {groups,canvas}=kit.finish();
  atlas('Details',canvas);
  atlas('Grain',require('./detail/grain.cjs')());
  for(const group of groups){
    const geo=group.geometry();
    if(geo)mesh(group.name,geo,'detail',-Math.round(group.range)-1);
  }
  for(const {g,part} of studio)mesh('Portrait '+part,g,'portrait');
  const header=new Writer();header.str('WTU1');header.int(entries.length);
  const campus=Buffer.concat([header.bytes(),files.bytes()]);
  save('Sources/campus.bin.gz',z.gzipSync(campus,{level:6}));
  atlas('Locator',require('./detail/locator.cjs')(campus));
  const summary={stats,trees:instances.length/10,joints,visitors,entries};
  save('Sources/manifest.json',JSON.stringify(summary,null,2));
  console.log(stats,'joints',joints,'meshes',entries.length);
  for(const name of ['terrain','walls','plaza','sky']){
    const map=await loadImage(input('assets/'+name+'.webp'));
    const c=createCanvas(map.width,map.height);c.getContext('2d').drawImage(map,0,0);
    atlas(name,c);
  }
  const c=createCanvas(1536,1536);
  for(let i=0;i<2;i++)c.getContext('2d').drawImage(await loadImage(input('assets/canopy-'+i+'.webp')),0,i*768);
  atlas('Canopy',c);
  atlas('Forecourt',require('./detail/reflection.cjs')(files.bytes(),c));
}
module.exports={api,THREE};
if(require.main===module)convert().catch(e=>{console.error(e);process.exitCode=1});

