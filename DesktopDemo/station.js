'use strict';
const el=id=>document.getElementById(id), canvas=el('game');
let exercise,mode,unity, playing=false, paused=false, drag=false, keys=new Set(), right=false;
const send=s=>unity?.SendMessage('Desktop','Command',s);
function display(running){
 playing=running;
 el('hud').hidden=!running;el('screen').hidden=running;
 el('menu').hidden=false;el('panel').hidden=true;
 keys.clear();right=drag=false;
 if(running)canvas.focus();
}
function begin(){
 if(!unity)return;
 exercise=el('exercise').value;mode=el('mode').value;
 paused=false;display(true);
 el('feedback').textContent='';
 send('start,'+exercise+','+mode);
}
function toggle(){
 if(playing){
   send('pause');paused=true;display(false);
   el('title').textContent='Paused';el('go').textContent='Resume';
   el('desc').textContent='Your progress is on hold. Restart to apply any changes to exercise or mode.';
 }else if(paused){display(true);paused=false;send('resume')}
}
el('pause').onclick=toggle;
el('go').onclick=()=>paused?toggle():begin();
el('restart').onclick=begin;
el('help').onclick=()=>{el('menu').hidden=true;el('panel').hidden=false};
el('back').onclick=()=>display(false);
window.station=text=>{
 const [type,label,num,t,feedback]=text.split('|');
 if(type==='end'){
   display(false);paused=false;
   el('title').textContent=label==='Completed'?'Complete':label==='TimedOut'?'Time up':'Run ended';
   el('go').textContent='Play Demo';
   el('desc').textContent=num+' seconds  •  '+t+(exercise==='care'?' replacements':' misses')+'  •  '+label;
 }else{
   el('clock').textContent=Math.floor(t/60)+':'+String(t%60).padStart(2,'0');
   el('progress').textContent=exercise==='care'?num+' / 3':'Kit handling';
   el('hint').textContent=mode==='timed'?'Timed assessment  ·  E use   F align   G drop':label;
   el('feedback').textContent=mode==='timed'?'':feedback;
 }
};
function motion(){
 let axis=(a,b)=>Number(keys.has(a))-Number(keys.has(b));
 send(['move',axis('KeyD','KeyA'),axis('KeyW','KeyS'),axis('ArrowRight','ArrowLeft')].join(','));
}
const actions={KeyH:'home',KeyC:'crouch',KeyF:'focus',KeyE:'use',KeyG:'drop',KeyB:'reset',Digit1:'pick,0',Digit2:'pick,1',Digit3:'pick,2',Space:'keyboard'};
window.addEventListener('keydown',e=>{
 if(e.metaKey||e.ctrlKey||e.altKey||e.repeat)return;
 if(e.code==='KeyP'||e.code==='Escape'){toggle();return;}
 if(!playing)return;
 e.preventDefault();
 if(e.code==='KeyR'){begin();return;}
 keys.add(e.code);motion();
 if(actions[e.code])send(actions[e.code]);
},true);
window.addEventListener('keyup',e=>{
 if(!playing)return;
 keys.delete(e.code);motion();if(e.code==='Space')send('up');
},true);
function point(e){send('point,'+(e.clientX/innerWidth)+','+(1-e.clientY/innerHeight))}
canvas.oncontextmenu=e=>e.preventDefault();
canvas.addEventListener('pointerdown',e=>{
 if(!playing)return;canvas.setPointerCapture(e.pointerId);
 if(e.button===2){right=true;return}
 if(e.button===0){point(e);drag=true;send('down')}
});
canvas.addEventListener('pointermove',e=>{
 if(!playing)return;
 if(right)send('look,'+e.movementX+','+e.movementY);
 else if(!keys.has('Space'))point(e);
});
canvas.addEventListener('pointerup',e=>{
 if(e.button===2)right=false;
 if(drag&&e.button===0){send('up');drag=false;}
});
window.addEventListener('blur',()=>{if(playing)toggle()});
function fail(reason){el('desc').textContent='Could not start WebGL. Try reloading in current Chrome or Firefox with hardware acceleration enabled. '+reason;el('go').textContent='Reload';el('go').disabled=false;el('go').onclick=()=>location.reload()}
createUnityInstance(canvas,{
 dataUrl:'Build/Web.data',frameworkUrl:'Build/Web.framework.js',codeUrl:'Build/Web.wasm',
 streamingAssetsUrl:'StreamingAssets',companyName:'Station 17',productName:'First Response',productVersion:'1.0',
 devicePixelRatio:Math.min(1,1600/innerWidth,1000/innerHeight),
 showBanner:(msg,type)=>{if(type==='error')fail(msg);else console.warn(msg)}
},p=>el('go').textContent='Loading station  '+Math.round(100*p)+'%').then(instance=>{
 unity=instance;el('go').disabled=el('restart').disabled=false;el('go').textContent='Play Demo';
}).catch(fail);
