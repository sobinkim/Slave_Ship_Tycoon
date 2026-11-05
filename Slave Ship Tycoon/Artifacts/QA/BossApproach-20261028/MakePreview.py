import csv
from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parent
rows = list(csv.DictReader(line for line in (root / 'Result.csv').read_text().splitlines() if '=' not in line))
times = []
next_time = 0.0
for row in rows:
    current = float(row['time'])
    if current >= next_time:
        times.append(current)
        next_time = current + (0.15 if current >= 5.5 else 0.8)
sources = sorted((root / 'After').glob('frame-*.png'))
indices = [i for i, time in enumerate(times) if 5.5 <= time < 7.35 and i < len(sources)]
frames = []
durations = []
for i in indices:
    with Image.open(sources[i]) as source:
        frame = source.crop((0, 0, source.width, min(source.height, 1128)))
        frame = frame.resize((540, round(frame.height * 540 / frame.width)), Image.Resampling.NEAREST)
        frames.append(frame.convert('P', palette=Image.Palette.ADAPTIVE, colors=128))
    durations.append(max(40, round(((times[i+1] if i+1 < len(times) else times[i]+0.15)-times[i])*1000)))
frames[0].save(root / 'FastApproach.gif', save_all=True, append_images=frames[1:], duration=durations, loop=0)
print({'frames': len(frames), 'seconds': sum(durations)/1000, 'output': str(root / 'FastApproach.gif')})
