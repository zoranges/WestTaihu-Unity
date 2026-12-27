// Sample the original two-link IK rig in actor space. Keep the student and
// crowd joint indices identical even though their meshes use different outfits.
const THREE=require('three');
const assert=require('node:assert/strict');

module.exports=function sample({a,bones,Writer,save}){
  const names=['Eyes','Head','Lucky leaf','Daypack'];
  for(const side of ['Left ','Right '])for(const joint of ['knuckles','hand','elbow','shoulder'])names.push(side+joint);
  names.push('Chest');
  for(const side of ['Left ','Right '])for(const joint of ['ankle','knee','hip'])names.push(side+joint);
  names.push('Pelvis');
  assert.deepEqual(bones.map(j=>j.name),names);
  const motion=new Writer(),frames=80;
  motion.int(bones.length);motion.int(frames);
  const p=new THREE.Vector3(),q=new THREE.Quaternion(),s=new THREE.Vector3();
  const tracks=[[0,5.5],[1.6,161*.00981/1.6],[5.2,287*.00981/5.2],[0,.62]];
  for(const [track,[speed,duration]] of tracks.entries()){
    const jump=track===3,dt=duration/(jump?frames-1:frames);
    a.resetPose();
    // The source rig integrates distance. Settle the speed filter with an
    // exact number of full strides, so both clips start at right heel strike.
    a.animate(5*duration,speed,1);
    for(let i=0;i<frames;i++){
      const t=i/(jump?frames-1:frames),angle=t*Math.PI*2;
      // Periodic breathing prevents a head/pack pop at the wrap. Blink is
      // applied by the playback clock, independently of locomotion cadence.
      const time=track===0?.95+.84*Math.sin(angle):1+.08*Math.sin(angle);
      a.animate(i?dt:0,speed,time,0,jump?{jump:t}:{});
      a.root.updateMatrixWorld(true);
      for(const joint of bones){
        joint.matrixWorld.decompose(p,q,s);
        assert(Math.abs(q.lengthSq()-1)<1e-5&&Math.min(s.x,s.y,s.z)>0,joint.name);
        motion.floats([p.x,p.y,-p.z,-q.x,-q.y,q.z,q.w,s.x,s.y,s.z]);
      }
    }
  }
  save('Assets/Campus/motion.bytes',motion.bytes());
};
