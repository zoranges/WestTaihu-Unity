// Recover the individual placements from the artist's scale figures. Store each
// sculpted outfit only once, even when the same pose is seen on different paths.
module.exports=function people({api,THREE,parts,terrain,mesh,save,kit,bind}){
  const fig=parts.find(p=>p.name==='Scale figures').geo.attributes.position;
  const starts=[0], people=[];
  for(let i=3;i<fig.count;i+=3){
    if(Math.hypot(fig.getX(i)-fig.getX(i-1),fig.getZ(i)-fig.getZ(i-1))>1.2)starts.push(i);
  }
  starts.push(fig.count);
  const palettes=[
    [0xd4e0ed,0x5482a7,0x334860,0x211f29],[0xa45648,0xdfc4a6,0x343946,0x332225],
    [0x426675,0xa1c9c7,0x1f2c39,0x211f20],[0xede1ce,0xa18374,0x504542,0x311d18],
    [0x707884,0xabb2bf,0x1b2931,0x2e2524],[0xe5b769,0x664d41,0x354152,0x2f231e],
    [0x3b546d,0x768ca0,0x2f3c4c,0x201a21],[0x91b6a5,0xece2ce,0x48434c,0x201c18]
  ];
  function midpoint(start,count){
    const box=new THREE.Box3(),p=new THREE.Vector3();
    for(let i=start;i<start+count;i++)box.expandByPoint(p.fromBufferAttribute(fig,i));
    return box;
  }
  for(let i=0;i<starts.length-1;i++){
    const a=starts[i],n=starts[i+1]-a;
    if(n!==504&&n!==540)throw Error('Changed placement topology');
    const b=midpoint(a,n), center=midpoint(a+360,72).getCenter(new THREE.Vector3());
    const L=midpoint(a+108,36).getCenter(new THREE.Vector3());
    const R=midpoint(a+288,36).getCenter(new THREE.Vector3());
    let yaw=Math.atan2(R.z-L.z,R.x-L.x)*180/Math.PI;
    const {x,z}=center, y=terrain.support(x,z,b.min.y+.075);
    const scale=(b.max.y-b.min.y)/1.765;
    people.push({x,y,z,yaw,scale,look:(i*5+Math.floor(i/7))%palettes.length});
  }
  require('./routes.cjs')({terrain,people,parts});
  save('Sources/visitors.json',JSON.stringify({bind,people},null,2));
  const joint=name=>{
    const id=bind.findIndex(b=>b.name===(name==='Ponytail'?'Head':name));
    if(id<0)throw Error('Missing student joint '+name);
    return id;
  };
  for(const [i,[shirt,trim,pants,hair]] of palettes.entries()){
    const pony=i===1||i===4||i===7,cap=i===0||i===6;
    const skin=[0xcb9069,0xe4b591,0xc98d67,0xe3ae85][i%4];
    const a=api.makeStudent({},{local:true,shirt,trim,pants,hair,skin,pony,cap,glasses:i===2||i===4});
    require('./student.cjs')({a,THREE,look:i});
    // All outfits use the same neutral pose. Vertex UV.x stores the owning
    // joint until Unity converts it into a rigid skin weight.
    a.animate(1/60,0,.01);
    a.root.updateMatrixWorld(true);
    const buf={position:[],normal:[],tint:[],index:[],uv:[],finish:[]};
    const pack=[0x39495c,0x5e4034,0x294850,0x7e6c4e,0x73394a,0x465463,0x455349,0x69585d][i];
    const fabric=new THREE.Color(pack),base=new THREE.Color(0x4d6972);
    for(const channel of ['r','g','b'])fabric[channel]/=base[channel];
    const unif=new THREE.Color(shirt),c=new THREE.Color();
    a.root.traverseVisible(o=>{
      if(!o.isMesh)return;
      const geom=o.geometry.clone().applyMatrix4(o.matrixWorld);
      const {position:p,normal:n,dye,finish}=geom.attributes;
      const id=joint(o.parent.name);
      const start=buf.position.length/3;
      for(let j=0;j<p.count;j++){
        if(dye.getX(j)<0)c.copy(unif).multiplyScalar(-dye.getX(j));
        else c.fromBufferAttribute(dye,j);
        if(o.parent.name==='Daypack'&&c.r<c.b&&c.b<.55)c.multiply(fabric);
        c.convertLinearToSRGB();
        buf.tint.push(c.r,c.g,c.b);
        buf.uv.push(id,0);buf.finish.push(finish.getX(j));
        buf.position.push(p.getX(j),p.getY(j),p.getZ(j));
        buf.normal.push(n.getX(j),n.getY(j),n.getZ(j));
      }
      for(const v of geom.index.array)buf.index.push(start+v);
    });
    const geometry=new THREE.BufferGeometry();
    for(const key of ['position','normal','tint'])geometry.setAttribute(key,new THREE.Float32BufferAttribute(buf[key],3));
    geometry.setAttribute('uv',new THREE.Float32BufferAttribute(buf.uv,2));
    geometry.setAttribute('finish',new THREE.Uint8BufferAttribute(buf.finish,1));
    geometry.setIndex(buf.index);
    mesh('Visitor close '+i,geometry,'visitor');
    // The distant silhouette follows the same body joints and clothing.
    const g=kit.group('Visitor distant '+i,140);
    const at=name=>a.root.getObjectByName(name).getWorldPosition(new THREE.Vector3()).toArray();
    const ellipsoid=new THREE.SphereGeometry(1,8,6);
    const oval=([x,y,z],r,dy,dz,col)=>g.emit(ellipsoid,new THREE.Vector3(x,y,z),new THREE.Quaternion(),
      new THREE.Vector3(r,dy,dz),col,'cloth');
    const [x,y,z]=at('Eyes'),pelvis=at('Pelvis');
    g.bind(joint('Head'));
    oval([x,y,z],.102,.135,.106,skin);
    oval([x,y+.065,z+.028],.113,.11,.117,cap?shirt:hair);
    if(pony)oval([x,y+.02,z+.14],.06,.132,.065,hair);
    if(cap)oval([x,y+.09,z-.10],.114,.014,.084,trim);
    g.bind(joint('Chest'));
    const centre=at('Chest');
    oval([centre[0],centre[1]+.275,centre[2]],.224,.32,.137,shirt);
    oval([centre[0],centre[1]+.048,centre[2]],.183,.09,.129,trim);
    g.bind(joint('Daypack'));
    oval([pelvis[0],pelvis[1]+.248,pelvis[2]+.172],.154,.246,.104,pack);
    for(const side of ['Left ','Right ']){
      const A=at(side+'shoulder'),B=at(side+'elbow'),C=at(side+'knuckles');
      g.bind(joint(side+'shoulder'));
      g.rod(A,B,.069,shirt,'cloth',6);
      g.bind(joint(side+'elbow'));
      g.rod(B,at(side+'hand'),.056,shirt,'cloth',6);
      g.bind(joint(side+'hand'));
      oval(C,.041,.067,.045,skin);
      g.bind(joint(side+'hip'));
      g.rod(at(side+'hip'),at(side+'knee'),.083,pants,'cloth',7);
      g.bind(joint(side+'knee'));
      const foot=at(side+'ankle');
      g.rod(at(side+'knee'),foot,.066,pants,'cloth',7);
      g.bind(joint(side+'ankle'));
      oval([foot[0],foot[1]-.022,foot[2]-.045],.069,.06,.125,0xe9e6dd);
    }
  }
  return people.length;
};
