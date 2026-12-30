// Three independent worlds share MusicBee's transport, rendering budget and local album textures.
const forever = (() => {
  const albums=['Goodbye & Good Riddance','Death Race for Love','Legends Never Die','Fighting Demons','The Party Never Ends'];
  const hues=['#71ddff','#ff6448','#ff9da6','#88cff8','#fa98ff'];
  const root=document.createElement('section');root.id='forever';root.hidden=true;document.body.appendChild(root);
  root.innerHTML=`<style>
  body.in35 header,body.in35 footer,body.in35 #artistCard,body.in35 #hint{display:none!important}
  #forever{position:fixed;inset:0;pointer-events:none;font:500 clamp(12px,1.21vw,20px) "Segoe UI",sans-serif;
    color:#f9faff;background:linear-gradient(#040417a8,transparent 19%,transparent 66%,#05051d52 79%,#030410f5);--accent:#7be4ff}
  #forever nav,#dock35,#tooltip35,#rail35,#lyric35,#intro35{position:absolute}
  #forever nav{top:4%;left:3.1%;right:3.1%;display:flex;align-items:center;gap:1vw}
  #forever b{font-weight:750}#forever nav b{font-size:.84em;letter-spacing:.19em;white-space:nowrap;display:flex;align-items:center;gap:1vw}
  #forever nav strong{font:italic 1000 2.3em "Segoe UI Black";color:var(--accent);letter-spacing:-.055em;line-height:1}
  #forever button{color:inherit;background:none;font:inherit;cursor:pointer;border:none;padding:.57em 1.03em;border-radius:50px;white-space:nowrap;pointer-events:auto}
  #forever .glass{background:#080919af;border:1px solid #dcecfc3d;box-shadow:0 6px 23px #0003;backdrop-filter:blur(17px);border-radius:100px;padding:4px;display:flex}
  #views35{margin-left:auto}#forever button:hover,#forever button:focus-visible{background:#bce8ff31}
  #forever button.chosen{background:var(--accent);color:#0c0c24;font-weight:700}
  #dock35{bottom:3.4%;left:3.2%;right:3.2%;display:flex;align-items:center;gap:1.25em}
  #art35{height:clamp(40px,5vw,90px);border-radius:.65em;box-shadow:0 4px 17px #0007}
  #now35{min-width:10em;max-width:28vw}#now35>*{display:block;white-space:nowrap;overflow:hidden;text-overflow:ellipsis}
  #now35 b{font-size:1.12em}#now35 span{color:#c6c6db;margin-top:.17em;font-size:.88em}
  #forever #keys35 button{font-size:1.25em;width:2em;padding:.35em 0;font-family:"Segoe MDL2 Assets"}
  #progress35{height:3px;background:#fff4;flex:1;border-radius:6px}#fill35{background:var(--accent);height:100%;box-shadow:0 0 10px var(--accent);border-radius:inherit}
  #time35{font-variant-numeric:tabular-nums;font-size:.88em}#forever #exit35{padding-inline:1em}
  #lyric35{bottom:16.5%;left:8%;right:8%;text-align:center;font-weight:750;font-size:clamp(16px,2.65vw,64px);text-shadow:0 2px 12px #020319,0 0 20px #040615;line-height:1.2;text-wrap:balance}
  #lyric35{width:max-content;max-width:75%;margin:auto;left:0;right:0;border:1px solid #fff3;background:#060923cc;backdrop-filter:blur(14px);border-radius:.57em;padding:.35em .82em;font-size:clamp(15px,2.32vw,57px)}
  #lyric35:has(small:empty) small{display:none}#lyric35[hidden]{display:none}
  #lyric35 span{color:var(--accent)}
  #lyric35 small{display:block;font-size:.48em;color:#e1e2ed;opacity:.86;font-weight:500;margin-top:.45em}
  #rail35{left:3%;top:21%;display:flex;flex-direction:column;gap:1vh;align-items:center}
  #forever #rail35[hidden]{display:none}
  #forever #rail35 button{padding:0;border-radius:.58em;transition:transform .22s;overflow:hidden;box-shadow:0 2px 8px #0009}
  #rail35 img{width:clamp(32px,min(7.9vh,6.7vw),95px);aspect-ratio:1;display:block;object-fit:cover}
  #forever #rail35 button:hover{transform:translateX(.4em) scale(1.08)}
  #forever #rail35 button.selected{outline:2px solid var(--accent);outline-offset:2px}
  #forever #rail35 #auto35{padding:.38em .63em;letter-spacing:.12em;font-size:.78em;background:#070819b0;color:white}
  #tooltip35{display:none;border-radius:2em;padding:.6em 1.05em;background:#030519ee;border:1px solid #ffffff42}
  #forever nav,#dock35,#rail35{transition:opacity .36s}
  .hide #forever nav,.hide #dock35,.hide #rail35{opacity:0;visibility:hidden}
  #intro35{right:3.5%;top:14%;padding:.5em 1em;background:#05091ebf;border:1px solid #ffffff35;border-radius:.8em;font-size:1.03em;font-weight:600;line-height:1.6;text-shadow:0 1px 12px black;letter-spacing:.02em}
  #intro35 small{font-size:.68em;text-transform:uppercase;letter-spacing:.22em;display:block;color:var(--accent);font-weight:800}
  #trail35{position:absolute;inset:0;pointer-events:none}#trail35 i{position:absolute;border-radius:50%;background:var(--accent);box-shadow:0 0 8px var(--accent)}
  @media(max-aspect-ratio:13/10),(max-width:760px){#forever nav b span,#progress35,#time35{display:none}#keys35{margin-left:auto}#forever button{padding:.5em .68em}#now35{min-width:0;max-width:44vw}#forever nav{left:2%;right:2%}#intro35{top:18%}}
  @media(max-height:440px){#intro35{display:none}#lyric35{bottom:20%}#rail35{gap:1.4vh}#rail35 img{width:7vh}}
  @media(prefers-reduced-motion:reduce){#forever *{transition:none!important}}
  </style><nav><b><strong>999</strong><span>SHADOW GARDEN</span></b>
    <div class="glass" id="views35"><button data-m="1" title="R">Bedroom</button><button data-m="2" title="N">Night Drive</button><button data-m="3" title="A">Album worlds</button></div>
    <button class="glass" id="exit35" data-do="KeyZ" title="Return to original Cinema">Cinema ↗</button></nav>
    <div id="intro35"></div><div id="rail35"></div><div id="lyric35"></div>
    <div id="dock35"><img id="art35" alt=""><div id="now35"><b></b><span></span></div>
      <div class="glass" id="keys35"><button data-do="ArrowLeft" aria-label="Previous"></button><button id="pp35" data-do="Space" class="chosen" aria-label="Play or pause"></button><button data-do="ArrowRight" aria-label="Next"></button></div>
      <div id="progress35"><div id="fill35"></div></div><span id="time35"></span><button class="glass" data-do="Digit9">999 Vault ↗</button></div>
    <div id="trail35"></div><div id="tooltip35"></div>`;
  const pics=[],tags=[],buttons=root.querySelectorAll('[data-m]'),rail=$('rail35'),tip=$('tooltip35');
  const drawTex=(w,h,fn)=>{const m=texture(w,h);fn(m.image.getContext('2d'),w,h);m.needsUpdate=true;return m};
  const defaults=['G & G R','D R F L','L N D','F D','T P N E'];
  for(let i=0;i<5;i++){
    const tx=drawTex(384,384,(g,w,h)=>{g.fillStyle='#11142c';g.fillRect(0,0,w,h);g.fillStyle=hues[i];g.textAlign='center';g.font='900 49px Segoe UI';g.fillText(defaults[i],192,210)});
    const b=document.createElement('button'),im=document.createElement('img');
    b.title=albums[i]+'  /  '+(i+1);b.dataset.era=i;im.alt=albums[i];im.src=tx.image.toDataURL();b.appendChild(im);rail.appendChild(b);pics.push(tx);tags.push(b)
  }
  rail.insertAdjacentHTML('beforeend','<button id="auto35" title="Follow the current album">AUTO</button>');
  let mode=0,manual=-1,current=-1,live=null,token='',introAt=0,mx=0,my=0,selected=null,loaded=0,frames35=0,trail=[],trailAt=0;
  const vec=new T.Vector2(),ray=new T.Raycaster();
  function pick(){
    if(!live||!live.hits.length)return null;
    ray.setFromCamera(vec,live.cam);let hit=ray.intersectObjects(live.hits,false)[0];return hit?hit.object.userData:null
  }
  function hint(label,x,y){
    tip.style.display=label?'block':'none';renderer.domElement.style.cursor=label?'pointer':'';
    if(label){tip.textContent=label;tip.style.left=Math.min(innerWidth-tip.offsetWidth-10,x+14)+'px';tip.style.top=Math.max(4,y-46)+'px'}
  }
  addEventListener('pointermove',e=>{
    if(!mode)return;
    vec.x=2*e.clientX/innerWidth-1;vec.y=1-2*e.clientY/innerHeight;
    mx=vec.x;my=vec.y;
    selected=e.target===renderer.domElement?pick():null;
    hint(selected?.label,e.clientX,e.clientY);
    if(info.trails&&!info.still&&e.target===renderer.domElement&&performance.now()-trailAt>22){
      trailAt=performance.now();const dot=document.createElement('i');$('trail35').appendChild(dot);
      dot.style.cssText='width:5px;height:5px;left:'+e.clientX+'px;top:'+e.clientY+'px';
      dot.animate([{opacity:.78},{opacity:0,transform:'translateY(11px) scale(.2)'}],340).onfinish=()=>dot.remove()
    }
  });
  renderer.domElement.addEventListener('pointerleave',()=>{hint('');mx=my=0});
  renderer.domElement.addEventListener('click',e=>{if(mode&&e.detail===1){vec.set(2*e.clientX/innerWidth-1,1-2*e.clientY/innerHeight);let item=pick();if(item){if(item.action==='ride')cmd='KeyN';else cmd=item.action}}});
  root.onclick=e=>{const b=e.target.closest('button');if(!b)return;b.blur();reveal();
    if(b.dataset.m)cmd=['','KeyR','KeyN','KeyA'][+b.dataset.m];
    if(b.dataset.do)cmd=b.dataset.do;
    if(b.dataset.era!=null)manual=+b.dataset.era;
    if(b.id==='auto35')manual=-1
  };
  root.ondblclick=e=>e.stopPropagation();
  addEventListener('keydown',e=>{if(mode===3&&/^Digit[0-5]$/.test(e.code)){manual=Number(e.code.slice(-1))-1;reveal()}});
  const stack=document.createElement('section');stack.id='shelf35';stack.hidden=true;
  rail.insertAdjacentHTML('beforeend','<button id="stackButton" title="Album shelf  /  W">Shelf</button>');
  stack.innerHTML=`<style>
    #forever #stackButton{font-size:.9em;background:#070820dc;padding:.49em .8em}
    #shelf35{position:absolute;inset:0;pointer-events:auto;background:radial-gradient(ellipse at 50% 25%,#140e2f91,#030513f7);backdrop-filter:blur(21px);text-align:center;perspective:135vh;z-index:2}
    #forever #stack35{position:absolute;top:49%;left:50%;transform-style:preserve-3d;width:0;height:0}
    #forever #stack35 button{position:absolute;--size:min(41vh,28vw);width:var(--size);height:var(--size);left:calc(var(--size)*-.5);top:calc(var(--size)*-.5);padding:0;transition:transform .49s,filter .39s;box-shadow:0 2vh 5vh #000a;border-radius:1vh}
    #stack35 img{display:block;width:100%;height:100%;border-radius:1vh;border:1px solid #ffffff66}
    #stack35 button::after{content:'';display:block;transform:scaleY(-1);height:88%;width:100%;background:inherit;opacity:.32;mask-image:linear-gradient(transparent 38%,black);margin-top:.7vh}
    #shelf35 h2{font-size:min(4vh,3vw);margin:0;line-height:1.4;font-weight:750}#shelf35 label{font-size:1em;color:var(--accent);letter-spacing:.24em}
    #albumCaption{position:absolute;top:10%;left:0;width:100%}
    #shelfControls{display:flex;gap:1vw;position:absolute;bottom:11%;left:50%;transform:translateX(-50%);align-items:center}
    #forever #shelfControls button{background:#05091ebf;border:1px solid #fff5;padding:.7em 1.4em}
    #forever #shelfControls #open35{color:#0a0d22;background:var(--accent);font-weight:700}
    #forever #shelfClose{position:absolute;right:4%;top:5%;font-size:1.15em;border:1px solid #fff6}
    body.in35:has(#shelf35:not([hidden])){cursor:auto}
  </style><div id="albumCaption"><label></label><h2></h2></div><button id="shelfClose">Close ×</button>
    <div id="stack35"></div><div id="shelfControls"><button id="prev35" aria-label="Previous album">←</button><button id="peek35">Preview world</button><button id="open35">Browse album ↗</button><button id="next35" aria-label="Next album">→</button></div>`;
  root.appendChild(stack);let focus35=0;
  const cards=albums.map((name,i)=>{
    const b=document.createElement('button');b.title=name;const im=new Image();im.alt=name;b.appendChild(im);
    b.onclick=()=>{if(i===focus35)preview35();else shelf35(i)};
    $('stack35').appendChild(b);return b
  });
  function preview35(){manual=focus35;stack.hidden=true;token='';reveal()}
  function shelf35(i){
    stack.hidden=false;focus35=(i+5)%5;stack.style.setProperty('--accent',hues[focus35]);
    stack.querySelector('label').textContent='999    /    ALBUM '+(focus35+1)+' OF 5';
    stack.querySelector('h2').textContent=albums[focus35];
    cards.forEach((b,j)=>{
      let d=(j-focus35+7)%5-2;
      const image=tags[j].firstChild.src;
      if(b.firstChild.src!==image){b.firstChild.src=image;b.style.backgroundImage='url("'+image+'")';b.style.backgroundSize='cover'}
      b.style.transitionDuration=info.still?'0s':'.44s';
      b.style.transform='translate3d('+d*91+'%,0,'+(-Math.abs(d)*19)+'vh) rotateY('+(-d*27)+'deg)';
      b.style.filter='brightness('+(1-.24*Math.abs(d))+')'
    })
  }
  $('stackButton').onclick=()=>shelf35(current);
  $('shelfClose').onclick=()=>{stack.hidden=true;reveal()};
  $('prev35').onclick=()=>shelf35(focus35-1);$('next35').onclick=()=>shelf35(focus35+1);
  $('peek35').onclick=preview35;$('open35').onclick=()=>{cmd='Album'+focus35;stack.hidden=true};
  let wheelAt=0;stack.onwheel=e=>{if(performance.now()-wheelAt>190){wheelAt=performance.now();shelf35(focus35+Math.sign(e.deltaY))}};
  addEventListener('keydown',e=>{
    if(mode!==3||e.repeat)return;
    if(e.code==='KeyW'||(!stack.hidden&&['ArrowLeft','ArrowRight','Escape','Enter'].includes(e.code))){
      e.preventDefault();e.stopImmediatePropagation();
      if(stack.hidden)shelf35(current);
      else if(e.code==='Enter')preview35();
      else if(e.code==='ArrowLeft'||e.code==='ArrowRight')shelf35(focus35+(e.code==='ArrowLeft'?-1:1));
      else{stack.hidden=true;reveal()}
    }
  },true);
  function update(s){
    if(s.jackets?.length)s.jackets.forEach((url,i)=>{
      if(!url||i>=5)return;let im=tags[i].firstChild;
      im.onload=()=>{if(!stack.hidden)shelf35(focus35);const a=pics[i];a.image.getContext('2d').drawImage(im,0,0,384,384);a.needsUpdate=true;loaded++};im.src=url
    });
    if(mode!==s.view35){mode=s.view35||0;stack.hidden=true;manual=-1;token='';selected=null;hint('');root.hidden=!mode;document.body.classList.toggle('in35',!!mode);reveal()}
    if(!mode){if(live){live.dispose();live=null}return}
    current=mode===3?(manual<0?(s.era>=0?s.era:2):manual):-1;
    const key=mode+'|'+current+'|'+s.key+'|'+s.album;
    if(token!==key){
      token=key;introAt=performance.now();root.style.setProperty('--accent',current<0?'#82efff':hues[current]);
      buttons.forEach(b=>b.classList.toggle('chosen',+b.dataset.m===mode));rail.hidden=mode!==3;
      $('intro35').innerHTML='<small></small><div></div>';
      $('intro35').firstChild.textContent=mode===1?'Bedroom   /   01':mode===2?'Night Drive   /   02':manual>=0?'Preview   /   0'+(current+1):s.era>=0?'Playing album':'Default world';
      $('intro35').lastChild.textContent=mode===1?'Select a sleeve or the turntable':mode===2?'Midnight express':albums[current];
      if(!s.still)$('intro35').animate([{opacity:0,transform:'translateY(10px)'},{opacity:1,transform:'none'}],520);
      tags.forEach((el,i)=>el.classList.toggle('selected',i===current))
    }
    $('auto35').classList.toggle('selected',manual===-1);$('auto35').style.background=manual===-1?'#050823ed':'#080921b0';
    if(s.img&&$('art35').getAttribute('src')!==s.img)$('art35').src=s.img;
    $('now35').firstChild.textContent=s.title||'Shadow Garden';$('now35').lastChild.textContent=s.artist||'MusicBee';
    $('time35').textContent=s.time;$('fill35').style.width=100*clamp(s.ms/Math.max(1,s.d))+'%';
    $('pp35').textContent=s.playing?'\uE769':'\uE768';
    const l=$('lyric35');l.hidden=!s.line;
    let road=mode===2||current===0||current===1;l.style.top=road?'19%':'auto';l.style.bottom=road?'auto':'16.5%';
    let cut=s.word>=0?s.wordEnd:Math.floor(s.line.length*s.progress);
    const ink=document.createElement('span'),next=document.createElement('small');ink.textContent=s.line.slice(0,cut);
    next.textContent=s.line?(s.sub||s.next):'';l.replaceChildren(ink,document.createTextNode(s.line.slice(cut)),next);
  }
  // Keep only the currently selected scene resident. Batch static solids by material.
  function make(k){
    const room=k===-2,drive=k===-1||k===0||k===1,storm=k===3,party=k===4;
    const sc=new T.Scene(),cam=new T.PerspectiveCamera(47,1,.055,245),group=new T.Group(),hits=[],steps=[],cache=new Map(),local=[];
    sc.add(group);let seed35=73238;
    const rnd=()=>((seed35=Math.imul(seed35,1664525)+1013904223>>>0)/4294967296);
    const tex=(w,h,f)=>{let tm=drawTex(w,h,f);local.push(tm);return tm};
    const mat=(c,lit=false)=>{if(c.isMaterial)return c;let id=c+'/'+lit;if(!cache.has(id))cache.set(id,lit?new T.MeshLambertMaterial({color:c}):basic(c));return cache.get(id)};
    const box=(p,x,y,z,w,h,d,c,lit=false)=>mesh(p,geo,mat(c,lit),x,y,z,w,h,d);
    const tile=(p,x,y,z,w,h,map,transparent=false)=>plane(p,basic(0xffffff,{map,transparent,depthWrite:!transparent,side:T.DoubleSide}),x,y,z,w,h);
    function light(x,y,z,c,power,reach){
      let o=new T.PointLight(c,power,reach,1.65);o.position.set(x,y,z);sc.add(o);return o
    }
    function bloom(p,x,y,z,w,h,c,a=.5){let o=halo(p,x,y,z,1,a);o.scale.set(w,h,1);o.material.color.set(c);return o}
    function hit(o,label,action){o.userData={label,action};hits.push(o);return o}
    function sign(txt,col,sz=104,w=768,h=176,face='Segoe UI Black'){
      return tex(w,h,(g)=>{g.font='italic 900 '+sz+'px "'+face+'"';g.textAlign='center';g.textBaseline='middle';g.fillStyle=col;g.shadowColor=col;
        for(let blur of [27,10,2]){g.shadowBlur=blur;g.fillText(txt,w/2,h*.49,w*.94);g.fillStyle='#fff'}})
    }
    function line(p,pts,c,thick=.015){
      let curve=new T.CatmullRomCurve3(pts.map(a=>new T.Vector3(...a)));
      return mesh(p,new T.TubeGeometry(curve,Math.max(10,pts.length*3),thick,6,false),mat(c),0,0,0)
    }
    function batch(p){
      const batches=new Map();
      for(let a of p.children.slice()){
        if(a.geometry!==geo||a.material.transparent||hits.includes(a))continue;
        let list=batches.get(a.material)||[];list.push(a);batches.set(a.material,list)
      }
      for(let [m,list] of batches){if(list.length<3)continue;
        let merged=new T.InstancedMesh(geo,m,list.length);
        list.forEach((o,i)=>{o.updateMatrix();merged.setMatrixAt(i,o.matrix);p.remove(o)});merged.frustumCulled=false;p.add(merged)
      }
    }
    const tone=k===1?['#16091c','#731332','#ff413b','#ffb356','#ff4d23','#ffe79b']:
      k===0?['#020624','#123e93','#0387d4','#ffe68d','#00acef','#4ff8ff']:
      k===2?['#311747','#ab477f','#ff777f','#ffcc7c','#ff8491','#fff1b9']:
      storm?['#020918','#263659','#647f94','#b6eafa','#73bcff','#eefbff']:
      party?['#150b40','#481086','#ab3fec','#ff6d9d','#ff5ee6','#6effff']:
      ['#040922','#221466','#972677','#fa6574','#ff358f','#26daff'];
    function skyMap(w,h,night=false){
      return tex(w,h,(g)=>{
        const grad=g.createLinearGradient(0,0,0,h);
        const pal=night?['#06051c','#181960','#762e98','#ff688e']:tone;
        [0,.37,.69,.86].forEach((a,i)=>grad.addColorStop(a,pal[i]));g.fillStyle=grad;g.fillRect(0,0,w,h);
        for(let i=0;i<1300;i++){g.globalAlpha=rnd()*.77;g.fillStyle=i%6?'white':tone[5];let r=rnd()*1.8;g.fillRect(rnd()*w,rnd()*h*.72,r,r)}
        g.globalAlpha=1;
        let cx=w*(night?.68:storm?.61:.5),cy=h*(night?.47:drive?.664:.59),r=h*(night?.125:drive?.184:storm?.108:.161);
        let fog=g.createRadialGradient(cx,cy,r*.6,cx,cy,r*2.15);
        fog.addColorStop(0,tone[3]+'97');fog.addColorStop(1,tone[3]+'00');g.fillStyle=fog;g.fillRect(0,0,w,h);
        g.save();g.beginPath();g.arc(cx,cy,r,0,pi*2);g.clip();
        let sun=g.createLinearGradient(0,cy-r,0,cy+r);sun.addColorStop(0,night?'#fafaff':'#fff7c8');sun.addColorStop(.46,night?'#e4bcff':tone[3]);sun.addColorStop(1,tone[4]);g.fillStyle=sun;
        if(drive&&!night){for(let j=-20;j<20;j++)g.fillRect(0,cy+j*r/20,w,(j<-6?1.05:(.97-.021*(j+6)))*r/20)}
        else g.fillRect(0,0,w,h);g.restore();
        for(let m=0;m<45;m++){
          let x=w*rnd(),y=h*(.35+rnd()*.48),a=(storm?.19:.058);
          g.fillStyle=storm?'#111537':'#ffbecd';
          for(let j=0;j<21;j++){g.globalAlpha=a*rnd();g.beginPath();g.ellipse(x+(rnd()-.5)*w*.22,y+rnd()*h*.032,12+rnd()*w*.056,1+rnd()*h*.023,0,0,2*pi);g.fill()}
        }
        g.globalAlpha=1;
        for(let layer=0;layer<4;layer++){
          if(drive||night||party){
            for(let x=0;x<w;){
              let dx=5+rnd()*w*.023,ht=h*((night?.16:.057)+rnd()*(night?.31:.15))*(.47+.53*Math.abs(x/w-.5)*2),y=h*(.875+.041*layer)-ht;
              g.fillStyle=['#412967','#291952','#17143f','#0d0c2c'][layer];g.fillRect(x,y,dx,h-y);
              if(rnd()>.55)g.fillRect(x+dx*.45,y-ht*.25,1.7,ht*.35);
              for(let ix=x+3;ix<x+dx-2;ix+=5)for(let iy=y+4;iy<h;iy+=7)if(rnd()>.61){g.fillStyle=rnd()>.45?'#ffd393':'#97b9ff';g.fillRect(ix,iy,2,3)}
              x+=dx+1
            }
          }else{
            g.beginPath();g.moveTo(0,h);for(let x=0;x<=w;x+=3){
              let slope=Math.abs(x/w-.5)*2;
              g.lineTo(x,h*(.684+.024*layer-(.23+.06*sin(.011*x+layer)+.037*sin(.034*x-layer*3)+rnd()*.023)*slope))
            }
            g.lineTo(w,h);g.fillStyle=storm?['#425a78','#313f64','#192847','#0e1933'][layer]:['#b85577','#853965','#4b2857','#271939'][layer];g.fill()
          }
        }
      })
    }
    function rain(){
      const n=950,arr=new Float32Array(n*6);
      for(let j=0;j<n;j++){let i=j*6,x=rnd()*32-16,y=rnd()*13,z=8-rnd()*36;
        arr.set([x,y,z,x+.045,y+.3+rnd()*.22,z-.07],i)}
      const buf=new T.BufferGeometry();buf.setAttribute('position',new T.BufferAttribute(arr,3));
      const drops=new T.LineSegments(buf,new T.LineBasicMaterial({color:0xb9dfff,...add,opacity:storm?.21:.14}));drops.frustumCulled=false;sc.add(drops);
      steps.push((t,p,s)=>{drops.visible=!s.still&&!s.low;for(let j=0;j<n;j++){let i=j*6,y=(j*.763-t*9%13+13)%13;arr[i+1]=y;arr[i+4]=y+.33}buf.attributes.position.needsUpdate=true})
    }
    if(room){
      const black=0x101326,pink=0xff329c,blue=0x28caff,cream=0xffda96;
      const solid=(...a)=>box(group,...a,true);
      const rect=(...a)=>box(group,...a);
      sc.background=new T.Color(0x170f32);sc.add(new T.HemisphereLight(0xffddff,0x8855ee,1.04));
      light(-3.8,4,-2.1,pink,16,7);light(3.5,3.7,-1.8,blue,16,9);light(0,4,1,0x9966ff,9,7);
      // Painted boards, edge lighting, ceiling and wall trim.
      solid(0,3,-4.25,14,6.3,.19,0x524465);solid(0,6.06,-.6,14, .15,8,0x29264b);
      for(let side of [-1,1]){
        solid(side*6.91,3,-.8,.2,6.2,7,0x362755);
        rect(side*6.78,5.86,-.7,.045,.05,7,side<0?pink:blue);
        rect(side*6.78,3,-4.07,.045,5.8,.04,side<0?pink:blue)
      }
      for(let i=0;i<26;i++)solid(-6.75+i*.54,-.08,-.7,.53,.13,8.2,i%3===0?0x473647:0x382d44);
      for(let i=0;i<40;i++)solid(-6.75+i*.17,3,-4.12,.13,5.98,.04,i%3===0?0x292238:0x201931);
      rect(0,5.86,-4.02,13.58,.052,.045,0xce89ff);bloom(group,-2,5.81,-3.9,16,.94,0xf72bff,.56);
      // City window with mullions and suspended warm string lights.
      const windowGlass=tile(group,3.35,3.64,-4.01,6.12,3.86,skyMap(1280,750,true));
      hit(windowGlass,'Explore Night Drive','ride');
      for(let i=0;i<=4;i++)rect(.28+i*1.535,3.64,-3.93,i===0||i===4?.14:.076,4,.11,black);
      for(let y of [1.68,4.68,5.6])rect(3.35,y,-3.87,6.27,.095,.17,black);
      solid(3.35,1.56,-3.72,6.46,.12,.6,0x656789);
      for(let i=0;i<4;i++)solid(3.35,5.5-i*.13,-3.8,6.23,.065,.23,0x392e54).rotation.x=.45;
      const bulb=new T.SphereGeometry(1,10,9),cord=[];
      for(let i=0;i<28;i++){
        let x=-.06+i*.245,y=5.78-.74*Math.abs(sin(i*pi/14));
        cord.push([x,y,-3.58]);mesh(group,bulb,mat(cream),x,y-.048,-3.58,.031,.046,.03);
        if(i%2===0)bloom(group,x,y-.04,-3.5,.4,.4,cream,.63)
      }line(group,cord,black,.009);
      // Cut neon wall sign with a halo over ribbed acoustic panels.
      const neon=hit(tile(group,-3.47,4.96,-3.94,4,1.57,sign('999','#ff0087',200,590,260),true),'Open the 999 Vault','Digit9');
      bloom(group,-3.47,4.93,-3.8,7,2.2,pink,.31);
      for(let i=0;i<5;i++){
        let x=-5.91+i*1.212;
        solid(x,3.35,-4,1.16,1.18,.17,0x090916);
        hit(tile(group,x,3.35,-3.89,1.056,1.056,pics[i]),albums[i]+'  ·  Browse tracks','Album'+i);
        rect(x,2.715,-3.92,1.07,.014,.032,i<3?pink:blue)
      }
      // Studio monitors, record player, amp, LED equalizer and record crate.
      solid(-3.04,1.39,-1.86,7.05,.16,2.46,0x916776);
      rect(-3.04,1.29,-.65,7.05,.035,.025,pink);
      bloom(group,-3.2,1.26,-.56,8,.35,pink,.72);
      for(let x of [-6.24,.16])solid(x,.65,-1.9,.27,1.3,2.13,0x201735);
      const disc=new T.CylinderGeometry(1,1,1,64),rim=new T.TorusGeometry(1,.045,6,44);
      const cyl=(p,x,y,z,r,h,c)=>mesh(p,disc,mat(c),x,y,z,r,h,r);
      let woof=[];
      for(let x of [-5.81,-.27]){
        solid(x,2.094,-2.43,.88,1.26,.76,0x252331);
        for(let j of [0,1]){
          const y=1.88+j*.567,r=j?.145:.305;
          cyl(group,x,y,-2.035,r,.078,0x090617).rotation.x=pi/2;
          let o=mesh(group,rim,mat(j?pink:blue),x,y,-1.99,r*.87,r*.87,.7);if(!j)woof.push(o);
          mesh(group,bulb,mat(0x372745,true),x,y,-1.982,.51*r,.51*r,.093)
        }
      }
      solid(-3.06,2.03,-2.86,4.06,1.07,.09,black);rect(-3.06,2.04,-2.80,3.9,.91,.04,0x060717);
      const eq=[];for(let i=0;i<55;i++)eq.push(box(sc,-4.91+i*.068,1.98,-2.77,.042,.25,.02,i%9?i<26?0xff56ac:0x76daff:cream));
      const deck=new T.Group();deck.position.set(-3.26,1.46,-1.43);sc.add(deck);
      hit(box(deck,0,.08,0,2.82,.2,1.49,0x403854,true),'Play or pause','Space');
      const lp=hit(cyl(deck,-.37,.212,0,.699,.068,0x090917),'Play or pause','Space');
      for(let i=0;i<9;i++){
        let r=.31+i*.045;let o=mesh(deck,rim,mat(i%2?0x45304f:0x25204a),-.37,.251,0,r,r,.08);o.rotation.x=pi/2;o.scale.set(r,r,.08)
      }
      const recordLabel=cyl(deck,-.37,.258,0,.235,.012,pink);cyl(deck,-.37,.277,0,.043,.043,cream);
      let pin=box(deck,-.37,.266,.15,.038,.012,.085,0xffffff);
      cyl(deck,.56,.26,-.5,.119,.13,black);
      line(deck,[[.56,.37,-.51],[.56,.37,.07],[.24,.35,.33],[.1,.31,.34]],0xdfd3f3,.027);
      for(let i=0;i<4;i++)cyl(deck,1.08,.203,-.5+i*.312,.076,.095,i%2?cream:blue);
      for(let i=0;i<14;i++)solid(-6+i*.174,.55,-1.64,.135,1.07,1.05,[0xae4168,0xddbb66,0x49558f,0x863976,0x22203d][i%5]);
      solid(-4.85,.1,-1.68,2.78,.2,1.4,black);
      hit(tile(group,-1.46,2.1,-1.65,1.23,1.23,sleeve),'Now playing  ·  999 Vault','Digit9').rotation.x=-.13;
      // Bed, folded duvet, stitched pillows, bedside lamp and leafy plant.
      solid(4,.58,-1.14,4.96,.92,5.33,0x302140);solid(4,1.86,-3.47,4.98,1.89,.22,0x383251);
      solid(4,1.14,-1.14,4.88,.44,5.23,0xa49dc5);
      const soft=new T.SphereGeometry(1,30,18);
      for(let i=0;i<2;i++)mesh(group,soft,mat(i?0xb9b7da:0x8881bb,true),2.86+i*2.25,1.65,-2.62,1.32,.41,.85).rotation.x=.32;
      solid(4,1.41,-.1,5.1,.33,3.62,0x363a83);
      for(let i=0;i<19;i++){
        let x=1.6+i*.265;
        mesh(group,soft,mat(i%3?0x3f4388:0x484987,true),x,1.53,-.16,.265,.134+.037*sin(i),1.86);
        mesh(group,soft,mat(0x3f4388,true),x,1.03,1.625,.215,.64,.106)
      }
      solid(4,1.67,-1.69,5.23,.165,.37,0xbf6fb1);
      solid(.967,.66,-2.73,.98,1.29,1.08,0x624365);cyl(group,.985,1.67,-2.67,.055,.78,cream);
      mesh(group,new T.CylinderGeometry(.245,.42,.54,28),mat(0xffbc7e),.985,2,-2.67);
      light(.96,2.18,-2.43,0xff7054,4,3.4);bloom(group,.985,2,-2.23,2.2,1.75,0xffad65,.55);
      for(let j=0;j<2;j++){
        let x=j?5.87:-6.3,z=j?-3.12:-1.41,y=j?2.68:1.51;
        cyl(group,x,y+.23,z,.28,.445,0x503753);
        for(let i=0;i<13;i++){
          let a=6.28*i/13;let leaf=mesh(group,soft,mat(i%3?0x288769:0x205965,true),x+.25*cos(a),y+.65+rnd()*.45,z+.3*sin(a),.11,.67,.085);
          leaf.rotation.z=-.8*cos(a);leaf.rotation.x=.7*sin(a)
        }
      }
      const rug=tex(900,430,(g,w,h)=>{g.fillStyle='#1e183a';g.fillRect(0,0,w,h);g.strokeStyle='#85549b';g.lineWidth=4;
        for(let i of [14,22,41])g.strokeRect(i,i,w-i*2,h-i*2);
        for(let i=0;i<10;i++){g.beginPath();g.ellipse(450,215,156-i*10,156-i*10,0,0,2*pi);g.stroke()}});
      tile(group,-2.21,.001,1.28,6.15,2.98,rug).rotation.x=-pi/2;
      batch(group);
      steps.push((t,p,s)=>{
        pin.position.set(-.37+.15*sin(t*3.49),.267,.15*cos(t*3.49));pin.rotation.y=t*3.49;
        eq.forEach((bar,i)=>{bar.scale.y=.04+(.44+.38*sin(15*i+t*7)*sin(20*i+t*3))*p;bar.position.y=1.64+bar.scale.y/2});
        woof.forEach(o=>o.scale.x=o.scale.y=.232+.041*p);
        cam.position.set(-.54+(s.still?0:mx*.31),4.47+(s.still?0:my*.12),7.1+Math.max(0,1.66-cam.aspect)*5.5);
        cam.lookAt(-.29,2.62,-2.42)
      })
    }
    if(!room){
      sc.background=new T.Color(tone[0]);sc.fog=new T.FogExp2(tone[1],drive?.013:.009);
      const horizon=tile(sc,0,25,-132,354,141,skyMap(2048,1056));horizon.material.fog=false;
      const water=new T.ShaderMaterial({
        uniforms:{tm:{value:0},glow:{value:0},a:{value:new T.Color(tone[4])},b:{value:new T.Color(tone[5])},c:{value:new T.Color(tone[3])},road:{value:drive?1:0}},
        vertexShader:'varying vec3 v;void main(){vec4 w=modelMatrix*vec4(position,1.);v=w.xyz;gl_Position=projectionMatrix*viewMatrix*w;}',
        fragmentShader:`varying vec3 v;uniform vec3 a,b,c;uniform float tm,glow,road;
        float hash(vec2 p){vec3 u=fract(p.xyx*.1031);u+=dot(u,u.yzx+33.33);return fract((u.x+u.y)*u.z);}
        void main(){
          vec2 p=v.xz;float x=abs(p.x);
          float t=tm*(road>.5?13.:1.);float z=p.y-t;
          float f=sin(z*29.+sin(p.x*8.+z)*2.)+sin(z*53.+p.x*3.)+sin(z*13.+p.x*7.);
          float n=hash(floor(vec2(p.x*11.,z*48.)));
          float rip=mix(f*.18+n,.48,smoothstep(5.,55.,-p.y));vec3 col=vec3(.006,.005,.023);
          if(road>.5){
            float lane=1.-smoothstep(.035,.115,abs(x-2.55));lane*=step(4.1,mod(z,7.3));
            float stripe=1.-smoothstep(.05,.1,abs(x-6.35));
            col+=lane*vec3(.41,.5,.78)+stripe*c;
            vec3 light=p.x>0.?b:a;float r=x+.29*rip;
            col+=light*(.09+.6*glow)*exp(-abs(r-5.24)*1.3)*(.62+.4*rip)*(.63+.36*cos(z*.46));
            col+=light*.29*exp(-abs(x-6.7)*.66);
            float tail=exp(-abs(x+.08*rip-1.)*3.1)*smoothstep(-.5,1.,p.y);
            col+=vec3(1.,.01,.076)*tail*(.23+.26*rip)+a*.09*exp(-x*.32);
            col+=c*exp(-x*.7)*.17*(.72+rip*.36);
            col+=vec3(.023,.024,.043)*n;
          }else{
            float s=abs(p.x+f*.43+rip*.47);
            col+=a*(.095+.12*rip+.05*glow);
            col+=mix(a,c,.77)*exp(-s*.28)*(.3+max(0.,rip)*.65)*(.75+.2*sin(p.y*22.));
            col+=b*(.089+.062*f)*exp(-abs(s-7.)*.35);
          }
          col=mix(col,a*.27,smoothstep(16.,130.,-p.y)*.83);gl_FragColor=vec4(max(col,vec3(.0)),1.);
          #include <colorspace_fragment>
        }`});
      const floor=plane(sc,water,0,0,-56,270,144);floor.rotation.x=-pi/2;
      steps.push((t,p)=>{water.uniforms.tm.value=t;water.uniforms.glow.value=p});
      if(storm||k===-1||k===0)rain();
    }
    if(drive){
      const tracks=[];
      const nightWindows=Array.from({length:5},(_,i)=>tex(192,512,(g,w,h)=>{
        g.fillStyle=i%2?'#101337':'#101027';g.fillRect(0,0,w,h);
        for(let y=5;y<h;y+=14)for(let x=4;x<w;x+=13){
          let on=rnd()>.59;g.fillStyle=on?(rnd()>.29?tone[(i%2)+4]:'#ffca87'):'#383467';
          g.globalAlpha=on?rnd()*.85+.12:.46;g.fillRect(x,y,9,6)
        }
      })).map(map=>basic(0xffffff,{map}));
      const signs=['999','AFTER DARK','FOREVER','MIDNIGHT','999','VAULT'];
      if(k===0)signs.splice(0,6,'GOODBYE','999','G R','999','G & G R','GOOD RIDDANCE');
      if(k===1)signs.splice(0,6,'RACE','999','D R F L','999','OVERDRIVE','FINISH');
      const ads=signs.map((s,i)=>sign(s,tone[4+i%2],i%2?85:140));
      for(let j=0;j<7;j++){
        let sector=new T.Group();sc.add(sector);tracks.push(sector);
        for(let side of [-1,1]){
          let col=side<0?tone[4]:tone[5];
          for(let i=0;i<6;i++){
            let h=5+rnd()*22,x=side*(11+Math.floor(i/3)*6.8+rnd()*4),z=2-i%3*5.8;
            box(sector,x,h*.5,z,4.3,h,5,nightWindows[Math.floor(rnd()*5)]);
            if(i%2===0)box(sector,x-side*2.18,h*.5,z+2.45,.082,h,.076,col);
            if(i===1){
              let billboard=tile(sector,side*8.04,4.65,z,4.69,1.48,ads[(j+(side+1)*2)%6],true);
              billboard.rotation.y=-side*1.32
            }
          }
          box(sector,side*6.9,.325,0,.31,.65,18,0x161936);
          box(sector,side*6.87,.671,0,.35,.046,18,col);
          for(let i=0;i<6;i++)box(sector,side*6.7,.34,-8+3*i,.04,.14,.87,0xffdf92);
          box(sector,side*6.8,3.12,0,.122,6.08,.135,0x343754);
          box(sector,side*5.95,6.09,0,1.97,.12,.13,0x565678);
          box(sector,side*5.31,5.99,0,.92,.125,.28,col);
          bloom(sector,side*5.31,5.88,.18,4,3,col,.76);
          for(let a=0;a<3;a++)box(sector,side*7.25,1.37+a*.44,0,.13,.04,18,col)
        }
        if(j%3===1){
          box(sector,0,7.46,0,15,.69,.28,0x161633);box(sector,0,7.09,0,15,.05,.31,tone[4]);
          tile(sector,0,7.53,.16,4.8,1.14,ads[j===1?2:0],true)
        }
        batch(sector)
      }
      // Low-slung coupe, rear glass and an illuminated wraparound tail.
      sc.add(new T.HemisphereLight(0xaaaaee,0x694982,1.6));
      const car=new T.Group();sc.add(car);
      const paint=k===0?0x145db8:k===1?0xa61326:0x372763;
      const body=(x,y,z,w,h,d,c)=>box(car,x,y,z,w,h,d,c,true);
      body(0,.51,0,3.16,.58,4.34,paint);
      body(0,.71,0,3.04,.43,4.26,paint);
      body(0,.942,-.39,2.68,.41,2.73,0x10112b);
      body(0,1.304,-.26,2.22,.067,1.58,paint);
      body(0,1.096,.962,2.33,.064,1.07,0x11142b).rotation.x=.41;
      for(let i=0;i<6;i++)box(car,0,.99+i*.056,1.33-i*.126,2.31,.013,.034,0x716391);
      body(0,.594,2.185,3.02,.411,.105,0x08081b);
      for(let a of [-1,1]){
        for(let b of [-1,1])mesh(car,new T.CylinderGeometry(.382,.382,.34,24),mat(0x070715),a*1.468,.386,b*1.26).rotation.z=pi/2;
        body(a*1.24,1.084,.984,.115,.124,1.13,paint).rotation.x=.4;
        body(a*1.57,1.022,-.64,.51,.152,.344,paint);
        body(a*1.05,1.056,1.877,.067,.294,.174,0x191534);
        box(car,a*1.546,.78,.056,.054,.068,3.95,a<0?tone[4]:tone[5]);
        box(car,a*1.25,.422,2.24,.43,.051,.025,0xf62632);
        for(let j=0;j<3;j++)box(car,a*(.84+j*.22),.64,2.243,.145,.11,.025,0xff163d);
        bloom(car,a*1.078,.71,2.295,2.16,.83,0xff0027,.99);
        bloom(car,a*1.35,.14,1.48,1.16,.38,tone[4],.95)
      }
      body(0,1.197,1.913,3.34,.076,.321,0x12142d);box(car,0,1.22,2.076,3.26,.02,.016,tone[4]);
      box(car,0,.76,2.25,2.86,.045,.027,0xff4459);box(car,0,.413,2.245,.6,.249,.05,0xffe9bf);
      tile(car,0,.417,2.277,.578,.207,tex(230,77,(g,w,h)=>{g.fillStyle='#ffdfa4';g.fillRect(0,0,w,h);g.fillStyle='#230d36';g.font='italic 900 70px Segoe UI Black';g.textAlign='center';g.fillText('999',w/2,62)}));
      light(-3.3,3,2,tone[4],10,7);light(3.3,3,1,tone[5],14,8);
      batch(car);
      steps.push((t,p,s)=>{
        tracks.forEach((sector,j)=>{sector.position.z=9-((j*18+126-t*13%126)%126)});
        let offset=.26*sin(t*.5);car.position.x=offset;car.rotation.y=-.011*cos(t*.5);
        cam.position.set(offset*.62+(s.still?0:mx*.42),2.59+.069*sin(t*.92),8.55+Math.max(0,1.5-cam.aspect)*2.1);
        cam.lookAt(0,1.53,-9.6)
      })
    }
    if(!room&&!drive){
      if(party){
        const wheel=new T.Group();wheel.position.set(-7.1,6.6,-13);sc.add(wheel);
        for(let r of [4.79,4.99,3.9,.76])mesh(wheel,new T.TorusGeometry(r,.047,6,100),mat(r>4.8?0xff6af8:0xfbd87e),0,0,0);
        for(let i=0;i<24;i++){
          let a=i*pi/12;
          box(wheel,2.5*cos(a),2.5*sin(a),0,5,.034,.031,i%2?0xfd57cc:0xa578fa).rotation.z=a;
          box(wheel,5.05*cos(a),5.05*sin(a),0,.43,.33,.26,i%2?0xffcc5c:0x77e8ff)
        }
        for(let j of [-1,1])box(group,-7.1+j*1.2,3.23,-12.87,.16,7.2,.16,0xff7ed2).rotation.z=j*.35;
        for(let i=0;i<4;i++){
          let x=2.6+i*3,ht=2+rnd()*2;
          mesh(group,new T.ConeGeometry(1.98,ht,22),mat(i%2?0xfa4899:0x945ae4),x,ht*.5+.9,-12);
          box(group,x,.52,-12,3.9,1.04,2.5,0x301339);
          box(group,x,1.03,-10.72,3.9,.083,.07,0xffda88);
          for(let j=0;j<5;j++)box(group,x-1.4+j*.7,.48,-10.72,.18,.86,.08,i%2?0xfa4899:0x945ae4)
        }
        for(let j=0;j<5;j++){
          let buf=new T.BufferGeometry(),a=new Float32Array(216*3);
          for(let i=0;i<a.length;i+=3){let ang=2.4*i,rr=.16+rnd()*.84;a[i]=rr*cos(ang);a[i+1]=rr*sin(ang);a[i+2]=rnd()-.5}
          buf.setAttribute('position',new T.BufferAttribute(a,3));
          let burst=new T.Points(buf,new T.PointsMaterial({size:.172,color:[0x7affff,0xff74bc,0xffbb7e,0xffdeaa,0xff86ff][j],map:glowTex,...add}));sc.add(burst);
          steps.push(t=>{let age=(.32*t+j*.432+.21)%1;burst.position.set(j*9-16,14+sin(j*2)*4-5*age*age,-25);burst.scale.setScalar(.1+6*Math.sqrt(age));burst.material.opacity=sin(age*pi)})
        }
        steps.push(t=>wheel.rotation.z=t*.085)
      }else{
        const shard=new T.OctahedronGeometry(1),pet=new T.SphereGeometry(1,7,5),crown=new T.Group();sc.add(crown);
        if(storm){
          for(let i=0;i<32;i++){let side=i%2?1:-1,z=rnd()*30-29,h=2+rnd()*10;
            let obj=mesh(group,shard,mat(i%4===0?0x254569:0x101b39),side*(6+rnd()*13),.3,z,1.4,h,1.8);obj.rotation.z=(rnd()-.5)*.67;
            let edge=new T.LineSegments(new T.EdgesGeometry(shard),new T.LineBasicMaterial({color:0x9ad5ff,transparent:true,opacity:.44}));obj.add(edge)
          }
          let crack=[];
          for(let i=0;i<18;i++)crack.push([7+sin(i*2.3)*.49+i*.099,19-.8*i,-38]);
          line(group,crack,0xafceff,.048);
        }else{
          // Foreground cherry branches built from curved limbs and clustered flowers.
          for(let side of [-1,1]){
            for(let i=0;i<6;i++){
              let x0=side*(8+rnd()*2),z=-rnd()*7;
              let pts=[[x0,-.1,z],[x0*.85,1.4,z],[x0*.95,3+i*.38,z],[x0*(.75-i*.035),4+i*.42,z-.5],[x0*(.53-i*.036),4.9+i*.47,z-.68]];
              line(group,pts,0x291531,.056+i*.012);
              for(let j=0;j<38;j++){let t=rnd(),x=pts[3][0]*(1-t)+pts[4][0]*t,y=pts[3][1]*(1-t)+pts[4][1]*t;
                mesh(group,pet,mat([0x9a3459,0xf8849b,0xffb49f,0xc74679][j%4]),x+rnd()*1.1-.55,y+rnd()*.73-.36,z-rnd(),.134,.087,.116)}
            }
          }
        }
        for(let j=0;j<3;j++){
          let n=storm?34:123,obj=new T.InstancedMesh(storm?shard:pet,mat((storm?[0x88dbfd,0x41659f,0x182338]:[0xef4976,0xff99aa,0xffc3bd])[j]),n);
          obj.frustumCulled=false;crown.add(obj);let dummy=new T.Object3D();
          steps.push((t,p,s)=>{
            obj.visible=!s.low||j<2;
            for(let i=0;i<n;i++){let a=j*n+i,f=a*1.337;
              dummy.position.set(sin(f)*12+.68*sin(t+f),((a*2.477+12-t*(storm?.37:1.12)%12)%12)-1,(a*1.717)%20-15);
              dummy.rotation.set(t+f,f+t*.37,f*.87+t);dummy.scale.set(.053,.019,storm?.25:.104);dummy.updateMatrix();obj.setMatrixAt(i,dummy.matrix)
            }obj.instanceMatrix.needsUpdate=true
          })
        }
      }
      const gallery=new T.Group();sc.add(gallery);
      box(gallery,0,0,-.106,3.83,3.83,.18,0x120d24);
      box(gallery,0,0,.004,3.746,3.746,.02,tone[4]);
      hit(tile(gallery,0,0,.039,3.68,3.68,pics[k]),'Browse '+albums[k],'Album'+k);
      bloom(gallery,0,0,-.3,9.85,8.14,tone[4],.6);
      gallery.position.set(0,2.64,-1.6);
      for(let j=0;j<3;j++){
        const ring=mesh(group,new T.TorusGeometry(1,.006,6,120),mat(j===0?tone[5]:tone[4]),0,.083,-1.4);
        ring.rotation.x=pi/2;
        steps.push((t,p)=>{ring.scale.setScalar(2.33+j*.59+.21*p+.15*sin(1.4*t+j))})
      }
      steps.push((t,p,s)=>{cam.position.set(s.still?0:mx*.36+.33*sin(.16*t),3.26+sin(t*.22)*.09,8.99+Math.max(0,1.12-cam.aspect)*4);cam.lookAt(0,2.48,-1.6)})
    }
    batch(group);
    return {k,cam,hits,run(t,p,s){
      if(cam.aspect!==camera.aspect){cam.aspect=camera.aspect;cam.updateProjectionMatrix()}
      for(let step of steps)step(t,p,s);
      renderer.setRenderTarget(null);renderer.render(sc,cam)
    },dispose(){
      const materials=new Set(),geos=new Set();
      sc.traverse(o=>{if(o.isInstancedMesh)o.dispose();if(o.material)materials.add(o.material);if(o.geometry&&o.geometry!==geo&&o.geometry!==quad&&!o.isSprite)geos.add(o.geometry)});
      for(let m of materials)m.dispose();for(let g of geos)g.dispose();for(let a of local)a.dispose();sc.clear()
    }}
  }
  function render(s,t,p,now,dt35){
    const k=mode===1?-2:mode===2?-1:current;
    if(!live||k!==live.k){if(live)live.dispose();live=make(k);frames35=0;hint('')}
    live.run(t*(s.speed||1),p,s);frames35++;
    $('intro35').style.opacity=(mode===2||current===1||current===0)&&s.line?0:clamp(1-(now-introAt-2600)/590);
    frameStats35(s,now,dt35)
  }
  return {update,render,get k(){return live?.k},get loaded(){return loaded},get drawn(){return frames35},get scene(){return live}}
})();

