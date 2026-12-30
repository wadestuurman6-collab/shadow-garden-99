const venues=['Eternal Stadium','Tokyo Midnight',"Heaven’s Gate",'Beautiful Nightmares','Galaxy Arena','Underground','Ocean of Memories','End of the World'];
const hues=['#996fff','#fa478e','#ffd27e','#fa2846','#779aff','#ef592c','#29e6db','#ff7636'];
const families=[0,2,3,1,7,6,0,2,6,5,2,1,5,1,3,6,1,2,5,7,2,6,6,2,3,6,4,6,4,1,4,0,7];
const clamp=x=>Math.min(1,Math.max(0,x)),ease=x=>clamp(x)**2*(3-2*clamp(x));
let place=0,phaseMark='',measure=[],median=16,p95=20,bmStart=0,benchmark=0,mframe=0,angle=0,lastShot=0;
function metrics(){
 if(benchmark){let reply='score:'+benchmark;benchmark=0;return reply}
 return 'fps:'+rate+':'+Math.round(median)+':'+Math.round(p95)
}
const scenery=new T.Group();scene.add(scenery);
const slab=basic(0x090512),accent=basic(0xf591ff),rim=basic(0xffdfa9);
const ball=new T.SphereGeometry(1,32,18),torus=new T.TorusGeometry(1,.013,6,96),spire=new T.ConeGeometry(1,1,7);
const screens=new T.Group();scene.add(screens);
const pool=new T.ShaderMaterial({transparent:true,depthWrite:false,side:T.DoubleSide,
 uniforms:{tm:{value:0},album:{value:sleeve},dye:{value:new T.Color()},chop:{value:0}},
 vertexShader:'varying vec2 p;void main(){p=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',
 fragmentShader:`varying vec2 p;uniform float tm,chop;uniform sampler2D album;uniform vec3 dye;
 void main(){float wave=sin(155.*p.y+tm*2.+3.*sin(p.x*15.-tm))+sin(p.y*341.-tm+20.*p.x);vec2 uv=vec2(p.x+.01*chop*wave,1.-p.y+.016*wave);
 float shine=pow(max(0.,cos(70.*p.x+wave*.4)),18.);vec3 c=texture2D(album,clamp(uv,0.,1.)).rgb;
 gl_FragColor=vec4(c+dye*(shine*.25+.08),.47*smoothstep(0.,.85,p.y));}`});
const reflection=plane(scene,pool,0,.027,1,8,10);reflection.rotation.x=-pi/2;
const haze=new T.ShaderMaterial({transparent:true,depthWrite:false,blending:T.AdditiveBlending,
 uniforms:{tm:{value:0},tint:{value:new T.Color()},amp:{value:.15}},
 vertexShader:'varying vec2 p;void main(){p=uv;gl_Position=projectionMatrix*modelViewMatrix*vec4(position,1.);}',
 fragmentShader:`varying vec2 p;uniform vec3 tint;uniform float tm,amp;
 float hash(vec2 v){return fract(sin(dot(v,vec2(41.3,19.7)))*4343.5);}
 float noise(vec2 v){vec2 i=floor(v),f=fract(v);f=f*f*(3.-2.*f);return mix(mix(hash(i),hash(i+vec2(1,0)),f.x),mix(hash(i+vec2(0,1)),hash(i+vec2(1,1)),f.x),f.y);}
 void main(){vec2 v=p*vec2(7.,2.)+vec2(tm*.12,tm*.035);float n=noise(v)+.55*noise(v*2.3)+.21*noise(v*5.);
 gl_FragColor=vec4(tint,amp*n*n*pow(max(0.,sin(3.14159*p.y)*sin(3.14159*p.x)),1.6));}`});
plane(scene,haze,0,1.55,-4,52,6);
const shade=plane(scene,basic(0x000000,{map:glowTex,transparent:true,depthWrite:false,opacity:.8}),0,.02,0,11,5);
shade.rotation.x=-pi/2;
const terraces=new Float32Array(3800*3),partyGeo=new T.BufferGeometry();
for(let i=0;i<3800;i++){let a=i*3,x=rand()*2-1;terraces[a]=x*34;terraces[a+1]=.32+rand()**2*(3+5*Math.abs(x));terraces[a+2]=-17-rand()*5+9*x*x}
partyGeo.setAttribute('position',new T.BufferAttribute(terraces,3));
const farFans=new T.InstancedMesh(new T.SphereGeometry(1,5,4),slab,2300);
for(let i=0;i<2300;i++){
 let n=i*3;stick.position.set(terraces[n],terraces[n+1]-.34,terraces[n+2]);stick.scale.set(.16,.28,.17);stick.updateMatrix();farFans.setMatrixAt(i,stick.matrix);
}
venue.add(farFans);
const phones=new T.Points(partyGeo,new T.PointsMaterial({size:.16,map:glowTex,color:0xffead6,...add}));venue.add(phones);
const paper=new T.InstancedMesh(quad,basic(white,{side:T.DoubleSide}),540);
paper.frustumCulled=false;venue.add(paper);
for(let i=0;i<540;i++)paper.setColorAt(i,new T.Color([0x6feaff,0xffda87,0xff77dd,0xffffff][i%4]));
const lightning=new T.Group();scene.add(lightning);
for(let j=0;j<3;j++){
 let points=[],x=-14+14*j;for(let i=0;i<21;i++){points.push(new T.Vector3(x,18-i*.7,-11));x+=rand()*2-1}
 lightning.add(new T.Line(new T.BufferGeometry().setFromPoints(points),new T.LineBasicMaterial({color:0xc4e7ff,...add})))
}
const underText=plane(band,basic(0x040211,{map:glowTex,transparent:true,opacity:.88,depthWrite:false}),0,-.15,-.1,27,6.1);
underText.renderOrder=4;underText.material.fog=false;
const scrollMat=basic(white,{map:sleeve,transparent:true,opacity:.11,depthWrite:false});
const mural=plane(scene,scrollMat,0,7,-31,75,43);
let rotary=null,lanterns=[],planets=[];
function buildShow(k){
 weather.parent===garden&&garden.remove(weather);if(weather.parent!==scene)scene.add(weather);
 const s=info,idx=families[k]||0;
 place=s.stage&&s.venue>0?s.venue-1:idx;
 let tone=s.stage?hues[place]:s.tint;
 if(s.act==='Juice WRLD'&&!s.stage){
    const album=(s.album||'').toLowerCase();
    tone=album.includes('death race')?'#ff6b48':album.includes('legends never die')?'#ee75bd':album.includes('goodbye')?'#ffe151':album.includes('fighting demons')?'#75a8fa':album.includes('party never')?'#48eaba':'#be78ff';
 }
 if(s.light>0)tone=hues[s.light-1];
 const xtra=k>=13;
 let bright=new T.Color(tone),ink=new T.Color('#080615');
 accent.color.copy(bright);purple.color.copy(bright);fill.material.color.copy(bright);teal.color.set(place===2?'#fff1db':'#64e5ff');
 haze.uniforms.tint.value.copy(bright);pool.uniforms.dye.value.copy(bright);pool.uniforms.chop.value=place===6?2:.4;
 const backdrop=sky.image,ctx=backdrop.getContext('2d'),grad=ctx.createLinearGradient(0,140,0,620);
 if(s.stage||xtra){
  grad.addColorStop(0,'#020316');grad.addColorStop(.37,'#11092c');grad.addColorStop(.56,tone);grad.addColorStop(.85,'#080819');
  ctx.fillStyle=grad;ctx.fillRect(0,0,1536,864);
  for(let i=0;i<1900;i++){ctx.globalAlpha=rand()*.8;ctx.fillStyle=whiteString(i);ctx.fillRect(rand()*1536,rand()*557,rand()*2,rand()*2)}
  ctx.globalAlpha=1;
  if(place===1||place===5){
   for(let i=0;i<66;i++){let x=i*24,y=280+rand()*170,w=22+rand()*42;ctx.fillStyle=i%2?'#130e26':'#080518';ctx.fillRect(x,y,w,261);
    for(let row=y+6;row<504;row+=6)for(let col=x+3;col<x+w-4;col+=7)if(rand()>.57){ctx.fillStyle=whiteString(i);ctx.fillRect(col,row,4,2)}}
  }
  sky.needsUpdate=true;
 }
 function whiteString(i){return i%4?tone:'#fff0d2'}
 for(let [,glow] of lanterns)glow.material.dispose();scenery.clear();lanterns=[];planets=[];rotary=null;
 rings.forEach((r,i)=>r.visible=place===0||place===4||place===7||i===0);
 if(xtra&&!s.stage){
    // Every artist has a distinct constellation and orbit.
    let seed=k*1.71;
    for(let n=0;n<4+k%6;n++){
      let star=arc(-11+Math.sin(seed*3.2)*6,8+Math.cos(seed*2)*2,-19-n,3+n*.72,n%3?accent:rim);
      star.rotation.z=seed;star.rotation.y=Math.sin(n*.14+seed)*.83;star.scale.y*=.16+.37*Math.abs(Math.sin(k));star.scale.z=.8;
    }
 }
 if(xtra){
  city.forEach(m=>m.visible=place===1||place===5);
  mount.forEach(m=>m.visible=[0,2,3,7].includes(place));
  skyBody.visible=place===4||place===7;orbit.visible=place===4;
  weather.visible=place===1||k===19;roses.visible=k===20||k===25
 }
 let obj=(shape,m,x,y,z,a,b=a,c=a)=>mesh(scenery,shape,m,x,y,z,a,b,c);
 function arc(x,y,z,r,m=accent){return obj(torus,m,x,y,z,r)}
 if(place===0){
  for(let i=0;i<6;i++){let r=arc(0,1+i*1.4,-20,26-i*.55,i%2?rim:accent);r.rotation.x=1.47;r.scale.y=6;r.scale.z=.7}
  for(let x of [-18,18])for(let j=0;j<7;j++)obj(geo,accent,x,9,-14+j*2,.12,14,.14).rotation.z=.4*Math.sign(x);
 }
 if(place===1){
  for(let j=0;j<34;j++){let x=(j%2?1:-1)*(10+rand()*21),h=5+rand()*12,z=-14-rand()*9;
    obj(geo,slab,x,h/2,z,2,h,2);obj(geo,j%2?teal:accent,x+.7,h*.55,z+1.05,.055,h*.9,.1);
    obj(geo,accent,x,h,z,2,.06,2)}
  weather.visible=true;
 }
 if(place===2){
  for(let j=0;j<7;j++)arc(0,7,-9-j*1.7,8+j*.56,j%2?rim:accent);
  for(let side of [-1,1])for(let j=0;j<8;j++){let h=18-j*.8;obj(geo,rim,side*(14+j*2),h*.5,-14-j*1.7,.55,h,.7)}
 }
 if(place===3||place===7){
  obj(ball,slab,0,10,-23,7);arc(0,10,-22.75,7.05,place===7?rim:accent);
  for(let j=0;j<45;j++){let r=rand()*6+1,a=j*1.72;
    let rock=obj(spire,j%5?slab:accent,cos(a)*r,10+sin(a)*r,-15-rand()*3,.15,rand()*2+.55,.23);rock.rotation.z=a}
  for(let side of [-1,1])for(let i=0;i<12;i++)obj(spire,slab,side*(11+i*1.6),1,-13-rand()*6,2,rand()*20+10,2)
 }
 if(place===4||k===13){
  rotary=arc(0,7,-16,9);rotary.scale.y=2;rotary.rotation.z=.32;
  for(let j=0;j<8;j++){let r=rand()*2+.3,x=(j%2?1:-1)*(7+rand()*19),y=6+rand()*9;
    let p=obj(ball,j%3?slab:accent,x,y,-17,r);planets.push(p);let b=arc(x,y,-16,r*1.45,rim);b.scale.y=r*.39;b.rotation.z=.48}
 }
 if(place===5){
  for(let i=0;i<11;i++){let z=5-i*2.4;obj(geo,slab,0,12,z,40,1,.8);obj(geo,accent,0,11.42,z,28,.07,.07);
   for(let sign of [-1,1])obj(geo,slab,sign*16,5,z,.94,15,1).rotation.z=sign*.3}
 }
 if(place===6){
  grid.visible=false;ground.material.color.set(0x031f30);
  for(let i=0;i<58;i++){let x=rand()*42-21,z=-18+rand()*18,y=rand()*10+.2;
   const light=obj(geo,rim,x,y,z,.13,.24,.13);let glow=halo(scenery,x,y,z,1.8,.85);glow.material.color.set(0xff9d4d);lanterns.push([light,glow,x,y]);}
 }else grid.visible=true;
 if(!s.stage&&(k===4||k===26)){
  rotary=new T.Group();scenery.add(rotary);rotary.position.set(11,6,-13);
  mesh(rotary,torus,accent,0,0,0,6,6,6);
  for(let i=0;i<12;i++){let a=i*pi/6;mesh(rotary,geo,rim,0,0,0,.03,12,.03,a);mesh(rotary,geo,accent,cos(a)*6,sin(a)*6,0,.58,.53,.62)}
 }
 if(!s.stage&&(k===24||k===18))for(let j=0;j<58;j++){let x=rand()*55-27;obj(spire,slab,x,3,-9-rand()*11,1.5,5+rand()*10,1.5)}
 if(s.act==='Juice WRLD'&&s.stage){
   for(let sign of [-1,1]){
     for(let n=0;n<3;n++){
       let x=sign*10.4+(n-1)*.88;
       arc(x,7.53,-3.08,.32,accent);obj(geo,accent,x+.18,7.12,-3.08,.05,.74,.044).rotation.z=-.4;
     }
   }
 }
 if(s.stage)weather.visible=place===1;
 if(s.stage&&place===6)phones.material.color.set(0x71ffee);else phones.material.color.set(0xffead6);
 if(s.stage&&place===0)phones.material.size=.27;
 if(s.stage&&!s.still)for(let m of spots)m.material.color.lerp(bright,.45);
 metalKey='';
}
let metalKey='';
function metal(g,s){
 if(!s.ink)return '#fff9ff';
 let grad=g.createLinearGradient(0,70,0,285),set=[[],['#ffdeff','#93ffff','#edb9ff','#e9ffff'],['#fff7cf','#ffc457','#b87918','#ffefb2'],['#e5faff','#fff','#6990ff','#ffd4ff']][s.ink];
 set.forEach((c,i)=>grad.addColorStop(i/3,c));return grad
}
function duo(g,s){
 let a=s.line.split(' '),n=Math.ceil(a.length/2);
 g.clearRect(0,0,2048,448);g.font='700 104px Segoe UI';g.fillStyle='#ffd18f';g.fillText(a.slice(0,n).join(' '),490,166,915);
 g.fillStyle='#9aeaff';g.fillText(a.slice(n).join(' ')||s.next||'',1558,166,915);
 g.font='600 55px Segoe UI';g.fillStyle='#ffe9dc';g.fillText('A',490,323);g.fillStyle='#bdedff';g.fillText('B',1558,323)
}

let currentSong,entered=0,benchmarkId=-1;
const graph=document.createElement('canvas');graph.width=296;graph.height=84;graph.style.cssText='position:fixed;top:9%;right:3%;display:none;background:#060415cc;border-radius:16px;width:230px;pointer-events:none';document.body.appendChild(graph);
function direct(s,t,now,ms,hit,chorus,quiet,power,wide,dt){
 const motion=!s.still,p=s.stage;
 if(s.key!==currentSong){currentSong=s.key;entered=now}
 let intro=s.eternal&&motion?1-ease((now-entered)/4400):0;
 let outro=s.eternal&&motion&&s.d>10000?ease((ms-s.d+4450)/4300):0;
 let reach=Math.max(intro,outro);
 uniforms.rim.value.set(s.stage?hues[place]:s.tint);
 uniforms.edge.value=s.oled?0:.065+.19*hit;
 uniforms.black.value=s.oled?1:0;
 uniforms.fade.value=s.eternal?Math.max(.16,1-reach*.77):1;
 let speed=s.speed==null?1:s.speed;
 if(s.eternal&&motion){
    let shot=chorus?.59:quiet?-.38:.11,delta=Math.min(dt,80)*.0021;
    angle+=(shot-angle)*delta;
    let q=angle+sin(t*.27*speed)*.21+intro*.92;
    let r=(p?20:19)+reach*15-1.3*hit+1.5*cos(t*.48);
    camera.position.set(sin(q)*r*.68,4.8+reach*7+sin(t*.31)*1.5,wide*r*cos(q*.57));
    camera.lookAt(0,p?4.75:4,0);
    art.scale.multiplyScalar(1+intro*1.1);
    band.scale.multiplyScalar(1-reach*.75);
 }
 if(camera.aspect>2.28){camera.fov=39;camera.updateProjectionMatrix()}else if(camera.fov!==47){camera.fov=47;camera.updateProjectionMatrix()}
 if(s.still){art.rotation.set(0,0,0);band.rotation.set(0,0,0)}
 if(motion&&s.ink===1)band.position.y+=sin(t*2.5)*.13;
 band.scale.multiplyScalar((s.scale||1)*(1+(s.bounce||0)*hit*.075));
 caption.material.opacity=1-outro;
 mural.visible=s.mural!==false;mural.material.opacity=.055+power*.067;mural.position.x=sin(t*.11)*4;
 shade.position.x=art.position.x+sin(t)*.65;shade.scale.x=10-power*3;shade.material.opacity=.46+power*.42;
 reflection.position.x=art.position.x;reflection.position.z=p?-1:2;reflection.visible=(!p&&!s.portrait)||place===6;shade.visible=art.visible;
 pool.uniforms.tm.value=t;haze.uniforms.tm.value=t*speed;haze.uniforms.amp.value=(.095+.18*power)*(s.lights||1);
 fill.material.opacity*=s.lights||1;fill2.material.opacity*=s.lights||1;
 if(s.oled){fill.material.opacity*=.32;fill2.material.opacity*=.3;skyWall.material.color.set(0x626074)}else skyWall.material.color.set(0xffffff);
 if(rotary)rotary.rotation.z=t*.11;
 for(let i=0;i<lanterns.length;i++){let [l,g,x,y]=lanterns[i];l.position.x=g.position.x=x+sin(t*.8+i)*.7;l.position.y=g.position.y=.5+(y+t*.53)%12}
 phones.material.opacity=.62+.26*sin(t*1.7)+hit*.12;phones.position.y=.045*sin(t*4);phones.material.size=.155+power*.08;
 paper.visible=motion&&p&&s.quality>0&&(chorus||outro>0||s.phase==='DROP');
 if(paper.visible)for(let i=0;i<540;i++){
   let a=i*3,u=base[a],b=base[a+1],z=base[a+2],age=(u+t*.215)%1;
   stick.position.set((i%2?1:-1)*(10-7*age+5*b+sin(t+i)),.55+45*age*(1-age)+2*b,z*5-4);
   stick.scale.set(.05,.115,.1);stick.rotation.set(t*5+i,i,t*7+i);stick.updateMatrix();paper.setMatrixAt(i,stick.matrix)
 }
 stick.rotation.set(0,0,0);if(paper.visible)paper.instanceMatrix.needsUpdate=true;
 lightning.visible=motion&&s.flashes&&(place===1||place===3||place===7)&&hit>.74&&t%3.6<.29;
 for(let l of lightning.children)l.material.opacity=.63*hit;
 if(!motion){dissolve.visible=false;wash.visible=false}else wash.visible=true;
 frameStats35(s,now,dt)
}
function frameStats35(s,now,dt){
 if(s.bench&&s.bench!==benchmarkId){benchmarkId=s.bench;bmStart=now;measure=[]}
 if(dt>1&&dt<500&&(s.playing||bmStart)){
   measure.push(dt);if(measure.length>210)measure.shift()
 }
 if(++mframe%10===0&&measure.length){
   let values=measure.slice().sort((a,b)=>a-b);median=values[Math.floor(values.length*.5)];p95=values[Math.floor(values.length*.95)];
   if(bmStart&&now-bmStart>5200){benchmark=Math.max(1,Math.round(1000/(.4*median+.6*p95)));bmStart=0}
   graph.style.display=s.graph||bmStart?'block':'none';
   if(s.graph||bmStart){let c=graph.getContext('2d');c.clearRect(0,0,296,84);c.fillStyle='#ebddff';c.font='bold 14px Segoe UI';
   c.fillText((bmStart?'TESTING':'LIVE')+'   '+rate+' FPS    P95   '+p95.toFixed(1)+' ms',14,23);c.beginPath();measure.slice(-88).forEach((x,i)=>c.lineTo(14+3*i,74-Math.min(42,.7*x)));c.strokeStyle='#8ef4da';c.lineWidth=2;c.stroke()}
 }
}

