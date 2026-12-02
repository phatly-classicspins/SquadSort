"""Slice and register AI-authored frames without scaling or repainting the art."""
import argparse,json,shutil,zipfile
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont

parser=argparse.ArgumentParser();parser.add_argument('source');args=parser.parse_args()
out=Path('docs/art/duck-2d-20261130');out.mkdir(parents=True,exist_ok=True)
source=Image.open(args.source).convert('RGBA');assert source.getchannel('A').getextrema()==(0,255) or source.getchannel('A').getextrema()[0]==0
shutil.copy2(args.source,out/'source-sheet.png')
w,h=source.size
rows=[('idle',[240,220,240,220],True),('blink',[1000,80,100,120],True),('waddle',[110,110,110,110],True),('celebrate',[150,180,180,240],False)]
cells=[]
for row in range(4):
 for col in range(4):
  crop=source.crop((round(col*w/4),round(row*h/4),round((col+1)*w/4),round((row+1)*h/4)))
  box=crop.getchannel('A').point(lambda a:255 if a>=64 else 0).getbbox()
  if box is None:raise ValueError('Empty animation cell')
  cells.append((crop,box))
size=max(320,max(max(c.size) for c,b in cells));size=(size+15)//16*16
baseline=round(size*.88)
atlas=Image.new('RGBA',(size*4,size*4));frames={};animations={};review=[]
font=ImageFont.truetype('C:/Windows/Fonts/arial.ttf',22)
for row,(name,durations,loop) in enumerate(rows):
 files=[];preview=[];apng=[]
 row_floor=max(b[3] for c,b in cells[row*4:row*4+4])
 for col in range(4):
  cell,box=cells[row*4+col]
  # Translate each frame on a common canvas; preserve the hop in the celebration row.
  dx=round(size/2-(box[0]+box[2])/2)
  dy=baseline-(row_floor if name=='celebrate' else box[3])
  image=Image.new('RGBA',(size,size));image.alpha_composite(cell,(dx,dy))
  frame_name=f'blue-duck-{name}-{col:02}'
  target=out/'frames'/(frame_name+'.png');target.parent.mkdir(exist_ok=True);image.save(target)
  atlas.alpha_composite(image,(col*size,row*size))
  frames[frame_name]={'file':str(target.relative_to(out)).replace('\\','/'),'rectTopLeft':[col*size,row*size,size,size],'rectUnityBottomLeft':[col*size,(3-row)*size,size,size],'pivot':[.5,.12],'durationMs':durations[col],'registrationTranslation':[dx,dy],'sourceCell':[round(col*w/4),round(row*h/4),round((col+1)*w/4),round((row+1)*h/4)]}
  files.append(frame_name);apng.append(image)
  bg=Image.new('RGBA',(size,size),'#b8f0fa');bg.alpha_composite(image);preview.append(bg.convert('RGB'))
  assert image.getchannel('A').getbbox() is not None
 clips=out/'animations';clips.mkdir(exist_ok=True)
 apng[0].save(clips/(name+'.png'),save_all=True,append_images=apng[1:],duration=durations,loop=0 if loop else 1,disposal=0,blend=0)
 preview[0].save(clips/(name+'.gif'),save_all=True,append_images=preview[1:],duration=durations,loop=0,disposal=2)
 animations[name]={'frames':files,'durationMs':durations,'loop':loop,'previewGif':'animations/'+name+'.gif','transparentAnimatedPng':'animations/'+name+'.png'}
 review.append((name,preview[0]))
atlas.save(out/'blue-duck-atlas.png');Image.open(out/'frames/blue-duck-idle-00.png').save(out/'blue-duck.png')
metadata={'asset':'blue-duck-2d','generator':'built-in image_gen','reference':'reference/mockup.png','sourceResolution':[w,h],'frameSize':[size,size],'atlas':'blue-duck-atlas.png','frames':frames,'animations':animations,'unityImport':{'textureType':'Sprite','spriteMode':'Multiple','pixelsPerUnit':1,'pivot':[.5,.12],'filterMode':'Bilinear','mipmaps':False,'alphaIsTransparency':True,'compression':'Uncompressed','meshType':'FullRect'},'notes':['Reconstructed 2D art from the supplied mockup.','Original pixels retained; integer translation and transparent canvas padding only. No frame stretching.','Preview GIFs loop for inspection; celebrate is a one-shot clip in metadata.','Generated poses are authored visual frames, not animations extracted from a game binary.']}
(out/'animations.json').write_text(json.dumps(metadata,ensure_ascii=False,indent=2),encoding='utf-8')
board=Image.new('RGB',(size*4,size+85),'#d9f6fb');draw=ImageDraw.Draw(board)
for i,(name,frame) in enumerate(review):board.paste(frame,(i*size,0));draw.text((i*size+20,size+16),name.upper(),font=font,fill='#193a55')
board.save(out/'overview.jpg',quality=95)
cards=''.join(f'<section><h2>{name}</h2><img src="animations/{name}.gif"><a href="animations/{name}.png">APNG trong suốt</a></section>' for name,_,_ in rows)
page='''<!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>Blue Duck · 2D animations</title><style>body{font:17px Arial;background:#e5f8fc;color:#193a55;margin:32px}main{display:grid;grid-template-columns:repeat(auto-fit,minmax(260px,1fr));gap:20px}section{background:white;border-radius:24px;padding:20px}img{max-width:100%;image-rendering:auto}a{display:block;color:#066cb2;margin-top:15px}p{line-height:1.6}</style><h1>Vịt xanh · sprite 2D</h1><p>4 animation · 16 frame PNG nền trong suốt. GIF bên dưới có nền xanh chỉ để xem chuyển động. Các frame dùng chung canvas và pivot, không kéo giãn hình.</p><main>CARDS</main><a href="blue-duck-atlas.png">Sprite atlas</a><a href="blue-duck.png">Sprite đứng yên</a><a href="animations.json">Frame rect / pivot / timing</a></html>'''.replace('CARDS',cards)
(out/'review.html').write_text(page,encoding='utf-8')
with zipfile.ZipFile(out.parent/'duck-2d-20261130.zip','w',zipfile.ZIP_DEFLATED) as z:
 for file in out.rglob('*'):
  if file.is_file():z.write(file,str(file.relative_to(out)))
print(json.dumps({'output':str(out),'frames':len(frames),'frameSize':size,'animations':list(animations),'alphaExtrema':atlas.getchannel('A').getextrema()}))
