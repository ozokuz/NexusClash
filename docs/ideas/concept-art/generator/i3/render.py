"""Wraps the drawings as SVG: full-bleed backdrop, subject fitted inside a safe circle."""
import colorsys, math, random, re, subprocess
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
from kit import T
SAFE=22.5  # of the 32 half width
COL=dict(q.split(":") for q in """clankers:#1f6470 elarans:#274f96 tailwrights:#7a5230 sylvaren:#2c6b3c underkarn:#8a4b2a
snaggletooths:#4f6b26 unresting:#2d5a4e mycelate:#7b3a5c combhold:#93600f windhoof:#8b5a26 torrin:#5b6774 brineguard:#1c5b78 echoveil:#4a3564
facetborn:#2d6f92 cogwick:#7d5a1c gorrakai:#6b3420 blackquill:#2e3f5a gilded:#6d6a1e aeonshell:#4d6330 cinderhoard:#8a3a12 rimefolk:#3c76a0
pyrekin:#8f2f12 gelatinate:#2f7a4a silkbound:#51407c ninecourts:#8a4a63 masquerade:#6a2446 ratline:#a3432f tempestari:#35537f athenaeum:#5a4326
nullborn:#3c2465 larderfolk:#8a5a1c thistledown:#4f7f3a kilnborn:#8c4a22 lingering:#2c5560 somnari:#4a3b80 greyfall:#3f4a58 gambit:#3b3f4d
fablefolk:#7a4a1e monoliths:#7d3348 signal:#2b5a5e afterimage:#27558f registry:#701c2c""".split())
ACC={"tailwrights":"#d99a4e","underkarn":"#e8893c","unresting":"#7fd6a8","mycelate":"#a9d05a","torrin":"#e0a052","blackquill":"#7fa3d6","athenaeum":"#e2b45a",
 "greyfall":"#6cc3dd","gambit":"#d95a4c","lingering":"#8fe0cf","signal":"#6fdcc8","echoveil":"#a98cf0","gorrakai":"#e0603a","masquerade":"#e0608e","nullborn":"#a06cf0","silkbound":"#b08cf0"}
def hexv(h,s,v): return "#"+"".join(f"{round(c*255):02x}" for c in colorsys.hsv_to_rgb(h,min(1,s),min(1,v)))
def hsv(c): return colorsys.rgb_to_hsv(*[int(c[i:i+2],16)/255 for i in(1,3,5)])
def tones(k):
    h,s,v=hsv(ACC[k]) if k in ACC else hsv(COL[k])
    if k not in ACC: s,v=min(.62,s*.85+.06),.86
    t={n:("#"+a,"#"+b) for n,(a,b) in T.items() if n!="a"}; t["a"]=(hexv(h,s,v),hexv(h,s*1.15,v*.52)); return t
def mix(a,b,k): return "#"+"".join(f"{round(int(a[i:i+2],16)*(1-k)+int(b[i:i+2],16)*k):02x}" for i in(1,3,5))
def paint(k,body):
    t=tones(k); used=sorted(set(re.findall(r"url\(#(\w+)\)",body))); out=""
    for u in used:
        a,b=t[u[0]]
        if u.endswith("2"): a,b=mix(a,b,.62),mix(b,"#08090c",.35)
        else: b=mix(a,b,.72)
        out+=f'<linearGradient id="{u}" x1=".2" y1="0" x2=".7" y2="1"><stop offset="0" stop-color="{a}"/><stop offset="1" stop-color="{b}"/></linearGradient>'
    return out,re.sub(r"\{(\w)\}",lambda m:mix(*t[m[1]],.3),body)
def backdrop(k,name):
    h,s,v=hsv(COL[k]); rn=random.Random(k+name)
    a,b,c=hexv(h,s*.62,.36),hexv(h,s*.7,.17),hexv(h,s*.6,.07); acc=tones(k)["a"][0]
    d=f'<radialGradient id="bg" cx=".5" cy=".44" r=".74"><stop offset="0" stop-color="{a}"/><stop offset=".55" stop-color="{b}"/><stop offset="1" stop-color="{c}"/></radialGradient><radialGradient id="halo"><stop offset="0" stop-color="{acc}" stop-opacity=".34"/><stop offset="1" stop-color="{acc}" stop-opacity="0"/></radialGradient>'
    o='<rect width="64" height="64" fill="url(#bg)"/>'
    for _ in range(7):
        q=rn.uniform(0,6.28); w=rn.uniform(.12,.4); R=48; o+=f'<path d="M32 30L{32+R*math.cos(q):.0f} {30+R*math.sin(q):.0f}L{32+R*math.cos(q+w):.0f} {30+R*math.sin(q+w):.0f}Z" fill="{(c:=rn.choice(["#fff","#000"]))}" opacity="{rn.choice([".02",".03"] if c=="#fff" else [".07",".12"])}"/>'
    return d,o+'<circle cx="32" cy="31" r="25" fill="url(#halo)"/>'
def fit(k,body):
    d,b=paint(k,body)
    s=f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="-50 -50 100 100" width="200" height="200"><defs>{d}</defs>{b}</svg>'
    from io import BytesIO; from PIL import Image
    im=Image.open(BytesIO(subprocess.run(["rsvg-convert"],input=s.encode(),capture_output=True,check=True).stdout)).getchannel("A").point(lambda q:255 if q>40 else 0)
    x0,y0,x1,y1=im.getbbox(); cx,cy=(x0+x1)/2,(y0+y1)/2; px=im.load()
    p=[(x,y) for y in range(y0,y1) for x in range(x0,x1) if px[x,y] and (x in(x0,x1-1) or not px[x-1,y] or not px[min(199,x+1),y])]
    for st in(8,4,2,1,.5):  # walk the centre to the middle of the smallest circle round the drawing
        go=True
        while go:
            go=False; best=max(math.hypot(x-cx,y-cy) for x,y in p)
            for dx,dy in((st,0),(-st,0),(0,st),(0,-st)):
                r=max(math.hypot(x-cx-dx,y-cy-dy) for x,y in p)
                if r<best-1e-6: cx+=dx; cy+=dy; go=True; break
    r=max(math.hypot(x-cx,y-cy) for x,y in p)/2+.4; return d,b,SAFE/r,cx/2-50,cy/2-50
def svg(k,name,body):
    d,b,s,cx,cy=fit(k,body); d2,bg=backdrop(k,name)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="256" height="256"><defs>{d2}{d}</defs><g id="background">{bg}</g>'
            f'<g id="subject" transform="translate(32 32) scale({s:.3f}) translate({-cx:.2f} {-cy:.2f})">{b}</g></svg>')
def png(s,p,w=256): subprocess.run(["rsvg-convert","-w",str(w),"-o",str(p)],input=s.encode(),check=True)
