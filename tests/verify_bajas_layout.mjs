// Renderiza solo HTML sintético previamente capturado, sin cookies ni tokens.
import {spawn} from 'node:child_process';
import {readFile,writeFile,mkdir} from 'node:fs/promises';
import path from 'node:path';
import {pathToFileURL} from 'node:url';
const evidence=JSON.parse(await readFile('docs/resultado-integracion-bajas-2026-11-23.json','utf8'));
const folder=evidence.VisualHtmlDirectory;
if(!folder || !path.basename(folder).startsWith('HairFlow-bajas-visual-'))throw Error('Origen visual rechazado');
const profile=path.join(folder,'viewport-'+Date.now());await mkdir(profile);
const child=spawn('C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe',
 ['--headless','--disable-gpu','--no-first-run','--disable-background-networking','--disable-sync','--remote-debugging-port=0',`--user-data-dir=${profile}`,'about:blank'],
 {windowsHide:true,stdio:'ignore'});
let ws;
try {
 let lines;
 for(let n=0;n<100;n++){
  try{lines=(await readFile(path.join(profile,'DevToolsActivePort'),'utf8')).trim().split('\n');break;}catch{await new Promise(r=>setTimeout(r,100));}
 }
 if(!lines)throw Error('El navegador no abrió el puerto de pruebas');
 ws=new WebSocket(`ws://127.0.0.1:${lines[0]}${lines[1].trim()}`);
 await new Promise((resolve,reject)=>{ws.onopen=resolve;ws.onerror=reject;});
 let next=0;const pending=new Map();const loads=new Map();
 ws.onmessage=e=>{
  const m=JSON.parse(e.data);
  if(m.id && pending.has(m.id)){const [ok,fail]=pending.get(m.id);pending.delete(m.id);m.error?fail(Error(m.error.message)):ok(m.result);}
  if(m.method==='Page.loadEventFired' && loads.has(m.sessionId)){loads.get(m.sessionId)();loads.delete(m.sessionId);}
 };
 const send=(method,params={},sessionId)=>new Promise((ok,fail)=>{
  const id=++next;pending.set(id,[ok,fail]);ws.send(JSON.stringify({id,method,params,sessionId}));
 });
 const {targetId}=await send('Target.createTarget',{url:'about:blank'});
 const {sessionId}=await send('Target.attachToTarget',{targetId,flatten:true});
 await send('Page.enable',{},sessionId);
 const results=[];
 for(const page of ['index','confirmar'])for(const width of [360,768,1440]){
  await send('Emulation.setDeviceMetricsOverride',{width,height:900,deviceScaleFactor:1,mobile:false},sessionId);
  const loaded=new Promise(resolve=>loads.set(sessionId,resolve));
  await send('Page.navigate',{url:pathToFileURL(path.join(folder,page+'.html')).href},sessionId);
  await Promise.race([loaded,new Promise((_,fail)=>setTimeout(()=>fail(Error('Carga visual agotada')),15000))]);
  const {result}=await send('Runtime.evaluate',{expression:'JSON.stringify({width:innerWidth,scroll:document.documentElement.scrollWidth,height:document.documentElement.scrollHeight,bg:getComputedStyle(document.documentElement).backgroundColor})',returnByValue:true},sessionId);
  const metrics=JSON.parse(result.value);
  if(metrics.width!==width || metrics.scroll>width || metrics.bg!=='rgb(21, 21, 21)')throw Error(`Layout incorrecto: ${page} ${JSON.stringify(metrics)}`);
  const image=await send('Page.captureScreenshot',{format:'png',captureBeyondViewport:true,clip:{x:0,y:0,width,height:Math.min(metrics.height,6000),scale:1}},sessionId);
  const screenshot=path.join(folder,`${page}-viewport-${width}.png`);await writeFile(screenshot,Buffer.from(image.data,'base64'));
  results.push({page,...metrics,screenshot});
 }
 await writeFile('docs/resultado-visual-bajas-2026-11-23.json',JSON.stringify({source:'HTML sintético de MVC HTTPS, tokens eliminados',results},null,2));
 console.log('Seis layouts comprobados: 360, 768 y 1440 px reales; sin desbordamiento; fondo oficial cargado.');
 await send('Browser.close');
}finally{
 ws?.close();if(child.exitCode===null)child.kill();
}
