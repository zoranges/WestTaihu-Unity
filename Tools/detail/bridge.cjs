// The four 31 m crossings share the baked landing and post grid. The mobile
// close-up pass adds stone profiles, inset panels and fittings; ornamental
// dimensions are estimates. Coordinates here are in the original campus frame.
const crossings = [
  [364,16,'文思桥','WENSI BRIDGE'],
  [411,16,'文亨桥','WENHENG BRIDGE'],
  [161,13,'文汇桥','WENHUI BRIDGE'],
  [608,13,'文在桥','WENZAI BRIDGE']
];
const mid=755, limestone=0xe3dfd2, coping=0xf2efdf, sand=0xbdb7a9;
const metal=0x445058, dark=0x29353c, brass=0xb39157, steel=0xa2aeb0;

function seatPaint(parts){
  // The original crossings project 1.60 m past the abrupt end of the deck
  // (and 45 cm above the approach). Move the 7 strips at either end as whole
  // quads before terrain extraction so render and foot contact stay together.
  const canal=parts.find(p=>p.name.startsWith('Canal |'));
  if(!canal)throw new Error('Canal geometry missing');
  const {position,kind}=canal.geo.attributes;
  let count=0;
  for(let i=0;i<position.count;i+=3){
    if(kind.getX(i)!==12 || Math.abs(position.getY(i)-.61)>.001)continue;
    const center=(position.getZ(i)+position.getZ(i+1)+position.getZ(i+2))/3-mid;
    const x=position.getX(i);
    if(Math.abs(Math.abs(center)-16)>.4||!crossings.some(([cx])=>Math.abs(x-cx)<4))continue;
    for(let j=i;j<i+3;j++)position.setZ(j,position.getZ(j)-Math.sign(center)*1.9);
    count++;
  }
  if(count!==4*2*7*2)throw new Error('Unexpected bridge paint layout: '+count);
  position.needsUpdate=true;
  canal.geo.computeBoundingSphere();
}

// Square frustum with a pitched or bevelled perimeter. End faces are covered
// by the adjacent courses of the base, coping or lantern.
function profile(g,x,z,bottom,top,base,cap,color,finish='stone'){
  const loop=(y,s)=>[[x-s,y,z-s],[x-s,y,z+s],[x+s,y,z+s],[x+s,y,z-s]];
  const lo=loop(bottom,base/2),hi=loop(top,cap/2);
  for(let i=0;i<4;i++){
    const j=(i+1)%4;
    g.face(lo[i],lo[j],hi[j],hi[i],color,finish);
  }
}

function lantern(g,x,z){
  // Short bronze lantern on the existing pier, out of the footpath.
  const band=(y,w,h,color)=>g.box(x,y,z,w,h,w,color,'metal');
  band(1.993,.258,.064,dark);
  profile(g,x,z,2.025,2.16,.222,.135,metal,'metal');
  band(2.16,.164,.034,brass);
  profile(g,x,z,2.177,2.814,.119,.088,metal,'metal');
  band(2.815,.146,.072,dark);
  band(2.857,.188,.021,brass);
  profile(g,x,z,2.867,2.967,.157,.346,metal,'metal');
  band(2.982,.388,.051,dark);
  g.box(x,3.22,z,.288,.442,.288,0xffe6b4,'light');
  for(const s of [-1,1])for(const t of [-1,1]){
    g.box(x+s*.149,3.22,z+t*.149,.028,.45,.028,dark,'metal');
  }
  band(3.328,.312,.022,metal);
  band(3.451,.377,.048,metal);
  band(3.485,.434,.026,brass);
  profile(g,x,z,3.498,3.608,.434,.107,metal,'metal');
  band(3.616,.125,.029,dark);
}

// Shallow dressed-stone panel, visible from both the water and the path.
// Recess the central field into a sloped double reveal, leaving a drip edge.
function panel(g,x,n,z){
  const ring=(d,w,h)=>[
    [x+n*d,1.08-h,z-w],[x+n*d,1.08-h,z+w],
    [x+n*d,1.08+h,z+w],[x+n*d,1.08+h,z-w]
  ];
  const edge=ring(.101,1.037,.25),rim=ring(.146,.991,.215),field=ring(.116,.936,.164);
  for(let i=0;i<4;i++){
    const j=(i+1)%4;
    g.face(edge[i],edge[j],rim[j],rim[i],limestone);
    g.face(rim[i],rim[j],field[j],field[i],sand);
  }
  g.face(...field,0xd6d1c3);
  // Central lozenge formed from four facets of the same stone.
  const p=(u,v,d)=>[x+n*d,1.08+v,z+u];
  for(const s of [-1,1])for(const t of [-1,1]){
    g.face(p(s*.31,0,.115),p(0,t*.136,.115),p(0,t*.060,.153),p(s*.15,0,.153),limestone);
  }
  g.face(p(-.15,0,.153),p(0,.06,.153),p(.15,0,.153),p(0,-.06,.153),0xc9c1ae);
}

function plaque(g,x,n,name,en){
  // Preserve the existing name and placement with a higher-resolution inset.
  const xx=d=>x+n*d;
  const yaw=n*Math.PI/2;
  g.box(xx(.236),1.183,mid,.079,.819,3.575,limestone);
  g.box(xx(.286),1.183,mid,.026,.752,3.457,0xfff3dc);
  for(const sign of [-1,1]){
    g.box(xx(.305),1.183+sign*.37,mid,.027,.023,3.48,brass,'metal');
    g.box(xx(.304),1.183,mid+sign*1.73,.03,.724,.025,brass,'metal');
    for(const t of [-1,1]){
      g.rod([xx(.29),1.183+t*.287,mid+sign*1.63],[xx(.325),1.183+t*.287,mid+sign*1.63],.027,brass,'metal',8);
    }
  }
  g.label(name,xx(.31),1.266,mid,2.1,.413,0x692d28,yaw);
  g.label(en,xx(.31),.934,mid,1.68,.109,0x704f37,yaw);
}

function deck(g,cx,w){
  // A slip-resistant light coping and a darker curb, following the existing
  // narrow raised strips. Tile tops sit above the imported 0.6205 m walkway.
  for(const s of [-1,1]){
    const edge=cx+s*w/2,inner=dx=>edge-s*dx;
    g.box(inner(2.018),.617,mid,.16,.059,30.94,0x989489);
    g.box(inner(1.947),.634,mid,.043,.034,30.94,sand);
    for(let i=0;i<31;i++){
      const z=740+i;
      g.box(inner(1.345),.626,z,1.143,.028,.979,[0xd9d3c2,0xccc8b9,0xd5d0c2,0xd4cdbf][i%4]);
      g.box(inner(.255),.588,z,.482,.056,.985,limestone);
    }
    for(const offset of [-10,10]){
      const x=inner(1.32),z=mid+offset;
      g.box(x,.643,z,.59,.017,.38,metal,'metal');
      for(let i=-4;i<=4;i++)g.box(x+i*.06,.654,z,.026,.013,.312,dark,'metal');
    }
    // Edge fascia, drip moulding and bearing blocks below deck level.
    g.box(edge,.481,mid,.107,.123,30.96,limestone);
    g.box(edge,.381,mid,.064,.067,30.93,0x786f5d);
    for(const offset of [-12.2,-6.25,0,6.25,12.2]){
      g.box(edge,.219,mid+offset,.202,.366,.484,0xaea796);
      g.box(edge,.372,mid+offset,.247,.082,.642,0xcfc9b9);
    }
  }
  for(const sign of [-1,1]){
    const z=mid+sign*12.24;
    g.box(cx,.594,z,w-4.26,.02,.158,dark,'asphalt');
    for(const t of [-1,1])g.box(cx,.603,z+t*.061,w-4.27,.014,.037,steel,'metal');
  }
}

function balustrade(g,cx,w,s,name,en){
  const x=cx+s*(w*.5-.46),inner=dx=>x-s*dx;
  // 13 piers at 2.5 m pitch, centered over the baked 320 mm shafts.
  for(let i=-6;i<=6;i++){
    const z=mid+i*2.5;
    g.box(x,1.877,z,.422,.044,.414,sand);
    profile(g,x,z,1.899,1.963,.423,.319,coping);
    g.box(x,1.964,z,.325,.022,.325,limestone);
    if(i===0)continue; // carved name panel occupies the central bay
    g.box(x,.775,z,.422,.183,.454,sand);
    g.box(x,.876,z,.397,.061,.412,limestone);
    g.box(x,1.178,z,.349,.536,.342,limestone);
    g.box(x,1.416,z,.4,.07,.384,limestone);
    g.box(x,1.715,z,.413,.051,.427,sand);
    if(Math.abs(i)===6||Math.abs(i)===3)lantern(g,x,z);
    // Tubular handrail with bent supporting arms and post collars.
    const a=[inner(.165),1.473,z],b=[inner(.292),1.473,z];
    g.rod(a,b,.027,metal,'metal',8);
    g.rod(b,[b[0],1.586,z],.023,metal,'metal',8);
    g.rod([b[0],1.586,z-.038],[b[0],1.586,z+.038],.053,brass,'metal',10);
  }
  for(const side of [-1,1]){
    const from=mid+side*1.85,end=mid+side*15.13;
    g.rod([inner(.292),1.586,from],[inner(.292),1.586,end],.04,steel,'metal',10);
    for(const z of [from,end])g.rod([inner(.292),1.586,z],[inner(.143),1.586,z],.04,steel,'metal',10);
  }
  for(const n of [-s,s]){
    for(let i=-6;i<6;i++){
      const offset=(i+.5)*2.5;
      if(Math.abs(offset)>1.76)panel(g,x,n,mid+offset);
      g.box(x+n*.194,1.658,mid+offset,.034,.036,2.119,sand);
      g.box(x+n*.208,1.508,mid+offset,.03,.041,2.131,limestone);
    }
    plaque(g,x,n,name,en);
  }
}

function shore(g,cx,s){
  const z=mid+s*11;
  // The 3 m grid matches the concrete posts on platforms at each bank.
  for(let i=-7;i<=7;i++){
    const x=cx+i*3;
    g.box(x,.498,z,.312,.199,.339,sand);
    g.box(x,1.652,z,.279,.06,.286,limestone);
    g.box(x,1.697,z,.203,.04,.201,coping);
    if(i===-7||i===7){
      g.box(x,1.828,z,.145,.228,.149,0xffe6be,'light');
      g.box(x,1.953,z,.217,.044,.211,metal,'metal');
    }
  }
  // Polish the rail above the existing square cap. No new objects on the path.
  g.rod([cx-21.43,1.687,z],[cx+21.43,1.687,z],.044,steel,'metal',10);
  g.box(cx,.307,z-s*.348,46,.107,.117,0x786e60);
}

function approach(g,cx,w,s,ground,floors){
  // Stop short of the cross-street paint at 4.395 m. The two wider southern
  // approaches narrow and bend towards the actual centres of the access roads.
  const run=s<0?4.25:6.2, narrow=s>0&&w===16;
  const center=t=>cx+(narrow?(cx===364?-1:1)*t:0);
  const width=t=>w/2-(narrow?1.32*t:0), z=t=>mid+s*(15.5+t*run);
  const x=(u,t)=>center(t)+u*width(t)/(w/2);
  const surface=(u)=>ground.support(x(u,1),z(1),.2)+.003;
  const end=surface(1),lane=w/2-2.098;
  if(end<.16||end>.17)throw Error('Unexpected approach road at '+cx+' / '+s);
  const height=(t,h,e)=>h+(e-h)*t;
  const pt=(u,t,y)=>[x(u,t),y,z(t)];
  function strip(a,b,t,r,h,y,color,material){
    const q=[pt(a,t,h),pt(a,r,y),pt(b,r,y),pt(b,t,h)];
    if((b-a)*s<0)q.reverse();
    g.face(...q,color,material);
  }
  // The walk solver indexes horizontal triangles only. Each strip uses the
  // midpoint of the visual grade and shares boundaries with both neighbours.
  function walk(a,b,h,y){
    const n=Math.ceil((h-y)/.05);
    for(let i=0;i<n;i++){
      const t=i/n,r=(i+1)/n,v=height((t+r)/2,h,y);
      const A=pt(a,t,v),B=pt(a,r,v),C=pt(b,r,v),D=pt(b,t,v);
      floors.push(...A,...B,...C,...A,...C,...D);
    }
  }
  strip(-lane,lane,0,1,.59,end,0x596368,'asphalt');
  walk(-lane,lane,.59,end);
  for(const side of [-1,1]){
    const edge=side*w/2,inner=side*lane;
    const tip=surface(edge-side*.48);
    strip(inner-side*.22,inner-side*.10,0,1,.597,end+.007,0xe9e6d8,'trim');
    walk(inner,edge,.617,tip);
    const n=Math.round(run);
    for(let i=0;i<n;i++){
      const t=i/n,r=(i+1)/n,h=height(t,.64,tip),y=height(r,.64,tip);
      strip(inner,inner+side*.16,t,r,h,y,0x989489,'stone');
      strip(inner+side*.16,edge,t,r,h,y,[0xd9d3c2,0xccc8b9,0xd5d0c2,0xd4cdbf][i%4],'stone');
    }
    // Return the stone to the asphalt on the inside and below grade outside.
    g.face(pt(inner,0,.64),pt(inner,1,Math.max(tip,end)),pt(inner,1,Math.min(tip,end)-.006),pt(inner,0,.58),sand);
    g.face(pt(edge,0,.64),pt(edge,1,tip),pt(edge,1,-.02),pt(edge,0,-.02),sand);
  }
}

module.exports=function({parts,group,api,THREE,colliders}){
  seatPaint(parts);
  const ground=api.buildWalkTerrain(parts,[]),floors=[];
  for(const [x,w,name,en] of crossings){
    const g=group(en,185);
    deck(g,x,w);
    for(const s of [-1,1]){
      balustrade(g,x,w,s,name,en);
      approach(g,x,w,s,ground,floors);
    }
  }
  const geo=new THREE.BufferGeometry();
  geo.setAttribute('position',new THREE.Float32BufferAttribute(floors,3));
  geo.setAttribute('kind',new THREE.Uint8BufferAttribute(new Uint8Array(floors.length/3).fill(2),1));
  colliders.push({name:'Canal | bridge approaches',geo});
  for(const cx of [246,325,455,536]){
    const g=group('Canal landings '+cx,135);
    for(const s of [-1,1])shore(g,cx,s);
  }
};

