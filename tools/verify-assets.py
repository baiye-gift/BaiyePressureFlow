"""Decode and validate original source + native KAnim; does not run Unity."""
from pathlib import Path
from PIL import Image, ImageChops, ImageDraw, ImageFont
import hashlib, json, math, re, struct, xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[1]
SIZES = {'pump':(1,2), 'pipe':(1,1), 'bridge':(3,1), 'valve':(2,1),
         'shutoff':(2,1), 'adapter':(2,1), 'vent':(1,1), 'thermostat':(2,1)}
BASE = {'ui','place','off','on','idle'}
CHECKS = 0

def check(condition, message):
    global CHECKS
    if not condition:
        raise AssertionError(message)
    CHECKS += 1

class Reader:
    def __init__(self,path):
        self.data=path.read_bytes(); self.offset=4
    def read(self,fmt):
        values=struct.unpack_from('<'+fmt,self.data,self.offset)
        self.offset += struct.calcsize('<'+fmt)
        return values
    def string(self):
        n=self.read('I')[0]
        result=self.data[self.offset:self.offset+n].decode('utf-8')
        self.offset+=n
        return result

def read_anim(path):
    r=Reader(path)
    check(r.data[:4]==b'ANIM','ANIM magic: '+str(path))
    version,_,_,count=r.read('4I')
    check(version==5,'ANIM v5')
    clips={}
    for _ in range(count):
        name=r.string(); _,rate,n=r.read('IfI'); frames=[]
        for _ in range(n):
            bounds=r.read('4f'); ne=r.read('I')[0]
            frames.append([(*r.read('4I'),r.read('11f')) for _ in range(ne)])
            check(all(math.isfinite(v) for v in bounds),'nonfinite clip bounds')
        check(name not in clips,'duplicate clip: '+name)
        clips[name]=(rate,frames)
    maximum=r.read('I')[0]; hashes={}
    for _ in range(r.read('I')[0]):
        h=r.read('I')[0]; hashes[h]=r.string()
    check(r.offset==len(r.data),'unconsumed ANIM bytes')
    check(maximum==max(len(f) for _,frames in clips.values() for f in frames),'native visible element max')
    return clips,hashes

def read_build(path,source_count):
    r=Reader(path)
    check(r.data[:4]==b'BILD','BILD magic')
    version,ns,_=r.read('3I'); r.string()
    check(version==10,'BILD v10')
    symbols={}; count=0
    for _ in range(ns):
        header=r.read('5I'); frames=[]
        for _ in range(header[4]):
            values=r.read('3I8f'); frames.append(values); count+=1
            check(values[1]>0 and values[2]==0,'sprite duration/atlas index')
            check(all(0<=v<=1 for v in values[-4:]),'UV outside shared atlas')
            check(values[-4]<values[-2] and values[-3]<values[-1],'empty UV')
        check(header[0] not in symbols,'duplicate build symbol')
        symbols[header[0]]=frames
    for _ in range(r.read('I')[0]): r.read('I'); r.string()
    check(r.offset==len(r.data),'unconsumed BILD bytes')
    check(count==source_count,'source/build frame count mismatch')
    return symbols

def geometry(part,build):
    symbol,index,_,_,f=part
    check(symbol in build,'missing native symbol')
    matches=[b for b in build[symbol] if b[0]<=index<b[0]+b[1]]
    check(len(matches)==1,'missing/overlapping native symbol frame')
    b=matches[0]; cx,cy,w,h=b[3:7]
    corners=[(.005*(f[4]*x+f[6]*y+f[8]),-.005*(f[5]*x+f[7]*y+f[9]))
             for x in (cx-w/2,cx+w/2) for y in (cy-h/2,cy+h/2)]
    check(all(math.isfinite(v) for p in corners for v in p),'nonfinite native geometry')
    return b,(min(x for x,y in corners),min(y for x,y in corners),
              max(x for x,y in corners),max(y for x,y in corners))

def decode_frame(frame,build,atlas,size):
    """Rasterize actual BILD UVs + ANIM affine matrices for inspection.

    Native element storage is front-to-back. Painter compositing reverses that
    order. This offline decoder is not Unity's shader or a game screenshot.
    """
    result=Image.new('RGBA',size)
    for part in reversed(frame):
        b,_=geometry(part,build); f=part[4]; cx,cy,w,h=b[3:7]
        uv=tuple(round(v*n) for v,n in zip(b[-4:],(atlas.width,atlas.height,atlas.width,atlas.height)))
        im=atlas.crop(uv);pw,ph=im.size
        im.putalpha(im.getchannel("A").point(lambda v:round(v*f[0]*f[3])))
        aa=1.28*f[4]*w/pw;bb=1.28*f[6]*h/ph
        cc=1.28*(f[4]*(cx-w/2)+f[6]*(cy-h/2)+f[8])+size[0]/2
        dd=1.28*f[5]*w/pw;ee=1.28*f[7]*h/ph
        ff=1.28*(f[5]*(cx-w/2)+f[7]*(cy-h/2)+f[9])+size[1]
        det=aa*ee-bb*dd
        check(abs(det)>1e-12,'singular native matrix')
        inverse=(ee/det,-bb/det,(bb*ff-ee*cc)/det,
                 -dd/det,aa/det,(dd*cc-aa*ff)/det)
        result.alpha_composite(im.transform(size,Image.Transform.AFFINE,inverse,Image.Resampling.BICUBIC))
    return result

def native_name(mask):
    return ''.join(c for bit,c in ((1,'L'),(2,'R'),(8,'U'),(4,'D')) if mask&bit) or 'None'

def verify(name,kind):
    source=ROOT/'art/source'/name; dest=ROOT/'anim/assets'/name
    check((source/(name+'.scml')).is_file(),'missing original source: '+name)
    tree=ET.parse(source/(name+'.scml')).getroot()
    files={f.attrib['id']:f.attrib for f in tree.findall('folder/file')}
    clips={a.attrib['name']:a for a in tree.findall('entity/animation')}
    check(BASE<=clips.keys(),'missing base animation: '+name)
    native,hashes=read_anim(dest/(name+'_anim.bytes'))
    atlas=Image.open(dest/(name+'.png'))
    check(atlas.mode=='RGBA' and max(atlas.size)<=1024 and atlas.height<=512,'atlas alpha/size budget: '+name)
    check(atlas.getchannel('A').getextrema()==(0,255),'atlas missing transparent/opaque pixels')
    build=read_build(dest/(name+'_build.bytes'),len(files))
    check(clips.keys()==native.keys(),'source/native clip mismatch')
    for file in files.values():
        im=Image.open(source/file['name'])
        check(im.mode=='RGBA' and im.size==(int(file['width']),int(file['height'])),'source sprite size/alpha')
        check(im.getchannel('A').getbbox() is not None or file['name']=='leak_ceiling_3.png',
              'empty sprite outside native emission end frame')
        symbol=re.sub(r'_\d+$','',Path(file['name']).stem)
        index=int(re.search(r'_(\d+)$',Path(file['name']).stem)[1])
        hashvalue=next(key for key,value in hashes.items() if value==symbol)
        b=next(b for b in build[hashvalue] if b[0]<=index<b[0]+b[1])
        uv=tuple(round(v*n) for v,n in zip(b[-4:],(atlas.width,atlas.height,atlas.width,atlas.height)))
        crop=atlas.crop(uv)
        check(crop.size==im.size,'compiled atlas changed original sprite size: '+file['name'])
        # The compiler can round premultiplied RGB at translucent edge pixels.
        # Compare visible premultiplied error, preserving alpha exactly; opaque
        # source colors still allow at most one 8-bit level of difference.
        difference=ImageChops.difference(crop,im)
        alpha=im.getchannel('A')
        check(all(ImageChops.multiply(difference.getchannel(channel),alpha).getextrema()[1]<=1 for channel in 'RGB') and difference.getchannel('A').getextrema()==(0,0),
              'compiled atlas changed visible source pixels/alpha: '+file['name'])
    check(Image.open(source/'ui_0.png').size==(128,128),'UI icon dimensions')
    w,h=SIZES[kind]
    for clip,(_,frames) in native.items():
        if (clip=='place' or clip.endswith('_place')):
            check(len(frames)==1 and len(frames[0])==1 and hashes[frames[0][0][0]].startswith('plan'), 'missing separate plan: '+name+'/'+clip)
            plan=decode_frame(frames[0],build,atlas,(256*w,256*h))
            alpha=plan.getchannel('A')
            uv=geometry(frames[0][0],build)[0][-4:]
            raw=atlas.crop(tuple(round(t*n) for t,n in zip(uv,atlas.size*2))).getchannel('A')
            check(180<=raw.getextrema()[1]<=220 and sum(alpha.histogram()[30:90])>500, 'white outline and translucent fill '+name+'/'+clip)
            check(all(ImageChops.multiply(ImageChops.invert(plan.getchannel(c)),alpha).getextrema()[1]<8 for c in 'RGB'),'colored plan: '+name+'/'+clip)
        check(bool(frames),'empty native clip '+clip)
        for frame in frames:
            check(bool(frame),'empty native frame '+clip)
            for part in frame:
                b,bounds=geometry(part,build)
                if clip!='ui':
                    x0,y0,x1,y1=bounds
                    check(-w/2-.005<=x0<=x1<=w/2+.005 and -.005<=y0<=y1<=h+.005,
                          f'outside logical footprint {name}/{clip}: {bounds}')
                # Check UV crop really contains its symbol in the final atlas.
                uv=tuple(round(v*n) for v,n in zip(b[-4:],(atlas.width,atlas.height,atlas.width,atlas.height)))
                check(atlas.crop(uv).getchannel('A').getbbox() is not None or
                      (hashes.get(part[0])=='leak_ceiling' and part[1]==3),
                      'empty compiled UV crop outside native emission end frame')
    if name in ('baiye_pressure_liquid_pump','baiye_pressure_liquid_pipe'):
        frame=decode_frame(native['place'][1][0],build,atlas,(256,SIZES[kind][1]*256))
        check(25<frame.getpixel((128,128))[3]<255,'missing translucent placement ghost')
        if kind=='pipe':
            for state in ('None','None_place','place'):
                alpha=decode_frame(native[state][1][0],build,atlas,(256,256)).getchannel('A')
                left,top,right,bottom=alpha.point(lambda a:255 if a>=25 else 0).getbbox()
                check(68<=right-left<=82 and 68<=bottom-top<=82,'isolated liquid fitting must match pipe width: '+state)
                check(abs(left+right-256)<=3 and abs(top+bottom-256)<=3,'isolated fitting misaligned')
            check(native['None_place'][1]==native['place'][1],'isolated blueprint mismatch')
    if kind=='pump':
        check({'working_pre','working_loop','working_pst'}<=clips.keys(),'native pump states')
        for tag in ('mechanism','bellows' if 'gas' in name else 'ripple'):
            check(len({str(next(v for v in frame if hashes[v[0]]==tag)) for frame in native['working_loop'][1]})>3,'static pump part '+tag)
        check(len(native['working_loop'][1])==8,'pump mechanical loop frames')
        for idle_clip in ('off','on','idle'):
            check(len(native[idle_clip][1])==1,'powered idle must not run the pump mechanism')
        check(len({str(f) for f in native['working_loop'][1]})>3,'pump working part does not move')
    if kind in ('pump','shutoff','vent','thermostat'):
        signal=decode_frame(native['off'][1][0],build,atlas,(256*SIZES[kind][0],256*SIZES[kind][1])).getchannel('A')
        sx,sy=128,signal.height-128
        check(signal.getpixel((sx,sy))>=200,'automation center outside hardware: '+name)
        check(sum(signal.getpixel((x,y))>=200 for x in range(sx-12,sx+13) for y in range(sy-12,sy+13))>=600,
              'automation center lacks surrounding housing: '+name)
    if kind=='bridge':
        check({'working_pre','working_loop','working_pst'}<=clips.keys(),'bridge native working compatibility clips')
    if kind in ('valve','shutoff','vent'):
        check({'lo','med','hi','closed','open','opening','closing'}<=clips.keys(),'native control clips')
    if kind=='shutoff':
        check('on_flow' in native,'native powered shutoff working clip missing')
    if kind in ('valve','shutoff'):
        casing=[part for part in native['off'][1][0] if hashes.get(part[0])=='body']
        face=decode_frame(casing,build,atlas,(512,256)).getchannel('A')
        check(all(face.getpixel((x,y))>=200 for x in range(100,157,8) for y in range(96,161,8)),
              'automation cell center must sit inside the solid valve casing: '+name)
        opened=decode_frame(native['on'][1][0],build,atlas,(512,256))
        closed=decode_frame(native['off'][1][0],build,atlas,(512,256))
        check(ImageChops.difference(opened.convert('RGB'),closed.convert('RGB')).getbbox() is not None,'valve open and closed poses are identical: '+name)
        pipes=[part for part in native['off'][1][0] if hashes.get(part[0])=='conduit']
        check(bool(pipes),'valve conduit must remain separate from the signal casing')
        hardware=decode_frame(pipes,build,atlas,(512,256)).getchannel('A')
        for x in (128,384):
            occupied=[y for y in range(256) if hardware.getpixel((x,y))>=128]
            check(bool(occupied),'control native port has no visible coupling')
            check(abs((occupied[0]+occupied[-1]+1)/2-128)<=2,
                  f'control coupling must center on native port: {name} x={x} y={(occupied[0]+occupied[-1]+1)/2}')
    if kind=='vent':
        check('leak' in native and len(native['leak'][1])==4,'native vent emission pulse missing')
        check({'meter_target','leak_ceiling'}<=set(hashes.values()),'native vent meter symbols missing')
        for frame in native['leak'][1]:
            check(all(hashes.get(p[0])=='leak_ceiling' for p in frame),'vent emission clip contains hardware')
        check(Image.open(source/'leak_ceiling_3.png').getchannel('A').getbbox() is None,'vent emission pulse does not finish transparent')
        for clip in ('off','closed','place','ui'):
            check(all(hashes.get(p[0])!='leak_ceiling' for frame in native[clip][1] for p in frame),'vent falsely emits while idle')
    if kind=='pipe':
        for mask in range(16):
            planned=native[native_name(mask)+'_place'][1][0]
            finished=native[native_name(mask)][1][0]
            ghost=decode_frame(planned,build,atlas,(256,256)).getchannel('A')
            for bit,xy in ((1,(2,128)),(2,(253,128)),(4,(128,253)),(8,(128,2))):
                check((ghost.getpixel(xy)>20)==bool(mask&bit),'wrong blueprint connection '+name+'/'+native_name(mask))
            check(f'mask_{mask}' in clips,'missing pipe mask')
            check(native_name(mask) in clips and native_name(mask)+'_place' in clips,'native graph clip')
            parts=native[f'mask_{mask}'][1][0]
            names={hashes.get(p[0]) for p in parts}
            for bit,side in ((1,'west'),(2,'east'),(4,'south'),(8,'north')):
                check(('arm_'+side in names)==bool(mask&bit),'wrong pipe connector '+side)
                if mask&bit:
                    part=next(p for p in parts if hashes.get(p[0])=='arm_'+side)
                    _,b=geometry(part,build)
                    edge={'west':b[0],'east':b[2],'south':b[1],'north':b[3]}[side]
                    check(abs(edge-{'west':-.5,'east':.5,'south':0,'north':1}[side])<.0001,'pipe arm seam')
            check(parts==native[native_name(mask)][1][0],'native clip mapping mismatch')
        check(sum(not file['name'].startswith('plan') for file in files.values())<=12,'pipe must share arms and canonical junction cores in one atlas')
    if kind=='adapter':
        check({'arrow_ltr','arrow_rtl','arrow_neutral'}<=clips.keys(),'adapter arrow clips')
        for clip in ('arrow_ltr','arrow_rtl','arrow_neutral'):
            names={hashes.get(p[0]) for p in native[clip][1][0]}
            check({'port_high','port_low'}<=names,'fixed HP/LP marks missing')
            check('arrow' in names,'arrow symbol missing')
        check(native['arrow_ltr'][1]!=native['arrow_rtl'][1],'direction arrows identical')
        for direction in ('arrow_ltr','arrow_rtl'):
            poses=[native[direction+suffix][1][0] for suffix in ('','_flow','_blocked')]
            check(len(set(map(str,poses)))==3,'needle poses collapsed')
            for tag in ('arrow','port_high','port_low'):
                check(len({str(next(v for v in pose if hashes[v[0]]==tag)) for pose in poses})==1,'gauge moved a fixed mark')
        # Check actual native port sprite bounds contain their own cell center.
        frame=native['arrow_neutral'][1][0]
        for symbol,x in (('port_high',-.5),('port_low',.5)):
            _,b=geometry(next(p for p in frame if hashes.get(p[0])==symbol),build)
            check(b[0]<=x<=b[2] and b[1]<=.5<=b[3],'fixed port does not cover its cell')
        # Rotate decoded port pixels as native building rotation does, about
        # footprint center, and verify footprint dimensions and visible ports.
        preview=decode_frame(frame,build,atlas,(512,256))
        for angle in (0,90,180,270):
            rotated=preview.rotate(angle,expand=True)
            check(rotated.size==((512,256) if angle%180==0 else (256,512)),'rotated adapter footprint')
            check(rotated.getchannel('A').getbbox() is not None,'empty rotated adapter')
    if kind=='thermostat':
        required=BASE|{'heating','cooling','passthrough','blocked'}
        check(set(native)==required,'thermostat static clip contract')
        fixed={'port_input','port_output','direction'}
        reference={hashes.get(p[0]):p for p in native['off'][1][0] if hashes.get(p[0]) in fixed}
        check(set(reference)==fixed,'thermostat permanent directional symbols')
        for clip,(_,frames) in native.items():
            check(len(frames)==1,'thermostat must never have ambient animation')
            if clip not in ('ui','place'):
                current={hashes.get(p[0]):p for p in frames[0] if hashes.get(p[0]) in fixed}
                check({k:(v[:4],v[4][4:]) for k,v in current.items()}=={k:(v[:4],v[4][4:]) for k,v in reference.items()},'thermostat flow marks changed with state')
        for symbol,x in (('port_input',-.5),('port_output',.5)):
            _,b=geometry(reference[symbol],build)
            check(b[0]<=x<=b[2] and b[1]<=.5<=b[3],'thermostat mark must cover actual port cell')
        states=[native[c][1][0] for c in ('off','heating','cooling','passthrough','blocked')]
        check(len({str(f) for f in states})==5,'thermostat status frames must differ')
        preview=decode_frame(native['place'][1][0],build,atlas,(512,256))
        for angle in (0,90,180,270):
            rotated=preview.rotate(angle,expand=True)
            check(rotated.size==((512,256) if angle%180==0 else (256,512)),'thermostat rotated footprint')
            check(rotated.getchannel('A').getbbox() is not None,'empty rotated thermostat')
        states_out=Image.new('RGB',(1280,750),'#282C35');d=ImageDraw.Draw(states_out)
        label_font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',22)
        d.text((20,15),'恒温器状态与四向旋转 · 实际编译资源离线解码，非游戏截图',font=label_font,fill='#F1D8A0')
        for i,(clip,label) in enumerate((('off','停止'),('heating','加热'),('cooling','冷却'),('passthrough','直通'),('blocked','阻塞'))):
            image=decode_frame(native[clip][1][0],build,atlas,(512,256)).resize((256,128),Image.Resampling.LANCZOS)
            states_out.paste(image,(i*256,70),image);d.text((i*256+80,205),label,font=label_font,fill='#F1D8A0')
        for i,angle in enumerate((0,90,180,270)):
            image=preview.rotate(angle,expand=True);image.thumbnail((290,290),Image.Resampling.LANCZOS)
            states_out.paste(image,(i*320+(320-image.width)//2,320),image)
            d.text((i*320+90,640),str(angle)+'°',font=label_font,fill='#F1D8A0')
        (ROOT/'art/native-decoded').mkdir(exist_ok=True)
        states_out.save(ROOT/'art/native-decoded'/(name+'-states.png'))
    # Keep a decoded native frame next to its editable sources for review.
    decoded=ROOT/'art/native-decoded';decoded.mkdir(exist_ok=True)
    decode_frame(native['place'][1][0],build,atlas,(w*256,h*256)).save(decoded/(name+'.png'))
    return {'asset':name,'footprint':[w,h],'atlas':list(atlas.size),
            'sprites':len(files),'clips':list(clips),'sha256':hashlib.sha256((dest/(name+'_anim.bytes')).read_bytes()).hexdigest()}

def verify_medium_shapes():
    decoded={}
    for medium in ('liquid','gas'):
        name=f'baiye_pressure_{medium}_pipe';dest=ROOT/'anim/assets'/name
        clips,_=read_anim(dest/(name+'_anim.bytes'))
        tree=ET.parse(ROOT/'art/source'/name/(name+'.scml')).getroot()
        build=read_build(dest/(name+'_build.bytes'),len(tree.findall('folder/file')))
        atlas=Image.open(dest/(name+'.png'))
        for clip in ('LR','UD'):
            full=decode_frame(clips[clip][1][0],build,atlas,(256,256)).getchannel('A')
            if clip=='UD':full=full.transpose(Image.Transpose.ROTATE_90)
            centers=[]
            # Avoid the deliberately asymmetric mechanical coupling bands.
            for x in (2,10,60,72,90,128,150,170,192,245,253):
                occupied=[y for y in range(256) if full.getpixel((x,y))>=128]
                check(bool(occupied),'straight pipe axis missing')
                centers.append((occupied[0]+occupied[-1]+1)/2)
            check(max(centers)-min(centers)<=1 and all(abs(y-128)<=1 for y in centers),
                  f'compiled straight pipe axis bows or rotates off center: {medium}/{clip}: {centers}')
        decoded[medium]={clip:decode_frame(clips[clip][1][0],build,atlas,(256,256)).resize((32,32),Image.Resampling.LANCZOS) for clip in ('LR','UD','LU','LRU')}
        # Every rotated native center must meet its arms as one connected shape.
        for mask in range(16):
            im=decode_frame(clips[native_name(mask)][1][0],build,atlas,(256,256)).resize((64,64),Image.Resampling.LANCZOS)
            occupied={(i%64,i//64) for i,a in enumerate(im.getchannel('A').get_flattened_data()) if a>=96}
            visited=set();queue=[next(iter(occupied))]
            while queue:
                point=queue.pop()
                if point in visited:continue
                visited.add(point);x,y=point
                queue.extend(q for q in ((x-1,y),(x+1,y),(x,y-1),(x,y+1)) if q in occupied and q not in visited)
            check(visited==occupied,'native rotated junction disconnected from arm: '+medium+'/'+native_name(mask))
    for clip in decoded['liquid']:
        a=[v>=96 for v in decoded['liquid'][clip].getchannel('A').get_flattened_data()]
        b=[v>=96 for v in decoded['gas'][clip].getchannel('A').get_flattened_data()]
        intersection=sum(x and y for x,y in zip(a,b));union=sum(x or y for x,y in zip(a,b))
        check(intersection/union<.8,'gas/liquid must differ in silhouette at32px, not only in glyph/color: '+clip)


def catalogue():
    canvas=Image.new('RGB',(1380,782),'#292738')
    d=ImageDraw.Draw(canvas)
    def write(x,y,text,size,col='#FFE7BE',anchor='lm'):
        d.text((x,y),text,font=ImageFont.truetype('C:/Windows/Fonts/msyhbd.ttc',size),fill=col,anchor=anchor)
    write(42,53,'白楪   /   紧凑高压输运',34)
    write(1335,55,'0.3.2      ·      编译资源预览',21,'#DBCFBE','rm')
    for row,medium in enumerate(('liquid','gas')):
        top=101+row*332
        accent=('#67E4DC','#FFB356')[row]
        d.line((42,top,1336,top),fill='#514958',width=2)
        write(44,top+36,('液体输运','气体输运')[row],21,accent)
        for kind,x,y,width,title,clip in [
            ('pump',132,top+175,119,'两格泵','working_loop'),
            ('pipe',309,top+115,128,'高压管','LU'),
            ('bridge',309,top+239,212,'管桥','on'),
            ('valve',542,top+105,205,'调节阀','open'),
            ('shutoff',542,top+246,205,'开关阀','open'),
            ('adapter',780,top+171,252,'转接头','arrow_ltr_flow'),
            ('vent',996,top+171,128,'排口','open'),
            ('thermostat',1221,top+171,255,'恒温器','heating' if not row else 'cooling')]:
            name='baiye_pressure_'+medium+'_'+kind
            dest=ROOT/'anim/assets'/name
            native,_=read_anim(dest/(name+'_anim.bytes'))
            count=len(ET.parse(ROOT/'art/source'/name/(name+'.scml')).findall('folder/file'))
            b=read_build(dest/(name+'_build.bytes'),count)
            im=decode_frame(native[clip][1][0],b,Image.open(dest/(name+'.png')),tuple(256*n for n in SIZES[kind]))
            im=im.resize((width,round(im.height*width/im.width)),Image.Resampling.LANCZOS)
            canvas.paste(im,(x-width//2,y-im.height//2),im)
            write(x,y+im.height//2+11,title,16,'#CFCAD5','mm')
    canvas.save(ROOT/'docs/workshop-catalogue.png')

def main():
    check((ROOT/'art/palette.json').is_file(),'missing art/palette.json')
    report=[verify(f'baiye_pressure_{medium}_{kind}',kind) for medium in ('liquid','gas') for kind in SIZES]
    verify_medium_shapes()
    catalogue()
    # Assemble only decoded compiled frames on the same cell grid. This exposes
    # registration/rotation errors that a cropped standalone icon can conceal.
    alignment=Image.new('RGB',(1600,1000),'#282C35');ad=ImageDraw.Draw(alignment)
    af=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',22)
    ad.text((24,14),'管轴与真实端口格对齐 · 编译资源离线解码，非游戏截图',font=af,fill='#F1D8A0')
    for row,medium in enumerate(('liquid','gas')):
        y=88+row*450
        ad.text((24,y-25),'液体：细圆管' if medium=='liquid' else '气体：宽风道',font=af,fill='#D77562')
        pipe=Image.open(ROOT/'art/native-decoded'/f'baiye_pressure_{medium}_pipe.png')
        for col,kind in enumerate(('valve','shutoff','adapter')):
            scene=Image.new('RGBA',(1024,256));sd=ImageDraw.Draw(scene)
            for xx in range(0,1025,256):sd.line((xx,0,xx,255),fill='#69717D',width=1)
            sd.line((0,128,1023,128),fill='#92A5A0',width=1)
            for i in range(4):
                if kind!='adapter' or i<2:scene.alpha_composite(pipe,(i*256,0))
            if kind=='adapter':
                # LP is a schematic ordinary pipe, not another pressure pipe.
                sd=ImageDraw.Draw(scene)
                sd.line((512,128,1023,128),fill='#242634',width=28 if medium=='liquid' else 40)
                sd.line((512,128,1023,128),fill='#92A5A0',width=18 if medium=='liquid' else 30)
            hardware=Image.open(ROOT/'art/native-decoded'/f'baiye_pressure_{medium}_{kind}.png')
            scene.alpha_composite(hardware,(256,0))
            sd=ImageDraw.Draw(scene)
            for xx in (384,640):sd.ellipse((xx-5,123,xx+5,133),outline='#F1D8A0',width=2)
            x=24+col*520
            half=scene.resize((512,128),Image.Resampling.LANCZOS);alignment.paste(half,(x,y),half)
            caption=kind+(' / LP为普通管示意线' if kind=='adapter' else ' / 中心点为原生端口格中心')
            ad.text((x,y+138),caption,font=af,fill='#F1D8A0')
            for i,angle in enumerate((0,90,180,270)):
                rotated=scene.rotate(angle,expand=True);rotated.thumbnail((112,190),Image.Resampling.LANCZOS)
                alignment.paste(rotated,(x+i*128+(112-rotated.width)//2,y+200),rotated)
                ad.text((x+i*128+30,y+400),str(angle)+'°',font=af,fill='#92A5A0')
    alignment.save(ROOT/'art/native-decoded/port-alignment-preview.png')
    signal_sheet=Image.new('RGB',(1440,1030),'#282C35');sd=ImageDraw.Draw(signal_sheet)
    sf=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',24)
    sd.text((25,18),'自动化接口与阀门状态 · 实际编译资源离线解码，非游戏截图',font=sf,fill='#F1D8A0')
    for row,medium in enumerate(('liquid','gas')):
        for col,kind in enumerate(('pump','shutoff','vent','thermostat')):
            im=Image.open(ROOT/'art/native-decoded'/f'baiye_pressure_{medium}_{kind}.png').copy()
            d=ImageDraw.Draw(im);sx,sy=128,im.height-128;d.ellipse((sx-17,sy-17,sx+17,sy+17),fill='#92A5A0',outline='#F1D8A0',width=4)
            im.thumbnail((300,235),Image.Resampling.LANCZOS);x,y=col*355+25,row*310+70
            signal_sheet.paste(im,(x,y),im);sd.text((x,y+245),medium+' / '+kind,font=sf,fill='#F1D8A0')
    for i,(medium,kind) in enumerate((('liquid','valve'),('gas','valve'),('liquid','shutoff'),('gas','shutoff'))):
        name=f'baiye_pressure_{medium}_{kind}';dest=ROOT/'anim/assets'/name
        clips,_=read_anim(dest/(name+'_anim.bytes'));count=len(ET.parse(ROOT/'art/source'/name/(name+'.scml')).findall('folder/file'))
        build=read_build(dest/(name+'_build.bytes'),count);atlas=Image.open(dest/(name+'.png'))
        for j,clip in enumerate(('open','closed')):
            im=decode_frame(clips[clip][1][0],build,atlas,(512,256));im.thumbnail((165,83),Image.Resampling.LANCZOS)
            signal_sheet.paste(im,(i*355+20+j*170,740),im)
        sd.text((i*355+25,850),medium+' / '+kind,font=sf,fill='#F1D8A0')
        sd.text((i*355+25,888),'开启          关闭',font=sf,fill='#92A5A0')
    sd.text((25,969),'浅绿点：逻辑输入格中心；所有端口均由同一建筑旋转。',font=sf,fill='#92A5A0')
    signal_sheet.save(ROOT/'art/native-decoded/automation-ports-preview.png')
    sheet=Image.new('RGB',(1920,1680),'#282C35');d=ImageDraw.Draw(sheet)
    label_font=ImageFont.truetype('C:/Windows/Fonts/msyh.ttc',23)
    d.text((25,15),'十六种建筑 · 实际编译资源离线解码，非游戏截图',font=label_font,fill='#F1D8A0')
    for i,item in enumerate(report):
        x=(i%4)*480+30;y=(i//4)*395+75;im=Image.open(ROOT/'art/native-decoded'/(item['asset']+'.png'))
        half=im.resize((im.width//2,im.height//2),Image.Resampling.LANCZOS);sheet.paste(half,(x,y),half)
        small=im.resize((item['footprint'][0]*32,item['footprint'][1]*32),Image.Resampling.LANCZOS);sheet.paste(small,(x,y+280),small)
        d.text((x,y+350),item['asset'].removeprefix('baiye_pressure_'),font=label_font,fill='#F1D8A0')
    sheet.save(ROOT/'art/native-decoded/contact-sheet.png')
    (ROOT/'art/asset-manifest.json').write_text(json.dumps(report,indent=2)+'\n',encoding='utf-8')
    check(len(report)==16,'sixteen original assets')
    check(sum(item['atlas'][0]*item['atlas'][1] for item in report)<=4500000,'total atlas pixel budget')
    native_files=[p for p in (ROOT/'anim/assets').rglob('*') if p.is_file()]
    expected={ROOT/'anim/assets'/item['asset']/(item['asset']+suffix) for item in report for suffix in ('.png','_anim.bytes','_build.bytes')}
    check(set(native_files)==expected,'sixteen exact native triplets; no extra runtime files')
    print(f'PASS {CHECKS} asset assertions; 16 original KAnim packages; ANIM/BILD decode, UV/symbol/frame references, source alpha, footprint bounds, 16 pipe masks and seams, native aliases, pump mechanics, fixed adapter ports/arrows, thermostat static states and permanent ports. No Unity rendering.')
    for item in report:
        print(f"{item['asset']}: footprint {item['footprint']}, atlas {item['atlas']}, {item['sprites']} source sprites, {len(item['clips'])} clips")

if __name__=='__main__': main()
