from pathlib import Path
import shutil

root = Path(__file__).resolve().parents[1]
source = root / 'Artifacts/UIAudit-20261026/Icons-v6'
output = root / 'Assets/SB/UI/InGame/Icons/Pixel'
output.mkdir(parents=True, exist_ok=True)
for name in ['UiHullHealth', 'UiAttack', 'UiFireRate', 'UiCargo', 'UiChaseSpeed', 'UiAcceleration', 'UiUpgrade', 'UiSkill', 'UiFleet', 'UiRecruit', 'UiTotalOffensive', 'UiFocusFire']:
    shutil.copy2(source / f'{name}.png', output / f'{name}.png')
for name in ['Gold', 'Diamond', 'Emerald']:
    shutil.copy2(root / f'Artifacts/UIAudit-20261026/Proposal/assets/{name}.png', output / f'{name}.png')
