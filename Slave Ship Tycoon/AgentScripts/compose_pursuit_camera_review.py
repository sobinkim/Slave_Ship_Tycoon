import json
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

root = Path(__file__).resolve().parent.parent / "Artifacts/PursuitCameraMotion/VisualReview"
data = json.loads((root / "Profiles.json").read_text(encoding="utf-8-sig"))
font = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 18)
small = ImageFont.truetype("C:/Windows/Fonts/arial.ttf", 15)
selected = [0, 1, 3, 5, 7]
tile_width = 288
tile_height = round(800 * tile_width / 1080)
row_height = tile_height + 80
sheet = Image.new("RGB", (tile_width * len(selected), row_height * len(data["profiles"])), "#16212b")
draw = ImageDraw.Draw(sheet)
for row, profile in enumerate(data["profiles"]):
    y = row * row_height
    draw.text((10, y + 4), f'{profile["name"]} | peak lag {profile["peakLag"]:.3f}', font=font, fill="#f5edd5")
    animation = []
    durations = []
    for index, frame in enumerate(profile["frames"]):
        with Image.open(root / profile["name"] / frame["file"]) as source:
            crop = source.convert("RGB").crop((0, 300, 1080, 1100))
        canvas = crop.resize((540, 400), Image.Resampling.LANCZOS)
        animation.append(canvas)
        durations.append(round((profile["frames"][index + 1]["time"] - frame["time"]) * 1000)
                         if index + 1 < len(profile["frames"]) else 600)
        if index not in selected:
            continue
        col = selected.index(index)
        x = col * tile_width
        shot = crop.resize((tile_width, tile_height), Image.Resampling.LANCZOS)
        sheet.paste(shot, (x, y + 28))
        reference_x = x + round(profile["frames"][0]["playerViewportX"] * tile_width)
        current_x = x + round(frame["playerViewportX"] * tile_width)
        draw.line((reference_x, y + 28, reference_x, y + 28 + tile_height), fill="#d69849", width=1)
        draw.line((current_x, y + 28 + tile_height - 20, current_x, y + 28 + tile_height), fill="#83e0c6", width=3)
        draw.text((x + 8, y + 32 + tile_height), f't={frame["time"]:.2f} v={frame["speed"]:.2f}', font=small, fill="white")
        draw.text((x + 8, y + 51 + tile_height), f'lag={-frame["cameraX"]:.3f}', font=small, fill="#b8cfde")
    animation[0].save(root / f'{profile["name"]}.gif', save_all=True, append_images=animation[1:],
                      duration=durations, loop=0, optimize=False)
sheet.save(root / "Comparison.png")
print(root / "Comparison.png")

final_root = root.parent / "FinalPreview"
if (final_root / "Profiles.json").exists():
    final = json.loads((final_root / "Profiles.json").read_text(encoding="utf-8-sig"))["profiles"][0]
    frames = []
    durations = []
    for i, record in enumerate(final["frames"]):
        with Image.open(final_root / final["name"] / record["file"]) as source:
            frame = source.convert("RGB").crop((0, 300, 1080, 1100)).resize((540, 400), Image.Resampling.LANCZOS)
        frames.append(frame)
        durations.append(max(30, round((final["frames"][i + 1]["time"] - record["time"]) * 1000))
                         if i + 1 < len(final["frames"]) else 700)
    frames[0].save(final_root / "Pursuit-Camera-Preview.gif", save_all=True, append_images=frames[1:],
                   duration=durations, loop=0, optimize=False)
    indices = [0, 5, 10, 15, 20, 25, 30, 39]
    film = Image.new("RGB", (1440, 594), "#16212b")
    film_draw = ImageDraw.Draw(film)
    for n, index in enumerate(indices):
        x, y = (n % 4) * 360, (n // 4) * 297
        film.paste(frames[index].resize((360, 267), Image.Resampling.LANCZOS), (x, y + 30))
        f = final["frames"][index]
        film_draw.text((x + 8, y + 5), f't={f["time"]:.2f} speed={f["speed"]:.2f} lag={-f["cameraX"]:.3f}', font=small, fill="white")
    film.save(final_root / "Filmstrip.png")
    print(final_root / "Pursuit-Camera-Preview.gif")
    print([(round(f["time"], 2), round(f["cameraX"], 3)) for f in final["frames"]])
