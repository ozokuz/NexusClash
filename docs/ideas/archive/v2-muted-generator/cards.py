import sys; from pathlib import Path
from PIL import Image, ImageDraw, ImageFont
import icons
A=Path(__file__).parent; order=__import__("re").findall(r'^def ((?:'+"|".join(icons.F)+r')_\w+)\(',(A/"build_models.py").read_text(),8)
T={"tailwrights":"Tailwrights","sylvaen":"Sylvaen","underkarn":"Underkarn","torrin":"Torrin","silkbound":"Silkbound","ratline":"Ratline Union","nullborn":"Nullborn","monoliths":"The Monoliths","afterimage":"Afterimage","gambit":"The Gambit","kilnborn":"Kilnborn","registry":"The Registry","gilded":"Gilded Mire","ninecourts":"Nine Courts","lingering":"The Lingering","signal":"The Quiet Signal"}
T={k:T.get(k,k.capitalize()) for k in icons.F}
N={"kings":"King's","yesterdays":"Yesterday's","tomorrows":"Tomorrow's"}
import subprocess
fp=subprocess.run(["fc-match","-f","%{file}","sans:bold"],capture_output=True,text=True).stdout
f=lambda z:ImageFont.truetype(fp,z)
out=icons.OUT.parent/"cards"; out.mkdir(exist_ok=True)
for k,(col,items) in icons.F.items():
    ms=[n for n in order if n.startswith(k)]; w=1280; c=Image.new("RGB",(w,690),"#262b38"); d=ImageDraw.Draw(c)
    d.rectangle((0,0,w,58),fill=col); d.text((24,12),T[k],font=f(28),fill="#fff")
    cw=w//len(ms); sz=min(400,cw-20)
    for i,n in enumerate(ms):
        im=Image.open(A/"renders"/f"{n}.png").convert("RGBA").resize((sz,sz),3)
        c.paste(im,(i*cw+(cw-sz)//2,66+(400-sz)//2),im)
        t={"foreman_01":"Foreman-01","tempest_tock":"Tempest Tock-Tock","thunder_uncle_bazhir":"Thunder-Uncle Bazhir","skarn_one_drum":"Skarn One-Drum","drop_turret":"Temporary Turret"}.get(n.split("_",1)[1]) or " ".join(N.get(x,x.capitalize() if x not in("and","in","under","of","the") or x==n.split("_")[1] else x) for x in n.split("_")[1:]); d.text((i*cw+cw//2,484),t,font=f(18),fill="#f6f1e3",anchor="mm")
    d.line((24,506,w-24,506),fill="#454d60",width=2)
    q=len(items); z=min(116,w//q-14)
    for i,(n,_,_p) in enumerate(items):
        x=i*w//q+w//q//2; im=Image.open(A/"ipng"/f"{k}__{icons.slug(n)}.png").convert("RGBA").resize((z,z),3)
        c.paste(im,(x-z//2,520+(116-z)//2),im); d.multiline_text((x,658),n if q<7 else __import__("textwrap").fill(n,14),font=f(16 if q<7 else 14),fill="#f6f1e3",anchor="mm",align="center")
    c.quantize(255).save(out/f"{k}.png",optimize=True)
    print(k,len(ms))
