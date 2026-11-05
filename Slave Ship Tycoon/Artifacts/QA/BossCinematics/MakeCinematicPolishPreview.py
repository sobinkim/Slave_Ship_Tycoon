from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parents[3]
out = root / 'Artifacts/QA/BossCinematics'
for name in ('Intro', 'Loot'):
    rows = [(float(t), root / p) for t, p in
            (line.split(',', 1) for line in (out / f'Polished{name}Frames.csv').read_text().splitlines() if line)]
    frames = [Image.open(p).convert('RGB').crop((0, 76, 1080, 980)).resize((540, 452), Image.Resampling.NEAREST) for _, p in rows]
    durations = [max(20, round((rows[i+1][0]-t)*1000)) if i+1 < len(rows) else 650 for i, (t, _) in enumerate(rows)]
    frames[0].save(out / f'Polished-{name}.gif', save_all=True, append_images=frames[1:], duration=durations, loop=0, optimize=False)
    print(out / f'Polished-{name}.gif')
