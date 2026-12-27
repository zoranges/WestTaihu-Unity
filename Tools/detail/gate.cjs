'use strict';

// East entrance, measured in the coordinates of aerialGate.js.
// X increases towards Fengze Road. Z=614 is the axis of the monument.
module.exports=function eastGate({parts,aerial,group}){
  const Z=614, east=Math.PI/2, tau=Math.PI*2;
  const graphite=0x39464c,steel=0x859397,satin=0xb7c2c3,teal=0x174755;
  const pearl=0xe0ddd2,ivory=0xfff8df,bronze=0x976e43,gold=0xd1b27c;
  let seed=231177;
  const rand=()=>((seed=(Math.imul(1664525,seed)+1013904223)>>>0)/4294967296);
  const pick=colors=>colors[Math.floor(rand()*colors.length)];
  function panel(g,x,y,z,w,h,c,m='stone'){
    g.face([x,y-h/2,z+w/2],[x,y-h/2,z-w/2],[x,y+h/2,z-w/2],[x,y+h/2,z+w/2],c,m);
  }
  function paving(g,x,y,z,w,d,c,m='stone'){
    g.face([x-w/2,y,z-d/2],[x-w/2,y,z+d/2],[x+w/2,y,z+d/2],[x+w/2,y,z-d/2],c,m);
  }

  // Keep the original four ink outlines. Close only the exposed edges of
  // the 34 mm gap behind the lettering, never the internal triangle seams.
  const wall=group('East monument - stone and relief',126);
  const street=parts.find(p=>p.name==='Street furniture').geo.attributes.position;
  const edges=new Map();
  for(let i=0;i<street.count;i+=3){
    const poly=[];
    for(let j=i;j<i+3;j++){
      const x=street.getX(j), y=street.getY(j), z=street.getZ(j);
      if(Math.abs(x-597.944)>.002||Math.abs(z-Z)>5||y<1.15||y>2.64)break;
      poly.push([x,y,z]);
    }
    if(poly.length!==3)continue;
    for(let j=0;j<3;j++){
      const a=poly[j],b=poly[(j+1)%3];
      const key=[a.join(','),b.join(',')].sort().join('|');
      if(!edges.delete(key))edges.set(key,[a,b]);
    }
  }
  if(!edges.size)throw Error('Missing raised East entrance lettering. Run prepareAerialGate before eastGate.');
  for(const [a,b] of edges.values()){
    wall.face(a,b,[597.909,b[1],b[2]],[597.909,a[1],a[2]],0x692a1e,'metal');
  }
  // Sandstone panels stop between glyphs and above the English inscription.
  const seams=[-7.79,-5.69,-2.82,.062,2.86,5.67,7.79];
  const sandstone=[0xd4beaa,0xcfb89f,0xd4bca3,0xd4bda7,0xd0b9a2,0xd4beaa];
  for(let i=0;i<seams.length-1;i++){
    const mid=Z+(seams[i]+seams[i+1])/2,w=seams[i+1]-seams[i]-.018;
    panel(wall,597.921,1.955,mid,w,1.785,sandstone[i]);
    panel(wall,597.920,.803,mid,w,.474,0xc9af95);
    if(i)panel(wall,597.915,1.713,Z+seams[i],.014,2.28,0x9a7f68);
  }
  for(const y of [1.052,2.855])panel(wall,597.917,y,Z,15.56,.016,0x997e63);
  wall.box(597,2.905,Z,1.856,.041,15.646,0x836b57,'trim');
  wall.box(597,2.958,Z,1.905,.068,15.693,0xe9d5bb);
  wall.box(597,.397,Z,1.889,.215,15.653,0x807064);
  for(const s of [-1,1]){
    const side=Z+s*7.81;
    wall.box(597,1.723,side,1.825,2.281,.026,0xcab49e);
    wall.box(597,1.052,side+s*.016,1.815,.015,.014,0x927b66,'trim');
    wall.box(597.91,1.722,Z+s*7.797,.038,2.29,.045,0xe1cab1);
  }

  const bed=group('East monument - parterre',62);
  for(let i=0;i<20;i++){
    const z=Z-7.2+(i+.5)*.72;
    bed.box(599.085,.357,z,.032,.139,.71,i%3?0xbda78c:0xc6b399);
    bed.box(599.034,.439,z,.132,.038,.713,0xe7d7ba);
  }
  // Irregular small bunches with deep foliage beneath. The top of the bed
  // stays below the first row of English lettering at Y=.693.
  for(let i=0;i<192;i++){
    const x=598.15+.754*rand(),z=Z+(i/192-.5)*14.85+.033*rand(),y=.571+.036*rand();
    const tone=pick([0x982133,0xbf2232,0xde3c41,0xb02343,0xdf5650,0x951c2d]);
    for(let k=0;k<4;k++){
      const a=rand()*tau,dx=Math.cos(a)*.103,dz=Math.sin(a)*.103;
      const u=x+dx,v=z+dz,tip=y+.055*rand();
      bed.face([x,.533,z],[u-dz*.36,y-.005,v+dx*.36],[u+dx*.67,tip,v+dz*.67],
        [u+dz*.36,y-.022,v-dx*.36],pick([0x456033,0x30482e,0x667137]),'leaf');
    }
    for(let k=0;k<3;k++){
      const a=k*tau/3+i,dx=.066*Math.cos(a),dz=.066*Math.sin(a);
      bed.face([x,y-.032,z],[x+dx-dz*.58,y+.039,z+dz+dx*.58],
        [x+dx*1.26,y+.06,z+dz*1.26],[x+dx+dz*.58,y+.033,z+dz-dx*.58],tone,'leaf');
    }
  }

  // A shallow inset of jointed granite offers a scale cue in the foreground.
  // The open vehicle lanes are kept clear of both the sign and the planters.
  const approach=group('East entrance - forecourt',118);
  paving(approach,609.55,.288,Z,20.72,14.46,0x817d71);
  for(let i=0;i<22;i++)for(let j=0;j<12;j++){
    const x=599.21+(i+.5)*.94,z=Z+(j-5.5)*1.2;
    const stripe=j===0||j===11||i===0||i===21;
    const c=stripe?pick([0x8f8d85,0x918d83,0x888884]):pick([0xb9b5aa,0xb5b2aa,0xbab5aa,0xb8b4ab,0xb5b1a8]);
    paving(approach,x,.292,z,.925,1.185,c);
  }
  for(const s of [-1,1]){
    paving(approach,609.55,.296,Z+s*5.984,18.80,.093,0x6b6c66);
    paving(approach,609.55,.296,Z+s*7.15,20.68,.084,0x686963);
    paving(approach,609.55,.296,Z+s*6.146,18.80,.078,0xbfae90);
    for(let i=0;i<8;i++){
      const x=600.44+2.548*i,z=Z+s*6.65;
      paving(approach,x,.298,z,.129,.236,0x424945,'metal');
      paving(approach,x,.302,z,.077,.182,0xd6c9a9,'light');
    }
    const lane=Z+s*10.18;
    for(const x of [584.3,606.05,616.9]){
      // At the north lane (s=-1), westbound traffic moves toward negative X.
      const end=x+s*1.64;
      paving(approach,x,.291,lane,3.16,.18,0xddd9c8,'trim');
      for(const r of [-1,1]){
        const start=end-s*1.062;
        approach.face([end,.292,lane],[start,.292,lane+r*.666],
          [start-s*.085,.292,lane+r*.45],[end-s*.464,.292,lane],0xddd9c8,'trim');
      }
    }
    // Short guidance markings before each narrowed lane and at the apron.
    for(let i=0;i<6;i++){
      const x=595.2+i*4.48;
      paving(approach,x,.29,Z+s*11.681,2.68,.091,0xe1dbbf,'trim');
      paving(approach,x,.29,Z+s*8.97,2.68,.091,0xe1dbbf,'trim');
    }
    for(let i=0;i<5;i++)paving(approach,605.17,.293,Z+s*(16.42+i*.724),1.125,.355,0xdddccc,'trim');
    for(let i=0;i<7;i++){
      const z=Z+s*(12.248+i*.51);
      approach.face([598.33,.289,z],[599.5,.289,z+s*.384],
        [599.5,.289,z+s*.53],[598.33,.289,z+s*.145],0xdab355,'trim');
    }
    for(let i=0;i<10;i++){
      const z=Z+s*(8.562+i*.922);
      paving(approach,603.2,.296,z,.12,.906,0xd2ccbb,'trim');
    }
    // Grated runoff trench immediately behind the crossing.
    for(let j=0;j<5;j++){
      const z=Z+s*(16.38+j*.737);
      paving(approach,604.235,.293,z,.189,.732,0x4f575b,'metal');
      for(let k=-4;k<=4;k++)paving(approach,604.235,.298,z+k*.077,.136,.03,0x2c3133,'trim');
    }
  }

  // Use the original clipped crowns as a volume scaffold. Sampling the
  // baked branch positions keeps leaves registered when the trees vary.
  const pots=group('East entrance - avenue planters',84);
  for(const s of [-1,1]){
    for(let i=0;i<10;i++){
      const x=i<8?556.6+i*4.5:608.4+(i-8)*6.5, z=Z+s*(i<8?5.91:8.13);
      pots.box(x,.345,z,1.368,.085,1.368,0x65392f);
      pots.box(x,.877,z,1.366,.039,1.366,0xb07447,'trim');
      pots.box(x,.927,z,1.429,.056,1.429,0x87522e,'metal');
      for(const a of [-1,1]){
        pots.box(x,.614,z+a*.672,1.32,.453,.023,0x985741,'wood');
        pots.box(x+a*.672,.614,z,.023,.453,1.32,0x995844,'wood');
        for(const b of [-1,1])pots.box(x+a*.657,.631,z+b*.657,.095,.52,.095,0x6a3a2a,'wood');
        if(i<8)continue;
        for(let j=-4;j<=4;j++){
          pots.box(x+j*.132,.618,z+a*.688,.018,.429,.012,0x76412d,'wood');
          pots.box(x+a*.688,.618,z+j*.132,.012,.429,.018,0x77432d,'wood');
        }
      }
    }
  }
  const crown=aerial?.find(o=>o.id==='gate')?.geo.attributes;
  if(crown){
    const {position,paint}=crown;
    for(let i=0;i<position.count;i+=4){
      if(Math.round(paint.getW(i)*255)!==9||position.getY(i)<1.11)continue;
      const a=position.getX(i),b=position.getZ(i);
      if(a<555||Math.abs(b-Z)>10)continue;
      const samples=a>605?4:1;
      for(let n=0;n<samples;n++){
        const p=i+n%4, q=i+(n+1)%4, f=.25+.5*rand();
        const x=position.getX(p)*f+position.getX(q)*(1-f);
        const z=position.getZ(p)*f+position.getZ(q)*(1-f);
        const y=position.getY(p)*f+position.getY(q)*(1-f);
        const c=y>3?pick([0x678346,0x6f8842,0x719149,0x5a733b]):pick([0x3b622e,0x2b4f2e,0x4b7133,0x4a6232]);
        const ang=rand()*tau,u=Math.cos(ang),v=Math.sin(ang);
        for(let j=0;j<2;j++){
          const dx=(j?-v:u)*.119,dz=(j?u:v)*.119;
          pots.face([x-dx,y-.13,z-dz],[x-dz,y+.036,z+dx],
            [x+dx,y+.18,z+dz],[x+dz,y+.101,z-dx],c,'leaf');
        }
      }
    }
  }

  for(const s of [-1,1]){
    const g=group('East shelter '+(s<0?'north':'south'),110);
    const lane=Z+s*17.85,z=Z+s*24.38;
    // Offset rails follow the same 48-sided elliptical shells as the kiosks.
    function ring(factor,y,h,colour){
      const pos=(i,Y)=>[597+3.74*factor*Math.cos(i*tau/48),Y,z+4.66*factor*Math.sin(i*tau/48)];
      for(let i=0;i<48;i++)g.face(pos(i,y),pos(i,y+h),pos(i+1,y+h),pos(i+1,y),colour,'metal');
    }
    ring(.947,1.925,.05,0x657f88);
    ring(.947,2.877,.04,satin);
    ring(.983,3.215,.062,graphite);
    ring(.983,4.012,.04,0xa7b0ae);
    ring(1.038,4.335,.032,pearl);
    // Glazed pedestrian door, access reader and sill.
    // Deep returns meet the recessed arc above the plinth.
    g.box(600.581,1.781,z,.33,2.84,1.417,graphite,'metal');
    g.box(600.758,1.884,z,.044,2.415,1.225,0x47616c,'darkGlass');
    g.box(600.782,.552,z,.052,.298,1.348,steel,'metal');
    for(const dz of [-.64,0,.64])g.box(600.795,1.844,z+dz,.042,2.689,.045,satin,'metal');
    for(const dz of [-.118,.118]){
      g.rod([600.868,1.14,z+dz],[600.868,1.81,z+dz],.021,pearl,'metal',8);
      for(const h of [1.18,1.77])g.box(600.822,h,z+dz,.091,.039,.038,steel,'metal');
    }
    g.box(600.79,2.735,z,.052,.052,1.345,satin,'metal');
    g.box(600.833,1.462,z,.034,.067,1.309,0xc99a62,'trim');
    g.box(600.775,3.62,z,.24,.586,2.11,0x2e4450,'metal');
    g.box(600.907,3.62,z,.034,.496,2.024,teal,'trim');
    g.label(s>0?'门卫室':'访客登记',600.938,3.61,z,s>0?1.16:1.506,.32,ivory,east);
    g.box(600.63,1.451,z+s*.895,.192,.308,.178,graphite,'metal');
    g.box(600.728,1.5,z+s*.895,.015,.089,.121,0x1c262b,'glass');
    g.box(600.732,1.399,z+s*.895,.012,.018,.084,0x81bea0,'light');
    // A suspended wayfinding blade, roof standing seams and cross-braced legs.
    g.box(603.85,2.66,lane,.09,.414,2.14,graphite,'metal');
    g.box(603.906,2.661,lane,.027,.356,2.063,teal,'trim');
    g.label('人行通道',603.936,2.66,lane,1.313,.238,ivory,east);
    for(const t of [-1,1]){
      const e=lane+1.837*t;
      g.box(603.84,2.925,lane+.774*t,.031,.232,.042,satin,'metal');
      g.box(597,2.714,e,13.987,.046,.105,0x788690,'metal');
      for(let k=0;k<17;k++){
        const x=590.48+k*.815;
        g.beam([x,3.368,lane],[x,2.691,e],.027,.029,0xa5b0b8,'metal');
      }
      for(const x of [590.17,593.56,597,600.44,603.83]){
        g.box(x,.36,e,.204,.151,.205,0x6a7980,'metal');
        g.box(x,.467,e,.132,.086,.129,steel,'metal');
        g.box(x,2.485,e,.163,.182,.151,steel,'metal');
        g.beam([x,2.1,e],[x,2.812,e-.627*t],.041,.041,satin);
        for(const h of [1.102,1.247])g.box(x,h,e,.096,.067,.096,0xbe4938,'trim');
      }
    }
    for(let i=0;i<4;i++){
      const x=591.87+i*3.42;
      g.box(x,3.1,lane,1.52,.071,.183,steel,'metal');
      g.box(x,3.056,lane,1.415,.035,.142,0xfff5d4,'light');
      for(const end of [-1,1])g.box(x+end*.62,3.19,lane,.029,.142,.036,graphite,'metal');
    }
    // Inspectors' ledges and swivelling monitor. Keep the clear centre lane.
    const counter=lane+s*1.12;
    g.box(597,1.2,counter,2.493,.065,1.007,satin,'trim');
    for(let i=0;i<8;i++)g.box(598.24,.704+i*.045,counter,.029,.022,.664,0x303b42,'metal');
    g.box(597.45,1.396,counter,.364,.036,.24,graphite,'metal');
    g.rod([597.45,1.409,counter],[597.45,1.623,counter],.031,steel);
    g.box(597.45,1.716,counter,.05,.319,.471,graphite,'metal');
    g.box(597.416,1.716,counter,.023,.264,.429,0x284252,'darkGlass');
    g.box(597.482,1.722,counter,.026,.122,.135,steel,'metal');
    // Warning stripes, status lamps, guide bushings and recessed bearings.
    const end=Z+s*11.824;
    g.box(597.301,1.397,end,.027,.406,.217,graphite,'metal');
    g.box(597.319,1.452,end,.014,.139,.134,0x70bf9b,'light');
    for(let i=0;i<5;i++)g.box(597.3,.56+i*.109,end,.034,.05,.222,0xcb892f,'trim');
    for(let i=0;i<12;i++){
      const u=Z+s*(15.94-i*4.1/12);
      g.box(597.143,1.068,u-s*4.1/24,.033,.069,.072,graphite,'metal');
      g.box(597.073,1.703,u,.045,.072,.069,0xb83834,'trim');
      if(i%2===0){
        g.rod([597.132,.393,u],[597.165,.393,u],.059,steel,'metal',8);
        g.box(597.106,.842,u,.064,.134,.053,graphite,'metal');
      }
    }
  }

  // The previously blank display behind the name stone. Keep the lettering
  // high enough to read from the pavement over the monument.
  const board=group('East entrance - campus display',188);
  panel(board,545.459,5.388,Z,9.18,6.91,0x153943,'trim');
  for(let i=0;i<3;i++){
    const row=(t)=>[545.484+i*.015,3.91-i*.64+.51*Math.sin(t*5.9+.87*i)+.238*Math.sin(t*10.5),Z+4.55-t*9.1];
    for(let k=0;k<30;k++){
      const a=row(k/30),b=row((k+1)/30);
      board.face(a,b,[b[0],1.99,b[2]],[a[0],1.99,a[2]],[0x286067,0x327b80,0x58a2a2][i],'trim');
    }
  }
  board.label('西太湖校区',545.507,6.883,Z,6.622,1.262,ivory,east);
  board.label('WEST TAIHU CAMPUS',545.518,5.568,Z,5.815,.469,gold,east);
  for(const side of [-1,1]){
    board.box(545.495,5.374,Z+side*4.62,.108,6.97,.08,graphite,'metal');
    board.box(545.497,5.56,Z+side*3.657,.042,.039,.97,bronze,'metal');
  }
};

