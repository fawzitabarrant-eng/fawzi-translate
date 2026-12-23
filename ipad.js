const $=id=>document.getElementById(id);
let worker,ready=false,preparing=false,recording=false,ctx,stream,source,node,mute;
let blocks=[],samples=0,quiet=0,voiced=false,overlap=false,pre=[],pending=0,sequence=0;
let fileBusy=false,finishFile=null,lastError='',noise=0.0007;
function status(t,error=false){$('status').textContent=t;$('status').className=error?'muted error':'muted'}
function controls(){
  const busy=preparing||recording||pending>0||fileBusy;
  $('prepare').disabled=busy; $('lang').disabled=busy; $('engine').disabled=busy;
  $('start').disabled=!ready||busy; $('stop').disabled=!recording;
  $('file').disabled=!ready||busy;
  $('badge').textContent=recording?'Écoute active':pending?'Traitement':'En attente';
  $('badge').className='pill'+(recording?' live':'');
}
function ensureWorker(){
  if(worker)return;
  worker=new Worker('./ipad-worker.js?v=6',{type:'module'});
  worker.onmessage=({data:d})=>{
    if(d.type==='status')status(d.text);
    if(d.type==='progress'&&d.total)$('progress').style.width=Math.min(100,d.loaded/d.total*100)+'%';
    if(d.type==='ready'){ready=true;preparing=false;$('progress').style.width='100%';status('IA prête · '+d.backend);controls()}
    if(d.type==='result'){
      $('empty').hidden=true;$('empty').style.display='none';
      for(const [id,value] of [['text',d.translation],['originalText',d.original]]){
        const el=$(id);el.textContent+=(el.textContent?' ':'')+value;
      }
      $('originalDetails').hidden=false;
      const box=$('text').parentElement;box.scrollTop=box.scrollHeight;
    }
    if(d.type==='error'){lastError=d.text;status(d.text,true);if(!ready){preparing=false;controls()}}
    if(d.type==='done'){
      pending=Math.max(0,pending-1);
      if(finishFile){const f=finishFile;finishFile=null;f()}
      if(lastError){status(lastError,true);lastError=''}
      else status(recording?'Écoute active · '+pending+' portion(s) en attente':pending?'Traitement en cours…':'Traitement terminé.');
      controls();
    }
  };
  worker.onerror=e=>{
    status('Moteur indisponible : '+e.message,true);ready=false;preparing=false;pending=0;
    worker.terminate();worker=null;stopCapture(false);controls();
  };
}
$('prepare').onclick=()=>{
  ready=false;preparing=true;ensureWorker();status('Téléchargement de l’IA… Le mode Turbo peut dépasser 1,6 Go.');
  worker.postMessage({type:'prepare',engine:$('engine').value,language:$('lang').value});controls();
};
for(const id of ['lang','engine'])$(id).onchange=()=>{
  ready=false;status('Prépare le moteur pour ces réglages.');controls();
};
function resample(parts,rate){
  const n=parts.reduce((s,x)=>s+x.length,0),raw=new Float32Array(n);
  let k=0;for(const x of parts){raw.set(x,k);k+=x.length}
  if(rate===16000)return raw;
  const out=new Float32Array(Math.round(n*16000/rate)),ratio=rate/16000;
  for(let i=0;i<out.length;i++){
    const a=Math.floor(i*ratio),b=Math.min(n,Math.max(a+1,Math.floor((i+1)*ratio)));
    let sum=0;for(let j=a;j<b;j++)sum+=raw[j];out[i]=sum/(b-a);
  }
  return out;
}
function submit(audio,hasOverlap){
  pending++;worker.postMessage({type:'audio',audio,language:$('lang').value,
    overlap:hasOverlap,sequence:sequence++},[audio.buffer]);controls();
}
function send(final){
  if(!samples||!ctx)return;
  const audio=resample(blocks,ctx.sampleRate);
  if(audio.length>=8000)submit(audio,overlap);
  if(final){blocks=[];samples=0;overlap=false;return}
  const keep=Math.round(ctx.sampleRate*0.8),raw=new Float32Array(samples);
  let pos=0;for(const b of blocks){raw.set(b,pos);pos+=b.length}
  const tail=raw.slice(-keep);blocks=[tail];samples=tail.length;overlap=true;
}
function receive(x){
  if(!recording)return;
  let power=0;for(const v of x)power+=v*v;
  const rms=Math.sqrt(power/x.length),loud=rms>Math.max(0.002,Math.min(0.008,noise*3));
  if(!voiced&&!loud)noise=noise*.95+rms*.05;
  if(!voiced){
    pre.push(x);if(pre.length>3)pre.shift();
    if(!loud)return;
    blocks=pre;pre=[];samples=blocks.reduce((s,b)=>s+b.length,0);voiced=true;quiet=0;
  }else{blocks.push(x);samples+=x.length;quiet=loud?0:quiet+x.length}
  if(pending>=6){stopCapture(true);status('Traitement trop lent. Écoute arrêtée pour éviter de perdre des mots.',true);return}
  if(quiet>ctx.sampleRate*.35){send(true);voiced=false;quiet=0}
  else if(samples>=ctx.sampleRate*3.2)send(false);
}
async function stopCapture(flush){
  recording=false;
  if(flush&&samples)send(true);
  if(node){node.port.onmessage=null;node.disconnect();node=null}
  if(source){source.disconnect();source=null}
  if(mute){mute.disconnect();mute=null}
  if(stream){stream.getTracks().forEach(t=>t.stop());stream=null}
  if(ctx){const c=ctx;ctx=null;try{await c.close()}catch{}}
  blocks=[];samples=0;voiced=false;overlap=false;pre=[];controls();
}
$('start').onclick=async()=>{
  try{
    ensureWorker();
    stream=await navigator.mediaDevices.getUserMedia({audio:{echoCancellation:true,noiseSuppression:true,autoGainControl:true}});
    ctx=new AudioContext();await ctx.resume();
    await ctx.audioWorklet.addModule('./ipad-audio-worklet.js?v=6');
    source=ctx.createMediaStreamSource(stream);node=new AudioWorkletNode(ctx,'capture');
    mute=ctx.createGain();mute.gain.value=0;
    blocks=[];samples=0;quiet=0;voiced=false;overlap=false;pre=[];recording=true;
    node.port.onmessage=e=>receive(e.data);
    source.connect(node);node.connect(mute);mute.connect(ctx.destination);
    status('Écoute active');controls();
  }catch(e){await stopCapture(false);status('Micro indisponible : '+e.message,true)}
};
$('stop').onclick=async()=>{await stopCapture(true);status(pending?'Fin du traitement…':'Écoute arrêtée.')};
$('file').onchange=async e=>{
  const file=e.target.files[0];if(!file)return;
  fileBusy=true;controls();
  try{
    const c=new AudioContext(),a=await c.decodeAudioData(await file.arrayBuffer());
    const mono=new Float32Array(a.length);
    for(let ch=0;ch<a.numberOfChannels;ch++){const v=a.getChannelData(ch);for(let i=0;i<v.length;i++)mono[i]+=v[i]/a.numberOfChannels}
    const audio=resample([mono],a.sampleRate);await c.close();
    for(let i=0;i<audio.length;i+=16000*15){
      status('Fichier · '+Math.round(i/audio.length*100)+' %');
      const done=new Promise(resolve=>finishFile=resolve);
      submit(audio.slice(i,i+16000*15),false);await done;
      if(!worker||lastError)break;
    }
  }catch(err){status('Fichier illisible : '+err.message,true)}
  finally{fileBusy=false;e.target.value='';controls()}
};
$('clear').onclick=()=>{$('text').textContent='';$('originalText').textContent='';$('empty').hidden=false;$('empty').style.display='';$('originalDetails').hidden=true};
$('copy').onclick=async()=>{try{await navigator.clipboard.writeText($('text').textContent)}catch{status('Copie indisponible. Sélectionne le texte.',true)}};
$('compactToggle').onclick=()=>{
  const on=document.body.classList.toggle('compact');
  $('compactToggle').textContent=on?'Réglages':'Mode compact';
};
$('alpha').oninput=()=>document.documentElement.style.setProperty('--alpha',Number($('alpha').value)+'%');
if('serviceWorker' in navigator)navigator.serviceWorker.register('./ipad-sw.js?v=6').catch(()=>{});
controls();
