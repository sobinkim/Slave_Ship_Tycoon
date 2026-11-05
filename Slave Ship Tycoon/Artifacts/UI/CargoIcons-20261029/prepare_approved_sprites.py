"""Mechanical sheet slicing/nearest-neighbor sizing. No sprite repainting."""
from pathlib import Path
from PIL import Image
import shutil,json

root=Path(__file__).resolve().parents[3]
out=Path(__file__).resolve().parent/'Applied'
out.mkdir(exist_ok=True)
source=Path(r'C:/Users/sobin/.codex/generated_images/01a1634b-aad6-77d1-ba48-6c6c51452df1/exec-582e1823-1740-4920-bbd0-772e008f2daa.png')
shutil.copy2(source,out/'Approved-Sprites.png')
sheet=Image.open(source).convert('RGBA')
names=['Gold','Diamond','Emerald','GoldCargo','DiamondCargo','EmeraldCargo','ShipMaterials','OtherCargo']
tiles={}
for i,name in enumerate(names):
    w,h=sheet.size
    tile=sheet.crop((i%4*w//4,i//4*h//2,(i%4+1)*w//4,(i//4+1)*h//2))
    bounds=tile.getchannel('A').getbbox()
    if bounds is None: raise RuntimeError(name+' has no alpha bounds')
    tile=tile.crop(bounds)
    # Match the approved coarse pixel density, using point sampling only.
    logical=24 if i<3 else 40
    scale=logical/max(tile.size)
    tile=tile.resize((max(1,round(tile.width*scale)),max(1,round(tile.height*scale))),Image.Resampling.NEAREST)
    tile.save(out/(name+'.png'))
    tiles[name]=tile

def fit(tile,size,padding=0):
    canvas=Image.new('RGBA',size)
    scale=min((size[0]-padding*2)/tile.width,(size[1]-padding*2)/tile.height)
    resized=tile.resize((round(tile.width*scale),round(tile.height*scale)),Image.Resampling.NEAREST)
    canvas.alpha_composite(resized,((size[0]-resized.width)//2,(size[1]-resized.height)//2))
    return canvas

changed=[]
def save_with_backup(path,image):
    path=root/path
    backup=out/'Backup'/path.relative_to(root)
    backup.parent.mkdir(parents=True,exist_ok=True)
    if not backup.exists():shutil.copy2(path,backup)
    image.save(path)
    changed.append(str(path.relative_to(root)).replace('\\','/'))

for name in names[:3]:
    for folder in ['Assets/SB/Art/Sprites/UI','Assets/SB/UI/InGame/Icons/Pixel']:
        p=Path(folder)/(name+'.png')
        size=Image.open(root/p).size
        save_with_backup(p,fit(tiles[name],size,round(min(size)*.045)))

# The generated cargo sheet was superseded by the exact screenshot slices.
# Do not overwrite the corrected atlas when rebuilding the currency textures.
if not (out.parent/'ReferenceMatch'/'Slices.json').exists():
    p=Path('Assets/SB/Art/Sprites/Cargo/CargoInventoryAtlas.png')
    atlas=Image.open(root/p).convert('RGBA')
    for name,x,y in [('GoldCargo',64,594),('DiamondCargo',576,594),('EmeraldCargo',1088,594),('ShipMaterials',64,80),('OtherCargo',576,80)]:
        top=atlas.height-y-334
        atlas.paste(fit(tiles[name],(420,334),8),(x,top))
    save_with_backup(p,atlas)
(out/'Changed-Assets.json').write_text(json.dumps(changed,indent=2),encoding='utf-8')
print('\n'.join(changed))
