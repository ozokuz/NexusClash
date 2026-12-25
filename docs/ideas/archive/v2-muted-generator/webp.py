from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
from PIL import Image
import sys
def go(p):
    im=Image.open(p).convert("RGBA"); im.crop(im.getchannel("A").point(lambda a:255 if a>12 else 0).getbbox()).save(Path(sys.argv[2])/(p.stem+".webp"),quality=88,method=4)
if __name__=="__main__":
    with ProcessPoolExecutor(4) as e: print(len(list(e.map(go,Path(sys.argv[1]).glob("*.png")))))
