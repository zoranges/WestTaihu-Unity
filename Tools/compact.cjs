// WTU1 stores each vertex as 9 floats followed by RGBA. Compare the entire
// record, including signed zero, so seams, printed signs and hard edges survive.
const stride=40;
const scenery=new Set(['bake','tower','aerial','sign','door','court','rail','statue','detail']);
module.exports=function compact(data,name,mode,bone,count){
  // Distant visitors share the detail mode. Canopies use 24 vertices per tree.
  if(bone>=0||!scenery.has(mode)||name.startsWith('Visitor ')||name==='Scale figures')
    return {data,count};
  const seen=new Map(),remap=new Uint32Array(count);
  const indexStart=count*stride,vertices=Buffer.allocUnsafe(indexStart);
  for(let i=0;i<count;i++){
    const p=i*stride,key=data.toString('latin1',p,p+stride);
    let id=seen.get(key);
    if(id===undefined){
      id=seen.size;
      seen.set(key,id);
      data.copy(vertices,id*stride,p,p+stride);
    }
    remap[i]=id;
  }
  if(seen.size===count)return {data,count};
  const outStart=seen.size*stride;
  const out=Buffer.allocUnsafe(outStart+data.length-indexStart);
  vertices.copy(out,0,0,outStart);
  for(let p=indexStart;p<data.length;p+=4){
    const old=data.readUInt32LE(p);
    if(old>=count)throw new RangeError(name+' vertex index '+old);
    out.writeUInt32LE(remap[old],outStart+p-indexStart);
  }
  return {data:out,count:seen.size};
};
