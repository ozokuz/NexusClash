import re,sys; from pathlib import Path; from concurrent.futures import ThreadPoolExecutor
import render; from draw import I
from PIL import Image,ImageDraw
from io import BytesIO
IDEAS=Path(__file__).resolve().parents[3]; OUT=IDEAS/"concept-art/icons"; HERE=Path(__file__).parent
def slug(s): return "".join(c for c in s.lower().replace("é","e").replace("à","a").replace(" ","_").replace("-","_") if c.isalnum() or c=="_")
F={}
for sec in re.split(r"^### ",(IDEAS/"factions-and-heroes.md").read_text(),flags=re.M)[1:]:
    if k:=re.search(r"cards/(\w+)\.png",sec): F[k[1]]=re.findall(r"- \*\*(P|1|2|SP|S), (.+?):\*\*",sec)
bad=[(k,n) for k in F for _,n in F[k] if n not in I.get(k,{})]+[(k,n) for k in I for n in I[k] if n not in {b for _,b in F[k]}]
assert not bad,bad
J=[(k,s,n) for k in F for s,n in F[k]]; only=set(sys.argv[1:])
def go(j):
    k,s,n=j
    try: t=render.svg(k,n,I[k][n])
    except Exception as e: raise RuntimeError(f"{k} {n}: {e}")
    (OUT/k/f"{slug(n)}.svg").write_text(t); render.png(t,HERE/"png"/f"{k}__{slug(n)}.png")
if __name__=="__main__":
    (HERE/"png").mkdir(exist_ok=True)
    with ThreadPoolExecutor(10) as e: list(e.map(go,[j for j in J if not only or j[0] in only or j[2] in only]))
    for q in range(0 if only else 4): # The sheets need every icon.
        fs=list(F)[q*11:q*11+11] ; W=10; o=Image.new("RGB",(W*140,len(fs)*156),"#fff"); d=ImageDraw.Draw(o)
        for y,k in enumerate(fs):
            for x,(s,n) in enumerate(F[k]):
                o.paste(Image.open(HERE/"png"/f"{k}__{slug(n)}.png").convert("RGB").resize((138,138)),(x*140,y*156)); d.text((x*140+3,y*156+140),n[:24],fill="#000")
        o.save(HERE/f"all{q}.png")
    print(len(J))
