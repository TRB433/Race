"""Six UK-style double bends; Python 3 + Pillow. Original atlas stays unchanged."""
from pathlib import Path
from PIL import Image, ImageDraw
import importlib.util, sys
sys.dont_write_bytecode=True
SRC=Path(__file__).resolve().parent; ROOT=SRC.parent
spec=importlib.util.spec_from_file_location('sign_faces',SRC/'build_textures.py')
base=importlib.util.module_from_spec(spec);spec.loader.exec_module(base)
SPECS=[(f'Sign_SBend_{kind}_{side}First',kind,side) for kind in ['Slight','Hard','Sharp'] for side in ['Left','Right']]
# Read from the tail upwards. The baseline path first swings left, then right.
PATHS={
 'Slight':[(35,45),(35,41),(34,38),(31,36),(29,34),(29,32),(30,30),(32,28),(32,25)],
 'Hard':[(39,45),(39,41),(37,38),(30,36),(26,34),(25,32),(26,30),(29,28),(32,27),(32,25)],
 'Sharp':[(41,45),(41,36),(40,33),(38,32),(36,34),(27,41),(24,41),(23,39),(23,36),(25,32),(29,29),(32,27),(32,25)]}
HEAD=[(32,20),(27,27),(37,27)]
def arrow(draw,kind,side):
    kind='Sharp' if kind=='Hairpin' else kind
    flip=lambda ps:[(64-x if side=='Right' else x,y) for x,y in ps]
    draw.line(flip(PATHS[kind]),fill=base.BLACK,width=5,joint='curve')
    draw.polygon(flip(HEAD),fill=base.BLACK)

def main():
    base.paint_arrow=arrow
    atlas=Image.new('RGB',(256,256),(112,116,110))
    # Reuse identical steel UV tiles so the meshes/materials match the existing set.
    with Image.open(ROOT/'Textures/Signs_Atlas.png') as existing:
        for t in range(11,16):
            x,y=t%4*64,t//4*64;atlas.paste(existing.crop((x,y,x+64,y+64)),(x,y))
    sheet=Image.new('RGB',(1440,290),(56,65,62));d=ImageDraw.Draw(sheet)
    report=[]
    for i,(name,kind,side) in enumerate(SPECS):
        face=base.face(30+i,'Hairpin' if kind=='Sharp' else kind,side)
        atlas.paste(face,((i%4)*64,(i//4)*64))
        x=i*240+24;sheet.paste(face.resize((192,192),Image.Resampling.NEAREST),(x,12))
        d.text((x,214),kind+' '+side.lower()+' first',fill=(231,230,215),font_size=19)
        # Ensure the full symbol is separated from the border, including the tightest bends.
        mask=Image.new('RGB',(64,64),(255,255,255));arrow(ImageDraw.Draw(mask),kind,side)
        interior=Image.new('L',(64,64));ImageDraw.Draw(interior).polygon([(32,15),(12,49),(52,49)],fill=255)
        symbol={(x,y) for y in range(64) for x in range(64) if mask.getpixel((x,y))==base.BLACK}
        assert symbol and all(interior.getpixel(p) for p in symbol),name+' touches the red border'
        report.append(name+': symbol inside white field; direction reads from bottom to top.')
    atlas.save(ROOT/'Textures/SBends_Atlas.png')
    sheet.save(SRC/'Previews/SBendFaces.png')
    (SRC/'SBendArtworkValidation.txt').write_text('\n'.join(report)+'\n')
    print('S_BEND_TEXTURES_COMPLETE')
if __name__=='__main__':main()
