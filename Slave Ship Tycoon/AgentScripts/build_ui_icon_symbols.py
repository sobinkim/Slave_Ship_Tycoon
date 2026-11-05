"""Small, editable SVG symbols for the independent UI proposal only."""
from pathlib import Path

root = Path(__file__).resolve().parents[1] / 'Artifacts/UIAudit-20261026/Icons-v3'
root.mkdir(parents=True, exist_ok=True)
ink='#101e29'; gold='#cfab65'; cream='#ddd7ba'; red='#b94a54'; teal='#79bcae'; steel='#869ca6'; wood='#956a4a'
def path(d, fill, stroke=ink, width=2):
    return f'<path d="{d}" fill="{fill}" stroke="{stroke}" stroke-width="{width}" stroke-linejoin="miter"/>'
def rect(x,y,w,h,fill):
    return f'<path d="M{x} {y}h{w}v{h}h-{w}z" fill="{fill}"/>'
def sail(x,y,w,h):
    return path(f'M{x} {y}v{h}h{w}l-2 -3z',cream)+rect(x-1,y-2,2,h+8,gold)

icons={}
icons['UiUpgrade']=path('M8 27l-3 -3L21 8l3 3z',wood)+path('M16 6l4 -4 10 10 -4 4 -4 -4 -3 3 -6 -6z',steel)+path('M17 6l3 -3 4 4 -3 3z',cream,width=0)
icons['UiSkill']=path('M18 3l2 9 9 4 -9 3 -4 11 -3 -11 -10 -3 10 -4z',cream)+rect(25,5,3,3,teal)+rect(4,25,3,3,teal)
icons['UiFleet']=sail(5,10,6,9)+sail(24,10,5,9)+sail(14,4,9,15)+path('M2 23h28l-4 5H7z',wood)+rect(9,24,14,2,gold)
icons['UiRecruit']=path('M7 4h18v24H7z',cream)+path('M5 4h4v6H4V6z',gold)+path('M23 23h5v5h-5z',gold)+rect(11,10,9,2,wood)+rect(11,15,6,2,wood)+path('M24 16v5h5v4h-5v5h-4v-5h-5v-4h5v-5z',teal)
icons['UiHullHealth']=path('M5 7l11 -4 11 4v10l-4 7 -7 6 -7 -6 -4 -7z',steel)+path('M15 6h3v20l-2 2 -7 -6 -3 -7V8z',cream,width=0)+path('M13 10h6v4h4v6h-4v4h-6v-4H9v-6h4z',teal)
icons['UiAttack']=path('M5 19l-2 -7 21 -8 4 11 -21 7z',steel)+path('M23 4l5 -1 3 11 -4 2z',cream)+path('M7 22h20v4H7z',wood)+path('M10 18h6v8h-6z',gold)+path('M7 25h5v5H7z M23 25h5v5h-5z',steel)
icons['UiFireRate']=path('M19 5h6l4 4v5l-4 4h-6l-4 -4V9z',steel)+path('M10 19h6l4 4v4l-4 4h-6l-4 -4v-4z',steel)+rect(2,7,10,2,gold)+rect(5,12,7,2,gold)+rect(1,22,4,2,gold)+rect(18,8,4,3,cream)+rect(9,22,4,3,cream)
icons['UiChaseSpeed']=path('M14 5l12 17H13z',cream)+rect(11,3,2,23,gold)+path('M12 4h9l-3 4h-6z',red)+path('M3 27h25l-3 3H7z',wood)+rect(2,12,6,2,teal)+rect(4,18,4,2,teal)
icons['UiAcceleration']=path('M4 7h7l9 9 -9 9H4l9 -9z',cream)+path('M16 7h7l9 9 -9 9h-7l9 -9z',teal)+rect(2,29,18,2,gold)
icons['UiTotalOffensive']=rect(6,3,3,27,gold)+path('M9 4h19l-4 7 4 5H9z',red)+path('M17 27v-7h-4l6 -6 6 6h-4v7z',cream)
icons['UiFocusFire']=path('M12 4h8l7 7v8l-7 7h-8l-7 -7v-8z',steel)+path('M13 9h6l3 3v6l-3 3h-6l-3 -3v-6z',ink,width=0)+rect(15,2,2,8,cream)+rect(15,21,2,8,cream)+rect(2,14,8,2,cream)+rect(22,14,8,2,cream)+rect(13,12,6,6,red)
icons['UiCargo']=path('M4 12l4 -6h16l4 6v16H4z',wood)+rect(5,13,22,3,gold)+rect(8,7,3,20,gold)+rect(21,7,3,20,gold)+path('M13 15h6v7h-6z',cream)
for name,body in icons.items():
    (root/f'{name}.svg').write_text(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 34 34" shape-rendering="crispEdges"><g transform="translate(1 1)">{body}</g></svg>',encoding='utf-8')
print(f'{len(icons)} editable symbols saved to {root}')
