"""Vector-authored 64px sign faces in a shared atlas. Python 3 + Pillow.
UK form/colour reference: https://www.gov.uk/guidance/the-highway-code/traffic-signs
The three bend severities are game-specific UK-style variations.
"""
from pathlib import Path
from PIL import Image, ImageDraw
import math, random, json
ROOT=Path(__file__).resolve().parent.parent
WHITE=(223,222,208); RED=(176,29,29); BLACK=(24,25,24)
TRI=[(30.5,5.7),(32,5),(33.5,5.7),(60,52),(61,54),(59,55),(5,55),(3,54),(4,52)]
SPECS=[(f'Sign_{kind}_{side}',kind,side) for kind in ['Slight','Hard','Hairpin'] for side in ['Left','Right']]
SPECS += [('Sign_NationalSpeedLimit','National','')]+[(f'Sign_Speed_{n}','Speed',str(n)) for n in [30,40,50,60]]
def paint_arrow(draw,kind,side):
    paths={
      'Slight':([(27,45),(27,38),(28,34),(31,30),(34,27)],[(37,23),(28,26),(35,32)]),
      'Hard': ([(25,45),(25,38),(26,34),(29,31),(35,31)],[(40,31),(33,25),(33,37)]),
      'Hairpin': ([(25,45),(25,34),(25,30),(27,27),(30,26),(33,27),(36,30),(36,39)],[(36,45),(30,37),(42,37)])}
    stem,head=paths[kind]
    flip=lambda ps:[(64-x if side=='Left' else x,y) for x,y in ps]
    draw.line(flip(stem),fill=BLACK,width=5,joint='curve');draw.polygon(flip(head),fill=BLACK)

def digit(n):
    im=Image.new('RGBA',(21,29)); d=ImageDraw.Draw(im)
    if n=='0':
        d.ellipse((1,0,19,28),fill=BLACK);d.ellipse((6,5,14,23),fill=(0,0,0,0))
    elif n=='4':
        d.polygon([(0,17),(11,0),(17,0),(17,17),(20,17),(20,22),(17,22),(17,28),(12,28),(12,22),(0,22)],fill=BLACK)
        d.polygon([(6,17),(12,7),(12,17)],fill=(0,0,0,0))
    else:
        points={
         '3':[(2,4),(5,2),(12,2),(17,5),(17,9),(14,12),(9,14),(14,14),(18,18),(18,23),(14,26),(6,26),(2,24)],
         '5':[(18,2),(4,2),(3,13),(10,12),(15,14),(18,18),(18,23),(14,26),(6,26),(2,24)],
         '6':[(17,3),(13,2),(7,3),(3,8),(2,15),(2,23),(6,26),(13,26),(18,22),(18,17),(14,13),(7,13),(2,17)]}[n]
        d.line(points,fill=BLACK,width=5,joint='curve')
    return im

def face(index,kind,side):
    im=Image.new('RGB',(64,64),WHITE);d=ImageDraw.Draw(im)
    if kind in ['Slight','Hard','Hairpin']:
        d.polygon(TRI,fill=RED);d.polygon([(32,15),(12,49),(52,49)],fill=WHITE)
        paint_arrow(d,kind,side)
    else:
        d.ellipse((2,2,62,62),fill=BLACK if kind=='National' else RED)
        d.ellipse((3,3,61,61) if kind=='National' else (8,8,56,56),fill=WHITE)
        if kind=='National':
            # Diagonal rising from bottom-left to top-right; no red border.
            mask=Image.new('L',(64,64));md=ImageDraw.Draw(mask);md.ellipse((2,2,62,62),fill=255)
            stripe=Image.new('RGB',(64,64),WHITE);sd=ImageDraw.Draw(stripe)
            sd.polygon([(-12,63),(1,76),(76,1),(63,-12)],fill=BLACK)
            # Restrict the single broad stripe to the disc.
            for y in range(64):
                for x in range(64):
                    if mask.getpixel((x,y)) and stripe.getpixel((x,y))==BLACK:im.putpixel((x,y),BLACK)
        else:
            for j,n in enumerate(side): im.paste(digit(n),(11+j*21,18),digit(n))
    # Restrained age: tonal variation, tiny edge nicks and dirt along the lower edge.
    r=random.Random(1700+index)
    for y in range(64):
        for x in range(64):
            color=im.getpixel((x,y)); shift=r.choice([0,0,0,0,-2,2])
            if y>47 and r.random()<.20: shift-=r.randrange(3,13)
            im.putpixel((x,y),tuple(max(0,min(255,c+shift)) for c in color))
    d=ImageDraw.Draw(im)
    for _ in range(12):
        if kind in ['Slight','Hard','Hairpin']:
            x=r.randrange(7,58);y=r.choice([53,54])
        else:
            a=r.random()*math.tau; x=round(32+29*math.cos(a));y=round(32+29*math.sin(a))
        d.point((x,y),fill=r.choice([(133,125,102),(170,168,151),(101,98,84)]))
    return im

def main():
    (ROOT/'Textures').mkdir(exist_ok=True);(ROOT/'Source~/Previews').mkdir(exist_ok=True)
    atlas=Image.new('RGB',(256,256),(112,116,110));faces=[]
    for i,(name,kind,side) in enumerate(SPECS):
        f=face(i,kind,side);faces.append(f);atlas.paste(f,((i%4)*64,(i//4)*64))
    for tile in range(11,16):
        im=Image.new('RGB',(64,64));r=random.Random(tile*99)
        for y in range(64):
            for x in range(64):
                base={11:(113,121,118),12:(134,141,137),13:(80,69,54),14:(176,178,165),15:(40,43,39)}[tile]
                n=r.choice([-6,-3,0,0,0,3,6]);
                if tile==12: n+= [-9,-4,2,7,1,-6,4,0][(x//8)%8]
                if tile==11 and r.random()<.018: base=(96,89,73)
                im.putpixel((x,y),tuple(c+n for c in base))
        atlas.paste(im,((tile%4)*64,(tile//4)*64))
    atlas.save(ROOT/'Textures/Signs_Atlas.png')
    # Labelled face sheet retains the native pixel treatment.
    sheet=Image.new('RGB',(960,780),(56,65,62));d=ImageDraw.Draw(sheet)
    labels=['Slight left','Slight right','Hard left','Hard right','Hairpin left','Hairpin right','National limit','30 mph','40 mph','50 mph','60 mph']
    for i,(f,label) in enumerate(zip(faces,labels)):
        x=(i%4)*240+24;y=(i//4)*260+12
        sheet.paste(f.resize((192,192),Image.Resampling.NEAREST),(x,y));d.text((x,y+206),label,fill=(231,230,215),font_size=20)
    sheet.save(ROOT/'Source~/Previews/SignFaces.png')
    print('SIGN_TEXTURES_COMPLETE: 11 faces at 64px, 256px shared atlas')
if __name__=='__main__':main()
