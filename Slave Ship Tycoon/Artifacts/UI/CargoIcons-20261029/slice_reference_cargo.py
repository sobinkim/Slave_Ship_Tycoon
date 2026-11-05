"""Slice the exact approved screenshot; do not regenerate or repaint its sprites."""
from pathlib import Path
from collections import deque
from PIL import Image
import json,shutil

root=Path(__file__).resolve().parents[3]
out=Path(__file__).resolve().parent/'ReferenceMatch'
out.mkdir(exist_ok=True)
source=Path(r'C:/Users/sobin/AppData/Local/Temp/codex-clipboard-22b03110-3914-4c07-90ae-3180e0123434.png')
if source.exists():shutil.copy2(source,out/'Approved-Reference.png')
else:source=out/'Approved-Reference.png'
screen=Image.open(source).convert('RGBA')
entries=[('GoldCargo',(20,420,160,532),64,594),
         ('DiamondCargo',(20,607,160,720),576,594),
         ('EmeraldCargo',(20,796,160,908),1088,594),
         ('ShipMaterials',(20,991,160,1095),64,80),
         ('OtherCargo',(20,1178,160,1283),576,80)]
report=[]
for name,rect,x,y in entries:
    tile=screen.crop(rect)
    w,h=tile.size
    pix=tile.load()
    visited=set()
    todo=deque((xx,yy) for xx in range(w) for yy in (0,h-1))
    todo.extend((xx,yy) for xx in (0,w-1) for yy in range(h))
    while todo:
        xx,yy=todo.popleft()
        if (xx,yy) in visited:continue
        visited.add((xx,yy))
        r,g,b,a=pix[xx,yy]
        # Only remove edge-connected neutral panel pixels outside the dark outline.
        if not (max(r,g,b)-min(r,g,b)<=22 and 35<=(r+g+b)/3<=78):continue
        pix[xx,yy]=(r,g,b,0)
        for nx,ny in ((xx-1,yy),(xx+1,yy),(xx,yy-1),(xx,yy+1)):
            if 0<=nx<w and 0<=ny<h and (nx,ny) not in visited:todo.append((nx,ny))
    # Keep the cargo silhouette, excluding any nearby reward-coin fragments.
    remaining={(xx,yy) for yy in range(h) for xx in range(w) if pix[xx,yy][3]}
    components=[]
    while remaining:
        seed=remaining.pop()
        component={seed}
        todo=deque([seed])
        while todo:
            xx,yy=todo.popleft()
            for pt in ((xx-1,yy),(xx+1,yy),(xx,yy-1),(xx,yy+1)):
                if pt in remaining:
                    remaining.remove(pt);component.add(pt);todo.append(pt)
        components.append(component)
    silhouette=max(components,key=len)
    for yy in range(h):
        for xx in range(w):
            if (xx,yy) not in silhouette:
                r,g,b,a=pix[xx,yy];pix[xx,yy]=(r,g,b,0)
    bounds=tile.getchannel('A').getbbox()
    tile=tile.crop(bounds)
    tile.save(out/(name+'.png'))
    report.append({'name':name,'sourceRect':rect,'bounds':bounds,'size':tile.size,'atlasRect':[x,y,420,334]})
(out/'Slices.json').write_text(json.dumps(report,indent=2),encoding='utf-8')
# Native-size reference contact sheet for extraction review.
sheet=Image.new('RGBA',(5*160,144),(48,49,46,255))
for i,(name,*_) in enumerate(entries):
    tile=Image.open(out/(name+'.png'))
    sheet.alpha_composite(tile,(i*160+(160-tile.width)//2,(144-tile.height)//2))
sheet.save(out/'Extracted-Preview.png')
if '--apply' in __import__('sys').argv:
    atlas_path=root/'Assets/SB/Art/Sprites/Cargo/CargoInventoryAtlas.png'
    backup=out/'CargoInventoryAtlas.before-reference.png'
    if not backup.exists():shutil.copy2(atlas_path,backup)
    atlas=Image.open(atlas_path).convert('RGBA')
    for name,rect,x,y in entries:
        tile=Image.open(out/(name+'.png')).convert('RGBA')
        scale=min(420/tile.width,334/tile.height)
        sized=tile.resize((round(tile.width*scale),round(tile.height*scale)),Image.Resampling.NEAREST)
        cell=Image.new('RGBA',(420,334))
        cell.alpha_composite(sized,((420-sized.width)//2,(334-sized.height)//2))
        atlas.paste(cell,(x,atlas.height-y-334))
    atlas.save(atlas_path)
print(json.dumps(report,indent=2))
