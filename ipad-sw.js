const CACHE='fawzi-ipad-6';
const shell=['./','./ipad.js?v=6','./ipad-worker.js?v=6','./ipad-audio-worklet.js?v=6',
 './ipad.webmanifest','./ipad-icon.png','./vendor/transformers.min.js'];
self.addEventListener('install',e=>e.waitUntil(
 caches.open(CACHE).then(c=>c.addAll(shell)).then(()=>self.skipWaiting())));
self.addEventListener('activate',e=>e.waitUntil(
 caches.keys().then(keys=>Promise.all(keys.filter(k=>k.startsWith('fawzi-ipad-')&&k!==CACHE)
 .map(k=>caches.delete(k)))).then(()=>self.clients.claim())));
self.addEventListener('fetch',e=>{
 const u=new URL(e.request.url);
 if(e.request.method!=='GET'||u.origin!==self.location.origin)return;
 e.respondWith((async()=>{
   const cache=await caches.open(CACHE);
   if(e.request.mode==='navigate'){
     try{const r=await fetch(e.request);if(r.ok)await cache.put('./',r.clone());return r}
     catch{return (await cache.match('./'))||Response.error()}
   }
   const saved=await cache.match(e.request);if(saved)return saved;
   const r=await fetch(e.request);if(r.ok)await cache.put(e.request,r.clone());return r;
 })());
});
