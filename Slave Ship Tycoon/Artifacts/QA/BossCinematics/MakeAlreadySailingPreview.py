from pathlib import Path
from PIL import Image, ImageDraw

root = Path(__file__).resolve().parents[3]
rows = [(float(t), root / p) for t, p in
        (line.strip().split(',', 1) for line in (root / 'Artifacts/QA/BossCinematics/BossAlreadySailingFrames.csv').read_text().splitlines() if line.strip())]
frames = [Image.open(p).convert('RGB').resize((540, 960), Image.Resampling.NEAREST) for _, p in rows]
durations = [max(20, round((rows[i+1][0]-t)*1000)) if i+1 < len(rows) else 600 for i, (t, _) in enumerate(rows)]
out = root / 'Artifacts/QA/BossCinematics'
frames[0].save(out / 'BossEntrance-AlreadySailing.gif', save_all=True, append_images=frames[1:], duration=durations, loop=0, optimize=False)
indices = [0, 18, 29, 34, 46, 66, 94]
sheet = Image.new('RGB', (270*len(indices), 260), '#20251f')
draw = ImageDraw.Draw(sheet)
for col, i in enumerate(indices):
    shot = Image.open(rows[i][1]).convert('RGB')
    shot = shot.crop((0, 76, 1080, 980)).resize((270, 226), Image.Resampling.NEAREST)
    sheet.paste(shot, (col*270, 25))
    draw.text((col*270+8, 6), f'{rows[i][0]:.2f}s', fill='#e5ddc6')
sheet.save(out / 'AlreadySailing-Sequence.png')
print(out / 'BossEntrance-AlreadySailing.gif')





battle_frames = [frame.crop((0, 38, 540, 490)) for frame in frames]
battle_frames[0].save(out / 'BossEntrance-AlreadySailing-Battle.gif', save_all=True, append_images=battle_frames[1:], duration=durations, loop=0, optimize=False)



