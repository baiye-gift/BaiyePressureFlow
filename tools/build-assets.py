"""Original pressure-workshop illustration and reproducible native KAnim build.

All geometry in this file is newly authored for BaiyePressureFlow. No game or
third-party textures are read. PNG layers/SCML remain editable; compiler is an
existing external build dependency, never shipped inside the mod.
"""
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont, ImageChops
import argparse, copy, json, math, os, subprocess, xml.etree.ElementTree as ET

ROOT=Path(__file__).resolve().parents[1]
SCALE=100/256
PALETTE={'ink':'#282D35','shadow':'#34353D','graphite':'#454953',
         'steel':'#666C73','edge':'#8B9294','ochre':'#C69A49',
         'ochre_shadow':'#8C6538','sand':'#E5CE99','high':'#E47B65',
         'high_shadow':'#A95248','low':'#91A7A7','dark':'#1D232A'}
SIZES={'pump':(1,2),'pipe':(1,1),'bridge':(3,1),'valve':(2,1),
       'shutoff':(2,1),'adapter':(2,1),'vent':(1,1)}
SS=2

def font(size,bold=True,zh=False):
    if zh:return ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc' if bold else 'C:/Windows/Fonts/msyh.ttc',size)
    path=Path('C:/Windows/Fonts/arialbd.ttf' if bold else 'C:/Windows/Fonts/arial.ttf')
    return ImageFont.truetype(str(path),size)

class Paint:
    """Supersampled outline/paint primitives; hard-shadow cartoon construction."""
    def __init__(self,w,h):
        self.im=Image.new('RGBA',(w*SS,h*SS));self.d=ImageDraw.Draw(self.im)
    def coords(self,points):return [(round(x*SS),round(y*SS)) for x,y in points]
    def poly(self,points,fill,outline='ink',width=6):
        p=self.coords(points);self.d.polygon(p,fill=PALETTE.get(fill,fill))
        if outline:self.d.line(p+[p[0]],fill=PALETTE.get(outline,outline),width=width*SS,joint='curve')
    def line(self,points,fill='ink',width=6):
        self.d.line(self.coords(points),fill=PALETTE.get(fill,fill),width=width*SS,joint='curve')
    def ellipse(self,box,fill,outline='ink',width=6):
        self.d.ellipse(tuple(round(v*SS) for v in box),fill=PALETTE.get(fill,fill),outline=PALETTE.get(outline,outline) if outline else None,width=width*SS)
    def rect(self,box,fill,outline='ink',width=6,radius=0):
        b=tuple(round(v*SS) for v in box)
        self.d.rounded_rectangle(b,radius=radius*SS,fill=PALETTE.get(fill,fill),outline=PALETTE.get(outline,outline) if outline else None,width=width*SS)
    def text(self,xy,text,size=25,fill='sand',anchor=None):
        self.d.text((xy[0]*SS,xy[1]*SS),text,font=font(size*SS),fill=PALETTE.get(fill,fill),anchor=anchor,stroke_width=0)
    def bolt(self,x,y,r=8):
        self.ellipse((x-r,y-r,x+r,y+r),'steel','ink',3)
        self.line([(x-r*.45,y+r*.25),(x+r*.45,y-r*.25)],'dark',2)
        self.line([(x-r*.5,y-r*.45),(x+r*.1,y-r*.55)],'edge',1)
    def plate(self,points,fill='graphite'):
        self.poly(points,fill)
        self.line([(points[0][0]+5,points[0][1]+7),(points[1][0]-5,points[1][1]+7)],'sand' if fill=='ochre' else 'edge',3)
    def wedge(self,x,y,w=48,h=80,fill='ochre'):
        self.poly([(x+8,y),(x+w,y+6),(x+w-8,y+h),(x,y+h-5)],fill)
        self.poly([(x+w-13,y+9),(x+w,y+6),(x+w-8,y+h),(x+w-20,y+h-4)],'ochre_shadow' if fill=='ochre' else 'shadow',None)
        self.line([(x+12,y+8),(x+w-7,y+12)],'sand' if fill=='ochre' else 'edge',3)
        self.bolt(x+w/2,y+18,5);self.bolt(x+w/2-3,y+h-18,5)
    def finish(self):return self.im.resize((self.im.width//SS,self.im.height//SS),Image.Resampling.LANCZOS)

class Asset:
    def __init__(self,medium,kind):
        self.medium=medium;self.kind=kind;self.name=f'baiye_pressure_{medium}_{kind}'
        w,h=SIZES[kind];self.size=(256*w,256*h)
        self.source=ROOT/'art/source'/self.name;self.source.mkdir(parents=True,exist_ok=True)
        # Retire the initial validator's derived preview location so the
        # compiler sees source sprites only. Editable source files stay intact.
        old_preview=self.source/'native-decoded-place.png'
        if old_preview.is_file():old_preview.unlink()
        self.dest=ROOT/'anim/assets'/self.name;self.dest.mkdir(parents=True,exist_ok=True)
        self.sprites={};self.layout={};self.clips={}
    def layer(self,name,im):
        bounds=im.getchannel('A').getbbox()
        if bounds is None:raise ValueError('Empty '+name)
        left,top,right,bottom=bounds;cropped=im.crop(bounds)
        self.sprites[name+'_0']=cropped
        self.layout[name]={'x':((left+right)/2-self.size[0]/2)*SCALE,
                           'y':(self.size[1]-(top+bottom)/2)*SCALE,
                           'scale_x':SCALE,'scale_y':SCALE}
        return name
    def parts(self,*names):return [(n,n+'_0',dict(self.layout[n])) for n in names]
    def clip(self,name,parts,frames=None,loop=False):
        self.clips[name]=(frames or [copy.deepcopy(parts)],loop)
    def icon(self,parts):
        im=self.render(parts);box=im.getchannel('A').getbbox();im=im.crop(box)
        im.thumbnail((116,116),Image.Resampling.LANCZOS)
        icon=Image.new('RGBA',(128,128));icon.alpha_composite(im,((128-im.width)//2,(128-im.height)//2))
        self.sprites['ui_0']=icon
        self.clip('ui',[('ui','ui_0',{'x':0,'y':50,'scale_x':SCALE,'scale_y':SCALE})])
    def render(self,parts):
        out=Image.new('RGBA',self.size)
        for _,sprite,attrs in parts:
            im=self.sprites[sprite]
            if attrs.get('angle',0):im=im.rotate(attrs['angle'],resample=Image.Resampling.BICUBIC,expand=True)
            x=round(attrs['x']/SCALE+self.size[0]/2-im.width/2)
            y=round(self.size[1]-attrs['y']/SCALE-im.height/2)
            out.alpha_composite(im,(x,y))
        return out
    def compile(self,kanimal):
        tree=ET.Element('spriter_data',scml_version='1.0',generator='BaiyePressureFlow Original Art',generator_version='0.1.0')
        folder=ET.SubElement(tree,'folder',id='0');ids={}
        for index,(name,im) in enumerate(self.sprites.items()):
            im.save(self.source/(name+'.png'));ids[name]=index
            ET.SubElement(folder,'file',id=str(index),name=name+'.png',width=str(im.width),height=str(im.height),pivot_x='0.5',pivot_y='0.5')
        entity=ET.SubElement(tree,'entity',id='0',name=self.name)
        for index,(name,(frames,loop)) in enumerate(self.clips.items()):
            anim=ET.SubElement(entity,'animation',id=str(index),name=name,length=str(len(frames)*80),interval='80',looping=str(loop).lower())
            main=ET.SubElement(anim,'mainline');timelines={}
            for fi,parts in enumerate(frames):
                key=ET.SubElement(main,'key',id=str(fi),time=str(fi*80))
                for z,(timeline,sprite,attrs) in enumerate(parts):
                    if timeline not in timelines:timelines[timeline]=ET.SubElement(anim,'timeline',id=str(len(timelines)),name=timeline)
                    tl=timelines[timeline];kid=str(len(tl.findall('key')))
                    tk=ET.SubElement(tl,'key',id=kid,time=str(fi*80),curve_type='instant')
                    ET.SubElement(tk,'object',folder='0',file=str(ids[sprite]),**{k:str(round(v,6)) for k,v in attrs.items()})
                    ET.SubElement(key,'object_ref',id=str(z),timeline=tl.attrib['id'],key=kid,z_index=str(z))
        ET.indent(tree)
        scml=self.source/(self.name+'.scml');ET.ElementTree(tree).write(scml,encoding='utf-8',xml_declaration=True)
        env=os.environ.copy();env['DOTNET_ROLL_FORWARD']='Major'
        result=subprocess.run([kanimal,'kanim',str(scml),'-o',str(self.dest)],env=env,text=True,capture_output=True)
        print(self.name+': '+result.stdout.strip())
        if result.returncode:raise RuntimeError(result.stderr or result.stdout)

def standard(asset,parts):
    for name in ('place','off','on','idle'):asset.clip(name,parts)
    asset.icon(parts)

def glyph(p,x,y,gas,size=14):
    """Medium is a shape: liquid droplet vs three short rising gas strokes."""
    if gas:
        for shift in (-size,0,size):
            p.line([(x+shift-3,y+8),(x+shift+4,y),(x+shift,y-7)],'low',4)
    else:
        p.poly([(x,y-size),(x+size*.7,y+2),(x+size*.65,y+size*.55),(x,y+size*.85),(x-size*.65,y+size*.55),(x-size*.7,y+2)],'low','ink',3)

def pipe(medium):
    a=Asset(medium,'pipe');gas=medium=='gas'
    width=104 if gas else 52
    radius=72 if gas else 56
    old=a.source/'core_0.png'
    if old.is_file():old.unlink()

    def body(paths):
        p=Paint(256,256)
        # Draw unions in two passes; branches have no false internal outlines.
        for color,w in (('ink',width+12),('graphite',width)):
            for path in paths:
                p.line(path,color,w)
                for x,y in (path[0],path[-1]):p.ellipse((x-w/2,y-w/2,x+w/2,y+w/2),color,None)
        im=p.finish();q=Paint(256,256)
        for path in paths:
            q.line([(x,y+width*.2) for x,y in path],'shadow',int(width*.4))
            q.line([(x,y-width*.28) for x,y in path],'steel',int(width*(.12 if gas else .22)))
            q.line([(x,y-width*.36) for x,y in path],'edge',3)
        shade=q.finish();shade.putalpha(ImageChops.multiply(shade.getchannel('A'),im.getchannel('A')));im.alpha_composite(shade)
        return im

    # Four cropped arms plus six canonical center shapes; rotations reuse them.
    # Gas: broad sheet-metal trunk/seams. Liquid: narrow cylindrical pipe/rings.
    west=body([[(-16,128),(128,128)]])
    q=Paint(256,256)
    if gas:
        q.rect((27,65,47,191),'steel','ink',4)
        q.line([(33,72),(33,184)],'edge',3)
        q.bolt(38,83,5);q.bolt(38,174,5)
        q.rect((29,119,45,136),'high',None)
    else:
        q.rect((24,90,45,166),'ochre','ink',4,radius=8)
        q.ellipse((32,91,47,165),'ochre_shadow','ink',3)
        q.line([(29,100),(29,155)],'sand',3)
        q.rect((29,120,39,132),'high',None)
    west.alpha_composite(q.finish())
    band=Image.new('L',(256,256));ImageDraw.Draw(band).rectangle((0,0,128-radius+7,255),fill=255)
    west.putalpha(ImageChops.multiply(west.getchannel('A'),band))
    for side,angle in (('west',0),('south',90),('east',180),('north',270)):
        a.layer('arm_'+side,west.rotate(angle))

    extent=Image.new('L',(256,256));ImageDraw.Draw(extent).rectangle((128-radius,128-radius,128+radius,128+radius),fill=255)
    for name,mask in (('cap',0),('end',1),('straight',3),('elbow',9),('tee',11),('cross',15)):
        if mask==9:
            r=54 if gas else 34;c=128-r
            arc=[(c+r*math.cos(math.radians(t)),c+r*math.sin(math.radians(t))) for t in range(90,-1,-5)]
            paths=[[(0,128)]+arc+[(128,0)]]
        elif mask==3:paths=[[(0,128),(256,128)]]
        else:
            ends=[point for bit,point in ((1,(0,128)),(2,(256,128)),(4,(128,256)),(8,(128,0))) if mask&bit]
            paths=[[point,(128,128)] for point in ends]
        if mask:
            im=body(paths)
            if gas:
                q=Paint(256,256)
                if mask==3:
                    q.line([(103,68),(110,188)],'ink',5)
                    q.line([(113,72),(119,181)],'edge',3)
                elif mask==9:
                    for angle in (25,55):
                        t=math.radians(angle)
                        q.line([(c+(r-width*.4)*math.cos(t),c+(r-width*.4)*math.sin(t)),(c+(r+width*.4)*math.cos(t),c+(r+width*.4)*math.sin(t))],'steel',4)
                else:
                    q.rect((115,114,141,139),'steel','ink',3,radius=4)
                detail=q.finish();detail.putalpha(ImageChops.multiply(detail.getchannel('A'),im.getchannel('A')));im.alpha_composite(detail)
        else:
            q=Paint(256,256)
            if gas:
                q.rect((76,76,180,180),'graphite','ink',7,radius=20)
                q.rect((88,88,168,168),'shadow','steel',5,radius=13)
                for x,y in ((91,91),(165,165)):q.bolt(x,y,6)
            else:
                q.ellipse((92,92,164,164),'ochre','ink',6)
                q.ellipse((102,102,154,154),'shadow','steel',4)
            glyph(q,128,127,gas,10);im=q.finish()
        im.putalpha(ImageChops.multiply(im.getchannel('A'),extent));a.layer('core_'+name,im)

    orientations={0:('cap',0),15:('cross',0)}
    for name,base in (('end',1),('straight',3),('elbow',9),('tee',11)):
        mask=base
        for angle in (0,90,180,270):
            if mask not in orientations:orientations[mask]=(name,angle)
            mask=sum(dest for bit,dest in ((1,4),(4,2),(2,8),(8,1)) if mask&bit)
    def parts(mask):
        arms=['arm_'+side for bit,side in ((1,'west'),(2,'east'),(4,'south'),(8,'north')) if mask&bit]
        name,angle=orientations[mask];center=a.parts('core_'+name)[0];attr=center[2]
        r=math.radians(angle);x,y=attr['x'],attr['y']-50
        attr['x']=x*math.cos(r)-y*math.sin(r);attr['y']=50+x*math.sin(r)+y*math.cos(r);attr['angle']=angle
        return a.parts(*arms)+[center]
    for mask in range(16):
        name=''.join(c for bit,c in ((1,'L'),(2,'R'),(8,'U'),(4,'D')) if mask&bit) or 'None'
        for clip in (f'mask_{mask}',name,name+'_place'):a.clip(clip,parts(mask))
    standard(a,parts(3));return a

def pump(medium):
    a=Asset(medium,'pump');gas=medium=='gas';p=Paint(*a.size)
    # Heavy rear spine and independently articulated compressor center.
    p.poly([(170,43),(210,48),(222,368),(199,440),(166,433)],'shadow')
    for y in (91,127,164,207,247):
        p.poly([(194,y),(221,y+3),(225,y+20),(196,y+18)],'steel','ink',4)
    p.plate([(57,82),(78,50),(173,44),(199,72),(188,328),(175,372),(61,366),(40,324)],'graphite')
    p.poly([(57,101),(74,83),(85,88),(74,326),(58,341)],'steel',None)
    p.poly([(171,78),(193,76),(182,318),(168,350),(153,348)],'shadow',None)
    # Outlet and cap: castellated, not a luminous canister.
    p.rect((91,18,160,59),'graphite',width=7,radius=5)
    p.wedge(76,36,100,42)
    p.rect((103,20,120,32),'high',None)
    p.plate([(43,108),(169,99),(183,135),(48,146)],'ochre')
    p.plate([(49,296),(183,289),(190,332),(46,341)],'ochre')
    for x,y in ((66,124),(159,119),(68,317),(168,311)):p.bolt(x,y,8)
    p.poly([(84,156),(159,150),(169,273),(153,291),(79,292),(68,272)],'dark','ink',5)
    # Two cylinders and mismatched compression ribs give a compact silhouette.
    p.rect((64,162,80,286),'steel','ink',4)
    p.rect((162,151,177,278),'steel','ink',4)
    for y in (174,203,236,266):
        p.poly([(79,y),(99,y-2),(102,y+10),(80,y+14)],'edge','ink',3)
    # Pressure scale is a mechanical engraving, not fake live flow data.
    p.rect((97,354,164,382),'dark','ink',4,radius=3)
    for x in range(104,158,9):p.line([(x,360),(x,374 if x%2 else 370)],'sand',2)
    p.poly([(103,349),(110,339),(117,349)],'high','ink',2)
    # Stable feet and visibly different intake hardware by medium.
    p.plate([(37,446),(85,438),(88,480),(26,480)],'graphite')
    p.plate([(164,438),(210,440),(230,480),(159,482)],'graphite')
    if gas:
        p.poly([(52,384),(86,367),(173,370),(203,395),(191,445),(169,464),(77,461),(47,439)],'ochre')
        p.ellipse((63,377,188,462),'dark','ink',7)
        p.ellipse((76,386,176,454),'steel','ink',5)
        for x in (86,112,138,164):p.line([(x,395),(x-3,446)],'dark',8)
        p.line([(74,416),(179,416)],'ochre_shadow',8)
    else:
        p.poly([(60,387),(186,385),(205,414),(193,452),(171,475),(161,445),(85,448),(75,475),(49,451),(42,419)],'ochre')
        p.poly([(77,400),(172,400),(186,424),(170,445),(84,447),(61,426)],'dark','ink',5)
        for x in (81,113,145,177):p.line([(x,414),(x-7,441)],'steel',7)
        p.line([(53,414),(65,399),(181,397)],'sand',4)
    glyph(p,125,95,gas,11)
    a.layer('body',p.finish())
    p=Paint(*a.size)
    if gas:
        p.ellipse((83,184,158,259),'ochre_shadow','ink',5)
        for angle in (0,120,240):
            r=math.radians(angle);cx,cy=120,221
            local=[(-8,-9),(8,-10),(30,-21),(32,-5),(12,10),(-6,8)]
            pts=[(cx+x*math.cos(r)-y*math.sin(r),cy+x*math.sin(r)+y*math.cos(r)) for x,y in local]
            p.poly(pts,'ochre','ink',4)
        p.ellipse((107,208,134,235),'steel','ink',4);p.bolt(120,221,6)
    else:
        p.rect((112,166,132,274),'steel','ink',4)
        p.line([(117,171),(117,268)],'sand',3)
        p.plate([(86,205),(153,202),(160,235),(87,241)],'ochre')
        p.line([(92,222),(151,217)],'ochre_shadow',5)
        p.bolt(98,214,5);p.bolt(145,210,5)
    a.layer('mechanism',p.finish())
    parts=a.parts('body','mechanism');standard(a,parts)
    frames=[]
    for i in range(8):
        f=copy.deepcopy(parts)
        if gas:f[1][2]['angle']=i*45
        else:f[1][2]['y']+=math.sin(i*math.pi/4)*3.5
        frames.append(f)
    a.clip('working_loop',parts,frames,True)
    # Native PoweredActiveController.on is powered standby, not active work.
    # Keep its mechanism static; only working_loop cycles mechanically.
    a.clip('working_pre',parts,frames[:3]);a.clip('working_pst',parts,list(reversed(frames[:3])))
    for name in ('working','on_loop'):a.clip(name,parts,frames,True)
    return a

def tube(p,x0,x1,y,r=27,gas=False):
    p.rect((x0,y-r,x1,y+r),'graphite',width=7,radius=4 if gas else 12)
    p.rect((x0+7,y-r+8,x1-7,y-r+17),'steel',None)
    p.rect((x0+8,y+r-14,x1-8,y+r-5),'shadow',None)
    if gas:
        for x in range(round(x0)+36,round(x1)-20,86):p.line([(x,y-r+5),(x+5,y+r-4)],'steel',4)

def bridge(medium):
    a=Asset(medium,'bridge');gas=medium=='gas';p=Paint(*a.size)
    if gas:
        # Broad folded trunk with chamfered sheet-metal elbows, like a gas duct.
        p.poly([(91,162),(91,110),(163,34),(603,34),(677,110),(677,162),(607,162),(607,141),(575,108),(191,108),(163,139),(163,162)],'graphite')
        p.line([(104,137),(108,119),(176,49),(592,49),(663,120),(663,141)],'edge',8)
        p.line([(170,99),(193,94),(577,94),(616,136)],'shadow',10)
        for x in (239,333,443,543):
            p.poly([(x,36),(x+12,36),(x+17,107),(x+5,107)],'steel','ink',3)
            p.bolt(x+7,49,4)
        for x in (94,606):
            p.rect((x,105,x+69,165),'steel','ink',5,radius=5)
            p.rect((x+8,115,x+61,155),'graphite','ink',3,radius=3)
            p.rect((x+27,119,x+43,139),'high',None)
        p.rect((357,35,410,108),'ochre','ink',5,radius=4)
        glyph(p,384,77,True,9)
    else:
        # Narrow round pipe rises on two curved shoulders, with ring couplings.
        path=[(128,140),(128,120),(137,99),(164,75),(188,65),(580,65),(606,77),(630,102),(640,121),(640,140)]
        for color,width in (('ink',61),('graphite',48)):
            p.line(path,color,width)
            for x,y in path:p.ellipse((x-width/2,y-width/2,x+width/2,y+width/2),color,None)
        p.line([(145,100),(170,79),(190,75),(577,75),(601,88)],'shadow',15)
        p.line([(140,111),(147,96),(176,70),(193,56),(578,56),(600,67)],'edge',6)
        for x in (250,502):
            p.rect((x,34,x+24,96),'ochre','ink',4,radius=8)
            p.ellipse((x+13,35,x+29,95),'ochre_shadow','ink',3)
            p.line([(x+5,42),(x+5,86)],'sand',3)
        for x in (128,640):
            p.rect((x-27,113,x+27,147),'ochre','ink',4,radius=8)
            p.rect((x-9,117,x+9,137),'high',None)
        p.rect((365,43,402,86),'steel','ink',4,radius=8);glyph(p,384,64,False,9)
    a.layer('body',p.finish());parts=a.parts('body');standard(a,parts)
    for clip in ('working_pre','working_loop','working_pst'):a.clip(clip,parts,loop=clip=='working_loop')
    return a

def controls(medium,kind):
    a=Asset(medium,kind);gas=medium=='gas';p=Paint(*a.size)
    tube(p,54,459,167,40 if gas else 24,gas=gas)
    for x in (91,361):
        if gas:
            p.rect((x,119,x+56,215),'steel','ink',5,radius=5)
            p.line([(x+10,125),(x+10,207)],'edge',3);p.bolt(x+43,133,5);p.bolt(x+43,200,5)
        else:
            p.rect((x+7,128,x+49,205),'ochre','ink',5,radius=13)
            p.ellipse((x+29,130,x+50,203),'ochre_shadow','ink',3)
            p.line([(x+14,139),(x+14,193)],'sand',3)
        p.rect((x+15,158,x+38,174),'high',None)
    p.poly([(187,125),(207,110),(297,110),(326,133),(317,198),(294,220),(208,221),(183,195)],'ochre')
    p.poly([(202,184),(316,177),(317,198),(294,220),(208,221)],'ochre_shadow',None)
    p.line([(200,135),(211,122),(292,122)],'sand',4)
    p.rect((237,71,271,132),'steel','ink',5)
    p.bolt(208,146,7);p.bolt(302,139,7);p.bolt(205,199,6);p.bolt(300,194,6)
    p.rect((224,166,281,193),'dark','ink',4,radius=3)
    glyph(p,254,178,gas,9)
    a.layer('body',p.finish())
    p=Paint(*a.size)
    if kind=='valve':
        # Squared handwheel gives a different silhouette from a circular tank.
        p.poly([(203,47),(229,28),(286,30),(310,49),(305,77),(284,92),(226,88),(203,73)],'graphite')
        p.poly([(220,51),(234,44),(280,46),(292,54),(289,66),(277,74),(233,72),(219,65)],'ochre','ink',4)
        p.line([(221,40),(237,34),(284,36)],'edge',3)
        p.line([(232,66),(281,48)],'graphite',8)
        p.ellipse((246,50,266,70),'steel','ink',3)
    else:
        p.plate([(218,28),(282,25),(305,49),(299,107),(210,111),(207,50)],'graphite')
        p.poly([(210,67),(300,62),(299,81),(212,86)],'steel','ink',4)
        p.poly([(216,38),(230,31),(239,106),(221,107)],'ochre','ink',4)
        p.poly([(274,31),(285,32),(293,44),(287,105),(274,106)],'ochre_shadow','ink',4)
        p.rect((247,45,269,76),'high','ink',3,radius=2)
        p.line([(251,49),(264,49)],'sand',2)
        p.bolt(251,96,7)
    a.layer('control',p.finish())
    parts=a.parts('body','control');standard(a,parts)
    for name in ('lo','med','hi','closed','open','opening','closing','on_pre','on_pst','off_pre','off_pst','on_flow'):
        # Native valves choose flow range; engraved hardware does not claim a
        # numeric mass. Only the actual native state changes the control pose.
        f=copy.deepcopy(parts)
        if name in ('closed','closing','off_pre','off_pst'):f[1][2]['y']-=3
        a.clip(name,f)
    return a

def adapter(medium):
    a=Asset(medium,'adapter');gas=medium=='gas';p=Paint(*a.size)
    tube(p,89,426,137,40 if gas else 27,gas=gas)
    if not gas:
        p.poly([(116,78),(176,68),(350,91),(386,114),(382,161),(345,184),(173,201),(110,183),(94,149),(96,110)],'graphite')
        p.poly([(119,156),(174,172),(348,158),(381,143),(382,161),(345,184),(173,201),(110,183)],'shadow',None)
        p.line([(113,102),(126,91),(173,82),(347,104)],'edge',5)
        # Three offset wedge ribs taper toward the ordinary port.
        for x,y,w,h in ((166,66,42,135),(229,82,39,107),(291,91,35,88)):
            p.wedge(x,y,w,h)
    if gas:
        p.rect((151,84,363,192),'graphite','ink',6,radius=9)
        p.rect((157,90,357,107),'steel',None)
        p.rect((158,171,356,186),'shadow',None)
        for x in (177,314):
            p.rect((x,83,x+21,194),'ochre','ink',4,radius=3)
            p.bolt(x+11,97,5);p.bolt(x+11,180,5)
        p.line([(231,90),(238,186)],'steel',4)
    p.rect((242 if gas else 219,125,292 if gas else 283,165),'dark','ink',4,radius=3)
    glyph(p,266 if gas else 250,140,gas,11)
    a.layer('body',p.finish())
    p=Paint(*a.size)
    if gas:
        p.rect((77,86,164,194),'high','ink',5,radius=6)
        p.rect((145,92,158,188),'high_shadow',None)
    else:
        p.poly([(79,93),(103,74),(145,74),(162,94),(158,184),(144,202),(100,202),(79,183)],'high')
        p.poly([(145,84),(158,94),(155,184),(143,198),(132,198),(137,91)],'high_shadow',None)
    p.rect((94,104 if gas else 112,145,178 if gas else 169),'dark','ink',5,radius=3 if gas else 4)
    p.line([(102,120),(136,120)],'steel',4)
    p.poly([(82,54),(103,38),(143,38),(157,53),(153,78),(85,78)],'high','ink',4)
    p.text((122,58),'HP',24,'dark','mm')
    p.bolt(89,177,6);p.bolt(148,181,6)
    a.layer('port_high',p.finish())
    p=Paint(*a.size)
    if gas:
        p.rect((359,98,422,182),'low','ink',5,radius=5)
        p.rect((405,104,416,175),'steel',None)
    else:
        p.poly([(361,99),(375,88),(406,89),(420,103),(420,174),(406,187),(375,187),(361,174)],'low')
        p.poly([(404,96),(417,106),(417,174),(405,184),(397,184),(399,100)],'steel',None)
    p.rect((372,108 if gas else 113,408,174 if gas else 166),'dark','ink',4,radius=3 if gas else 8)
    p.line([(379,122),(403,122)],'edge',3)
    p.rect((363,56,423,85),'low','ink',4,radius=12)
    p.text((393,71),'LP',22,'dark','mm')
    p.bolt(368,173,4);p.bolt(413,174,4)
    a.layer('port_low',p.finish())
    # One symbol with three actual bitmap frames; fixed HP/LP sprites never swap.
    for i,direction in enumerate(('neutral','ltr','rtl')):
        p=Paint(*a.size)
        p.poly([(226,206),(278,206),(286,218),(277,234),(228,234),(220,219)],'ink',None)
        if direction=='neutral':
            p.rect((233,216,245,225),'low',None);p.rect((259,216,271,225),'low',None)
        else:
            pts=[(230,216),(260,216),(260,211),(277,221),(260,231),(260,226),(230,226)]
            if direction=='rtl':pts=[(506-x,y) for x,y in pts]
            p.poly(pts,'sand',None)
        im=p.finish();bounds=im.getchannel('A').getbbox();a.sprites['arrow_'+str(i)]=im.crop(bounds)
        a.layout['arrow']={'x':((bounds[0]+bounds[2])/2-256)*SCALE,
                           'y':(256-(bounds[1]+bounds[3])/2)*SCALE,'scale_x':SCALE,'scale_y':SCALE}
    base=a.parts('body','port_high','port_low')
    for i,name in enumerate(('arrow_neutral','arrow_ltr','arrow_rtl')):
        a.clip(name,base+[('arrow','arrow_'+str(i),dict(a.layout['arrow']))])
    neutral=base+[('arrow','arrow_0',dict(a.layout['arrow']))]
    standard(a,neutral);return a

def vent(medium):
    a=Asset(medium,'vent');gas=medium=='gas';p=Paint(*a.size)
    p.plate([(37,176),(74,154),(192,156),(223,186),(219,221),(31,221)],'graphite')
    p.poly([(46,190),(208,190),(216,211),(37,211)],'shadow',None)
    p.bolt(55,199,8);p.bolt(195,200,8)
    p.poly([(81,173),(66,145),(60,77),(87,49),(173,43),(200,68),(198,140),(178,176)],'graphite')
    p.poly([(72,82),(86,65),(173,58),(185,72),(183,133),(172,151),(88,154)],'dark','ink',5)
    p.plate([(55,71),(68,51),(183,38),(208,61),(200,84),(66,95)],'ochre')
    p.poly([(58,134),(198,124),(204,151),(181,180),(79,184),(55,159)],'ochre')
    p.line([(66,143),(192,133)],'sand',4)
    for x,y in ((76,71),(186,63),(73,160),(187,151)):p.bolt(x,y,6)
    if gas:
        for y in (92,110,128):p.poly([(84,y),(176,y-7),(174,y+3),(83,y+10)],'steel','ink',3)
    else:
        for x in (93,121,149):p.poly([(x,87),(x+13,85),(x+18,136),(x+4,138)],'steel','ink',3)
    glyph(p,131,166,gas,11)
    p.rect((108,187,153,207),'high','ink',3,radius=3)
    a.layer('body',p.finish())
    # Native VentController's MeterController hides this two-pixel tracker and
    # anchors an emission-only clip here. It is a real symbol, not a missing
    # optional reference inherited from the vanilla prefab.
    p=Paint(*a.size);p.rect((127,127,129,129),'dark',None)
    a.layer('meter_target',p.finish())
    parts=a.parts('body','meter_target');standard(a,parts)
    for name in ('lo','med','hi','closed','open','opening','closing','working_pre','working_loop','working_pst'):
        a.clip(name,parts)
    emission=[]
    for index in range(4):
        if index<3:
            p=Paint(*a.size)
            # Coordinates are local to meter_target, so this little pulse sits
            # inside the nozzle when the native tracker applies its offset.
            for x,dy in ((115,0),(132,-7),(145,3)):
                y=224+index*8+dy
                p.poly([(x,y),(x+3,y+7),(x+3,y+11),(x-2,y+12),(x-4,y+8)],'sand',None)
            im=p.finish();bounds=im.getchannel('A').getbbox()
            a.sprites['leak_ceiling_'+str(index)]=im.crop(bounds)
            layout={'x':((bounds[0]+bounds[2])/2-128)*SCALE,
                    'y':(256-(bounds[1]+bounds[3])/2)*SCALE,'scale_x':SCALE,'scale_y':SCALE}
        else:
            # A transparent final frame guarantees no frozen residual stream.
            a.sprites['leak_ceiling_3']=Image.new('RGBA',(2,2))
            layout={'x':0,'y':0,'scale_x':SCALE,'scale_y':SCALE}
        emission.append([('leak_ceiling','leak_ceiling_'+str(index),layout)])
    a.clip('leak',parts,emission)
    return a

def contact_sheet(assets):
    # User-facing inventory shows only the fourteen buildable items.
    out=Image.new('RGB',(2080,1460),'#24282F');d=ImageDraw.Draw(out)
    d.text((40,18),'高压输运 · 压力工坊',font=font(40,zh=True),fill=PALETTE['sand'])
    d.text((40,74),'原创美术预览 · 非游戏截图 · 液体与气体各 7 个建筑',font=font(22,False,zh=True),fill=PALETTE['low'])
    labels={'pump':'两格可调泵','pipe':'高压管道','bridge':'高压管桥','vent':'高压排口','valve':'调节阀','shutoff':'自动化开关阀','adapter':'高低压转接头'}
    for row,medium in enumerate(('liquid','gas')):
        y=145+row*655
        d.text((40,y-32),'液体输运 · 细圆管与环形接箍' if medium=='liquid' else '气体输运 · 宽风道与折板接缝',font=font(23,zh=True),fill=PALETTE['high'])
        for kind,x,dy in [('pump',55,15),('pipe',370,35),('bridge',750,35),('vent',1670,35),('valve',365,310),('shutoff',955,310),('adapter',1515,310)]:
            a=next(a for a in assets if a.medium==medium and a.kind==kind)
            im=a.render(a.clips['place'][0][0]);out.paste(im,(x,y+dy),im)
            d.text((x,y+dy+im.height+7),labels[kind]+f'  {SIZES[kind][0]}×{SIZES[kind][1]}',font=font(20,zh=True),fill=PALETTE['sand'])
    d.text((40,1420),'HP 高压端 / LP 普通端 · 连接状态另见单独预览；三通、四通不属于额外建筑',font=font(21,False,zh=True),fill=PALETTE['low'])
    out.save(ROOT/'docs/art-preview.png')

    detail=Image.new('RGB',(1440,800),'#24282F');d=ImageDraw.Draw(detail)
    d.text((35,22),'管道连接状态 · 同一个建筑自动显示不同接法',font=font(31,zh=True),fill=PALETTE['sand'])
    d.text((35,72),'下列不是新增建筑。管格连接哪些邻格，就显示对应形态；小图为 32 像素尺寸。',font=font(20,False,zh=True),fill=PALETTE['low'])
    for row,medium in enumerate(('liquid','gas')):
        a=next(a for a in assets if a.medium==medium and a.kind=='pipe');y=135+row*300
        d.text((35,y+62),'液体管' if medium=='liquid' else '气体管',font=font(25,zh=True),fill=PALETTE['high'])
        for col,(mask,label) in enumerate(((0,'独立管格'),(3,'直管'),(9,'转角'),(11,'三向连接'),(15,'四向连接'))):
            x=220+col*240;full=a.render(a.clips[f'mask_{mask}'][0][0]);im=full.resize((180,180),Image.Resampling.LANCZOS);detail.paste(im,(x,y),im)
            small=full.resize((32,32),Image.Resampling.LANCZOS);detail.paste(small,(x+73,y+190),small)
            d.text((x+38,y+233),label,font=font(21,zh=True),fill=PALETTE['sand'])
    d.text((35,760),'离线资源预览；最终材质、缩放与拼接仍需游戏内检查。',font=font(19,False,zh=True),fill=PALETTE['low'])
    detail.save(ROOT/'docs/pipe-connections-preview.png')

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--kanimal',default='D:/缺氧mod开发/ForbiddenTechnologyPack/tools/kanimal-cli.exe');args=parser.parse_args()
    (ROOT/'art').mkdir(exist_ok=True)
    (ROOT/'art/palette.json').write_text(json.dumps({'authorship':'Original BaiyePressureFlow mechanical illustrations; reproducible geometry in tools/build-assets.py','pixels_per_cell':256,'scml_units_per_cell':100,'colors':PALETTE},indent=2)+'\n',encoding='utf-8')
    assets=[]
    for medium in ('liquid','gas'):
        assets += [pump(medium),pipe(medium),bridge(medium),controls(medium,'valve'),controls(medium,'shutoff'),adapter(medium),vent(medium)]
    for asset in assets:asset.compile(args.kanimal)
    contact_sheet(assets)
    print('Built 14 original layered assets, shared atlases and native-scale standalone preview.')

if __name__=='__main__':main()
