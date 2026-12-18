"""Assemble docs/images/gif-frames/*.png (rendered by DocShots) into docs/images/demo.gif.
   Usage:  python tools/DocShots/make-gif.py docs/images      (needs: pip install pillow)"""
import glob, os, sys
from PIL import Image

out = sys.argv[1] if len(sys.argv) > 1 else "docs/images"
files = sorted(glob.glob(os.path.join(out, "gif-frames", "f*.png")))
frames = []
for f in files:
    im = Image.open(f).convert("RGB").crop((0, 130, 400, 540))   # skip the empty polaroid area
    frames.append(im.resize((im.width * 4 // 5, im.height * 4 // 5), Image.LANCZOS))
pal = [fr.quantize(colors=128, method=Image.Quantize.MEDIANCUT, dither=Image.Dither.NONE) for fr in frames]
pal[0].save(os.path.join(out, "demo.gif"), save_all=True, append_images=pal[1:], duration=67, loop=0, optimize=True, disposal=1)
print(f"demo.gif: {len(frames)} frames, {os.path.getsize(os.path.join(out, 'demo.gif')) // 1024} KB")
