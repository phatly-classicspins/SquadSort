// Unit-test the offline page bootstrap and every clip using the real Spine runtime.
// This does not drive a browser or claim visual browser validation.
const fs=require('fs'),vm=require('vm');
const root='docs/art/duck-spine-prototype-20261130';
const page=fs.readFileSync(root+'/review.html','utf8');
const main=[...page.matchAll(/<script(?:\s[^>]*)?>([\s\S]*?)<\/script>/g)].map(m=>m[1]).find(s=>s.includes('const rig='));
let calls=0,nextFrame;
const drawing=new Proxy({}, {get:(target,key)=>key==='drawImage'?()=>calls++:()=>{},set:(t,k,v)=>(t[k]=v,true)});
function element(){return {children:[],checked:true,value:'1',textContent:'',dataset:{},classList:{toggle(){}},append(e){this.children.push(e);}};}
const ids=Object.fromEntries(['stage','status','buttons','bones','loop','speed','speedValue','pause'].map(n=>[n,element()]));
ids.stage.getContext=()=>drawing;ids.bones.checked=false;
class FakeImage{constructor(){this.width=1408;this.height=1056;}set src(v){this.source=v;}}
const context={console,Image:FakeImage,document:{getElementById:n=>ids[n],createElement:()=>element()},performance:{now:()=>0},requestAnimationFrame:cb=>{nextFrame=cb;},...ids};
vm.createContext(context);vm.runInContext(fs.readFileSync(root+'/runtime/spine-canvas.js','utf8'),context);vm.runInContext(main,context);vm.runInContext('atlasImage.onload()',context);
if(ids.buttons.children.length!==4)throw Error('Missing clip selectors');
const clips=[];let time=0;
for(const button of ids.buttons.children){button.onclick();const before=calls;for(let i=0;i<90;i++){time+=1000/30;const callback=nextFrame;callback(time);}if(calls-before<10)throw Error('No region draws');clips.push({name:button.dataset.clip,drawCalls:calls-before});}
ids.bones.checked=true;nextFrame(time+33);
const validation=JSON.parse(fs.readFileSync(root+'/validation.json','utf8'));validation.offlinePreviewBootstrapTest={passed:true,clips,debugBones:true,method:'VM with mocked DOM/canvas; real Spine animation evaluator and renderer'};validation.browserVisualValidated=false;fs.writeFileSync(root+'/validation.json',JSON.stringify(validation,null,2));console.log(JSON.stringify(validation.offlinePreviewBootstrapTest));
