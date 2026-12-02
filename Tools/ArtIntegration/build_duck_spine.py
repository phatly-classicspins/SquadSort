"""Pack imagegen-authored cutout parts and author a Spine 4.2 prototype rig."""
import argparse,json,math,shutil,base64
from pathlib import Path
from PIL import Image

parser=argparse.ArgumentParser();parser.add_argument('source');parser.add_argument('--out',default='docs/art/duck-spine-prototype-20261130');parser.add_argument('--accessory-width',type=float,default=162);parser.add_argument('--accessory-y',type=float,default=0);args=parser.parse_args()
out=Path(args.out);(out/'images').mkdir(parents=True,exist_ok=True)
source=Image.open(args.source).convert('RGBA');shutil.copy2(args.source,out/'source-parts.png')
shutil.copy2('docs/art/duck-2d-20261130/blue-duck.png',out/'reference.png')
names=['body','head','goggles','beak','eye-open-left','eye-open-right','eye-closed-left','eye-closed-right','wing-left','wing-right','foot-left','foot-right']
parts={};w,h=source.size
for i,name in enumerate(names):
 x=i%4;y=i//4;cell=source.crop((round(x*w/4),round(y*h/3),round((x+1)*w/4),round((y+1)*h/3)))
 box=cell.getchannel('A').point(lambda a:255 if a>=64 else 0).getbbox();assert box,name
 box=(max(0,box[0]-4),max(0,box[1]-4),min(cell.width,box[2]+4),min(cell.height,box[3]+4))
 image=cell.crop(box);image.save(out/'images'/f'{name}.png');parts[name]=image
cell_size=(max(max(im.size) for im in parts.values())+23)//16*16
atlas=Image.new('RGBA',(cell_size*4,cell_size*3));lines=['duck.png',f'size: {atlas.width},{atlas.height}','format: RGBA8888','filter: Linear,Linear','repeat: none','pma: false']
for i,(name,image) in enumerate(parts.items()):
 x=i%4*cell_size+4;y=i//4*cell_size+4;atlas.alpha_composite(image,(x,y))
 lines.extend([name,'  rotate: false',f'  xy: {x},{y}',f'  size: {image.width},{image.height}',f'  orig: {image.width},{image.height}','  offset: 0,0','  index: -1'])
atlas.save(out/'duck.png');(out/'duck.atlas').write_text('\n'.join(lines)+'\n')
bones=[{'name':'root'},{'name':'motion','parent':'root'},{'name':'body','parent':'motion','y':84,'length':90},{'name':'head','parent':'body','y':76,'length':85},
 {'name':'wing-left','parent':'body','x':-64,'y':8,'length':30},{'name':'wing-right','parent':'body','x':64,'y':8,'length':30},
 {'name':'foot-left','parent':'motion','x':-31,'y':16,'length':24},{'name':'foot-right','parent':'motion','x':31,'y':16,'length':24},
 {'name':'eye-left','parent':'head','x':-37,'y':1,'length':18},{'name':'eye-right','parent':'head','x':37,'y':1,'length':18},
 {'name':'goggles','parent':'head','y':64,'length':50},{'name':'beak','parent':'head','y':-35,'length':25}]
slots=[];attachments={}
def attach(slot,bone,path,width,x=0,y=0,alternatives=None):
 slots.append({'name':slot,'bone':bone,'attachment':path})
 def region(name,target_width):
  im=parts[name];return {'type':'region','path':name,'x':x,'y':y,'width':target_width,'height':round(target_width*im.height/im.width,4)}
 attachments[slot]={path:region(path,width)}
 for other,other_width in alternatives or []:attachments[slot][other]=region(other,other_width)
attach('foot-left','foot-left','foot-left',40);attach('foot-right','foot-right','foot-right',40)
attach('body','body','body',145)
attach('wing-left','wing-left','wing-left',43,-8,-6);attach('wing-right','wing-right','wing-right',43,8,-6)
attach('head','head','head',194);attach('goggles','goggles','goggles',args.accessory_width,y=args.accessory_y)
attach('eye-left','eye-left','eye-open-left',42,alternatives=[('eye-closed-left',36)])
attach('eye-right','eye-right','eye-open-right',42,alternatives=[('eye-closed-right',36)])
attach('beak','beak','beak',56)
def rotate(points):return [{'time':t,'value':v} for t,v in points]
def translate(points):return [{'time':t,'x':x,'y':y} for t,x,y in points]
def scale(points):return [{'time':t,'x':x,'y':y} for t,x,y in points]
def blink(start,end,duration):
 return {f'eye-{side}':{'attachment':[{'time':0,'name':f'eye-open-{side}'},{'time':start,'name':f'eye-closed-{side}'},{'time':end,'name':f'eye-open-{side}'},{'time':duration,'name':f'eye-open-{side}'}]} for side in ['left','right']}
idle={'bones':{'body':{'scale':scale([(0,1,1),(.6,1.015,1.025),(1.2,1,1),(1.8,1.015,1.025),(2.4,1,1)])},'head':{'rotate':rotate([(0,0),(.6,-1),(1.2,0),(1.8,1),(2.4,0)])},'wing-left':{'rotate':rotate([(0,0),(.6,-3),(1.2,0),(1.8,-3),(2.4,0)])},'wing-right':{'rotate':rotate([(0,0),(.6,3),(1.2,0),(1.8,3),(2.4,0)])}},'slots':blink(1.72,1.83,2.4)}
blink_anim={'slots':blink(.22,.34,1.4),'bones':{'head':{'rotate':rotate([(0,0),(.24,-1),(.4,0),(1.4,0)])}}}
ts=[0,.08,.16,.24,.32,.40,.48,.56,.64]
walk={'bones':{'motion':{'translate':translate([(t,0,3*(1-math.cos(t/.64*math.pi*4))) for t in ts])},'body':{'rotate':rotate([(t,3*math.sin(t/.64*math.pi*2)) for t in ts])},'head':{'rotate':rotate([(t,-2*math.sin(t/.64*math.pi*2)) for t in ts])}}}
for side,sign in [('left',1),('right',-1)]:
 walk['bones'][f'foot-{side}']={'rotate':rotate([(t,sign*16*math.sin(t/.64*math.pi*2)) for t in ts]),'translate':translate([(t,sign*2*math.sin(t/.64*math.pi*2),max(0,sign*6*math.sin(t/.64*math.pi*2))) for t in ts])}
 walk['bones'][f'wing-{side}']={'rotate':rotate([(t,sign*13*math.sin(t/.64*math.pi*2)) for t in ts])}
celebrate={'bones':{'motion':{'translate':translate([(0,0,0),(.12,0,-6),(.28,0,23),(.43,0,35),(.58,0,23),(.76,0,0),(.87,0,-3),(1,0,0),(1.25,0,0)])},'body':{'scale':scale([(0,1,1),(.12,1.06,.92),(.28,.97,1.04),(.58,1,1),(.76,1.04,.95),(.92,1,1),(1.25,1,1)])},'wing-left':{'rotate':rotate([(0,0),(.2,-55),(.42,-42),(.58,-55),(.82,-20),(1.25,0)])},'wing-right':{'rotate':rotate([(0,0),(.2,55),(.42,42),(.58,55),(.82,20),(1.25,0)])},'head':{'rotate':rotate([(0,0),(.3,-3),(.6,3),(.9,0),(1.25,0)])}},'slots':blink(.18,.82,1.25)}
data={'skeleton':{'hash':'duck-spine-prototype-v1','spine':'4.2.22','x':-115,'y':0,'width':230,'height':300,'fps':30,'images':'./images/'},'bones':bones,'slots':slots,'skins':[{'name':'default','attachments':attachments}],'animations':{'idle':idle,'blink':blink_anim,'walk':walk,'celebrate':celebrate}}
(out/'duck.json').write_text(json.dumps(data,indent=2),encoding='utf-8')
(out/'asset-manifest.json').write_text(json.dumps({'status':'Spine 4.2 region-rig prototype','nativeSpineProject':False,'bones':len(bones),'slots':len(slots),'parts':len(parts),'animations':list(data['animations']),'source':'built-in image_gen layered-parts reconstruction','runtime':'@esotericsoftware/spine-canvas 4.2.120','integration':'not installed into Unity gameplay'},indent=2),encoding='utf-8')
print(json.dumps({'output':str(out),'parts':len(parts),'atlasSize':atlas.size,'bones':len(bones),'animations':list(data['animations'])}))
