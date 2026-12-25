"""Icon parts: angular shapes with a lit left half and a shaded right half. Centred on 0,0, about 36 units tall."""
import math, random
T={"b":("ddd3bd","8d816c"),"s":("bcc4ca","5d6873"),"i":("6f7780","333941"),"g":("cfa352","6e4c1e"),"r":("b5453a","5a1a1b"),
   "e":("f0a043","a83a14"),"w":("96704c","4a3222"),"l":("8ba35f","3d5230"),"c":("a9cad6","42697b"),"v":("a487cf","4b3570"),
   "k":("2a2c33","101116"),"y":("b9704c","6a3724"),"p":("c4ddd6","5b8580"),"a":("ACC1","ACC2"),"x":("0c0d11","0c0d11")}
f1=lambda v:f"{v:.1f}".rstrip("0").rstrip(".") if "." in f"{v:.1f}" else str(v)
def pts(s): v=[float(q) for q in s.split()]; return list(zip(v[::2],v[1::2]))
def dd(p,close=True): return "M"+"L".join(f"{f1(x)} {f1(y)}" for x,y in p)+("Z" if close else "")
OUT='stroke="#0b0c10" stroke-width=".8" stroke-linejoin="round"'
def path(d,t="b",o=1,line=True): return f'<path d="{d}" fill="url(#{t})" {OUT if line else ""}'+(f' opacity="{o}"' if o<1 else "")+'/>'
def P(s,t="b",o=1,line=True): return path(dd(pts(s)),t,o,line)
def S(s,t="b"):
    """Right half of a symmetrical shape, top to bottom."""
    h=pts(s); l=[(-x,y) for x,y in h]
    return path(dd(h+l[::-1]),t+"2")+path(dd([(0,h[0][1])]+l+[(0,h[-1][1])]),t,line=False)
def D(d,t="b",o=1): return path(d,t,o)
def L(d,t="x",w=1.4,o=1): return f'<path d="{d}" fill="none" stroke="url(#{t})" stroke-width="{w}" stroke-linejoin="miter"'+(f' opacity="{o}"' if o<1 else "")+'/>' if t!="x" else f'<path d="{d}" fill="none" stroke="#0c0d11" stroke-width="{w}" opacity="{o}"/>'
def ln(s,w,t="b"):
    d=dd(pts(s),False); return f'<path d="{d}" fill="none" stroke="#0b0c10" stroke-width="{w+1.5}" stroke-linejoin="round"/><path d="{d}" fill="none" stroke="{{{t}}}" stroke-width="{w}" stroke-linejoin="round"/>'
def O(x,y,r,t="b",ry=None,line=True): return f'<ellipse cx="{x}" cy="{y}" rx="{r}" ry="{ry or r}" fill="url(#{t})" {OUT if line else ""}/>'
def at(x,y,s=1,*c,r=0,fx=1,o=1): return f'<g transform="translate({x} {y}) rotate({r}) scale({f1(s*fx) if s*fx==round(s*fx,1) else round(s*fx,3)} {round(s,3)})"'+(f' opacity="{o}"' if o<1 else "")+'>'+"".join(c)+'</g>'
def poly(n,r,off=0,ry=None): return " ".join(f"{r*math.sin(i*2*math.pi/n+off):.1f} {-(ry or r)*math.cos(i*2*math.pi/n+off):.1f}" for i in range(n))
def around(n,r,fn,start=0,span=360): return "".join(at(r*math.sin(math.radians(q)),-r*math.cos(math.radians(q)),1,fn(i),r=q) for i in range(n) for q in [start+span*i/n])
# --- effects
def _curve(x1,y1,cx,cy,x2,y2,prof,n=16):
    a,b=[],[]
    for i in range(n+1):
        t=i/n; x=(1-t)**2*x1+2*t*(1-t)*cx+t*t*x2; y=(1-t)**2*y1+2*t*(1-t)*cy+t*t*y2
        dx=2*(1-t)*(cx-x1)+2*t*(x2-cx); dy=2*(1-t)*(cy-y1)+2*t*(y2-cy); m=math.hypot(dx,dy) or 1; w=prof(t)
        a.append((x-dy/m*w,y+dx/m*w)); b.append((x+dy/m*w,y-dx/m*w))
    return a,b,(x2,y2),math.atan2(dy,dx)
def slash(x1,y1,cx,cy,x2,y2,w=3,t="b",o=1):
    a,b,_,_=_curve(x1,y1,cx,cy,x2,y2,lambda q:w/2*math.sin(math.pi*q)**.8); return path(dd(a+b[::-1]),t,o)
def dart(x1,y1,cx,cy,x2,y2,w=4,t="a",o=1):
    """A streak that swells into a barbed point."""
    a,b,(x,y),q=_curve(x1,y1,cx,cy,x2,y2,lambda k:w/2*(.12+.6*k)); h=w*1.9
    p=lambda u,v:(x+u*math.cos(q)-v*math.sin(q),y+u*math.sin(q)+v*math.cos(q))
    return path(dd(a+[p(-h*.25,h*.62),p(h,0),p(-h*.25,-h*.62)]+b[::-1]),t,o)
def spike(n=9,r=16,k=.34,t="a",seed=1,ry=None):
    rn=random.Random(seed); p=[]
    for i in range(2*n):
        q=i*math.pi/n+rn.uniform(-.1,.1); u=(r*rn.uniform(.72,1.05) if i%2==0 else r*k); p.append((u*math.sin(q),-u*math.cos(q)*((ry or r)/r)))
    return path(dd(p),t)
def rays(n,r1,r2,w=2,t="a",start=0,span=360,o=1): return "".join(at(0,0,1,path(f"M0 {-r1}L{w} {-(r1+(r2-r1)*.35)}L0 {-r2}L{-w} {-(r1+(r2-r1)*.35)}Z",t,o),r=start+span*i/n) for i in range(n))
def arc(r,a1,a2,w=3,t="a",o=1,ry=None):
    k=(ry or r)/r; a,b=[],[]
    for i in range(25):
        q=math.radians(a1+(a2-a1)*i/24); h=w/2*math.sin(math.pi*i/24)**.55
        a.append(((r+h)*math.sin(q),-(r+h)*math.cos(q)*k)); b.append(((r-h)*math.sin(q),-(r-h)*math.cos(q)*k))
    return path(dd(a+b[::-1]),t,o)
def ring(r,w=2.4,t="a",ry=None,o=1): return f'<ellipse rx="{r}" ry="{ry or r}" fill="none" stroke="#0b0c10" stroke-width="{w+1.4}" opacity="{o}"/><ellipse rx="{r}" ry="{ry or r}" fill="none" stroke="{{{t}}}" stroke-width="{w}" opacity="{o}"/>'
def speed(t="a",n=3,l=14): return "".join(path(f"M{-l-(i%2)*4} {i*7-(n-1)*3.5}L0 {i*7-(n-1)*3.5-1.3}V{i*7-(n-1)*3.5+1.3}Z",t,line=False) for i in range(n))
def bolt(t="a"): return P("3 -19 -9 2 -1 2 -5 19 10 -5 2 -5 9 -19",t)
def crack(t="x",w=1.6): return L("M-2 -16L3 -8L-3 -1L4 6L0 16M3 -8L9 -11M-3 -1L-10 2M4 6L11 8",t,w)
def embers(t="e",n=7,r=16,seed=3):
    rn=random.Random(seed); return "".join(at(rn.uniform(-r,r),rn.uniform(-r,r),rn.uniform(.6,1.4),P("0 -2 1.4 0 0 2 -1.4 0",t,line=False)) for _ in range(n))
def smoke(t="s",o=1): return D("M-18 10L-15 1L-9 -1L-8 -9L0 -13L8 -10L10 -3L17 0L18 9L10 13H-12Z",t,o)+L("M-9 -1L-4 3M8 -10L4 -4L8 0M-3 8L4 6",w=1.1,o=.7)
def wisp(t="p"): return D("M0 18C-10 10 4 4 -3 -4C-8 -10 2 -12 -1 -19C10 -12 2 -7 6 0C10 8 0 10 0 18Z",t)
# --- people
def man(t="b"): return S("0 -18 2.4 -17.4 3 -14.5 1.7 -11.6 6 -10 7.6 -7 8.4 2 6 2.6 4.9 -4 4.4 2 5.4 18 1.8 18 .4 5",t)
def run(t="b"): return ln("3 -10 -1 1",5.5,t)+ln("-1 1 6 6 4 15",3.6,t)+ln("-1 1 -7 7 -15 6",3.6,t)+ln("3 -10 9 -4 14 -8",2.8,t)+ln("2 -10 -5 -7 -8 0",2.8,t)+P("3 -19 7 -18 8 -14 5 -12 2 -14",t)
def bust(t="i",h="s",g="a"): return S("0 -2 7 -2 16 3 18 17 0 17",t)+S("0 -18 5 -17 8 -11 7.5 -2 4 2 0 3",h)+S("0 -9 6 -10.5 5.4 -7.6 1.4 -6.6 1.2 1 0 1","x")+P("-5 -9 -1.6 -8 -5 -7.6",g,line=False)+P("5 -9 1.6 -8 5 -7.6",g,line=False)
def hood(t="v",g="a"): return S("0 -19 6 -14 9 -5 9 1 18 8 19 18 0 18",t)+S("0 -12 4 -9 5.6 -3 4 3 0 6","x")+P("-4 -4 -1.4 -2.6 -4 -2.2",g,line=False)+P("4 -4 1.4 -2.6 4 -2.2",g,line=False)
def robot(t="s",g="a"): return S("0 -16 7 -16 8 -7 5 -5 5 -3 13 -3 17 2 17 14 12 14 11 6 10 16 0 16",t)+S("0 -13 5 -13 5 -9.5 0 -9.5","x")+S("0 -12.4 4 -12.4 4 -10.4 0 -10.4",g)+S("0 2 5 2 4 9 0 9","i")
def helm(t="s",g="a"): return S("0 -18 8 -15 11 -6 11 6 7 15 0 18",t)+S("0 -5 9 -7 8 -3 1.6 -1.5 1.4 12 0 12","x")+S("0 -18 1.4 -18 1.4 -7 0 -7","g")
def skull(t="b",g="x"): return S("0 -17 9 -15 13 -7 12 2 8 6 8 13 0 14",t)+P("-10 -4 -3 -3 -3.6 3 -8 4",g)+P("10 -4 3 -3 3.6 3 8 4",g)+S("0 4 1.8 8 0 8","x")+L("M-4.5 9V13.5M-1.5 10V14M1.5 10V14M4.5 9V13.5",w=1.1)
def crown(t="g"): return S("0 -12 4 -1 9 -5 9.5 1 16 -9 13 10 0 10",t)+S("0 5 13.6 5 13 10 0 10","i")+S("0 0 2.4 3 0 6","a")
def mask(t="b"): return S("0 -15 8 -15 14 -11 12 4 6 14 0 18",t)+P("-10 -6 -3 -3 -4 -1 -9 -2","x")+P("10 -6 3 -3 4 -1 9 -2","x")+S("0 7 6 5 3 9 0 9.6","x")
# --- beasts
def wolf(t="i",g="a"): return S("0 -8 5 -10 10 -19 13 -6 14 2 9 7 5 15 0 18",t)+P("-9 -2 -3.4 2 -8 2.4",g)+P("9 -2 3.4 2 8 2.4",g)+S("0 9 3 10 1.4 14 0 14","x")+L("M-14 2L-5 6M14 2L5 6M0 -8V4",w=1)
def jaws(t="b"): return P("-18 -12 18 -12 14 -5 11 2 8 -5 4 3 0 -5 -4 3 -8 -5 -11 2 -14 -5",t)+P("-16 14 16 14 13 8 9 1 6 8 2 0 -2 8 -6 0 -9 8 -12 3",t)
def cat(t="i",g="a"): return S("0 -9 5 -10 12 -19 14 -5 12 4 6 11 0 13",t)+P("-10 -3 -3 1 -8 2",g)+P("10 -3 3 1 8 2",g)+S("0 4 2 4 0 7","x")+L("M-6 7L-17 5M-6 9L-16 11M6 7L17 5M6 9L16 11",w=1)
def hare(t="b",g="r"): return S("0 -5 2.4 -6 3 -20 7 -19 7.6 -7 9 0 7 9 0 14",t)+P("-7.4 0 -3 2.4 -6.6 4",g)+P("7.4 0 3 2.4 6.6 4",g)+S("0 7 2 7 0 10","x")+S("4 -9 4.6 -17 5.8 -16 6 -9","r")
def owl(t="w",g="g"): return S("0 -12 6 -13 13 -18 14 -4 12 9 6 16 0 18",t)+at(-6,-3,1,O(0,0,5,"b"),O(0,0,2.8,g),O(0,0,1.4,"x"))+at(6,-3,1,O(0,0,5,"b"),O(0,0,2.8,g),O(0,0,1.4,"x"))+S("0 -2 2.2 1 0 7","g")+P("-14 -10 0 -5 14 -10 0 -7","x")
def bat(t="k",g="a"): return S("0 -5 2 -10 3.4 -5 6 -4 13 -12 26 -10 21 -4 22 3 16 1 13 7 8 3 4 9 0 14",t)+P("-2.4 -3 -.6 -2 -2 -1.6",g,line=False)+P("2.4 -3 .6 -2 2 -1.6",g,line=False)+L("M6 -4L13 7M10 -6L22 3",w=.9)+L("M-6 -4L-13 7M-10 -6L-22 3",w=.9)
def crow(t="k",g="a"): return P("20 -4 13 -7 9 -4 2 -6 -6 -18 -16 -20 -13 -14 -17 -13 -11 -8 -14 -6 -6 0 -18 8 -10 8 -12 12 -2 8 7 6 12 1 14 -3",t)+P("-6 -18 2 -6 -2 0 -10 -8",t+"2",line=False)+P("13 -5.4 11 -4.4 13 -4",g,line=False)
def dragon(t="r",g="e"): return P("-16 14 -14 2 -6 -7 -14 -9 -8 -12 -14 -17 -2 -13 2 -10 8 -7 17 -3 19 1 9 3 18 6 15 9 4 10 -2 18",t)+P("1 -4 6 -3 2 -1",g)+P("9 3 11 6 12.4 2.8 14.4 5.6 16 2.6","b")+L("M-10 6L-4 2M-9 12L-2 7",w=1.1)
def bee(t="g",g="c"): return P("-3 -4 -19 -14 -20 -5 -10 1 -3 0",g,.8)+P("3 -4 19 -14 20 -5 10 1 3 0",g,.8)+S("0 -14 4 -11 4 -7 7 -2 6 8 0 18",t)+S("0 -1 7 -2 7 2 0 3","x")+S("0 7 6.2 6 5 10 0 11","x")+L("M-2 -13L-6 -18M2 -13L6 -18",w=1.4)
def spider(t="k",g="a"): return "".join(L(f"M{s*4} {y}L{s*13} {y-k}L{s*q} {y+z}","i",2.2) for s in(1,-1) for y,k,q,z in((-3,11,17,-19),(-1,6,20,-2),(2,-1,20,14),(4,-6,14,19)))+S("0 -9 4 -7 4 -3 8 4 5 13 0 16",t)+S("0 3 3 8 0 12",g)+P("-3 -6 -.8 -5 -2.6 -4",g,line=False)+P("3 -6 .8 -5 2.6 -4",g,line=False)
def horse(t="w"): return P("-12 18 -10 2 -5 -8 -4 -18 0 -13 7 -9 16 1 14 7 9 7 4 3 3 9 7 18",t)+P("-12 18 -16 6 -13 -6 -6 -15 -5 -8 -10 2",t+"2")+P("4 -7 8 -5 4 -4","x")+L("M14 4L10 3",w=1.1)
def rat(t="i",g="r"): return P("-20 10 -14 0 -4 -6 5 -8 8 -13 12 -8 20 0 14 4 8 5 9 10 4 10 2 6 -8 7 -7 11 -12 11 -14 8",t)+P("10 -5 14 -3 10 -2",g)+L("M-14 9Q-24 14 -20 -4","y",2)
def shell(t="l"): return D("M-20 8L-17 -4L-9 -13H9L17 -4L20 8L12 12H-12Z",t)+L("M-9 -13L-6 -3H6L9 -13M-6 -3L-10 8M6 -3L10 8M-17 -4L-6 -3M17 -4L6 -3",w=1.5)
def pawprint(t="b"): return S("0 0 6 2 9 9 5 13 0 11",t)+"".join(at(x,y,1,P("0 -5 3 -1 1.6 4 -1.6 4 -3 -1",t),r=r) for x,y,r in((-11,-1,-25),(-4.4,-8,-8),(4.4,-8,8),(11,-1,25)))
def tentacle(t="a"): return D("M-10 18C-16 2 -2 -2 2 -8C5 -14 -3 -17 -6 -12C-6 -20 10 -21 10 -9C10 0 2 4 6 18Z",t)+"".join(O(x,y,1.5,"b") for x,y in((4,-1),(1,5),(1,11)))
# --- hands and body
def fist(t="b"): return P("-11 -8 -8 -12 -4 -10 -1 -13 3 -11 7 -12 11 -8 12 2 7 9 7 18 -7 18 -7 9 -12 3",t)+L("M-5 -9V-1M1 -11V-1M6 -11V-1M-11 0H4L6 4L-3 6",w=1.5)
def palm(t="b"): return P("-7 18 -8 7 -16 -2 -14 -6 -7 -1 -8 -14 -5 -15 -3 -4 -2 -18 1.6 -18 2 -4 5 -15 8 -14 7 -2 11 -8 13.6 -6 9 8 7 18",t)+L("M-5 6L6 3M-3 10L6 8",w=1.1)
def claw(t="b"): return P("-6 -18 6 -18 7 -8 14 -3 17 10 12 4 9 1 9 6 9 17 5 7 3 2 2 7 0 18 -3 7 -3 2 -6 5 -9 14 -10 4 -8 -4 -13 -1 -17 6 -15 -4 -7 -9",t)
def heart(t="r"): return S("0 -9 5 -15 12 -13 15 -6 12 3 0 17",t)
def eye(t="b",g="a"): return D("M-19 0L-8 -9H8L19 0L8 9H-8Z",t)+O(0,0,7.5,g)+P("0 -6.4 2.2 0 0 6.4 -2.2 0","x")
def ear(t="b"): return P("-6 -14 2 -18 11 -13 13 -3 8 4 5 14 -2 18 -7 13 -5 5 -10 -4",t)+L("M-3 -8L2 -12L8 -8L8 -3L3 2L1 9M-1 -4L3 -5L2 0",w=1.7)
def bone(t="b"): return P("-16 11 -12 15 -8 13 -8 9 9 -8 13 -8 15 -12 11 -16 7 -13 7 -9 -9 8 -14 7",t)
def claws(t="r"): return "".join(slash(-14+i*9,-17+i*2,-4+i*9,-2,-13+i*9,17-i*2,4,t) for i in range(4))
# --- arms
def sword(t="s"): return S("0 -21 2.6 -16 2.2 7 0 7",t)+S("0 7 8 6 7 10 0 10","g")+S("0 10 1.5 10 1.5 17 0 17","w")+S("0 16 2.4 18 0 21","g")
def sabre(t="s"): return D("M-2 9C2 -4 1 -14 -7 -21C6 -17 9 -3 3 9Z",t)+P("-5 8 6 8 8 11 -5 11","g")+P("-1 11 3 11 2 19 -2 19","w")
def dagger(t="s"): return S("0 -17 3 -9 2.2 4 0 4",t)+S("0 4 5.6 4 4.6 7 0 7","g")+S("0 7 1.6 7 1.3 15 0 16","w")
def axe(t="s"): return S("0 -17 1.5 -17 1.5 20 0 20","w")+P("1.4 -14 8 -18 14 -14 15 -4 9 1 1.4 -5",t)+P("-1.4 -13 -7 -11 -7 -7 -1.4 -6",t+"2")
def hammer(t="s"): return S("0 -6 1.8 -6 1.8 20 0 20","w")+S("0 -18 10 -18 14 -14 14 -9 10 -5 0 -5",t)+S("0 -18 3 -18 3 -5 0 -5","g")
def lance(t="s"): return S("0 -24 2.4 -14 1 -12 1 22 0 22","w")+S("0 -25 3.2 -14 0 -11",t)
def spear(t="s"): return lance(t)
def bow(t="w"): return D("M4 -21C-12 -15 -12 15 4 21C-6 12 -6 -12 4 -21Z",t)+L("M4 -20V20","b",1)
def arrow(t="b"): return S("0 -12 .9 -12 .9 17 0 17","w")+S("0 -21 4 -11 0 -13",t)+S("0 11 4 15 4 21 0 17","a")
def xbow(t="w"): return S("0 -12 2.6 -12 2.6 19 0 19",t)+D("M-18 -2C-12 -12 -6 -13 0 -13C6 -13 12 -12 18 -2C10 -8 6 -9 0 -9C-6 -9 -10 -8 -18 -2Z","s")+L("M-17 -3L0 3L17 -3","b",1)+S("0 -21 2.4 -15 0 -13","b")
def shield(t="s",m="g"): return S("0 -18 14 -14 14 1 9 12 0 19",m)+S("0 -14 10.6 -11 10.6 1 7 9.6 0 15",t)
def bomb(t="k"): return D("M-12 5L-9 -4L-1 -8L8 -5L12 4L9 13L0 17L-9 13Z",t)+P("-2 -8 4 -10 6 -6 2 -5","i")+L("M4 -9Q9 -18 14 -13","w",1.8)+at(15,-14,.45,spike(7,14,.35,"e"))+P("-8 2 -5 -3 -2 -4 -5 3","s",.5,False)
def rocket(t="s"): return S("0 -19 4 -12 4 8 0 8",t)+S("0 -19 4 -12 0 -12","r")+S("4 0 9 8 9 12 4 8","i")+S("0 9 3 9 0 20","e")
def turret(t="s"): return S("0 4 9 4 14 17 0 17","i")+S("0 -8 9 -7 11 4 0 5",t)+P("-3 -6 -3 -9 16 -16 18 -11 3 -4","i")+P("-6 -3 -1 -3 -1 0 -6 0","a")
def saw(t="s"): return P("-19 4 -16 -4 16 -9 19 -3 16 -1.4 14 .6 11 -.6 9 1.6 6 .4 4 2.6 1 1.4 -1 3.6 -4 2.4 -6 4.6 -9 3.4 -11 5.6 -14 4.4",t)+P("-20 -8 -13 -6 -13 6 -19 8 -22 1","w")
def pick(t="s"): return S("0 -12 1.6 -12 1.6 20 0 20","w")+S("0 -17 8 -15 19 -5 8 -9.6 0 -10",t)
def anvil(t="i"): return P("-20 -8 -8 -10 15 -10 15 -4 8 0 6 5 11 11 -9 11 -4 5 -5 0 -13 -3",t)
def trap(t="s"): return D("M-20 2C-16 -14 16 -14 20 2L16 5L13 -1L10 4L6 -4L3 3L-1 -5L-4 3L-8 -3L-11 4L-14 -1L-16 5Z",t)+D("M-20 8L-16 6L-13 12L-10 6L-6 13L-3 6L1 13L4 6L8 13L11 6L14 12L17 6L20 8C16 21 -16 21 -20 8Z","i")
def caltrop(t="s"): return P("0 -13 2.6 -1 13 7 1.4 4 0 6 -1.4 4 -13 7 -2.6 -1",t)+P("0 1 2.4 3 0 12 -2.4 3",t+"2")
# --- objects
def gear(t="g",n=9,r=13,hole="x"):
    p=[]
    for i in range(n):
        for k,q in((r,-.42),(r+4.5,-.24),(r+4.5,.24),(r,.42)): a=(i+q)*2*math.pi/n; p.append((k*math.sin(a),-k*math.cos(a)))
    return path(dd(p),t)+O(0,0,r*.68,t+"2")+O(0,0,r*.36,hole)
def wrench(t="s"): return P("-3 18 -3 -4 -8 -9 -8 -16 -3 -19 -3 -12 3 -12 3 -19 8 -16 8 -9 3 -4 3 18 0 20",t)
def lever(): return P("-13 18 -10 9 10 9 13 18","i")+at(0,9,1,S("0 -24 1.8 -24 1.8 0 0 0","s"),O(0,-25,4,"r"),r=32)
def glass(t="a"): return S("0 -18 11 -18 11 -15 0 -15","g")+S("0 15 11 15 11 18 0 18","g")+S("0 -15 9 -15 8 -8 1.4 0 8 8 9 15 0 15","c")+S("0 -7 6 -7 .8 -1 .5 9 6 14.6 0 14.6",t)
def watch(t="g"): return O(0,3,15,t)+O(0,3,11.5,"b")+S("0 -18 3 -17 2.4 -11 0 -11",t)+"".join(at(0,3,1,L("M0 -10.5V-8.5",w=1.3),r=30*i) for i in range(12))+P("-1 3 0 -6 1 3","x")+P("0 2 7 6 0 4.4","x")
def chain(t="s",n=3): return "".join(at(0,(i-(n-1)/2)*10,1,ring(4.2,2.4,t,6.5) if i%2==0 else ln("0 -6 0 6",2.8,t)) for i in range(n))
def shackle(t="s"): return at(-9,4,1,ring(7,3.4,t))+at(9,4,1,ring(7,3.4,t))+ln("-4 -2 0 -7 4 -2",2.6,"i")
def lock(t="g"): return at(0,-6,1,ring(6.4,3,"s",8))+S("0 -5 11 -5 11 13 0 16",t)+S("0 1 2.6 3 1.4 10 0 10","x")
def cage(t="a"): return L("M-12 -12V16M-6 -15V17M0 -17V18M6 -15V17M12 -12V16",t,2.4)+S("0 -20 13 -13 13 -10 0 -14",t)+S("0 14 14 12 14 17 0 20",t)
def bell(t="g"): return S("0 -17 3 -16 8 -9 9 5 14 11 0 11",t)+S("0 11 3.6 11 0 17","i")
def drum(t="r"): return D("M-16 -5V9C-12 16 12 16 16 9V-5Z",t)+O(0,-5,16,"b",6)+L("M-16 -1L-9 13L-2 2L5 14L12 2L16 8","g",1.5)
def horn(t="g"): return D("M-18 6C-6 8 6 2 10 -14L20 0C10 14 -6 17 -18 11Z",t)+L("M-9 8L-8 14M0 5L4 12M6 -2L13 6",w=1.3)
def banner(t="a"): return ln("-10 -20 -10 21",2,"w")+P("-9 -18 14 -16 9 -9 15 -1 -9 1",t)+P("-1 -13 3 -9 -1 -4 -5 -9","b")
def standard(t="a"): return ln("0 -21 0 21",2,"w")+S("0 -15 11 -15 11 10 5 6 0 13",t)+S("0 -17 13 -17 13 -14.6 0 -14.6","g")
def scroll(t="b"): return P("-11 -15 11 -15 11 15 -11 15",t)+S("0 -19 14 -19 14 -14 0 -14","w")+S("0 14 14 14 14 19 0 19","w")+L("M-7 -9H7M-7 -4H7M-7 1H4M-7 6H7",w=1.3)
def deed(t="b"): return P("-12 -18 9 -18 13 -13 12 16 5 14 0 17 -6 14 -12 17",t)+L("M-7 -11H7M-7 -6H7M-7 -1H7M-7 4H1",w=1.3)+at(6,8,.4,S("0 0 8 0 9 22 0 17","r"),spike(12,14,.8,"r"))
def book(t="r"): return P("0 -11 -8 -15 -20 -13 -20 11 -8 9 0 13",t)+P("0 -11 8 -15 20 -13 20 11 8 9 0 13",t+"2")+P("0 -12 -8 -16 -17 -14.6 -17 7.4 -8 6 0 9","b")+P("0 -12 8 -16 17 -14.6 17 7.4 8 6 0 9","b2")+L("M-14 -9L-4 -8M-14 -4L-4 -3M-14 1L-4 2M14 -9L4 -8M14 -4L4 -3",w=1.1)
def tome(t="r"): return P("-12 -18 11 -18 13 -16 13 18 -12 18",t)+P("-12 -18 -8 -18 -8 18 -12 18",t+"2")+S("0 -10 6 -3 0 5","g")+L("M-6 -14H11M-6 14H11","g",1.2)
def quill(t="b"): return D("M-12 18C-9 2 -2 -12 13 -20C16 -8 8 4 -6 8Z",t)+L("M-12 19L9 -15",w=1.2)+L("M-2 2L6 0M1 -4L10 -6",w=1)
def coin(t="g"): return O(0,0,14,t)+O(0,0,10.6,t+"2")+S("0 -7 4.6 0 0 7",t)
def coins(): return "".join(at(x,y,1,D("M-9 -1V3C-6 7 6 7 9 3V-1Z","g2"),O(0,-1,9,"g",3.6)) for x,y in((-9,12),(9,12),(-9,6.5),(9,6.5),(-9,1),(0,16),(0,10.5),(0,5)))
def chest(t="w"): return P("-17 -2 17 -2 16 14 -16 14",t)+D("M-17 -4L-14 -13H14L17 -4Z",t)+L("M-10 -13L-11 14M10 -13L11 14","g",2.4)+S("0 -6 3.4 -6 3 2 0 4","g")
def sack(t="w"): return D("M-5 -11L-9 -17L0 -15L9 -17L5 -11C16 -3 17 14 11 17H-11C-17 14 -16 -3 -5 -11Z",t)+L("M-6 -11H6M-4 -8L-8 4M5 -7L9 5",w=1.5)
def crate(t="w"): return P("-14 -13 14 -13 14 14 -14 14",t)+P("-10 -9 10 -9 10 10 -10 10",t+"2")+ln("-9 9 9 -8",2.6,t)+L("M-14 -13L-10 -9M14 -13L10 -9M-14 14L-10 10M14 14L10 10",w=1)
def barrel(t="w"): return D("M-9 -17H9C15 -6 15 6 9 17H-9C-15 6 -15 -6 -9 -17Z",t)+L("M-4 -17C-7 -6 -7 6 -4 17M4 -17C7 -6 7 6 4 17",w=1.1)+L("M-12 -10H12M-12 10H12","s",2.8)
def pot(t="i"): return D("M-15 -6H15C19 6 12 16 6 17H-6C-12 16 -19 6 -15 -6Z",t)+D("M-18 -10H18V-5H-18Z",t+"2")+O(0,-9.4,14,"e",2.6)
def lantern(t="e"): return S("0 -14 7 -9 9 -6 0 -6","i")+S("0 -6 7 -6 8 9 0 9",t)+S("0 9 10 9 9 14 0 14","i")+L("M-7.6 -6L-8 9M7.6 -6L8 9M0 -6V9",w=1.4)+at(0,-15,1,ring(3.6,1.6,"i"))
def lamp(t="g"): return D("M-20 -4L-12 -2C-8 -8 6 -8 10 -2L18 -7L20 -1L10 6C6 12 -8 12 -13 5Z",t)+S("0 -13 2 -10 5 -7 0 -7",t)+S("0 9 6 12 8 16 0 16",t)
def candle(): return S("0 -4 4 -3 4 14 0 14","b")+S("0 14 10 13 8 18 0 18","g")+at(0,-11,.45,flame())
def mirror(t="g"): return O(0,-4,12,t,15)+O(0,-4,9,"c",12)+P("-5 -9 1 -14 4 -13 -6 0","b",.6,False)+S("0 11 3 11 2.4 20 0 21",t)
def die(t="b"): return P("0 -17 15 -9 0 -1 -15 -9",t)+P("-15 -9 0 -1 0 17 -15 8",t)+P("15 -9 0 -1 0 17 15 8",t+"2")+O(0,-9,2.6,"x",1.6)+O(-10,-1,1.7,"x",2.4)+O(-5,8,1.7,"x",2.4)+O(8,4,1.8,"x",2.5)
def cards(): return "".join(at(x,y,1,P("-8 -13 8 -13 8 13 -8 13",t),P("-5.6 -10 5.6 -10 5.6 10 -5.6 10","x",1,False) if q else "",q,r=r) for x,y,r,t,q in((-9,2,-18,"b2",""),(9,2,18,"b2",""),(0,-2,0,"g",at(0,0,.4,eye()))))
def urn(t="y"): return S("0 -17 8 -17 8 -13 5 -12 6 -8 13 -1 12 8 6 17 0 17",t)+S("0 -2 13 -2 13 1 0 1",t+"2")
def train(t="i",g="e"): return S("0 -17 9 -15 14 -6 14 8 0 8",t)+S("0 -13 6 -11 8 -5 5 2 0 3",t+"2")+S("0 -9 3.6 -6 0 -3",g)+S("0 8 15 8 18 16 0 19","s")+L("M-6 9L-9 17M0 9V18M6 9L9 17",w=1.3)
def wheel(t="w"): return ring(14,4,t)+"".join(at(0,0,1,ln("0 -13 0 13",2.2,t),r=45*i) for i in range(4))+O(0,0,4,"s")
def cart(t="w"): return P("-18 -9 18 -9 14 6 -14 6",t)+L("M-17 -4H17M-16 1H16",w=1.2)+ln("16 -6 25 -12",2,t)+at(-8,9,.45,wheel("w"))+at(8,9,.45,wheel("w"))
def tent(t="y"): return S("0 -17 19 14 0 14",t)+S("0 -9 5 14 0 14","x")+L("M-3 -21L3 -14M3 -21L-3 -14","w",1.8)
def house(t="s",g="e"): return S("0 -17 17 -3 13 -3 13 15 0 15",t)+S("0 -18 19 -3 16 0 0 -13","i")+S("0 2 4 4 4 15 0 15",g)
def tower(t="s",g="e"): return S("0 -19 3 -19 3 -15 6 -15 6 -19 11 -19 11 -10 8 -7 10 17 0 17",t)+S("0 -5 2 -3 2 3 0 3",g)+S("0 8 3.4 10 3.4 17 0 17","x")
def hall(t="s"): return S("0 -18 20 -6 20 -2 0 -2",t)+"".join(P(f"{x-2.4} -2 {x+2.4} -2 {x+2} 13 {x-2} 13",t if x<0 else t+"2") for x in(-14,-5,5,14))+S("0 13 20 13 20 18 0 18",t)
def wall(t="s"): return P("-20 -12 -12 -12 -12 -8 -4 -8 -4 -12 4 -12 4 -8 12 -8 12 -12 20 -12 20 14 -20 14",t)+L("M-20 -2H20M-20 6H20M-10 -8V-2M8 -8V-2M-2 -2V6M14 -2V6M-13 6V14M4 6V14",w=1.3)
def gate(t="w"): return S("0 -18 9 -15 14 -8 14 17 0 17","s")+S("0 -13 6.4 -11 10 -6 10 17 0 17",t)+L("M0 -13V17M-5 -11V17M5 -11V17",w=1.1)+L("M-10 -2H10M-10 9H10","i",2.4)
def door(t="x"): return S("0 -18 9 -15 14 -8 14 17 0 17","s")+S("0 -13 6.4 -11 10 -6 10 17 0 17",t)
def portal(t="a"): return O(0,0,12,t,19)+O(0,0,8.6,"x",15)+arc(6,200,430,2.4,t,ry=11)+arc(3,30,250,1.8,t,ry=6)
def grave(t="s"): return D("M-11 16V-8L-6 -16H6L11 -8V16Z",t)+L("M-6 -7H6M-6 -2H6M-4 3H4",w=1.4)+P("-18 18 -14 13 14 13 18 18","w")
def basket(t="w"): return L("M-12 -2C-12 -22 12 -22 12 -2",t,3)+P("-16 -3 16 -3 11 15 -11 15",t)+L("M-15 2L14 2M-13 8L12 8M-8 -3L-6 15M0 -3V15M8 -3L6 15",w=1.2)
def web(t="p",r=19,w=1.3):
    q=lambda i,k:(r*k*math.cos(i*math.pi/4+.3),r*k*math.sin(i*math.pi/4+.3)); s=""
    for i in range(8):
        x,y=q(i,1); s+=f"M0 0L{x:.1f} {y:.1f}"
        for k in(.35,.65,.93): a,b,c=q(i,k),q(i+.5,k*.8),q(i+1,k); s+=f"M{a[0]:.1f} {a[1]:.1f}Q{b[0]:.1f} {b[1]:.1f} {c[0]:.1f} {c[1]:.1f}"
    return L(s,t,w)
def cocoon(t="p"): return S("0 -19 5 -15 8 -5 7 8 3 17 0 19",t)+L("M-7 -9L6 -13M-8 -3L8 -8M-8 3L8 -2M-7 9L8 4M-5 14L6 10",w=1.1)
def magnet(t="r"): return D("M-15 -4C-15 24 15 24 15 -4H7C7 12 -7 12 -7 -4Z",t)+P("-15 -4 -7 -4 -7 -12 -15 -12","s")+P("15 -4 7 -4 7 -12 15 -12","s2")
def bottle(t="a"): return S("0 -18 3 -18 3 -9 10 -1 10 13 7 17 0 17","c")+S("0 2 10 2 10 13 7 17 0 17",t)+S("0 -20 3.6 -20 3.6 -16 0 -16","w")
def tv(t="i",g="a"): return P("-18 -10 18 -10 18 14 -18 14",t)+P("-14 -6.6 9 -6.6 9 10.4 -14 10.4",g)+L("M0 -10L-9 -20M0 -10L9 -20","s",1.6)+O(13.6,-3,1.8,"g")+O(13.6,3,1.8,"g")+L("M-14 -2H9M-14 2H9M-14 6H9",w=.8,o=.6)
def mast(t="s"): return L("M0 -16L-9 18M0 -16L9 18M-3 -5H3M-5.4 4H5.4L-7 12M-5.4 4L7 12",t,2)+O(0,-17,2.6,"r")
def reel(t="i"): return O(0,0,17,t)+"".join(at(0,0,1,O(0,-10,4,"x"),r=60*i) for i in range(6))+O(0,0,3,"a")
def pawn(t="b"): return O(0,-11,5.6,t)+S("0 -6 5 -5 3 -2 4 5 8 11 0 11",t)+S("0 11 10 11 11 17 0 17",t)
def rook(t="b"): return S("0 -14 3 -14 3 -17 8 -17 8 -8 5 -6 6 8 10 11 0 11",t)+S("0 11 11 11 12 17 0 17",t)
def queen(t="i"): return S("0 -21 1.6 -19 1 -16 4 -10 6 -16 8 -15 5 -6 7 -4 3 -3 5 8 9 11 0 11",t)+S("0 11 11 11 12 17 0 17",t)
def king(t="i"): return S("0 -21 1.2 -21 1.2 -19 3.4 -19 3.4 -17 1.2 -17 1.2 -14 6 -12 4 -4 6 -2 3 -1 5 8 9 11 0 11",t)+S("0 11 11 11 12 17 0 17",t)
def rope(t="w"): return D("M6 4C14 -8 10 -18 20 -20C14 -14 18 -4 9 6Z",t)+at(-4,8,1,ring(14,2.6,t,6))
def bed(t="w"): return P("-19 -10 -16 -10 -16 0 16 0 16 -4 19 -4 19 9 -19 9",t)+P("-15 -5 -6 -5 -6 0 -15 0","b")+P("-6 -4 16 -2 16 2 -6 2","a")
def spool(t="p"): return S("0 -15 10 -15 7 -10 0 -10","w")+S("0 -10 6 -10 9 0 6 10 0 10",t)+S("0 10 7 10 10 15 0 15","w")+L("M-7 -5L7 -7M-8 0L8 -2M-7 5L8 3",w=1)
def bench(t="w"): return P("-18 -4 18 -4 18 0 -18 0",t)+P("-14 0 -10 0 -12 15 -16 15",t+"2")+P("14 0 10 0 12 15 16 15",t+"2")
# --- nature
def pine(t="l"): return S("0 12 2 12 2 19 0 19","w")+S("0 -20 6 -8 3.4 -8 9 2 5 2 12 13 0 13",t)
def tree(t="l"): return P("-3 19 -2 6 -9 -1 -7 -2 -1 2 0 -6 2 2 8 -3 9 -1 2 6 4 19","w")+D("M-16 -4L-13 -13L-4 -20L6 -19L15 -12L17 -3L10 2L3 -2L-4 2L-10 1Z",t)+L("M-13 -13L-5 -8L-8 -2M6 -19L4 -10L12 -6M-5 -8L4 -10",w=1)
def dead(t="w"): return P("-4 19 -2 6 -4 -1 -13 -8 -14 -14 -11 -10 -5 -6 -7 -17 -5 -18 -2 -7 1 -19 3 -19 2 -6 8 -12 9 -18 11 -13 8 -8 15 -10 6 -2 3 3 5 19",t)
def leaf(t="l"): return D("M0 18C-13 8 -11 -8 0 -19C11 -8 13 8 0 18Z",t)+L("M0 18V-13M0 8L-6 2M0 8L6 2M0 0L-5 -5M0 0L5 -5",w=1.1)
def thorn(t="l"): return D("M-20 10C-8 14 -10 -8 2 -6C12 -4 8 -16 20 -14C10 -10 14 2 2 0C-8 -1 -4 18 -20 10Z",t)+"".join(at(x,y,1,P("-2 1 0 -8 2 1","b"),r=r) for x,y,r in((-10,4,-60),(-3,-5,-20),(9,-6,30),(6,0,150),(-6,7,130)))
def roots(t="w"): return "".join(D(d,t) for d in("M-20 18C-14 6 -18 -4 -8 -10C-12 0 -6 6 -12 18Z","M20 18C14 6 18 -4 8 -10C12 0 6 6 12 18Z","M-8 18C-6 6 2 8 0 -4C6 4 0 10 6 18Z"))
def sprout(t="l"): return D("M-1 18C-2 8 0 2 -1 -4H2C3 4 2 10 3 18Z",t)+D("M0 -2C-6 -14 -14 -13 -17 -10C-14 -3 -8 0 0 -2Z",t)+D("M1 -5C6 -18 14 -17 18 -14C15 -6 9 -3 1 -5Z",t)
def log(t="w"): return P("-20 -5 10 -9 10 8 -20 9",t)+O(11,-.4,5,"b",8.6)+at(11,-.4,1,ring(2.4,1,"w",4.6))+L("M-18 0L4 -3M-14 5L6 3",w=1.1)
def stump(t="w"): return P("-12 -6 12 -6 14 9 20 16 8 13 0 17 -9 13 -20 16 -14 8",t)+O(0,-6,12,"b",4.6)+at(0,-6,1,ring(7,1,"w",2.6),ring(3,1,"w",1.1))
def rings(): return O(0,0,18,"w")+"".join(ring(r,1.5,t) for r,t in((14,"b"),(10,"b"),(6,"b")))+O(0,0,2.6,"a")
def rock(t="s"): return P("-15 11 -17 0 -9 -11 4 -13 14 -5 16 7 9 13 -6 14",t)+P("4 -13 14 -5 16 7 9 13 3 0",t+"2",line=False)+L("M-9 -11L3 0L9 13M3 0L4 -13M3 0L-16 2",w=1)
def mountain(t="s"): return P("-22 15 -11 -4 -7 1 2 -18 9 -5 12 -8 22 15",t)+P("2 -18 9 -5 12 -8 22 15 5 15 7 2",t+"2",line=False)+P("2 -18 7 -8 3 -6 1 -9 -3 -7","b")
def crystal(t="a"): return S("0 -20 6 -11 6 10 0 19",t)+P("-6 -11 0 -7 6 -11 0 -20","b",.55,False)+L("M0 -7V19M-6 -11L0 -7L6 -11",w=.9)
def cluster(t="a"): return at(-8,4,.7,crystal(t),r=-24)+at(9,5,.65,crystal(t),r=26)+at(0,-1,1,crystal(t))
def flame(t="e"): return D("M0 -20C4 -10 13 -6 12 6C11 15 5 18 0 18C-6 18 -12 14 -12 5C-12 -1 -8 -4 -7 -10C-3 -7 -2 -4 -2 -1C2 -6 2 -13 0 -20Z",t)+D("M1 -2C4 4 7 6 6 11C5 16 2 17 0 17C-4 17 -6 14 -6 10C-5 6 0 5 1 -2Z","b")
def snow(t="c"): return "".join(at(0,0,1,P("-1 0 -1 -18 0 -20 1 -18 1 0",t),L("M-5 -16L0 -11L5 -16M-4 -9L0 -5L4 -9",t,1.9),r=60*i) for i in range(6))
def ice(t="c"): return "".join(at(x,0,1,P(f"-4 16 {q-1} {-h} 5 16",t),P(f"{q-1} {-h} 5 16 0 16",t+"2",line=False)) for x,h,q in((-13,2,-4),(12,5,4),(-6,12,-2),(5,18,1)))
def cloud(t="s"): return D("M-20 7L-18 -1L-12 -4L-9 -12L1 -15L9 -10L11 -5L18 -2L20 7Z",t)+L("M-12 -4L-6 -1M9 -10L4 -5M11 -5L7 0",w=1.1)
def wave(t="c"): return D("M-21 14C-20 -4 -8 -17 8 -14C15 -12 17 -6 14 -2C10 -8 2 -6 1 0C0 8 10 10 21 10V16H-21Z",t)+L("M-16 10C-14 0 -6 -9 4 -10M-9 12C-8 4 -4 0 -2 -2",w=1.2)
def drop(t="a"): return S("0 -18 5 -7 10 3 8 11 0 16",t)
def moon(t="b"): return D("M5 -18C-24 -14 -20 20 8 17C-6 12 -10 -8 5 -18Z",t)
def shroom(t="r"): return D("M-4 0H4L6 17H-6Z","b")+D("M-18 2L-14 -9L-5 -16H5L14 -9L18 2L8 5H-8Z",t)+P("-9 -8 -5 -10 -4 -6 -8 -4","b")+P("3 -12 7 -10 5 -7 2 -9","b")+P("8 -4 12 -4 11 -1 8 -1","b")+L("M-10 5L-3 2M10 5L3 2",w=1)
def hexa(t="g",r=12): return P(poly(6,r),t)+P(poly(6,r*.7),t+"2")
def comb(t="g"): return "".join(at(x,y,1,hexa(t,9)) for x,y in((-8.2,-7),(8.2,-7),(0,7.2)))
def tornado(t="p"): return "".join(at(x,y,1,D(f"M{-w} -2C{-w} 5 {w} 5 {w} -2C{w*.6} 1.4 {-w*.6} 1.4 {-w} -2Z",t)) for x,y,w in((0,-15,18),(2,-8,14),(-1,-1,10.5),(1,6,7),(3,12,4),(1,17,2)))
def puddle(t="a"): return D("M-21 3L-13 -4L-2 -3L6 -6L17 -3L21 3L12 8L2 6L-8 9Z",t)
def hill(t="w"): return P("-22 14 -14 2 -4 -3 7 -2 16 5 22 14",t)
def burrow(t="w"): return P("-21 15 -15 0 -6 -8 7 -8 16 1 21 15",t)+S("0 -3 6 0 9 8 9 15 0 15","x")
def ground(t="w",w=20): return P(f"{-w} 0 {w} 0 {w-4} 3 {w*.3} 6 {-w*.4} 4.6 {-w+3} 3",t)
def star(t="a",r=15): return S(f"0 {-r} {r*.17:.1f} {-r*.17:.1f} {r} 0 {r*.17:.1f} {r*.17:.1f} 0 {r}",t)
def splinter(t="w"): return P("-2 14 -3 -4 0 -18 2 -5 3 13 0 9",t)
def feather(t="k"): return D("M0 20L-1 10C-9 2 -8 -12 2 -20C9 -10 8 2 1 10Z",t)+L("M0 18L1 -14M0 2L-5 -3M1 -5L6 -9",w=1,t="s")
def note(t="a"): return ln("-5 11 -5 -13 10 -17 10 7",2.6,t)+P("-6 -10 10 -14 10 -18 -6 -14",t)+O(-8,12,4.6,t,3.6)+O(7,8,4.6,t,3.6)
