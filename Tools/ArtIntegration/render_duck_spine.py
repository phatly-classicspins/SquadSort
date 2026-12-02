"""Render previews from world vertices evaluated by the official Spine runtime."""
from pathlib import Path
import json,math,shutil,base64,zipfile,sys
from PIL import Image,ImageDraw,ImageFont
out=Path(sys.argv[1] if len(sys.argv)>1 else 'docs/art/duck-spine-prototype-20261130');data=json.loads((out/'runtime-poses.json').read_text());size=420;factor=1.22;floor=385
parts={p.stem:Image.open(p).convert('RGBA') for p in (out/'images').glob('*.png')}
def render(pose,debug=False):
 canvas=Image.new('RGBA',(size,size),'#d7f4fb')
 for layer in pose['draw']:
  im=parts[layer['part']];v=layer['vertices'];points=[(size/2+v[i]*factor,floor-v[i+1]*factor) for i in range(0,8,2)]
  bl,tl,tr,br=points;a=(tr[0]-tl[0])/im.width;b=(bl[0]-tl[0])/im.height;c=tl[0];d=(tr[1]-tl[1])/im.width;e=(bl[1]-tl[1])/im.height;f=tl[1];det=a*e-b*d
  coeff=(e/det,-b/det,(b*f-e*c)/det,-d/det,a/det,(d*c-a*f)/det)
  transformed=im.transform((size,size),Image.Transform.AFFINE,coeff,Image.Resampling.BICUBIC);canvas.alpha_composite(transformed)
 if debug:
  draw=ImageDraw.Draw(canvas);bones={b['name']:b for b in pose['bones']}
  for bone in bones.values():
   x=size/2+bone['x']*factor;y=floor-bone['y']*factor
   if bone['parent']:
    p=bones[bone['parent']];draw.line((size/2+p['x']*factor,floor-p['y']*factor,x,y),fill='#fff39b',width=2)
   draw.ellipse((x-3,y-3,x+3,y+3),fill='#fb6183',outline='white')
 return canvas.convert('RGB')
render(data['setup']).save(out/'duck-setup.png');render(data['setup'],True).save(out/'duck-rig.png')
(out/'previews').mkdir(exist_ok=True)
for name,clip in data['animations'].items():
 frames=[render(p) for p in clip['frames'][:-1]]
 frames[0].save(out/'previews'/f'{name}.gif',save_all=True,append_images=frames[1:],duration=33,loop=0,disposal=2)
runtime=out/'runtime';runtime.mkdir(exist_ok=True);shutil.copy2('Tools/ArtIntegration/.runtime/spine/spine-canvas.js',runtime/'spine-canvas.js')
atlas_json=json.dumps((out/'duck.atlas').read_text());rig_json=(out/'duck.json').read_text();uri='data:image/png;base64,'+base64.b64encode((out/'duck.png').read_bytes()).decode()
page='''<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Duck · Spine rig prototype</title><style>*{box-sizing:border-box}body{margin:0;background:#edfaff;color:#163b57;font:16px system-ui,sans-serif}main{max-width:1100px;margin:auto;padding:30px}h1{margin:0 0 8px;font-size:30px}p{line-height:1.65;color:#42627a}.layout{display:grid;grid-template-columns:minmax(320px,1.5fr) minmax(250px,1fr);gap:25px;margin-top:24px}.stage,.panel{padding:22px;border-radius:25px;background:white;box-shadow:0 10px 35px #19598714}canvas{width:100%;aspect-ratio:1;display:block;background:#d7f4fb;border-radius:18px}.controls{display:flex;flex-wrap:wrap;gap:10px;margin-top:16px}button{cursor:pointer;border:0;border-radius:13px;padding:11px 17px;background:#dff4ff;color:#173d59;font-weight:700}button.on{background:#168bc9;color:white}label{display:block;margin:17px 0}input{vertical-align:middle}a{color:#067eb7}.badge{display:inline-block;padding:6px 11px;background:#d9f7e7;border-radius:20px;color:#187b51;font-size:13px}.panel img{width:100%;border-radius:14px}code{font-size:13px}#status{font-size:14px;min-height:24px}.gifs{display:grid;grid-template-columns:repeat(4,1fr);gap:16px;margin-top:25px}.gifs img{width:100%;border-radius:18px}@media(max-width:700px){.layout{grid-template-columns:1fr}.gifs{grid-template-columns:1fr 1fr}}</style><main><h1>Vịt xanh · Spine prototype</h1><span class="badge">12 xương · 10 slot · 12 ảnh tách lớp · Spine 4.2</span><p>Chuyển động theo xương trên runtime Spine chính thức. Bật “Hiện xương” để xem rig, chọn animation và chỉnh tốc độ. Đây là bản thử; chưa gắn vào Unity.</p><div class="layout"><section class="stage"><canvas id="stage" width="640" height="640"></canvas><div id="status">Đang tải rig…</div><div class="controls" id="buttons"></div><label><input type="checkbox" id="bones"> Hiện xương</label><label><input type="checkbox" id="loop" checked> Lặp animation để xem thử</label><label>Tốc độ <input id="speed" type="range" min="0.25" max="2" step="0.25" value="1"> <span id="speedValue">1×</span></label><button id="pause">Tạm dừng</button></section><aside class="panel"><h2>Rig tách lớp</h2><img src="duck-rig.png"><p>Đầu, thân, cánh, chân và mặt là các attachment riêng. Chớp mắt đổi attachment mắt mở/nhắm; các chuyển động còn lại chạy theo bone timeline.</p><p><a href="duck.json">Skeleton JSON</a> · <a href="duck.atlas">Texture atlas</a> · <a href="duck.png">Atlas PNG</a></p><p><a href="README.txt">Hướng dẫn import Spine / Unity</a><br><a href="validation.json">Kết quả kiểm tra runtime</a></p></aside></div><h2>GIF xem nhanh từ chính rig</h2><div class="gifs">GIFS</div></main><script src="runtime/spine-canvas.js"></script><script>const rig=RIG;const atlasText=ATLAS;const atlasImage=new Image();atlasImage.src=URI;atlasImage.onload=()=>{try{const atlas=new spine.TextureAtlas(atlasText);for(const page of atlas.pages)page.setTexture(new spine.CanvasTexture(atlasImage));const parser=new spine.SkeletonJson(new spine.AtlasAttachmentLoader(atlas));const data=parser.readSkeletonData(rig);const skeleton=new spine.Skeleton(data);const state=new spine.AnimationState(new spine.AnimationStateData(data));state.data.defaultMix=.15;const ctx=stage.getContext('2d');const renderer=new spine.SkeletonRenderer(ctx);let paused=false,last=performance.now(),current='idle';function select(name){current=name;skeleton.setToSetupPose();state.setAnimation(0,name,loop.checked);for(const b of buttons.children)b.classList.toggle('on',b.dataset.clip===name);document.getElementById('status').textContent='Spine 4.2 · '+name+' · '+data.bones.length+' bones';}for(const name of ['idle','blink','walk','celebrate']){const b=document.createElement('button');b.textContent=name;b.dataset.clip=name;b.onclick=()=>select(name);buttons.append(b);}loop.onchange=()=>select(current);speed.oninput=()=>speedValue.textContent=speed.value+'×';pause.onclick=()=>{paused=!paused;pause.textContent=paused?'Chạy tiếp':'Tạm dừng';};select('idle');function draw(now){const dt=Math.min((now-last)/1000,.06);last=now;if(!paused)state.update(dt*Number(speed.value));state.apply(skeleton);skeleton.updateWorldTransform(spine.Physics.update);ctx.setTransform(1,0,0,1,0,0);ctx.clearRect(0,0,640,640);ctx.translate(320,580);ctx.scale(1.82,-1.82);renderer.draw(skeleton);if(bones.checked){ctx.lineWidth=1.5;ctx.strokeStyle='#a66031';for(const b of skeleton.bones){if(b.parent){ctx.beginPath();ctx.moveTo(b.parent.worldX,b.parent.worldY);ctx.lineTo(b.worldX,b.worldY);ctx.stroke();}ctx.beginPath();ctx.arc(b.worldX,b.worldY,2.4,0,Math.PI*2);ctx.fillStyle='#ff4778';ctx.fill();}}requestAnimationFrame(draw);}requestAnimationFrame(draw);}catch(error){document.getElementById('status').textContent='Không tải được preview: '+error.message;console.error(error);}};</script></html>'''
page=page.replace('GIFS',''.join(f'<div><b>{n}</b><img src="previews/{n}.gif"></div>' for n in data['animations'])).replace('RIG',rig_json).replace('ATLAS',atlas_json).replace('URI',json.dumps(uri))
(out/'review.html').write_text(page,encoding='utf-8')
readme='''BLUE DUCK — SPINE 4.2 REGION RIG PROTOTYPE

12 bones, 10 slots, 12 part images. Animations: idle, blink, walk, celebrate.
duck.json and duck.atlas were parsed and sampled using the official Spine 4.2.120 runtime.
review.html uses the official Spine Canvas runtime offline. GIF previews are rendered from
the evaluated Spine bone/attachment world vertices, not the earlier sprite sheet.

SPINE EDITOR
Use Import Data and select duck.json. Images are in ./images/. Save a .spine project
from Spine after import. This package does NOT contain a native .spine project; an
Editor was not available for native project validation.

UNITY
Use a matching spine-unity 4.2 runtime. Import duck.json, duck.atlas (rename to
duck.atlas.txt for Unity when needed), and duck.png; create a SkeletonDataAsset and
SkeletonAnimation via the Spine Unity import workflow. No Unity gameplay assets or
scripts have been changed by this prototype. Check the corresponding Spine runtime
and editor licensing before integrating/distributing. The bundled runtime retains
its original license and copyright notice; see runtime/LICENSE.txt.

LIMITS
This is a region-attachment cutout rig, not a weighted mesh/deform rig.
Art is reconstructed from the user's mockup using built-in image_gen, then sliced
and packed. Parts overlap to conceal joints. Only the blue-goggles duck is included.
The animation data is authored directly in Spine JSON and checked by the official
runtime, not exported by an installed Spine Editor.
'''
(out/'README.txt').write_text(readme,encoding='utf-8')
print('Rendered 4 rig-driven GIF previews; offline Spine Canvas preview ready')
