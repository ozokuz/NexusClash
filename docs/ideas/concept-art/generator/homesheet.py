import sys;from pathlib import Path;from PIL import Image,ImageDraw
P=Path(sys.argv[1]);N=sys.argv[2:] or (P/"homes.txt").read_text().split()
for q in range(0,len(N),28):
    part=N[q:q+28];o=Image.new("RGB",(7*262,-(-len(part)//7)*276),"#59606e");d=ImageDraw.Draw(o)
    for i,n in enumerate(part):
        im=Image.open(P/"renders"/f"{n}.png").convert("RGBA").resize((260,260));o.paste(im,(i%7*262,i//7*276),im);d.text((i%7*262+4,i//7*276+262),n,fill="#fff")
    o.save(P/f"homes{q//28}.png")
