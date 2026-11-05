"""Extract the regular cells of the generated mockup icon atlas without repainting."""
from pathlib import Path
from PIL import Image, ImageChops
from collections import deque
import json, shutil, sys

out=Path(__file__).resolve().parents[1]/'Artifacts/UIAudit-20261026/Icons-v6'
out.mkdir(parents=True,exist_ok=True)
src=Path(sys.argv[1])
shutil.copy2(src,out/'Source-Atlas.png')
sheet=Image.open(src).convert('RGBA')
names=['UiUpgrade','UiSkill','UiFleet','UiRecruit','UiHullHealth','UiAttack','UiFireRate','UiChaseSpeed','UiAcceleration','UiTotalOffensive','UiFocusFire','UiCargo']
entries=[]
# Generated objects can extend beyond mathematical grid boundaries. Extract
# intact connected shapes and assign each to its nearest cell rather than cut them.
w,h=sheet.size; alpha=sheet.getchannel('A'); pixels=alpha.tobytes()
todo=bytearray(1 if a>32 else 0 for a in pixels)
masks=[bytearray(w*h) for _ in names]
for start in range(w*h):
    if not todo[start]:continue
    todo[start]=0; queue=deque([start]); component=[]
    xmin=w;xmax=0;ymin=h;ymax=0
    while queue:
        pos=queue.popleft();component.append(pos);x=pos%w;y=pos//w
        xmin=min(xmin,x);xmax=max(xmax,x);ymin=min(ymin,y);ymax=max(ymax,y)
        for other in ([pos-1] if x else [])+([pos+1] if x<w-1 else [])+([pos-w] if y else [])+([pos+w] if y<h-1 else []):
            if todo[other]:todo[other]=0;queue.append(other)
    if len(component)<5:continue
    cx=(xmin+xmax)/2;cy=(ymin+ymax)/2
    cell=min(range(12),key=lambda i:((cx-(i%4+.5)*w/4)/(w/4))**2+((cy-(i//4+.5)*h/3)/(h/3))**2)
    for pos in component:masks[cell][pos]=255
for i,name in enumerate(names):
    tile=sheet.copy()
    tile.putalpha(ImageChops.multiply(alpha,Image.frombytes('L',(w,h),bytes(masks[i]))))
    bounds=tile.getchannel('A').getbbox()
    if bounds:tile=tile.crop(bounds)
    tile.save(out/f'{name}.png')
    entries.append({'name':name,'sourceBounds':bounds,'size':tile.size})
(out/'Atlas-Layout.json').write_text(json.dumps(entries,indent=2),encoding='utf-8')
print(str(out))
