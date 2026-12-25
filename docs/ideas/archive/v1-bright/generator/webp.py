from pathlib import Path
from PIL import Image
import sys
for p in Path(sys.argv[1]).glob("*.png"):
    im=Image.open(p).convert("RGBA"); im.crop(im.getchannel("A").point(lambda a:255 if a>12 else 0).getbbox()).save(Path(sys.argv[2])/(p.stem+".webp"),quality=88,method=6)
