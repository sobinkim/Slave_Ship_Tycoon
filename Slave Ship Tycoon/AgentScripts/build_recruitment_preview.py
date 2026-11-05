from pathlib import Path
from PIL import Image

root = Path(__file__).resolve().parents[1] / "Artifacts/UI/RecruitmentFeel"
paths = sorted((root / "FramesFinal").glob("*.png"))
frames = [Image.open(p).convert("RGB").crop((0, 0, 1080, 1360)).resize((540, 680), Image.Resampling.NEAREST) for p in paths]
sheet = Image.new("RGB", (270 * 5, 340))
for col, n in enumerate((0, 20, 60, 90, len(frames) - 1)):
    sheet.paste(frames[n].resize((270, 340)), (col * 270, 0))
palette = sheet.quantize(colors=128)
animation = [im.quantize(palette=palette, dither=Image.Dither.NONE) for im in frames]
animation[0].save(root / "Recruitment-Reveal.gif", save_all=True, append_images=animation[1:], duration=90, loop=0, optimize=True)
frames[-1].save(root / "Result-Overview.png")
print("Built preview from", len(frames), "actual Unity frames")
