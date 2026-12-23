import { pipeline, env, Tensor } from './vendor/transformers.min.js';
env.allowLocalModels = false;
env.backends.onnx.wasm.numThreads = 1;
env.backends.onnx.wasm.wasmPaths = new URL('./vendor/',import.meta.url).href;
let asr, backend, selectedEngine, autoLanguage, autoCount=0, chain = Promise.resolve(), previous = '';
const translators = new Map();
const codes = {english:'en',dutch:'nl',arabic:'ar',french:'fr',en:'en',nl:'nl',ar:'ar',fr:'fr'};
const post = (type, data={}) => self.postMessage({type,...data});
const progress = p => { if(p.status==='progress' && p.total) post('progress',{file:p.file,loaded:p.loaded,total:p.total}); };
async function prepare(preference) {
  if(asr) return;
  if(preference!=='wasm') {
    try {
      const adapter = await navigator.gpu?.requestAdapter();
      if(!adapter?.features.has('shader-f16')) throw Error('GPU indisponible');
      post('status',{text:'Préparation de Whisper Turbo sur le GPU…'});
      asr = await pipeline('automatic-speech-recognition','onnx-community/whisper-large-v3-turbo',{
        device:'webgpu', dtype:{encoder_model:'fp16',decoder_model_merged:'q4'}, progress_callback:progress
      });
      backend='WebGPU · Turbo';
      return;
    } catch(e) { post('status',{text:'Passage au moteur compatible…'}); }
  }
  asr = await pipeline('automatic-speech-recognition','onnx-community/whisper-small',{
    device:'wasm',dtype:'q8',progress_callback:progress
  });
  backend='Compatible · Small';
}
async function translate(code,text) {
  if(code==='fr') return text;
  if(code==='ar') return translate('en',await translateTo('Xenova/opus-mt-ar-en',text));
  const model={en:'Xenova/opus-mt-en-fr',nl:'Xenova/opus-mt-nl-fr'}[code];
  if(!model) throw Error('Langue non prise en charge. Sélectionne la langue parlée.');
  return translateTo(model,text);
}
async function ensureTranslator(model) {
  if(!translators.has(model)) {
    post('status',{text:'Préparation de la traduction…'});
    translators.set(model,await pipeline('translation',model,{device:'wasm',dtype:'q8',progress_callback:progress}));
  }
  return translators.get(model);
}
async function translateTo(model,text) {
  const translator=await ensureTranslator(model);
  const sentences=text.match(/[^.!?؟]+[.!?؟]*\s*/gu)||[text];
  const translated=[];
  for(const sentence of sentences) {
    if(sentence.trim()) translated.push((await translator(sentence.trim(),{max_new_tokens:160}))[0].translation_text.trim());
  }
  return translated.join(' ');
}
async function detectLanguage(audio) {
  if(autoLanguage && autoCount++%8!==0) return autoLanguage;
  const features=await asr.processor(audio);
  const start=asr.model.config.decoder_start_token_id;
  const decoder_input_ids=new Tensor('int64',BigInt64Array.from([BigInt(start)]),[1,1]);
  const output=await asr.model({...features,decoder_input_ids});
  const scores=output.logits.data, languages=asr.model.generation_config.lang_to_id;
  let best=-Infinity, token='';
  for(const [name,id] of Object.entries(languages)) if(scores[id]>best){best=scores[id];token=name}
  const code=token.match(/[a-z]+/)?.[0];
  if(!['en','nl','ar','fr'].includes(code)) throw Error('Langue non reconnue. Sélectionne-la dans les réglages.');
  autoLanguage=code;autoCount=1;return code;
}
function removeOverlap(text, overlap) {
  const normalize = s => s.toLowerCase().replace(/[^\p{L}\p{N}]/gu,'');
  const a=previous.split(/\s+/), b=text.split(/\s+/);
  if(overlap) {
    for(let n=Math.min(8,a.length,b.length);n>0;n--) {
      if(a.slice(-n).map(normalize).join('|')===b.slice(0,n).map(normalize).join('|')) {
        previous=text; return b.slice(n).join(' ');
      }
    }
  }
  previous=text; return text;
}
async function handle(m) {
  if(m.type==='prepare') {
    autoLanguage=null;autoCount=0;previous='';
    if(asr && selectedEngine!==m.engine) {await asr.dispose();asr=null;}
    await prepare(m.engine);selectedEngine=m.engine;
    if(m.language==='en'||m.language==='ar') await ensureTranslator('Xenova/opus-mt-en-fr');
    if(m.language==='ar') await ensureTranslator('Xenova/opus-mt-ar-en');
    if(m.language==='nl') await ensureTranslator('Xenova/opus-mt-nl-fr');
    post('ready',{backend});return;
  }
  if(m.type==='audio') {
    if(!asr) throw Error('Prépare le moteur avant de démarrer.');
    const code=m.language==='auto'?await detectLanguage(m.audio):m.language;
    const options={task:'transcribe',return_timestamps:true,language:code,max_new_tokens:128};
    let r;
    try { r=await asr(m.audio,options); }
    catch(e) {
      if(!backend?.startsWith('WebGPU')) throw e;
      try {await asr.dispose();} catch {} asr=null;
      post('status',{text:'GPU indisponible pendant le calcul. Passage au mode compatible…'});
      await prepare('wasm');post('ready',{backend});r=await asr(m.audio,options);
    }
    const original=removeOverlap((r.text||'').trim(),m.overlap);
    if(original && !/^[\[(](music|musique|applause|applaudissements)[\])]$/i.test(original)) {
      const translation=await translate(code,original);
      post('result',{original,translation,language:code,sequence:m.sequence});
    }
    post('done');
  }
}
self.onmessage=e=>{
  chain=chain.then(()=>handle(e.data)).catch(err=>{
    post('error',{text:String(err.message||err)});
    if(e.data.type==='audio') post('done');
  });
};
