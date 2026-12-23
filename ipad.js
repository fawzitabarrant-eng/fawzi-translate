const $=id=>document.getElementById(id);
let worker,ready=false,recording=false,ctx,stream,processor,source,buffer=[],samples=0,pending=0,contextFrames=0,lastError="",quietSamples=0,voice=false,pre=[];
function status(s){$('status').textContent=s}
function controls(){
 $('prepare').disabled=recording||pending>0;
 $('lang').disabled=recording||pending>0; $('speed').disabled=recording||pending>0;
 $('start').disabled=!ready||recording||pending>0;
 $('stop').disabled=!recording;
 $('file').disabled=!ready||recording||pending>0;
}
function ensureWorker(){
 if(worker)return;
 worker=new Worker('./ipad-worker.js?v=4',{type:'module'});
 worker.onmessage=({data:d})=>{
  if(d.type==='status')status(d.text);
  if(d.type==='ready'){ready=true;status('Modèles prêts.');controls()}
  if(d.type==='result'){
   $('text').textContent+=($('text').textContent?' ':'')+d.translation;
   $('original').textContent+=($('original').textContent?' ':'')+d.original;
  }
  if(d.type==='done'){pending=Math.max(0,pending-1);if(lastError){status(lastError);lastError=''}else status(recording?'Écoute active · '+pending+' portions en attente':pending?'Transcription en cours…':'Traitement terminé.');controls()}
  if(d.type==='error'){lastError='Erreur : '+d.text;status(lastError);if(!ready){$('prepare').disabled=false}controls()}
 };
 worker.onerror=e=>{status('Chargement impossible : '+e.message);ready=false;pending=0;worker.terminate();worker=null;controls()};
}
$('prepare').onclick=()=>{ready=false;ensureWorker();status('Préparation en cours…');worker.postMessage({type:'prepare',lang:$('lang').value,speed:$('speed').value});$('prepare').disabled=true};
$('speed').onchange=()=>{ready=false;status('Prépare le modèle sélectionné.');controls()};
$('lang').onchange=()=>{ready=false;status('Prépare les modèles pour la langue choisie.');controls()};
function resample(parts,rate){
 const n=parts.reduce((a,b)=>a+b.length,0),raw=new Float32Array(n);let p=0;for(const x of parts){raw.set(x,p);p+=x.length}
 if(rate===16000)return raw;
 const out=new Float32Array(Math.round(n*16000/rate));
 for(let i=0;i<out.length;i++){const pos=i*rate/16000,j=Math.floor(pos),f=pos-j;out[i]=(raw[j]||0)*(1-f)+(raw[j+1]||0)*f}
 return out;
}
function send(final=false){
 if(!samples||samples<=contextFrames)return;
 const audio=resample(buffer,ctx.sampleRate),start=contextFrames/ctx.sampleRate;
 const end=audio.length/16000-(final?0:0.6);
 if(end<=start)return;
 pending++;worker.postMessage({type:'audio',audio,lang:$('lang').value,start,end},[audio.buffer]);
 if(final){buffer=[];samples=0;contextFrames=0;return}
 // Retain 0.6 s of uncommitted audio and 0.4 s of prior context.
 const keep=Math.round(ctx.sampleRate*1.0);
 const raw=new Float32Array(samples);let offset=0;for(const x of buffer){raw.set(x,offset);offset+=x.length}
 const tail=raw.slice(-keep);buffer=[tail];samples=tail.length;contextFrames=Math.round(ctx.sampleRate*0.4);
}
$('start').onclick=async()=>{
 try{
  ensureWorker();stream=await navigator.mediaDevices.getUserMedia({audio:{echoCancellation:true,noiseSuppression:true,autoGainControl:true}});
  ctx=new AudioContext();await ctx.resume();source=ctx.createMediaStreamSource(stream);
  processor=ctx.createScriptProcessor(4096,1,1);buffer=[];samples=0;contextFrames=0;quietSamples=0;voice=false;pre=[];recording=true;
  processor.onaudioprocess=e=>{
   if(!recording)return;
   const x=new Float32Array(e.inputBuffer.getChannelData(0));
   let power=0;for(const v of x)power+=v*v;
   const loud=Math.sqrt(power/x.length)>0.006;
   if(!voice){
    pre.push(x);if(pre.length>2)pre.shift();
    if(!loud)return;
    buffer=pre;pre=[];samples=buffer.reduce((n,a)=>n+a.length,0);voice=true;quietSamples=0;
   }else{buffer.push(x);samples+=x.length;quietSamples=loud?0:quietSamples+x.length}
   if(quietSamples>ctx.sampleRate*0.45){send(true);voice=false;quietSamples=0}
   else if(samples>=ctx.sampleRate*2.4)send();
  };
  source.connect(processor);processor.connect(ctx.destination);status('Écoute active');controls();
 }catch(e){status('Microphone indisponible : '+e.message);if(stream)stream.getTracks().forEach(t=>t.stop());controls()}
};
$('stop').onclick=async()=>{recording=false;if(processor)processor.disconnect();if(source)source.disconnect();send(true);if(stream)stream.getTracks().forEach(t=>t.stop());if(ctx)await ctx.close();status(pending?'Fin de la transcription…':'Écoute arrêtée.');controls()};
$('file').onchange=async e=>{
 const file=e.target.files[0];if(!file)return;
 try{const c=new AudioContext();const a=await c.decodeAudioData(await file.arrayBuffer());const mono=new Float32Array(a.length);for(let ch=0;ch<a.numberOfChannels;ch++){const v=a.getChannelData(ch);for(let i=0;i<v.length;i++)mono[i]+=v[i]/a.numberOfChannels}
 const audio=resample([mono],a.sampleRate);await c.close();
 for(let i=0;i<audio.length;i+=16000*20){const chunk=audio.slice(i,i+16000*20);pending++;worker.postMessage({type:'audio',full:true,audio:chunk,lang:$('lang').value,start:0,end:chunk.length/16000+0.01},[chunk.buffer])}controls();status('Fichier en cours de transcription…');
 }catch(err){status('Format audio non pris en charge : '+err.message)}
 e.target.value='';
};
$('clear').onclick=()=>{$('text').textContent='';$('original').textContent=''};
$('copy').onclick=async()=>{try{await navigator.clipboard.writeText($('text').textContent)}catch(e){status('Copie indisponible. Sélectionne le texte manuellement.')}};
$('compactToggle').onclick=()=>{const on=document.body.classList.toggle('compact');$('compactToggle').textContent=on?'Afficher les réglages':'Sous-titres compacts'};
$('alpha').oninput=()=>document.documentElement.style.setProperty('--alpha',Number($('alpha').value)/100);
if('serviceWorker' in navigator)navigator.serviceWorker.register('./ipad-sw.js').catch(()=>{});
controls();
