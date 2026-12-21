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
PALETTE={'ink':'#1A1325','shadow':'#1D324B','graphite':'#35657D',
         'steel':'#7FA3AE','edge':'#BFE3DC','ochre':'#FFA63D',
         'ochre_shadow':'#B65324','sand':'#FFE3AD','high':'#E8463E',
         'high_shadow':'#953233','low':'#58DBD9','dark':'#132034'}
SIZES={'pump':(1,2),'pipe':(1,1),'bridge':(3,1),'valve':(2,1),
       'shutoff':(2,1),'adapter':(2,1),'vent':(1,1),'thermostat':(2,1)}
SS=2

def font(size,bold=True,zh=False):
    if zh:return ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc' if bold else 'C:/Windows/Fonts/msyh.ttc',size)
    path=Path('C:/Windows/Fonts/arialbd.ttf' if bold else 'C:/Windows/Fonts/arial.ttf')
    return ImageFont.truetype(str(path),size)

class Paint:
    """Authored broken contours and pigment planes, baked once into sprites.

    Shape-local marks follow the material/lighting, never whole-image dirt.
    Long edges bow, corners sit out of square, contour widths vary, and each
    painted face has broad warm upper/cool lower planes before sparse hatching.
    """
    def __init__(self,w,h):
        self.im=Image.new('RGBA',(w*SS,h*SS));self.d=ImageDraw.Draw(self.im)
    def coords(self,points):return [(round(x*SS),round(y*SS)) for x,y in points]
    def contour(self,points,closed=False):
        out=[]; pairs=list(zip(points,points[1:]+points[:1] if closed else points[1:]))
        for i,((x,y),(xx,yy)) in enumerate(pairs):
            if i==0:out.append((x,y))
            length=math.hypot(xx-x,yy-y);n=max(1,int(length/18))
            for j in range(1,n+1):
                t=j/n; amount=math.sin(math.pi*t)*math.sin((x+y)*.07+i*1.9)*min(2.1,length*.024)
                out.append((x+(xx-x)*t-(yy-y)/max(1,length)*amount,y+(yy-y)*t+(xx-x)/max(1,length)*amount))
        return out
    def poly(self,points,fill,outline='ink',width=6):
        hand=self.contour(list(points),True);p=self.coords(hand);self.d.polygon(p,fill=PALETTE.get(fill,fill))
        xs=[x for x,y in points];ys=[y for x,y in points];w=max(xs)-min(xs);h=max(ys)-min(ys)
        if fill in ('graphite','steel','ochre','high','low') and min(w,h)>18:
            # Broad irregular planes establish volume even at 32px; surface
            # strokes remain sparse and deliberately subordinate to form.
            mask=Image.new('L',self.im.size);ImageDraw.Draw(mask).polygon(p,fill=255)
            marks=Image.new('RGBA',self.im.size);md=ImageDraw.Draw(marks)
            x0,y0,x1,y1=min(xs),min(ys),max(xs),max(ys)
            warm={'ochre':'#FFDA76','high':'#FF9980','graphite':'#609BA9','steel':'#979187','low':'#AFBAB0'}[fill]
            cool={'ochre':'#CA6424','high':'#A52636','graphite':'#243A54','steel':'#535966','low':'#647C82'}[fill]
            md.polygon(self.coords([(x0,y0),(x1,y0),(x1-6,y0+h*.24),(x0+w*.52,y0+h*.19),(x0,y0+h*.35)]),fill=warm)
            md.polygon(self.coords([(x0,y1-h*.18),(x0+w*.4,y1-h*.26),(x1,y1-h*.34),(x1,y1),(x0,y1)]),fill=cool)
            for i in range(max(1,min(6,int(w/55)))):
                xx=x0+12+(i+.25)*max(12,(w-25)/max(1,min(6,int(w/55))))
                yy=y0+h*(.43+.09*math.sin(xx*.2))
                md.line(self.coords([(xx,yy),(min(x1-8,xx+11),yy-2)]),fill=cool,width=SS)
                if h>60:md.line(self.coords([(xx+4,y1-h*.17),(xx+9,y1-h*.17-8)]),fill=cool,width=SS)
            marks.putalpha(ImageChops.multiply(marks.getchannel('A'),mask));self.im.alpha_composite(marks)
            self.d=ImageDraw.Draw(self.im)
        if outline:
            self.d.line(p+[p[0]],fill=PALETTE.get(outline,outline),width=width*SS,joint='curve')
            # Weight lies on the underside/right: ink is a drawn silhouette,
            # not a mathematically uniform vector stroke.
            for i,(a,b) in enumerate(zip(points,points[1:]+points[:1])):
                if b[0]<a[0] or b[1]>a[1]:
                    seg=self.coords(self.contour([a,b]));self.d.line(seg,fill=PALETTE.get(outline,outline),width=(width+1+(i%2))*SS,joint='curve')
            if fill in ('ochre','high','steel') and min(w,h)>30:
                # Three deliberate edge nicks, with a pale exposed lip and a
                # short dark return. They belong to the upper lit edge only.
                nicks=Image.new('RGBA',self.im.size);nd=ImageDraw.Draw(nicks)
                mask=Image.new('L',self.im.size);ImageDraw.Draw(mask).polygon(p,fill=255)
                for fraction in (.22,.73):
                    xx=min(xs)+w*fraction;yy=min(ys)+4
                    nd.line(self.coords([(xx-3,yy),(xx+3,yy+2),(xx+7,yy)]),fill=PALETTE['sand'] if fill=='ochre' else PALETTE['edge'],width=2*SS)
                nicks.putalpha(ImageChops.multiply(nicks.getchannel('A'),mask));self.im.alpha_composite(nicks);self.d=ImageDraw.Draw(self.im)
    def line(self,points,fill='ink',width=6):
        self.d.line(self.coords(self.contour(list(points))),fill=PALETTE.get(fill,fill),width=width*SS,joint='curve')
    def precise_line(self,points,fill='ink',width=6):
        self.d.line(self.coords(points),fill=PALETTE.get(fill,fill),width=width*SS,joint='curve')
    def ellipse(self,box,fill,outline='ink',width=6):
        x0,y0,x1,y1=box;cx=(x0+x1)/2;cy=(y0+y1)/2;rx=(x1-x0)/2;ry=(y1-y0)/2
        if min(rx,ry)<7:
            self.d.ellipse(tuple(round(v*SS) for v in box),fill=PALETTE.get(fill,fill),outline=PALETTE.get(outline,outline) if outline else None,width=width*SS);return
        points=[(cx+rx*math.cos(i*math.pi/16)*(1+.015*math.sin(i*2.1)),cy+ry*math.sin(i*math.pi/16)*(1+.023*math.cos(i*1.7))) for i in range(32)]
        self.poly(points,fill,outline,width)
    def rect(self,box,fill,outline='ink',width=6,radius=0):
        x0,y0,x1,y1=box;w=x1-x0;h=y1-y0
        if min(w,h)<12:
            self.d.rectangle(tuple(round(v*SS) for v in box),fill=PALETTE.get(fill,fill),outline=PALETTE.get(outline,outline) if outline else None,width=width*SS);return
        r=min(radius,w*.2,h*.2);k=min(2.5,min(w,h)*.055)
        self.poly([(x0+r,y0+k),(x1-r,y0),(x1,y0+r),(x1-k,y1-r),(x1-r,y1),(x0+r,y1-k),(x0,y1-r),(x0+k,y0+r)],fill,outline,width)
    def text(self,xy,text,size=25,fill='sand',anchor=None):
        self.d.text((xy[0]*SS,xy[1]*SS),text,font=font(size*SS),fill=PALETTE.get(fill,fill),anchor=anchor,stroke_width=0)
    def bolt(self,x,y,r=8):
        self.ellipse((x-r,y-r,x+r,y+r),'steel','ink',3)
        self.line([(x-r*.45,y+r*.25),(x+r*.45,y-r*.25)],'dark',2)
        self.line([(x-r*.5,y-r*.45),(x+r*.1,y-r*.55)],'edge',1)
    def plate(self,points,fill='graphite'):
        self.poly(points,fill)
        self.line([(points[0][0]+5,points[0][1]+7),(points[1][0]-5,points[1][1]+7)],'sand' if fill=='ochre' else 'edge',3)
    def gauge(self,x,y,r=24):
        self.ellipse((x-r-4,y-r-3,x+r+4,y+r+5),'graphite','ink',5)
        self.ellipse((x-r,y-r,x+r,y+r),'sand','ink',3)
        self.poly([(x-r+5,y+7),(x+r-5,y+3),(x+r-7,y+r-4),(x-r+6,y+r-4)],'ochre',None)
        for deg in (205,250,295,340):
            t=math.radians(deg);self.line([(x+math.cos(t)*(r-4),y+math.sin(t)*(r-4)),(x+math.cos(t)*(r-9),y+math.sin(t)*(r-9))],'ink',2)
        self.line([(x-3,y+5),(x+8,y-12)],'high_shadow',3);self.ellipse((x-3,y-3,x+3,y+3),'ink',None)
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
        from blueprint import blueprint
        blueprint(self)
        tree=ET.Element('spriter_data',scml_version='1.0',generator='BaiyePressureFlow Original Art',generator_version='0.1.0')
        folder=ET.SubElement(tree,'folder',id='0');ids={}
        # Keep high detail on moving parts and seam-critical tiles. Match
        # SCML transforms to each packed texture's actual dimensions.
        ratios={}
        for index,(name,im) in enumerate(self.sprites.items()):
            factor=1
            if name.startswith('plan'):factor=.40 if self.kind=='pipe' else .48
            elif name!='ui_0':
                if self.kind=='bridge':factor=.70
                elif self.kind=='thermostat' and name.startswith('state_'):factor=.63
                elif self.kind in ('valve','shutoff'):factor=.8
                elif self.kind=='pump' and name=='body_0':factor=.87
            if factor<1:
                w,h=im.size
                im=im.resize((round(w*factor),round(h*factor)),Image.Resampling.LANCZOS)
                ratios[name]=(w/im.width,h/im.height)
            if name.startswith('plan'):
                im.putalpha(im.getchannel('A').point(lambda a:min(214,a)))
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
                    if sprite in ratios:
                        rx,ry=ratios[sprite]
                        attrs=dict(attrs,scale_x=attrs['scale_x']*rx,scale_y=attrs['scale_y']*ry)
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
    width=108 if gas else 62
    radius=72 if gas else 56
    old=a.source/'core_0.png'
    if old.is_file():old.unlink()

    def body(paths):
        p=Paint(256,256)
        # Draw unions in two passes; branches have no false internal outlines.
        for color,w in (('ink',width+12),('graphite',width)):
            for path in paths:
                p.precise_line(path,color,w)
                for x,y in (path[0],path[-1]):
                    p.d.ellipse(tuple(round(v*SS) for v in (x-w/2,y-w/2,x+w/2,y+w/2)),fill=PALETTE[color])
        im=p.finish();q=Paint(256,256)
        for path in paths:
            q.precise_line([(x,y+width*.2) for x,y in path],'shadow',int(width*.4))
            q.precise_line([(x,y-width*.28) for x,y in path],'steel',int(width*(.12 if gas else .22)))
            q.precise_line([(x,y-width*.36) for x,y in path],'edge',3)
        shade=q.finish();shade.putalpha(ImageChops.multiply(shade.getchannel('A'),im.getchannel('A')));im.alpha_composite(shade)
        return im

    # Four cropped arms plus six canonical center shapes; rotations reuse them.
    # Gas: broad sheet-metal trunk/seams. Liquid: narrow cylindrical pipe/rings.
    west=body([[(-16,128),(128,128)]])
    q=Paint(256,256)
    if gas:
        enamel(q,(19,59,53,197),'copper',10,5)
        q.line([(33,72),(33,184)],'edge',3)
        q.bolt(38,83,5);q.bolt(38,174,5)
        q.rect((29,119,45,136),'high',None)
    else:
        enamel(q,(19,80,53,176),'brass',16,5)
        q.bolt(36,96,6);q.bolt(36,160,6)
        q.line([(29,100),(29,155)],'sand',3)
        q.rect((29,120,39,132),'high',None)
    west.alpha_composite(q.finish())
    band=Image.new('L',(256,256));ImageDraw.Draw(band).rectangle((0,0,128-radius+7,255),fill=255)
    west.putalpha(ImageChops.multiply(west.getchannel('A'),band))
    for side,angle in (('west',0),('south',90),('east',180),('north',270)):
        a.layer('arm_'+side,west.rotate(angle,center=(128,128)))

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
                # The unconnected tile is a short fitting, including after demolition.
                q.rect((91,91,165,165),'graphite','ink',6,radius=13)
                q.rect((100,99,156,157),'shadow','ochre',5,radius=9)
            glyph(q,128,127,gas,10);im=q.finish()
        im.putalpha(ImageChops.multiply(im.getchannel('A'),extent))
        a.layer('core_'+name,im)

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

    standard(a,parts(3))
    a.clip('place',parts(0))
    return a

def enamel(p,box,colour='blue',r=20,stroke=7):
    """Rounded castings: lower bevel, lit shoulder and specular glint."""
    x,y,u,v=box
    mid,hi,lo={'blue':('#33607A','#70A6AE','#20354D'),'brass':('#FFAE39','#FFE18A','#BF5825'),
               'ivory':('#FFE6B1','#FFFADE','#B78765'),'red':('#E84A42','#FF9280','#872739'),
               'glass':('#16677B','#5AB0B6','#133346'),'copper':('#C36A3E','#FFA762','#793947')}[colour]
    r=min(r,(u-x)/2,(v-y)/2)
    def slab(a,b,c,d,k,col):
        p.d.rounded_rectangle(tuple(round(i*SS) for i in (a,b,c,d)),radius=round(max(0,k)*SS),fill=col)
    slab(x,y,u,v,r,PALETTE['ink'])
    x+=stroke;y+=stroke;u-=stroke;v-=stroke;r-=stroke
    h=v-y
    slab(x,y,u,v,r,lo)
    slab(x,y,u,v-h*.16,r,hi)
    slab(x,y+h*.14,u,v-h*.16,r,mid)
    if u-x>33 and h>19:p.line([(x+r*.8,y+h*.07),(x+r*.8+(u-x)*.23,y+h*.07)],'#FFF3CD',3)

def hose(p,pts,w=20,copper=True):
    for size,dy,col in [(w+10,0,'ink'),(w,0,'#984330' if copper else '#25455F'),(int(w*.68),-w*.13,'#DC7840' if copper else '#437992'),(max(3,w//6),-w*.29,'#FFC87C' if copper else '#95C9C5')]:
        p.precise_line([(x,y+dy) for x,y in pts],col,size)

def dial(p,x,y,r):
    p.ellipse((x-r,y-r,x+r,y+r),'#355368','ink',7)
    p.ellipse((x-r+8,y-r+7,x+r-8,y+r-9),'#FFF0BE','ink',4)
    for deg in range(195,346,30):
        t=math.radians(deg)
        p.line([(x+math.cos(t)*r*f,y+math.sin(t)*r*f) for f in (.54,.74)],'ink' if deg<300 else 'high',4)

    p.ellipse((x-6,y-6,x+6,y+6),'high','ink',3)

def pump(medium):
    a=Asset(medium,'pump');gas=medium=='gas';p=Paint(*a.size)
    hose(p,[(79,163),(39,148),(19,120),(18,76),(34,48),(69,36),(117,38),(133,76)],23)
    hose(p,[(175,267),(214,271),(237,307),(237,353),(205,383),(168,380)],18)
    enamel(p,(78,12,184,72),'brass',26)
    enamel(p,(48,55,208,428),'blue',67,9)
    enamel(p,(36,402,221,475),'ivory',30)
    for x in (22,162):enamel(p,(x,454,x+72,498),'blue',18)
    if gas:
        enamel(p,(62,288,194,409),'copper',21)
        for y in (273,394):enamel(p,(42,y,214,y+38),'brass',13)
        p.ellipse((13,61,243,291),'#397389','ink',9)
        p.ellipse((33,81,223,271),'#FFCC69','ink',5)
        p.ellipse((42,90,214,262),'shadow','ink',5)
        for deg in range(0,360,45):
            t=math.radians(deg);p.bolt(128+104*math.cos(t),176+104*math.sin(t),7)
        for x in (12,209):enamel(p,(x,149,x+35,204),'brass',12,5)
        for x in (99,127,155):p.rect((x-6,438,x+6,462),'dark',None,radius=5)
    else:
        enamel(p,(53,81,203,388),'ivory',45)
        enamel(p,(68,104,188,362),'glass',35)
        p.poly([(75,199),(97,199),(138,199),(180,199),(180,324),(170,346),(145,354),(95,352),(76,334)],'#13B8BE',None)
        p.line([(86,143),(85,169)],'#B4F6EC',7)
        for x,y in ((96,220),(154,205),(151,326),(100,304)):
            p.ellipse((x-5,y-5,x+5,y+5),'#A0FFF0',None)
        for y in (93,341):
            for x in (35,181):
                enamel(p,(x,y,x+40,y+54),'brass',12,5);p.bolt(x+20,y+26,8)
        enamel(p,(48,393,208,489),'blue',44)
        for x in range(82,180,23):enamel(p,(x-7,423,x+8,474),'glass',8,5)
        p.line([(202,242),(223,224),(227,185)],'ink',13)
        enamel(p,(207,144,243,210),'red',17,6)
    a.layer('body',p.finish())
    p=Paint(*a.size)
    if gas:
        for deg in (0,120,240):
            t=math.radians(deg)
            pts=[(128+x*math.cos(t)-y*math.sin(t),176+x*math.sin(t)+y*math.cos(t)) for x,y in [(0,-10),(27,-45),(58,-51),(74,-25),(76,2),(62,18),(32,14),(2,9)]]
            p.poly(pts,'#FFE5B0','ink',6)
            p.poly([pts[i] for i in (4,5,6,7)],'#CB8850',None)
        p.ellipse((103,151,153,201),'high','ink',6);p.bolt(128,176,10)
    else:
        enamel(p,(114,130,142,271),'ivory',9,5)
        enamel(p,(86,245,170,286),'brass',14,6)
        p.line([(94,271),(163,271)],'ink',5)
    a.layer('mechanism',p.finish())
    if gas:
        # Pin the asymmetric impeller to its bearing, not to its crop center.
        a.sprites['mechanism_0']=p.finish().crop((45,93,211,259))
        a.layout['mechanism'].update(x=0,y=(512-176)*SCALE)
        p=Paint(*a.size)
        for y in (306,335,364):enamel(p,(57,y,199,y+36),'red',18,5)
        a.layer('bellows',p.finish())
    else:
        p=Paint(*a.size);p.poly([(76,192),(98,187),(137,196),(179,188),(179,210),(76,210)],'#13B8BE',None)
        p.line([(78,192),(98,187),(137,196),(177,188)],'#B5FFF0',5)
        a.layer('ripple',p.finish())
        p=Paint(*a.size);enamel(p,(88,88,168,191),'blue',20,6)
        enamel(p,(83,137,173,176),'brass',13,5)
        a.layer('sleeve',p.finish())
    parts=a.parts('body','mechanism','bellows') if gas else a.parts('body','ripple','mechanism','sleeve')
    standard(a,parts)
    frames=[]
    for i in range(8):
        f=copy.deepcopy(parts);phase=math.sin(i*math.pi/4)
        if gas:
            f[1][2]['angle']=-i*15
            f[2][2]['scale_y']*=1+.09*phase
            f[2][2]['scale_x']*=1-.04*phase
        else:
            f[2][2]['y']+=phase*10
            f[1][2]['y']-=phase*1.6
        frames.append(f)
    a.clip('working_loop',parts,frames,True)
    a.clip('working_pre',parts,frames[:3]);a.clip('working_pst',parts,list(reversed(frames[:3])))
    for name in ('working','on_loop'):a.clip(name,parts,frames,True)
    return a

def coupling(p,x,y,gas,colour='brass'):
    h=65 if gas else 48
    enamel(p,(x-23,y-h,x+23,y+h),colour,9 if gas else 21,6)
    for yy in (y-h+16,y+h-16):p.bolt(x,yy,6)

def bridge(medium):
    a=Asset(medium,'bridge');gas=medium=='gas';p=Paint(*a.size)
    if gas:
        p.plate([(75,151),(76,99),(185,20),(583,20),(690,99),(690,151),(589,151),(540,111),(228,111),(177,151)])
        for x in range(252,530,48):p.line([(x,31),(x-12,99)],'shadow',7)
    else:
        hose(p,[(128,135),(128,109),(151,78),(184,63),(216,59),(552,59),(585,63),(617,78),(640,109),(640,135)],60,False)
    for x in (128,640):
        enamel(p,(x-53,100,x+53,158),'brass',15)
        enamel(p,(x-40,117,x+40,173),'blue',11 if gas else 26)
        p.bolt(x,142,10)
    for x in (221,547):coupling(p,x,74 if gas else 59,gas)
    enamel(p,(346,24,422,105),'ivory',20)
    glyph(p,384,64,gas,18)
    a.layer('body',p.finish());parts=a.parts('body');standard(a,parts)
    for clip in ('working_pre','working_loop','working_pst'):a.clip(clip,parts,loop=clip=='working_loop')
    return a

def controls(medium,kind):
    a=Asset(medium,kind);gas=medium=='gas';p=Paint(*a.size)
    h=49 if gas else 33
    enamel(p,(54,128-h,444,128+h),'blue',10 if gas else 30)
    for x in (72,309,390):coupling(p,x,128,gas)
    if gas:
        for x in (252,271):p.line([(x,91),(x,165)],'shadow',6)
    a.layer('conduit',p.finish())
    p=Paint(*a.size)
    enamel(p,(60,69,239,207),'blue',25 if gas else 65)
    enamel(p,(84,96,211,166),'ivory',26)
    glyph(p,145,132,gas,19)
    for x in (104,189):p.bolt(x,131,8)
    if kind=='valve':
        enamel(p,(121,32,166,104),'brass',10)
    else:
        enamel(p,(75,16,211,102),'brass',20)
        for x in range(97,196,20):p.line([(x,30),(x,57)],'ink',7)
        hose(p,[(208,40),(248,38),(266,54),(266,96)],13)
    a.layer('body',p.finish())
    for i in (0,1):
        p=Paint(*a.size)
        if kind=='valve':
            p.ellipse((48,11,238,71),'high','ink',8)
            p.ellipse((71,24,215,56),'shadow','ink',4)
            for j in range(3):
                ang=(j*120+i*55)*math.pi/180
                p.line([(143,41),(143+76*math.cos(ang),41+18*math.sin(ang))],'high',10)
            p.line([(82,20),(113,15),(157,15)],'#FFD0A3',4)
            p.bolt(143,41,10)
            x=222 if not i else 64
            enamel(p,(x-12,25,x+13,54),'ivory',9,4)
        else:
            enamel(p,(90,57,195,99),'blue',13,5)
            x=117 if i else 168
            p.ellipse((x-16,63,x+16,94),'#FF4C41' if i else '#65F7B3','ink',4)
        a.layer('closed_control' if i else 'control',p.finish())
    parts=a.parts('conduit','body','control');standard(a,parts)
    closed=a.parts('conduit','body','closed_control')
    a.clip('off',closed)
    for name in ('lo','med','hi','closed','open','opening','closing','on_pre','on_pst','off_pre','off_pst','on_flow'):
        a.clip(name,closed if name in ('closed','closing','off_pre','off_pst') else parts)
    return a

def adapter(medium):
    a=Asset(medium,'adapter');gas=medium=='gas';p=Paint(*a.size)
    enamel(p,(67,94,452,167),'blue',13)
    p.plate([(107,62),(195,60),(314,103),(334,108),(334,151),(205,195),(107,196)],'ochre')
    enamel(p,(167,54,213,201),'blue',14)
    coupling(p,328,128,False,'copper')
    enamel(p,(232,65,276,139),'blue',13)
    dial(p,255,62,51)
    a.layer('body',p.finish())
    for side,x,h in [('high',128,75),('low',384,49)]:
        p=Paint(*a.size)
        enamel(p,(x-38,128-h,x+38,128+h),'copper' if side=='high' else 'blue',11 if gas else 35)
        for y in (128-h+15,128+h-15):p.bolt(x,y,7)
        enamel(p,(x-35,105,x+35,151),'ivory',11,4)
        p.text((x,128),'HP' if side=='high' else 'LP',27,'dark','mm')
        a.layer('port_'+side,p.finish())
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
    for label,dx,dy in [('rest',-24,-11),('run',3,-29),('stop',26,-12)]:
        p=Paint(*a.size)
        p.line([(255,62),(255+dx,62+dy)],'high' if label=='stop' else 'ink',6)
        p.ellipse((249,56,261,68),'high','ink',3)
        a.layer(label,p.finish())
    base=a.parts('body','port_high','port_low')
    for i,name in enumerate(('arrow_neutral','arrow_ltr','arrow_rtl')):
        for label,suffix in [('rest',''),('run','_flow'),('stop','_blocked')]:
            a.clip(name+suffix,base+a.parts(label)+[('arrow','arrow_'+str(i),dict(a.layout['arrow']))])
    neutral=base+a.parts('rest')+[('arrow','arrow_0',dict(a.layout['arrow']))]
    standard(a,neutral);return a

def vent(medium):
    a=Asset(medium,'vent');gas=medium=='gas';p=Paint(*a.size)
    enamel(p,(40,26,216,233),'brass',34 if gas else 82)
    enamel(p,(18,55,238,213),'blue',30 if gas else 77)
    enamel(p,(48,68,208,200),'glass',18 if gas else 61)
    for x in (34,222):p.bolt(x,133,10)
    enamel(p,(91,11,165,71),'ivory',17);glyph(p,128,40,gas,14)
    if not gas:
        enamel(p,(80,177,176,238),'brass',18)
        p.rect((96,213,160,228),'dark',None,radius=7)
    a.layer('body',p.finish())
    for opened in (True,False):
        p=Paint(*a.size)
        for y in (86,122,158):
            enamel(p,(59,y,197,y+(20 if opened else 37)),'ivory' if gas else 'blue',9,4)
        a.layer('slats' if opened else 'sealed',p.finish())
    p=Paint(*a.size);p.rect((127,127,129,129),'dark',None)
    a.layer('meter_target',p.finish())
    parts=a.parts('body','slats','meter_target');standard(a,parts)
    closed=a.parts('body','sealed','meter_target')
    for name in ('lo','med','hi','closed','open','opening','closing','working_pre','working_loop','working_pst','off'):
        a.clip(name,closed if name in ('closed','closing','off') else parts)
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

def thermostat(medium):
    a=Asset(medium,'thermostat');gas=medium=='gas';p=Paint(*a.size)
    enamel(p,(61,73,451,181),'blue',15 if gas else 48)
    for x in (78,434):coupling(p,x,128,gas)
    enamel(p,(153,34,359,213),'ivory',42)
    enamel(p,(168,51,344,193),'blue',32)
    for x in (190,224,258,292,326):p.line([(x,64),(x,180)],'shadow',8)
    enamel(p,(200,13,311,60),'brass',17)
    for x in (222,244,266,288):p.line([(x,26),(x,46)],'ink',6)
    a.layer('body',p.finish())
    for side,x in (('input',128),('output',384)):
        p=Paint(*a.size)
        if gas:
            p.plate([(x-37,80),(x+30,76),(x+39,93),(x+34,177),(x-34,180)],'steel')
            p.rect((x-23,93,x+23,164),'graphite','ink',4)
            p.bolt(x-26,90,5);p.bolt(x+26,166,5)
        else:
            p.ellipse((x-33,83,x+34,177),'ochre','ink',6)
            p.ellipse((x-18,94,x+20,166),'shadow','ink',4)
            p.line([(x-24,103),(x-25,148)],'sand',4)
        p.rect((x-29,111,x+29,145),'sand','ink',3)
        p.text((x,128),'IN' if side=='input' else 'OUT',21 if side=='input' else 18,'dark','mm')
        a.layer('port_'+side,p.finish())
    p=Paint(*a.size)
    # Permanent local left-to-right arrows survive every state and rotation.
    for x in (128,384):
        p.poly([(x-23,193),(x+5,193),(x+5,185),(x+26,201),(x+5,216),(x+5,208),(x-23,208)],'sand','ink',3)
    a.layer('direction',p.finish())
    status_colors=('shadow','high','low','sand','ochre_shadow')
    status_names=('off','heating','cooling','passthrough','blocked')
    for index,(color,status) in enumerate(zip(status_colors,status_names)):
        p=Paint(*a.size);p.rect((239,183,265,216),'dark','ink',3,radius=3)
        coil=[(180,91),(189,80),(311,80),(323,90),(323,105),(311,113),(200,113),(188,122),(188,139),(199,150),(320,150)]
        hose(p,coil,16)
        p.precise_line(coil,('#E78949','#FF4834','#43ECFF','#F7C570','#80687B')[index],12)
        if status=='heating':
            p.poly([(246,207),(246,195),(241,195),(252,187),(262,195),(257,195),(257,207)],color,None)
        elif status=='cooling':
            p.poly([(246,189),(257,189),(257,201),(262,201),(252,211),(241,201),(246,201)],color,None)
        elif status=='passthrough':
            p.poly([(243,196),(253,196),(253,191),(261,201),(253,209),(253,204),(243,204)],color,None)
        elif status=='blocked':
            p.line([(245,192),(259,207)],'high',5);p.line([(259,192),(245,207)],'high',5)
        else:p.rect((246,195,258,204),color,None)
        im=p.finish();bounds=im.getchannel('A').getbbox();a.sprites['state_'+str(index)]=im.crop(bounds)
        a.layout['state']={'x':((bounds[0]+bounds[2])/2-256)*SCALE,'y':(256-(bounds[1]+bounds[3])/2)*SCALE,'scale_x':SCALE,'scale_y':SCALE}
    base=a.parts('body','port_input','port_output','direction')
    for clip,index in (('place',0),('off',0),('on',0),('idle',0),('heating',1),('cooling',2),('passthrough',3),('blocked',4)):
        a.clip(clip,base+[('state','state_'+str(index),dict(a.layout['state']))])
    a.icon(a.clips['place'][0][0]);return a

def style_prototype(assets):
    out=Image.new('RGB',(1536,1050),'#282C35');d=ImageDraw.Draw(out)
    d.text((30,16),'手绘压力工坊 · 风格样张',font=font(32,zh=True),fill=PALETTE['sand'])
    d.text((30,62),'离线美术预览，非游戏截图 · 每格256像素原图及32像素缩略',font=font(21,False,zh=True),fill=PALETTE['low'])
    selection=[('liquid','pump',30,120),('liquid','valve',340,120),('liquid','thermostat',925,120),('gas','valve',340,580),('gas','thermostat',925,580)]
    for medium,kind,x,y in selection:
        a=next(a for a in assets if a.medium==medium and a.kind==kind);im=a.render(a.clips['on'][0][0]);out.paste(im,(x,y),im)
        small=im.resize((SIZES[kind][0]*32,SIZES[kind][1]*32),Image.Resampling.LANCZOS);out.paste(small,(x+20,y+im.height+24),small)
        title=('液体' if medium=='liquid' else '气体')+{'pump':'两格泵','valve':'调节阀','thermostat':'恒温器'}[kind]
        d.text((x,y+im.height+108),title,font=font(21,zh=True),fill=PALETTE['sand'])
    folder=ROOT/'art/prototypes';folder.mkdir(parents=True,exist_ok=True);out.save(folder/'handpainted-style.png')

def contact_sheet(assets):
    out=Image.new('RGB',(2080,2200),'#282C35');d=ImageDraw.Draw(out)
    d.text((40,18),'高压输运 · 手绘压力工坊',font=font(40,zh=True),fill=PALETTE['sand'])
    d.text((40,74),'离线美术预览 · 非游戏截图 · 液体与气体各8个建筑',font=font(22,False,zh=True),fill=PALETTE['low'])
    labels={'pump':'两格可调泵','pipe':'高压管道','bridge':'高压管桥','vent':'高压排口','valve':'调节阀','shutoff':'自动化开关阀','adapter':'高低压转接头','thermostat':'恒温器'}
    for row,medium in enumerate(('liquid','gas')):
        y=145+row*1000
        d.text((40,y-32),'液体输运 · 细圆管与环形接箍' if medium=='liquid' else '气体输运 · 宽风道与折板接缝',font=font(23,zh=True),fill=PALETTE['high'])
        layout=[('pump',55,15),('pipe',370,35),('bridge',750,35),('vent',1670,35),('valve',365,330),('shutoff',955,330),('adapter',1515,330),('thermostat',365,650)]
        for kind,x,dy in layout:
            a=next(a for a in assets if a.medium==medium and a.kind==kind);im=a.render(a.clips['on'][0][0]);out.paste(im,(x,y+dy),im)
            d.text((x,y+dy+im.height+7),labels[kind]+f'  {SIZES[kind][0]}×{SIZES[kind][1]}',font=font(20,zh=True),fill=PALETTE['sand'])
        tx=960;ty=y+698
        for line in ('恒温器：左端IN入口 → 右端OUT出口','四向旋转时，永久端口与箭头整体旋转','蛇管与散热鳍表示冷热机构，无环境热效应','HP / LP仅用于高低压转接头；未知方向为中性标记'):
            d.text((tx,ty),line,font=font(22,False,zh=True),fill=PALETTE['low']);ty+=40
        # Whole catalogue read at a literal32pixels per cell.
        xx=tx
        for kind in SIZES:
            a=next(a for a in assets if a.medium==medium and a.kind==kind);im=a.render(a.clips['on'][0][0]);im=im.resize((SIZES[kind][0]*32,SIZES[kind][1]*32),Image.Resampling.LANCZOS);out.paste(im,(xx,y+930-im.height),im);xx+=im.width+22
    d.text((40,2150),'连接形态另图展示；三通、四通均为同一管道建筑的自动状态。',font=font(21,False,zh=True),fill=PALETTE['low'])
    out.save(ROOT/'docs/art-preview.png')
    detail=Image.new('RGB',(1440,800),'#282C35');d=ImageDraw.Draw(detail)
    d.text((35,22),'管道连接状态 · 同一个建筑自动显示不同接法',font=font(31,zh=True),fill=PALETTE['sand'])
    d.text((35,72),'下列不是新增建筑。管格连接哪些邻格，就显示对应形态；小图为32像素尺寸。',font=font(20,False,zh=True),fill=PALETTE['low'])
    for row,medium in enumerate(('liquid','gas')):
        a=next(a for a in assets if a.medium==medium and a.kind=='pipe');y=135+row*300
        d.text((35,y+62),'液体管' if medium=='liquid' else '气体管',font=font(25,zh=True),fill=PALETTE['high'])
        for col,(mask,label) in enumerate(((0,'独立管格'),(3,'直管'),(9,'转角'),(11,'三向连接'),(15,'四向连接'))):
            x=220+col*240;full=a.render(a.clips[f'mask_{mask}'][0][0]);im=full.resize((180,180),Image.Resampling.LANCZOS);detail.paste(im,(x,y),im)
            small=full.resize((32,32),Image.Resampling.LANCZOS);detail.paste(small,(x+73,y+190),small)
            d.text((x+38,y+233),label,font=font(21,zh=True),fill=PALETTE['sand'])
    d.text((35,760),'离线资源预览；最终材质、缩放与拼接仍需游戏内检查。',font=font(19,False,zh=True),fill=PALETTE['low'])
    detail.save(ROOT/'docs/pipe-connections-preview.png')
    style_prototype(assets)

def main():
    parser=argparse.ArgumentParser();parser.add_argument('--kanimal',default='D:/缺氧mod开发/ForbiddenTechnologyPack/tools/kanimal-cli.exe');args=parser.parse_args()
    (ROOT/'art').mkdir(exist_ok=True)
    (ROOT/'art/palette.json').write_text(json.dumps({'authorship':'Original BaiyePressureFlow mechanical illustrations; reproducible geometry in tools/build-assets.py','pixels_per_cell':256,'scml_units_per_cell':100,'colors':PALETTE},indent=2)+'\n',encoding='utf-8')
    assets=[]
    for medium in ('liquid','gas'):
        assets += [pump(medium),pipe(medium),bridge(medium),controls(medium,'valve'),controls(medium,'shutoff'),adapter(medium),vent(medium),thermostat(medium)]
    for asset in assets:asset.compile(args.kanimal)
    contact_sheet(assets)
    print('Built 16 original layered assets, shared atlases and native-scale standalone preview.')

if __name__=='__main__':main()
