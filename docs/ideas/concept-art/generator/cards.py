"""One picture per Faction: Heroes, their Homes, other models and ability icons. Names come from the doc."""
import math,re,subprocess,sys,textwrap,unicodedata; from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
A=Path(__file__).parent; sys.path.insert(0,str(A/"i3")); import make
fp=subprocess.run(["fc-match","-f","%{file}","sans:bold"],capture_output=True,text=True).stdout
f=lambda z:ImageFont.truetype(fp,z)
words=lambda t:re.findall(r"[a-z0-9]+",unicodedata.normalize("NFKD",t).encode("ascii","ignore").decode().lower().replace("'",""))
COL=dict(re.findall(r"\b([a-z]+):(#[0-9a-f]{6})",(make.IDEAS/"site/build.py").read_text()))
order=re.findall(r"^def ([a-z]+_\w+)\(",(A/"build_models.py").read_text(),re.M)
def mask(im,z,passive):
    q=z*4; m=Image.new("L",(q,q)); d=ImageDraw.Draw(m)
    if passive: d.polygon([(q/2+q/2*math.sin(i*math.pi/3),q/2-q/2*math.cos(i*math.pi/3)) for i in range(6)],fill=255)
    else: d.rounded_rectangle((0,0,q-1,q-1),q//10,fill=255)
    return im.resize((z,z),3),m.resize((z,z),3)
W=1680; out=make.IDEAS/"concept-art/cards"
for sec in re.split(r"^### ",(make.IDEAS/"factions-and-heroes.md").read_text(),flags=re.M)[1:]:
    k=re.search(r"cards/(\w+)\.png",sec); 
    if not k: continue
    k=k[1]; title=re.sub(r"^\d+\. | \(.+$","",sec.split("\n")[0]); have=[n for n in order if n.startswith(k+"_")]
    homes=re.findall(r"- \*\*Home, (.+?):",sec); heroes=[h for h in re.findall(r"^\s+- \*\*([^*:]+)\*\*",sec,re.M)] if k not in("clankers","elarans") else re.findall(r"^- \*\*([^*:]+)\*\*,? ",sec,re.M)
    def find(n,home=False):
        r=[m for m in have if (set(m.split("_")[1:])==set(words(n))-({"the"} if home else set()) if home else set(m.split("_")[1:])<=set(words(n)))]
        assert len(r)==1,(k,n,r); have.remove(r[0]); return r[0],n
    hm=[find(n,True) for n in homes]; hs=[find(n) for n in heroes]; assert len(hm)==len(hs)==2,(k,heroes)
    pr=[(m,{"blackquill_crows_nest":"Crow's Nest"}.get(m) or " ".join(w if i and w in("and","in","under","of","the") else w.capitalize() for i,w in enumerate(m.split("_")[1:]))) for m in have]
    ms=[hs[0],hm[0],*pr,hm[1],hs[1]]; c=Image.new("RGB",(W,720),"#23262e"); d=ImageDraw.Draw(c)
    d.rectangle((0,0,W,58),fill=COL[k]); d.text((24,12),title,font=f(28),fill="#fff")
    cw=W//len(ms); sz=min(400,cw)
    for i,(m,n) in enumerate(ms):
        im=Image.open(A/"renders"/f"{m}.png").convert("RGBA").resize((sz,sz),3); c.paste(im,(i*cw+(cw-sz)//2,70+(400-sz)//2),im)
        d.text((i*cw+cw//2,488),n.split(",")[0],font=f(19 if len(n)<22 else 16),fill="#ece8dd",anchor="mm")
    d.line((24,512,W-24,512),fill="#454a57",width=2)
    z=112; g=(W//2-24)//5
    for i,(s,n) in enumerate(make.F[k]):
        x=(24 if i<5 else W//2)+(i%5)*g+g//2; im,m=mask(Image.open(A/"i3/png"/f"{k}__{make.slug(n)}.png").convert("RGB"),z,s.endswith("P"))
        c.paste(im,(x-z//2,530),m); d.multiline_text((x,678),textwrap.fill(n,15),font=f(16),fill="#ece8dd",anchor="mm",align="center")
    d.line((W//2,530,W//2,704),fill="#454a57",width=2)
    c.quantize(255).save(out/f"{k}.png",optimize=True); print(k,len(ms))
