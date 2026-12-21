"""Build white placement silhouettes from the original pressure artwork."""
from PIL import Image, ImageChops, ImageFilter, ImageOps

def line_art(surface):
    # Use actual texture alpha; rendering does not rely on the ANIM multiplier.
    mask=surface.getchannel('A').point(lambda x:255 if x>=100 else 0)
    inner=mask.filter(ImageFilter.MinFilter(15))
    border=ImageChops.subtract(mask,inner)
    light=ImageOps.grayscale(surface).filter(ImageFilter.GaussianBlur(2))
    detail=ImageChops.subtract(light.filter(ImageFilter.MaxFilter(7)),
                               light.filter(ImageFilter.MinFilter(7)))
    detail=detail.point(lambda x: 135 if x>=73 else 47)
    alpha=ImageChops.lighter(border.point(lambda x:round(x*.86)),
                             ImageChops.multiply(mask,detail))
    result=Image.new('RGBA',surface.size,'white')
    result.putalpha(alpha)
    return result

def blueprint(asset):
    for clip,(frames,_) in list(asset.clips.items()):
        if clip!='place' and not clip.endswith('_place'):
            continue
        if asset.kind=='pipe' and clip=='place':
            continue
        symbol='plan'+clip.split('_')[0].lower()
        asset.layer(symbol,line_art(asset.render(frames[0])))
        asset.clip(clip,asset.parts(symbol))
    if asset.kind=='pipe':
        asset.clips['place']=asset.clips['None_place']
