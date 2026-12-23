import { pipeline, env } from 'https://cdn.jsdelivr.net/npm/@huggingface/transformers@3.7.2/+esm';
env.allowLocalModels = false;
env.backends.onnx.wasm.numThreads = 1;
let asr, modelName, detected = null, translators = new Map(), chain = Promise.resolve();
const names = {english:'en',dutch:'nl',arabic:'ar',french:'fr'};
function status(text){postMessage({type:'status',text})}
async function prepare(speed='fast'){ 
 const name=speed==='ultra'?'tiny':speed==='precise'?'small':'base';
 if(asr&&modelName!==name){await asr.dispose();asr=null}
 if(!asr){asr=await pipeline('automatic-speech-recognition','onnx-community/whisper-'+name,{dtype:'q8',device:'wasm'});modelName=name}
}
async function trans(code,text){
 if(code==='fr') return text;
 const model={en:'Xenova/opus-mt-en-fr',nl:'Xenova/opus-mt-nl-fr',ar:'Xenova/opus-mt-ar-en'}[code];
 if(!model) return '[Langue non prise en charge] '+text;
 if(!translators.has(model)) translators.set(model,await pipeline('translation',model,{dtype:'q8',device:'wasm'}));
 let result=(await translators.get(model)(text,{max_new_tokens:160}))[0].translation_text;
 return code==='ar'?trans('en',result):result;
}
async function handle(m){
 if(m.type==='prepare'){
  detected=null; status('Téléchargement de la reconnaissance vocale…'); await prepare(m.speed);
  const code=names[m.lang];
  for(const c of (code?[code]:['en','nl','ar'])){
   const model={en:'Xenova/opus-mt-en-fr',nl:'Xenova/opus-mt-nl-fr',ar:'Xenova/opus-mt-ar-en'}[c];
   if(model&&!translators.has(model)){status('Préparation de la traduction '+c+'…');translators.set(model,await pipeline('translation',model,{dtype:'q8',device:'wasm'}))}
   if(c==='ar') await trans('en','Hello.');
  }
  postMessage({type:'ready'});return;
 }
 if(m.type==='audio'){
  if(!asr) await prepare();
  if(m.lang==='auto'&&!detected){
   const probe=await asr(m.audio,{task:'transcribe',return_timestamps:true,return_language:true});
   const l=(probe.chunks||[]).find(x=>x.language)?.language;
   detected=names[l]||(['en','nl','ar','fr'].includes(l)?l:null);
  }
  const options={task:'transcribe',return_timestamps:m.full?false:'word'};
  if(m.lang!=='auto') options.language=m.lang;
  else options.return_language=true;
  const r=await asr(m.audio,options);
  let code=names[m.lang]||detected||'';
  if(!code){postMessage({type:'error',text:'Choisis la langue parlée pour traduire sur iPad.'});return}
  const words=(r.chunks||[]).filter(x=>{const [a,b]=x.timestamp||[0,0];const mid=((a||0)+(b??a??0))/2;return mid>=m.start && mid<m.end}).map(x=>x.text);
  let original=m.full?(r.text||'').trim():words.join('').trim();
  if(!original){const fallback=await asr(m.audio,{task:'transcribe',...(m.lang==='auto'?{}:{language:m.lang})});original=(fallback.text||'').trim();if(!original){postMessage({type:'error',text:'Aucune parole reconnue dans cette portion audio.'})}}
  if(original){const translation=await trans(code,original);postMessage({type:'result',original,translation})}
  postMessage({type:'done'});
 }
}
onmessage=e=>{chain=chain.then(()=>handle(e.data)).catch(err=>{postMessage({type:'error',text:String(err.message||err)});if(e.data.type==='audio')postMessage({type:'done'})})};
