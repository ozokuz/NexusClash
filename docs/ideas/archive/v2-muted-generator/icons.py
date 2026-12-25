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
F={
"tailwrights":("#1d6f8f",[
 ("Good Timber",house(30,34,1.35,W)+plus(46,19,6)),
 ("Emergency Dam","".join(rc(12,y,40,9,W if i%2 else "#d9a86c",4)+ci(16,y+4.5,2.4,D) for i,y in enumerate((20,30,40)))+ar(32,8,32,18,L)),
 ("Burst the Banks",pa("M8 50V34Q12 14 32 14Q48 14 50 28Q42 22 37 28Q34 36 44 40Q52 42 56 50Z",B)+st("M14 44Q18 26 32 22",L,2.5)+rc(44,12,14,5,W,2,35)+rc(47,27,11,5,W,2,-30)),
 ("Slipstream",st("M8 26Q14 18 20 26T32 26T44 26",B,4)+st("M8 40Q14 32 20 40T32 40T44 40",B,4)+head(51,26,0)+head(51,40,0)),
 ("Log Roll",ci(37,33,16,W)+ci(37,33,12,"#e6bd86")+ri(37,33,7,W,2)+ci(37,33,2.5,W)+st("M7 24H17M5 33H16M7 42H17",L,3)),
 ("Tail Slap",g("rotate(38 32 30)",el(32,24,10,18,W)+st("M25 16L39 24M25 24L39 32M39 16L25 24M39 24L25 32",D,1.6))+burst(18,46,5,11)+st("M34 50H46M36 56H42",L,3)),]),
"sylvaren":("#2c6b3c",[
 ("Old Growth",ci(32,32,18,W)+ri(32,32,13,L,2)+ri(32,32,8,L,2)+ci(32,32,3,L)+ar(50,26,50,8,G,4)),
 ("Entangle",man(32,34,1.6)+st("M12 52Q20 40 32 44T50 34M14 30Q26 40 38 30T52 18",G,4)+el(17,28,5,3,G,-30)+el(50,38,5,3,G,30)),
 ("Awaken",tree(32,25,1.35)+ci(27,22,2.6,D)+ci(37,22,2.6,D)+st("M29 45L22 54M35 45L42 54M20 34L10 28M44 34L54 28",W,4)),
 ("Canopy",el(32,20,22,10,G)+el(17,26,10,6,"#4fa64a",-20)+el(47,26,10,6,"#4fa64a",20)+eye(32,42,.95)+st("M18 54L46 31",R,4)),
 ("Heartseeker",heart(38,28,1.25)+ar(8,54,50,16,L,3.5,9)+st("M8 54L8 47M8 54L15 54",G,3)),
 ("Seed Shot",st("M10 16Q22 8 30 22",L,2.5,"3 5")+el(32,42,8,10,W)+st("M32 34Q32 22 40 16",G,3.5)+el(46,15,8,4.5,G,-25)+el(26,24,7,4,G,30)+st("M12 54H52",L,3)),]),
"underkarn":("#8a4b2a",[
 ("Book of Grudges",rc(14,12,36,40,"#7a2a24",3)+rc(19,12,3,40,Y,0)+st("M28 24V40M33 24V40M38 24V40M43 24V40M25 38L46 26",L,2.6)),
 ("Hammerfall",burst(32,46,7,15,9)+hammer(34,22,-28,1.05)),
 ("Stand Fast",shield(32,30,1.45,S)+shield(32,30,1.1,D)+rock(32,29,1.05,L)+st("M10 54H54",Y,3.5)),
 ("Stone Sense",pa("M8 52V20L20 14L26 26L34 18L40 52Z",S)+eye(40,34,1.05,Y)+st("M22 24Q26 34 22 44",L,2,"3 4")),
 ("Burrow",rc(6,32,52,4,W)+man(15,23,.9)+st("M15 40V44Q15 52 24 52H40Q49 52 49 44V26",L,3.5,"5 5")+head(49,19,-90,Y,9)),
 ("Undermine",house(32,22,1.15)+rc(8,37,48,3,W)+rc(24,42,16,12,"#8a5a34",3)+st("M28 42V54M36 42V54",S,2)+st("M40 45Q48 44 48 50",L,2)+burst(49,52,2.5,6,6)),]),
"torrin":("#5b6774",[
 ("Landmark",pa("M20 52L22 14L33 9L42 16L44 52Z",S)+pa("M22 14L33 9L31 52H20Z",L,.35)+man(50,43,.85,Y)+man(13,43,.85,Y)),
 ("Landslide",pa("M8 14L26 14L10 34Z",S)+rock(27,25,.8)+rock(40,33,1)+rock(26,41,.75)+rock(48,49,.8)+st("M36 18L46 24M17 38L18 50",L,2.5)),
 ("Become the Mountain",pa("M6 52L26 16L36 30L42 22L58 52Z",S)+pa("M26 16L32 25L26 29L20 26Z",L)+ci(25,40,2.8,Y)+ci(37,40,2.8,Y)+plus(48,14,5)),
 ("Growing Up",rock(13,46,.6)+rock(28,42,.95)+rock(47,36,1.45)+ar(12,30,32,12,Y,3.5)),
 ("Skipping Stone",st("M8 24Q18 14 22 44Q30 16 38 44Q44 24 48 32",L,2.5,"4 4")+rock(51,30,.85)+burst(22,46,3,7,6)+burst(38,46,3,7,6)),
 ("Throw Me!",pa("M12 54L16 34L26 36L24 54Z",S)+pa("M10 36L14 22L28 20L32 34L24 40Z",S)+st("M30 20Q40 8 50 18",L,2.5,"3 4")+rock(48,25,.95,Y)+ci(45,24,1.7,D)+ci(51,24,1.7,D)),]),
"silkbound":("#51407c",[
 ("Every Thread",web(32,32,23)+ri(41,24,7,R,3)+ci(41,24,3,R)),
 ("Grand Web",web(32,32,26,L,2.4)+man(32,35,.95,Y)),
 ("Reel In",st("M54 20H22M54 32H22M54 44H22",L,2)+man(46,34,1.15,R)+ar(34,32,10,32,L,4,10)),
 ("Eight-Step",el(32,20,9,7,L)+st("M25 19L12 12L8 34M25 22L16 20L14 36M39 19L52 12L56 34M39 22L48 20L50 36",L,2.5)+man(24,46,.75,V)+man(40,46,.75,V)),
 ("Zipline",st("M6 14L58 36",L,2.5)+st("M30 25V33",L,2.5)+man(30,44,1.05,Y)+st("M14 34H8M16 41H9",L,2.5)+rc(4,10,4,44,S,1)+rc(56,32,4,22,S,1)),
 ("Gift Wrap",el(32,36,13,18,L)+st("M20 30L44 38M20 40L44 28M21 46L43 42",V,2.2)+pa("M32 18Q18 6 20 18Q22 22 32 18Q42 22 44 18Q46 6 32 18Z",R)),]),
"ratline":("#a3432f",[
 ("Express Service",train(38,33,1.15)+st("M6 26H18M4 34H18M8 42H18",Y,3)),
 ("All Aboard",train(32,30,1.45,B,.75)+st("M6 50H58",L,2.5,"6 4")+ar(18,14,18,24,L,3,6)+ar(30,10,30,20,L,3,6)),
 ("Emergency Brake",pa("M22 8H42L56 22V42L42 56H22L8 42V22Z",L)+pa("M23.5 12H40.5L52 23.5V40.5L40.5 52H23.5L12 40.5V23.5Z","#d8392b")+rc(20,24,5,14,L,2.5)+rc(26,18,5,18,L,2.5)+rc(32,17,5,18,L,2.5)+rc(38,20,5,18,L,2.5)+rc(20,32,23,14,L,5)),
 ("Solidarity",man(15,36,1.1)+man(49,36,1.1)+man(32,34,1.35,Y)+st("M12 52H52",R,4)),
 ("Strike!",rc(30,28,4,28,W)+rc(12,10,40,24,L,2)+rc(29.5,14,5,10,"#d8392b")+ci(32,29,2.6,"#d8392b")+rc(19.5,14,5,10,"#d8392b")+ci(22,29,2.6,"#d8392b")+rc(39.5,14,5,10,"#d8392b")+ci(42,29,2.6,"#d8392b")),
 ("Tunnel Crew",el(32,44,23,9,W)+el(32,44,17,6,D)+g("translate(32 32)",pa("M-10 12Q-10 -6 0 -8Q10 -6 10 12Z",S),ci(-8,-7,5,S),ci(8,-7,5,S),ci(-8,-7,2.6,"#f0a0b4"),ci(8,-7,2.6,"#f0a0b4"),ci(-4,0,1.8,D),ci(4,0,1.8,D),ci(0,6,2,"#f0a0b4"))+ar(12,30,12,14,Y,3)+ar(52,30,52,14,Y,3)),]),
"nullborn":("#3c2465",[
 ("Event Horizon",swirl(32,32,25)+ci(32,32,9,D)+ri(32,32,9,L,2)),
 ("Erase",man(32,34,1.9,V,.25)+g("translate(32 34) scale(1.9)",ri(0,-7,4.6,L,1.3,"2.2 2"),st("M-7 9Q-7 -1 0 -1Q7 -1 7 9Z",L,1.3,"2.2 2.2"))),
 ("Collapse",ci(32,32,6,V)+"".join(ar(32+26*math.cos(a),32+26*math.sin(a),32+10*math.cos(a),32+10*math.sin(a),L,3,7) for a in [i*math.pi/3+.5 for i in range(6)])),
 ("Not There",man(34,34,1.75,V,.45)+ar(5,34,59,34,Y,3,8)),
 ("Blink",el(15,44,10,4.5,V)+el(49,44,10,4.5,V)+man(15,32,.95,V,.45)+man(49,32,.95)+st("M17 16Q32 4 44 14",L,2.8,"4 4")+head(47,17,50,L,6)),
 ("Imaginary Friend",man(36,33,2.1,D)+g("translate(36 33) scale(2.1)",ri(0,-7,4.6,V,.8),st("M-7 9Q-7 -1 0 -1Q7 -1 7 9",V,.8))+ci(32.5,18,1.9,V)+ci(39.5,18,1.9,V)+man(14,44,.9)),]),
"monoliths":("#7d3348",[
 ("Good Beast",skullbeast(29,34,1.3)+ar(44,14,57,14,Y,3.5)+heart(16,14,.55)),
 ("Goad",st("M8 52L36 24",W,4)+pa("M32 20L46 12L40 28Z",L)+st("M52 26Q44 34 52 46M58 28Q50 36 57 48M46 28Q38 36 46 48",R,3.5)),
 ("Outgrowth",pa("M18 54Q32 44 46 54Z",S)+st("M32 50Q24 38 32 28",R,6)+ci(33,22,12,R)+ci(33,22,7,L)+ci(33,22,3.4,D)+st("M22 46L14 38M42 47L50 40",R,3.5)),
 ("Imprint",skullbeast(23,27,1.05)+skullbeast(47,44,.6)+st("M32 40L38 44",Y,3,"2 4")+st("M37 14Q50 14 50 28",Y,3)+head(50,31,90,Y,6)),
 ("Cry for Help",ci(20,32,11,R)+ci(17,28,2.4,Y)+el(24,35,4,5,D)+st("M34 24Q40 32 34 40M41 18Q50 32 41 46M48 12Q60 32 48 52",L,3)),
 ("Tantrum",pa("M24 8H40L42 34Q50 38 48 44H18Q16 38 22 34Z",R)+pa("M18 44L22 38L25 44L30 38L34 44L39 38L43 44Z",L)+st("M8 52L16 48M56 52L48 48M14 57H50",Y,3.5)),]),
"afterimage":("#27558f",[
 ("Déjà Vu",eye(26,26,1.2,B)+eye(38,38,1.2)),
 ("Same Again",man(20,34,1.35)+man(44,34,1.35,B,.55)+st("M20 14Q32 4 44 12",Y,3)+head(47,15,45,Y,6)+st("M44 54Q32 60 22 54",Y,3)+head(19,52,-140,Y,6)),
 ("Out of Step",clock(18,32,11,B)+clock(33,32,12)+pa("M46 20L58 32L46 44Z",Y)),
 ("Saw That Coming",man(30,37,1.6)+st("M6 14Q30 -2 50 18T58 46",Y,3)+head(58,49,85,Y,6)),
 ("Preview",eye(22,20,1)+man(18,46,.9)+st("M27 46H40",B,3,"2 5")+man(50,46,.9,B,.65)+st("M34 28L46 36",B,2.5,"2 4")),
 ("Paradox",st("M32 32C22 14 6 20 6 32S22 50 32 32S58 14 58 32S42 50 32 32Z",B,5)+ci(15,32,3.5,Y)+ci(49,32,3.5,R)),]),
"gambit":("#3b3f4d",[
 ("Every Direction","".join(ar(32+9*math.cos(a),32+9*math.sin(a),32+25*math.cos(a),32+25*math.sin(a),L if i%2 else Y,3,7) for i,a in enumerate([k*math.pi/4 for k in range(8)]))+ci(32,32,5,L)),
 ("Check",ri(32,34,20,R,3)+st("M32 8V18M32 50V60M6 34H16M48 34H58",R,3)+pa("M20 42L18 26L26 33L32 22L38 33L46 26L44 42Z",Y)),
 ("Exchange",pawn(17,34,1.15)+pawn(47,34,1.15,R)+st("M38 22L56 46M56 22L38 46",L,3.5)+st("M22 12H38",Y,3)+head(41,12,0,Y,6)),
 ("House Rules",rc(16,18,32,32,L,6,12)+g("rotate(12 32 34)",ci(24,26,3,D)+ci(40,26,3,D)+ci(32,34,3,R)+ci(24,42,3,D)+ci(40,42,3,D))),
 ("Castle",rook(18,36,1.05)+man(46,36,1.2,Y)+st("M20 14Q32 4 42 13",B,3)+head(45,16,45,B,6)+st("M44 55Q32 62 22 56",B,3)+head(19,54,-140,B,6)),
 ("Flip the Board",g("rotate(-28 32 38)","".join(rc(12+i*10,28+j*7,10,7,L if (i+j)%2 else "#8d5a3a",0) for i in range(4) for j in range(3)))+pawn(20,16,.7)+g("rotate(60 46 16)",pawn(46,16,.7,Y))),]),
"kilnborn":("#8c4a22",[
 ("Gather the Pieces",jar(32,34,.95)+"".join(g(f"translate({x} {y}) rotate({t})",pa("M-5 4L0 -5L5 3Z","#f0a070")) for x,y,t in((10,14,20),(54,14,80),(9,50,140),(55,50,200)))+ar(15,19,21,25,L,2.5,5)+ar(49,19,43,25,L,2.5,5)+ar(15,46,20,42,L,2.5,5)+ar(49,46,44,42,L,2.5,5)),
 ("Recast",jar(16,34,.8)+man(47,36,1.2,"#f0a070")+ar(26,34,37,34,Y,3.5)),
 ("Wet Clay",man(32,30,1.6)+pa("M6 40Q14 34 22 40T38 40T58 40V54H6Z","#d9784a")+st("M22 48H34M40 50H48",L,2.5,o=.6)),
 ("Golden Seams",jar(32,33,1.35)+st("M26 16L31 25L26 32L34 40L31 52M34 40L44 36M26 32L18 34",Y,3)),
 ("Hot from the Kiln",flame(32,20,1.05)+jar(32,43,.8)+st("M12 30Q8 36 12 42M52 30Q56 36 52 42",R,3)),
 ("Throw an Arm",g("rotate(-25 34 30)",rc(18,25,22,10,"#d9784a",3),rc(38,21,17,18,"#f0a070",4),st("M42 27H52M42 33H52",D,1.6))+st("M6 38L15 34M8 48L18 43M12 56L20 51",L,3)),]),
"registry":("#701c2c",[
 ("Fine Print",doc(28,32,1.25)+ri(42,40,9,Y,3)+st("M48 47L55 55",Y,4.5)),
 ("Binding Clause",man(14,30,1.1)+man(50,30,1.1,R)+ri(25,46,5,Y,3)+ri(33,46,5,L,3)+ri(41,46,5,Y,3)+st("M14 42L19 45M50 42L46 45",Y,3)),
 ("Loophole",doc(32,32,1.4)+ci(32,34,10,D)+ri(32,34,10,Y,3)+ar(18,50,40,26,G,3.5,8)),
 ("Easy Way Out",rc(16,10,30,44,W,1)+pa("M20 14H42V54H20Z",Y)+pa("M20 14L33 19V59L20 54Z","#7b4a2b")+ci(30,38,1.8,L)+heart(48,22,.75)),
 ("An Offer",ci(32,26,13,R)+pa("M32 14Q26 16 24 24Q26 20 32 18Z",L,.6)+st("M32 13L34 7",W,3)+el(40,8,6,3,G,-15)+pa("M10 44H22Q28 40 34 44H42Q46 47 40 49H52Q56 52 50 55H22L10 54Z",L)),
 ("Collect","".join(st(f"M32 32L{x} {y}",R,2.2,"3 3")+man(x,y,.62,L) for x,y in((12,14),(52,14),(12,50),(52,50)))+ci(32,32,10,Y)+ri(32,32,6.5,D,2)),]),
}
from icons_more import M
F.update(M)
def slug(s):
    return "".join(c for c in s.lower().replace("é","e").replace("à","a").replace(" ","_").replace("-","_") if c.isalnum() or c=="_")
def svg(col,body,passive):
    fr="M32 2L59 17V47L32 62L5 47V17Z" if passive else "M10 3H54Q61 3 61 10V54Q61 61 54 61H10Q3 61 3 54V10Q3 3 10 3Z"
    body=g("translate(32 32) scale(.74) translate(-32 -32)" if passive else "translate(32 32) scale(.86) translate(-32 -32)",body)
    return (f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 64 64" width="128" height="128"><defs><radialGradient id="b" cy=".3" r=".9"><stop offset="0" stop-color="{col}"/><stop offset="1" stop-color="{D}"/></radialGradient></defs>'
      f'<path d="{fr}" fill="url(#b)" stroke="{Y if passive else L}" stroke-width="2.5" stroke-linejoin="round"/>{body}</svg>')
import re
from combat import NEW
from support import SUP
NEW={**NEW,**SUP}
DOC=(OUT.parents[1]/"factions-and-heroes.md").read_text()
G2={}
for sec in re.split(r"^### ",DOC,flags=re.M)[1:]:
    k=re.search(r"cards/(\w+)\.png",sec)
    if not k: continue
    k=k[1]; col,items=F[k]; have=dict(items)
    G2[k]=(col,[(n,have[n] if n in have else NEW[n],s in("P","SP")) for s,n in re.findall(r"- \*\*(P|1|2|SP|S), (.+?):\*\*",sec)])
F=G2; assert len(F)==42
jobs=[]
for f,(col,items) in F.items():
    d=OUT/f; d.mkdir(parents=True,exist_ok=True)
    for n,b,passive in items:
        p=d/f"{slug(n)}.svg"; p.write_text(svg(col,b,passive)); jobs.append(p)
if __name__=="__main__":
    (Path(__file__).parent/"ipng").mkdir(exist_ok=True)
    def conv(p): subprocess.run(["rsvg-convert","-w","192",str(p),"-o",str(Path(__file__).parent/"ipng"/f"{p.parent.name}__{p.stem}.png")],check=True)
    list(ThreadPoolExecutor(8).map(conv,jobs)); print(len(jobs))
