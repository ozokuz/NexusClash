"""Ability icons: 64x64 SVG. Hex frame = passive, square frame = cast ability."""
import math, subprocess
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
OUT = Path("/home/ozoku/.worktrees/NexusClash/t3-1cba9faf-4b2301f77a77f4f3/docs/ideas/concept-art/icons")
L="#f6f1e3"; D="#1b1d27"; R="#ff6a4d"; Y="#ffc84a"; G="#7ddb6a"; B="#6fd0ff"; W="#b9824f"; S="#9aa6b5"; V="#c58bff"
def pa(d,f=L,o=1): return f'<path d="{d}" fill="{f}" opacity="{o}"/>'
def st(d,c=L,w=3,dash="",o=1): return f'<path d="{d}" fill="none" stroke="{c}" stroke-width="{w}" stroke-linecap="round" stroke-linejoin="round" opacity="{o}"'+(f' stroke-dasharray="{dash}"' if dash else "")+'/>'
def ci(x,y,r,f=L,o=1): return f'<circle cx="{x}" cy="{y}" r="{r}" fill="{f}" opacity="{o}"/>'
def ri(x,y,r,c=L,w=3,dash=""): return f'<circle cx="{x}" cy="{y}" r="{r}" fill="none" stroke="{c}" stroke-width="{w}"'+(f' stroke-dasharray="{dash}"' if dash else "")+'/>'
def el(x,y,a,b,f=L,t=0): return f'<ellipse cx="{x}" cy="{y}" rx="{a}" ry="{b}" fill="{f}" transform="rotate({t} {x} {y})"/>'
def rc(x,y,w,h,f=L,r=1.5,t=0): return f'<rect x="{x}" y="{y}" width="{w}" height="{h}" rx="{r}" fill="{f}" transform="rotate({t} {x+w/2} {y+h/2})"/>'
def g(t,*c,o=1): return f'<g transform="{t}" opacity="{o}">'+"".join(c)+'</g>'
def man(x,y,s=1,f=L,o=1): return g(f"translate({x} {y}) scale({s})",ci(0,-7,4.6,f),pa("M-7 9 Q-7 -1 0 -1 Q7 -1 7 9Z",f),o=o)
def house(x,y,s=1,f=L,d=D): return g(f"translate({x} {y}) scale({s})",pa("M-13 0 L0 -12 L13 0Z",f),rc(-10,-1,20,13,f),rc(-3,4,6,8,d,0))
def burst(x,y,a,b,n=8,f=Y):
    p=[(x+(a if i%2 else b)*math.sin(i*math.pi/n),y-(a if i%2 else b)*math.cos(i*math.pi/n)) for i in range(2*n)]
    return pa("M"+"L".join(f"{u:.1f} {v:.1f}" for u,v in p)+"Z",f)
def ar(x1,y1,x2,y2,c=L,w=3.5,h=7):
    a=math.atan2(y2-y1,x2-x1); q=lambda t,k:(x2-k*math.cos(a+t),y2-k*math.sin(a+t))
    p,r=q(.6,h),q(-.6,h); m=q(0,h*.6)
    return st(f"M{x1} {y1}L{m[0]:.1f} {m[1]:.1f}",c,w)+pa(f"M{x2} {y2}L{p[0]:.1f} {p[1]:.1f}L{r[0]:.1f} {r[1]:.1f}Z",c)
def head(x,y,deg,c=L,h=8): return g(f"translate({x} {y}) rotate({deg})",pa(f"M{h} 0L{-h*.5} {-h*.75}L{-h*.5} {h*.75}Z",c))
def shield(x,y,s=1,f=L): return g(f"translate({x} {y}) scale({s})",pa("M0 -14L12 -9V1Q12 11 0 16Q-12 11 -12 1V-9Z",f))
def eye(x,y,s=1,f=L,i=D): return g(f"translate({x} {y}) scale({s})",pa("M-16 0Q0 -15 16 0Q0 15 -16 0Z",f),ci(0,0,5.5,i),ci(1.8,-1.8,1.6,f))
def heart(x,y,s=1,f=R): return g(f"translate({x} {y}) scale({s})",pa("M0 12L-12 0Q-15 -9 -7 -10Q-2 -10 0 -5Q2 -10 7 -10Q15 -9 12 0Z",f))
def clock(x,y,r=11,f=L,c=D): return ci(x,y,r,f)+st(f"M{x} {y-r*.6}V{y}L{x+r*.45} {y+r*.25}",c,2.4)
def tree(x,y,s=1,f=G): return g(f"translate({x} {y}) scale({s})",rc(-3,2,6,14,W),ci(0,-6,10,f),ci(-8,0,7,f),ci(8,0,7,f))
def rock(x,y,s=1,f=S): return g(f"translate({x} {y}) scale({s})",pa("M-9 7L-10 -2L-4 -9L5 -8L10 0L7 7Z",f),pa("M-4 -9L5 -8L1 0L-10 -2Z",L,.45))
def pawn(x,y,s=1,f=L): return g(f"translate({x} {y}) scale({s})",ci(0,-10,5.5,f),pa("M-3 -6H3L6 8H-6Z",f),rc(-9,8,18,5,f))
def plus(x,y,s=5,c=G): return st(f"M{x-s} {y}H{x+s}M{x} {y-s}V{y+s}",c,4)
def flame(x,y,s=1,f=R,i=Y): return g(f"translate({x} {y}) scale({s})",pa("M0 -16Q12 -4 9 6Q7 14 0 14Q-7 14 -9 6Q-10 0 -4 -5Q-2 -3 -2 0Q3 -6 0 -16Z",f),pa("M0 -2Q6 4 4 9Q2 13 0 13Q-5 12 -4 7Q-3 3 0 -2Z",i))
def hammer(x,y,t=0,s=1): return g(f"translate({x} {y}) rotate({t}) scale({s})",rc(-2.2,-4,4.4,30,W),rc(-14,-14,28,13,S,2),rc(-14,-14,8,13,L,2))
def web(x,y,r,c=L,w=1.8):
    s="";n=8;P=lambda i,k:(x+k*math.cos(i*math.pi/4+.39),y+k*math.sin(i*math.pi/4+.39))
    for i in range(n): a=P(i,r); s+=f"M{x} {y}L{a[0]:.1f} {a[1]:.1f}"
    for k in (.35,.65,.95):
        for i in range(n):
            a,b=P(i,r*k),P(i+1,r*k);m=P(i+.5,r*k*.78); s+=f"M{a[0]:.1f} {a[1]:.1f}Q{m[0]:.1f} {m[1]:.1f} {b[0]:.1f} {b[1]:.1f}"
    return st(s,c,w)
def skullbeast(x,y,s=1): return g(f"translate({x} {y}) scale({s})",el(0,0,13,9,R),st("M-10 3L-17 -4L-16 16M10 3L17 -4L16 16M-5 6L-7 16M5 6L7 16",R,3),ci(-4,-1,2.4,Y),ci(4,-1,2.4,Y),rc(-3,-15,6,8,S))
def rook(x,y,s=1,f=L): return g(f"translate({x} {y}) scale({s})",pa("M-9 -13H-5V-10H-2V-13H2V-10H5V-13H9V-5H6L7 8H-7L-6 -5H-9Z",f),rc(-10,8,20,5,f))
def train(x,y,s=1,f=L,o=1): return g(f"translate({x} {y}) scale({s})",rc(-14,-4,20,10,f,4),rc(4,-13,11,19,f),rc(7,-10,5,6,D,0),rc(-11,-12,5,9,f,0),ci(-9,8,4,Y),ci(0,8,4,Y),ci(9,8,4,Y),o=o)
def jar(x,y,s=1,f="#d9784a"): return g(f"translate({x} {y}) scale({s})",rc(-7,-16,14,4,f),pa("M-5 -12H5Q14 -4 12 5Q10 14 6 15H-6Q-10 14 -12 5Q-14 -4 -5 -12Z",f))
def swirl(x,y,r,c=V,w=3):
    p=[(x+r*(i/40)*math.cos(i*.33),y+r*(i/40)*math.sin(i*.33)) for i in range(41)]
    return st("M"+"L".join(f"{a:.1f} {b:.1f}" for a,b in p),c,w)
def doc(x,y,s=1,f=L): return g(f"translate({x} {y}) scale({s})",pa("M-12 -17H6L12 -11V17H-12Z",f),pa("M6 -17L12 -11H6Z",S),st("M-7 -7H4M-7 -1H7M-7 5H7",D,2))
wave="M8 44Q14 36 20 44T32 44T44 44T56 44"
