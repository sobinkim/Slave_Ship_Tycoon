"""Material and silhouette refinement of the independent icon proposal."""
from pathlib import Path
import runpy
base=runpy.run_path(str(Path(__file__).with_name('build_ui_icon_symbols.py')))
p=base['path']; r=base['rect']; icons={k:f'<g transform="scale(2)">{v}</g>' for k,v in base['icons'].items()}
root=Path(__file__).resolve().parents[1]/'Artifacts/UIAudit-20261026/Icons-v4'
root.mkdir(parents=True,exist_ok=True)
ink='#101e29'; gold='#ddb352'; lightgold='#efd18a'; darkgold='#91612e'
cream='#e6dabc'; cloth='#b8a98e'; steel='#8a91a5'; light='#b9bfd0'; shadow='#51546d'
wood='#b5753f'; darkwood='#78482e'; red='#bf364b'; darkred='#812a40'; teal='#78baa9'
def f(d,c):return p(d,c,width=0)
def sail(x,y,s=1):
    a=p('M4 9Q18 12 27 6l-2 12 3 18Q16 40 2 36l4 -17z',cream)+f('M3 31l12 4 11 -2 2 3 -13 4 -13 -4z',cloth)+f('M10 13h2L9 30H7z M21 12h2l-1 19h-2z','#cec0a0')+p('M2 7l26 -3v4L2 11z',gold,width=1)+p('M13 1h3v46h-3z',wood,width=1)+p('M16 2h14l-5 5 5 4H16z',red,width=1)+f('M17 3h10l-3 2h-7z','#df5965')
    return f'<g transform="translate({x} {y}) scale({s})">{a}</g>'
def hull(x,y,s=1):
    a=p('M0 0l7 3h38l9 -5 -5 14 -9 5H14l-9 -5z',wood)+f('M7 5h38l-3 5H10z','#cb8947')+f('M10 11h32l-3 4H15z',darkwood)+r(5,2,43,3,gold)+r(12,6,2,7,shadow)+r(38,6,2,7,shadow)+r(17,8,17,1,darkwood)
    return f'<g transform="translate({x} {y}) scale({s} 1)">{a}</g>'
icons['UiUpgrade']=p('M12 57l-6 -5 33 -34 7 6z',wood)+f('M10 52l31 -30 2 3 -30 30z','#cd914c')+p('M27 15L37 5l7 2 15 16 -9 10 -9 -9 -5 5 -14 -14z',shadow)+f('M26 14l11 -7 6 2 11 12 -9 2 -10 -10 -5 6z',steel)+f('M29 12l9 -4 4 2 -8 5z',light)+p('M36 23l6 -5 5 5 -6 5z',gold,width=1)+r(10,50,3,3,lightgold)
icons['UiSkill']=p('M20 13l10 -6 13 5 7 13 -4 17 -14 12 -16 -10 -5 -16z',shadow)+f('M24 12l9 -3 9 5 4 13 -5 13 -11 9 -11 -9 -4 -14z',darkred)+f('M27 14l11 1 7 12 -7 15 -11 4 -8 -10z',red)+p('M34 7l3 15 15 7 -15 4 -7 21 -4 -20 -15 -6 15 -6z',cream)+f('M34 11l1 15 12 3 -14 1 -3 18 -2 -18 -12 -2 14 -3z',lightgold)+r(7,9,4,4,teal)+r(51,48,4,4,teal)
icons['UiFleet']=sail(1,14,.64)+hull(1,42,.46)+sail(42,14,.64)+hull(38,42,.46)+sail(20,2)+hull(11,45,.9)
icons['UiChaseSpeed']=sail(24,1,1.1)+hull(8,46,.9)+r(2,17,18,3,teal)+r(8,24,11,2,cream)+r(3,33,14,2,teal)+r(8,59,31,2,teal)
icons['UiAttack']=p('M10 37L5 24 43 9l8 20z',shadow)+f('M8 23L43 11l3 7 -35 14z',steel)+f('M11 24l31 -10 2 3 -31 10z',light)+p('M42 9l10 -4 8 22 -10 4z',steel)+p('M48 10l4 -1 5 16 -5 2z',ink,width=1)+p('M12 40h40v11H12z',wood)+f('M14 41h36v4H14z','#cb8947')+p('M19 34l10 -3 7 17H19z',gold)+f('M22 35l5 -1 3 9h-8z',lightgold)+p('M11 48h11v12H11z M43 48h11v12H43z',shadow)+r(14,50,5,4,steel)+r(46,50,5,4,steel)+r(25,40,2,2,lightgold)
icons['UiRecruit']+=f('M17 10h30v34l-4 3 -5 -2 2 -29 -23 1z',cream)+r(22,20,17,2,darkwood)+r(22,27,14,2,cloth)+r(22,34,11,2,cloth)+r(10,10,5,5,lightgold)+r(46,48,8,3,darkgold)+f('M40 35v9h-9v6h9v9h6v-9h9v-6h-9v-9z',teal)
icons['UiHullHealth']+=f('M32 10l18 7v16l-6 13 -11 10V13z',shadow)+f('M13 16l18 -7v43L20 41l-7 -12z',light)+p('M26 22h10v8h8v10h-8v8H26v-8h-8V30h8z',teal,width=1)+r(14,16,3,3,lightgold)+r(46,16,3,3,lightgold)
icons['UiFireRate']+=f('M36 12h11l8 8v8l-8 5H36l-5 -6V17z',steel)+f('M36 13h10l4 4h-8v4h-9v-5z',light)+f('M18 40h11l8 8v7l-7 5H18l-5 -7v-8z',steel)+f('M18 41h10l4 4h-9v4h-8v-4z',light)
icons['UiAcceleration']+=f('M10 16h10l16 16h-8z',cream)+f('M28 33h8L20 48H10z',steel)+f('M34 16h10l16 16h-8z',lightgold)+f('M52 33h8L44 48H34z',gold)+r(5,57,26,2,teal)+r(15,61,26,2,teal)
icons['UiTotalOffensive']+=f('M19 10h31l-6 8 6 10H19z',red)+f('M20 11h27l-3 3H20z','#dc5864')+f('M20 24h25l5 4H20z',darkred)+p('M34 55V40h-7l11 -11 11 11h-7v15z',cream,width=1)+r(13,8,2,48,lightgold)
icons['UiFocusFire']+=p('M25 19h13l9 9v10l-9 9H25l-9 -9V28z',darkred,width=1)+f('M26 22h11l7 7v8l-7 7H26l-7 -7v-8z',red)+p('M29 27h6l4 4v5l-4 4h-6l-4 -4v-5z',cream,width=1)+r(30,5,3,14,lightgold)+r(30,44,3,14,lightgold)+r(5,29,14,3,lightgold)+r(44,29,14,3,lightgold)
icons['UiCargo']+=f('M18 16h28l5 7H14z','#cd914c')+r(11,31,40,2,darkwood)+r(12,42,38,1,darkwood)+r(18,15,3,39,lightgold)+r(43,15,3,39,lightgold)+r(28,32,9,2,lightgold)
for name,body in icons.items():
    (root/f'{name}.svg').write_text(f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 66 66" shape-rendering="crispEdges"><g transform="translate(1 1)">{body}</g></svg>',encoding='utf-8')
print(f'{len(icons)} refined symbols saved to {root}')
