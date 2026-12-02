const fs=require('fs'),vm=require('vm'),path=require('path');
const root=process.argv[2]||'docs/art/duck-spine-prototype-20261130';
const context={console};vm.createContext(context);vm.runInContext(fs.readFileSync('Tools/ArtIntegration/.runtime/spine/spine-canvas.js','utf8'),context);
const s=context.spine;
const atlas=new s.TextureAtlas(fs.readFileSync(path.join(root,'duck.atlas'),'utf8'));
for(const page of atlas.pages)page.setTexture(new s.FakeTexture({width:page.width,height:page.height}));
const loader=new s.SkeletonJson(new s.AtlasAttachmentLoader(atlas));
const data=loader.readSkeletonData(fs.readFileSync(path.join(root,'duck.json'),'utf8'));
const skeleton=new s.Skeleton(data);skeleton.updateWorldTransform(s.Physics.update);
function pose(){
 const draw=[];
 for(const slot of skeleton.drawOrder){const a=slot.getAttachment();if(!(a instanceof s.RegionAttachment))continue;const vertices=new Float32Array(8);a.computeWorldVertices(slot,vertices,0,2);if([...vertices].some(v=>!Number.isFinite(v)))throw Error('Nonfinite vertices');draw.push({slot:slot.data.name,part:a.path,vertices:[...vertices]});}
 return {draw,bones:skeleton.bones.map(b=>({name:b.data.name,parent:b.parent?.data.name??null,x:b.worldX,y:b.worldY,a:b.a,b:b.b,c:b.c,d:b.d}))};
}
const result={runtime:'@esotericsoftware/spine-canvas@4.2.120',fps:30,setup:pose(),animations:{}};
for(const anim of data.animations){
 const frames=[];const count=Math.ceil(anim.duration*30)+1;
 for(let i=0;i<count;i++){const time=Math.min(i/30,anim.duration);skeleton.setToSetupPose();anim.apply(skeleton,-1,time,false,[],1,s.MixBlend.setup,s.MixDirection.mixIn);skeleton.updateWorldTransform(s.Physics.update);frames.push({time,...pose()});}
 result.animations[anim.name]={duration:anim.duration,loop:anim.name!=='celebrate',frames};
}
fs.writeFileSync(path.join(root,'runtime-poses.json'),JSON.stringify(result));
const validation={runtime:result.runtime,loaded:true,bones:data.bones.length,slots:data.slots.length,regions:atlas.regions.length,animations:data.animations.map(a=>({name:a.name,duration:a.duration,timelines:a.timelines.length,sampledFrames:result.animations[a.name].frames.length})),finiteWorldVertices:true,nativeSpineEditorValidated:false,unityIntegrated:false};
fs.writeFileSync(path.join(root,'validation.json'),JSON.stringify(validation,null,2));console.log(JSON.stringify(validation));
