// Web modelCourt uses three cumulative index ranges. Pack only the additional
// faces for each range, keeping the structural core visible from all distances.
module.exports=function court({THREE,api,mesh},site,glass){
  const sections=api.modelCourt(site,glass);
  for(const [level,range] of [0,115,44].entries()){
    const xyz=[],uv=[],colors=[],indices=[];
    for(const {geo,ends} of sections){
      const first=level===0?0:ends[level-1],end=ends[level];
      if(first%6||end%6||end<first)throw Error('Changed courtyard ranges');
      const {position:p,paint,uv:sourceUV}=geo.attributes;
      for(let j=first;j<end;j+=6){
        const base=xyz.length/3,src=geo.index.getX(j);
        for(let k=0;k<4;k++){
          const i=src+k;
          xyz.push(p.getX(i),p.getY(i),p.getZ(i));uv.push(sourceUV.getX(i),sourceUV.getY(i));
          colors.push(...paint.array.subarray(4*i,4*i+4));
        }
        indices.push(base,base+1,base+2,base,base+2,base+3);
      }
    }
    const g=new THREE.BufferGeometry();
    g.setAttribute('position',new THREE.Float32BufferAttribute(xyz,3));
    g.setAttribute('uv',new THREE.Float32BufferAttribute(uv,2));
    g.setAttribute('paint',new THREE.Uint8BufferAttribute(colors,4,true));
    g.setIndex(indices);
    mesh('Boya court '+site.n+' - '+['facade','stair flights','fittings'][level],g,'court',-1-range);
  }
};
