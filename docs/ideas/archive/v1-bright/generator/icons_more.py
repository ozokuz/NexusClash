import math
from icons_base import *
P="#e88ac0"
def gear(x,y,r,f=Y,h=D,n=8): return "".join(rc(x-r*.2,y-r*1.25,r*.4,r*.5,f,1,0) if False else g(f"rotate({i*360/n} {x} {y})",rc(x-r*.22,y-r*1.3,r*.44,r*.5,f,1)) for i in range(n))+ci(x,y,r,f)+ci(x,y,r*.38,h)
def bolt(x,y,s=1,f=Y): return g(f"translate({x} {y}) scale({s})",pa("M3 -16L-9 2H-1L-4 16L9 -3H1Z",f))
def cloud(x,y,s=1,f=S): return g(f"translate({x} {y}) scale({s})",ci(-8,2,7,f),ci(0,-3,9,f),ci(9,2,7,f),rc(-14,1,29,8,f,4))
def moon(x,y,s=1,f=Y): return g(f"translate({x} {y}) scale({s})",pa("M4 -14A14 14 0 1 0 14 6A11 11 0 0 1 4 -14Z",f))
def skull(x,y,s=1,f=L,e=D): return g(f"translate({x} {y}) scale({s})",pa("M-11 0Q-12 -13 0 -13Q12 -13 11 0L7 5V11H-7V5Z",f),ci(-4.5,-2,3.2,e),ci(4.5,-2,3.2,e),rc(-1,5,2,6,e,0),pa("M0 1L-1.8 4H1.8Z",e))
def crown(x,y,s=1,f=Y): return g(f"translate({x} {y}) scale({s})",pa("M-12 8L-14 -8L-6 -1L0 -11L6 -1L14 -8L12 8Z",f))
def sword(x,y,t=0,s=1,f=L): return g(f"translate({x} {y}) rotate({t}) scale({s})",pa("M0 -22L3.5 -16V6H-3.5V-16Z",f),rc(-8,6,16,3.5,Y),rc(-1.8,9,3.6,9,W))
def shroom(x,y,s=1,f="#e0564a"): return g(f"translate({x} {y}) scale({s})",rc(-4,-2,8,14,L,3),pa("M-14 0Q-13 -14 0 -14Q13 -14 14 0Z",f),ci(-6,-5,2.4,L),ci(3,-9,2.4,L),ci(8,-4,2,L))
def bomb(x,y,s=1,f=D): return g(f"translate({x} {y}) scale({s})",ci(0,3,11,f),ri(0,3,11,L,2),st("M6 -6Q10 -14 16 -11",W,3),burst(17,-12,2,5.5,6))
def coin(x,y,r=8): return ci(x,y,r,Y)+ri(x,y,r*.68,"#a8741c",1.8)
def hx(x,y,r,f=Y,o=1): return pa("M"+"L".join(f"{x+r*math.sin(i*math.pi/3):.1f} {y-r*math.cos(i*math.pi/3):.1f}" for i in range(6))+"Z",f,o)
def hr(x,y,r,c=Y,w=3): return st("M"+"L".join(f"{x+r*math.sin(i*math.pi/3):.1f} {y-r*math.cos(i*math.pi/3):.1f}" for i in range(6))+"Z",c,w)
def note(x,y,s=1,f=L): return g(f"translate({x} {y}) scale({s})",el(-3,8,5,3.8,f,-20),rc(.6,-10,2.6,18,f),pa("M.6 -10Q10 -8 9 1Q7 -5 .6 -5Z",f))
def mask(x,y,s=1,f=L,smile=1,t=0): return g(f"translate({x} {y}) rotate({t}) scale({s})",pa("M-12 -12Q0 -8 12 -12V0Q10 12 0 15Q-10 12 -12 0Z",f),el(-5,-3,2.8,2,D),el(5,-3,2.8,2,D),st("M-5 5Q0 10 5 5" if smile else "M-5 8Q0 3 5 8",D,2))
def cry(x,y,s=1,f=V,t=0): return g(f"translate({x} {y}) rotate({t}) scale({s})",pa("M0 -14L7 -3L0 14L-7 -3Z",f),pa("M0 -14L0 14L-7 -3Z",L,.35))
def snow(x,y,r,c=L,w=2.6):
    return "".join(g(f"rotate({i*60} {x} {y})",st(f"M{x} {y}V{y-r}M{x-r*.25} {y-r*.85}L{x} {y-r*.6}L{x+r*.25} {y-r*.85}",c,w)) for i in range(6))
def bug(x,y,s=1): return g(f"translate({x} {y}) scale({s})",el(-6,-7,7,4,"#cfeaf7",35),el(6,-7,7,4,"#cfeaf7",-35),el(0,2,7,10,Y),rc(-6.5,-1,13,3,D,1),rc(-6,5,12,3,D,1),ci(0,-9,4.5,D))
def slimeb(x,y,s=1,f=G): return g(f"translate({x} {y}) scale({s})",pa("M-14 10Q-14 -12 0 -12Q14 -12 14 10Q0 14 -14 10Z",f),ci(-4,0,2,D),ci(4,0,2,D))
def cath(x,y,s=1,f="#f0a04a"): return g(f"translate({x} {y}) scale({s})",pa("M-11 -14L-3 -9H3L11 -14L12 2Q10 11 0 11Q-10 11 -12 2Z",f),ci(-5,-1,2,D),ci(5,-1,2,D),pa("M-2 3H2L0 5.5Z",P),st("M-6 5L-15 3M-6 7L-14 9M6 5L15 3M6 7L14 9",L,1.3))
def paw(x,y,s=1,f=L): return g(f"translate({x} {y}) scale({s})",el(0,5,8,6.5,f),ci(-8,-3,3.3,f),ci(-3,-8,3.3,f),ci(3,-8,3.3,f),ci(8,-3,3.3,f))
def bun(x,y,s=1,f=L): return g(f"translate({x} {y}) scale({s})",el(-4.5,-14,3.2,9,f,-8),el(4.5,-14,3.2,9,f,8),el(-4.5,-14,1.4,6,P,-8),el(4.5,-14,1.4,6,P,8),el(0,0,10,9,f),ci(-4,-1,1.8,D),ci(4,-1,1.8,D),ci(0,2.5,1.4,P))
def ghost(x,y,s=1,f="#cffbee",o=1): return g(f"translate({x} {y}) scale({s})",pa("M-11 14V-3Q-11 -14 0 -14Q11 -14 11 -3V14L6 9L2 14L-2 9L-6 14Z",f),ci(-4,-3,2.3,D),ci(4,-3,2.3,D),o=o)
def owlh(x,y,s=1): return g(f"translate({x} {y}) scale({s})",pa("M-13 -15L-5 -10H5L13 -15V2Q12 13 0 13Q-12 13 -13 2Z","#a9835a"),ci(-5.5,-1,5.5,L),ci(5.5,-1,5.5,L),ci(-5.5,-1,2.5,D),ci(5.5,-1,2.5,D),pa("M-2 4H2L0 8Z",Y))
def book(x,y,s=1,f=L,c="#8d3444"): return g(f"translate({x} {y}) scale({s})",pa("M-18 -9Q-9 -14 0 -8Q9 -14 18 -9V13Q9 8 0 13Q-9 8 -18 13Z",c),pa("M-15 -9Q-8 -12 -1 -7V10Q-8 6 -15 9ZM15 -9Q8 -12 1 -7V10Q8 6 15 9Z",f))
def tri(x,y,r,f=B,o=1,t=0): return g(f"rotate({t} {x} {y})",pa(f"M{x} {y-r}L{x+r*.87:.1f} {y+r*.5}L{x-r*.87:.1f} {y+r*.5}Z",f,o))
def tv(x,y,s=1): return g(f"translate({x} {y}) scale({s})",st("M-4 -11L-10 -20M4 -11L10 -20",L,2),rc(-16,-12,32,25,W,3),rc(-12,-8,24,17,B,2))
def speed(x,y,c=L): return st(f"M{x} {y-8}h10M{x-3} {y}h11M{x} {y+8}h10",c,3)
def robot(x,y,s=1,f=S): return g(f"translate({x} {y}) scale({s})",rc(-9,-14,18,13,f,2),ci(-4,-8,2.2,B),ci(4,-8,2.2,B),rc(-11,1,22,13,f,2),rc(-1,-19,2,5,f))
def wine(x,y,s=1): return g(f"translate({x} {y}) scale({s})",pa("M-8 -14H8Q8 0 0 1Q-8 0 -8 -14Z",R),rc(-1,0,2,10,L),rc(-6,10,12,2.5,L))
def bird(x,y,s=1,f=D,c=L): return g(f"translate({x} {y}) scale({s})",f'<path d="M-15 -4Q-8 -12 0 -2Q8 -12 15 -4Q8 -5 3 4L0 9L-3 4Q-8 -5 -15 -4Z" fill="{f}" stroke="{c}" stroke-width="1.6"/>')
def tent(x,y,s=1,f=Y): return g(f"translate({x} {y}) scale({s})",pa("M0 -14L15 11H-15Z",f),pa("M0 -4L5 11H-5Z",D))
def horse(x,y,s=1,f=L): return g(f"translate({x} {y}) scale({s})",pa("M-9 14Q-10 0 -3 -9L-2 -15L3 -10Q11 -6 13 3L9 7L3 2Q3 8 7 14Z",f),ci(3,-4,1.6,D))
def wheel(x,y,r,c=W): return ri(x,y,r,c,3)+st(f"M{x-r} {y}H{x+r}M{x} {y-r}V{y+r}",c,2)
def cup(x,y,s=1): return g(f"translate({x} {y}) scale({s})",pa("M-16 -6H16Q16 12 8 14H-8Q-16 12 -16 -6Z","#4a5064"),el(0,-6,16,5,"#f0a04a"),rc(-19,-4,5,4,"#4a5064"),rc(14,-4,5,4,"#4a5064"))
def z(x,y,s,c=L): return st(f"M{x} {y}h{s}L{x} {y+s}h{s}",c,2.6)
def lamp(x,y,s=1): return g(f"translate({x} {y}) scale({s})",ri(0,-13,4,W,2),pa("M-8 -8H8L10 -5H-10Z",W),rc(-7,-5,14,15,Y,1),rc(-9,10,18,3,W))
def cable(*a): return st(*a)
M={
"clankers":("#1f6470",[
 ("On Schedule",clock(26,34,15)+gear(47,20,8)),
 ("Overclock",robot(27,38,1.15)+bolt(49,22,.95)+speed(5,30,Y)),
 ("Drop Turret",rc(20,30,18,12,S,3)+rc(36,32,17,5,L)+st("M24 42L16 54M34 42L42 54M29 42V54",S,3.5)+ar(29,8,29,25,Y,4,8)),
 ("Spare Parts",gear(24,28,10,S)+plus(46,18,6)+gear(43,43,7,L)),
 ("Lockdown",rc(14,12,36,40,S,2)+rc(18,16,28,32,"#5d6a7c",1)+ci(32,32,9,L)+ci(32,32,4,D)+st("M32 23V41M23 32H41",D,2)+st("M8 56H56",Y,3.5)),
 ("Magnet Pulse",pa("M12 14H22V30Q22 38 32 38Q42 38 42 30V14H52V30Q52 48 32 48Q12 48 12 30Z",R)+rc(12,12,10,8,L,0)+rc(42,12,10,8,L,0)+st("M27 10V24M32 6V26M37 10V24",Y,2.5,"3 3")),]),
"elarans":("#274f96",[
 ("Many Hats",hammer(18,28,-20,.75)+sword(47,28,20,.8)+man(32,40,1.1)),
 ("Shield Wall",shield(15,34,.85,S)+shield(49,34,.85,S)+shield(32,32,1.15,B)+rc(30,22,4,20,Y)+rc(24,28,16,4,Y)),
 ("To Arms!",man(20,42,1)+man(44,42,1)+sword(32,28,0,1.05)+st("M12 20L18 26M52 20L46 26",Y,3)),
 ("Overflow",wine(32,30,0)+pa("M16 26H48L42 52H22Z",S)+el(32,26,16,5,V)+st("M17 28Q12 36 14 46M47 28Q52 34 50 42",V,4)+cry(32,14,.7)),
 ("Mana Lance",st("M8 54L44 20",V,7)+st("M8 54L44 20",L,2.5)+burst(48,16,5,11,8,V)),
 ("Open the Way",el(16,32,8,18,V)+el(16,32,5,14,D)+el(48,32,8,18,V)+el(48,32,5,14,D)+ar(22,32,42,32,L,3.5,8)),]),
"snaggletooths":("#4f6b26",[
 ("Bolt It On",rc(18,16,28,32,S,2)+rc(12,24,20,16,W,1,-8)+ci(16,28,1.8,L)+ci(28,26,1.8,L)+ci(17,37,1.8,L)+gear(45,42,8)),
 ("Shoulder Rockets","".join(g(f"translate({x} {y}) rotate(35)",pa("M0 -13L4 -5V7H-4V-5Z",L),pa("M-4 7H4L0 15Z",R)) for x,y in((18,36),(33,26),(46,40)))),
 ("Eject!",rc(16,40,32,14,S,3)+burst(32,38,6,14)+man(32,18,1)+st("M18 24V32M46 24V32",L,2.5)),
 ("Rigged",house(28,30,1.2,W)+bomb(44,42,.75)),
 ("Sticky Bomb",man(38,36,1.5)+bomb(28,36,.75)+st("M22 46Q20 52 22 56M32 47Q33 52 31 57",G,3)),
 ("Finders Keepers",st("M14 50V24L32 12L50 24V50",W,3,"5 4")+gear(26,40,8,S)+rc(34,36,14,6,L,1,20)+rc(34,46,16,5,W,1,-6)),]),
"unresting":("#2d5a4e",[
 ("Still on Duty",skull(32,32,1.15)+st("M14 48Q6 32 14 18",G,3)+head(16,14,-50,G,6)+st("M50 16Q58 32 50 46",G,3)+head(48,50,130,G,6)),
 ("Reveille",g("rotate(-20 28 24)",pa("M10 22H34L46 13V35L34 26H10Z",Y))+skull(20,48,.6)+skull(36,50,.6)+skull(51,48,.6)),
 ("Last Charge",skull(38,30,1.1)+speed(9,28)+sword(48,46,65,.6)),
 ("Mourner",heart(32,30,1.3,G)+pa("M32 34Q26 44 32 47Q38 44 32 34Z",B)+pa("M22 48Q18 54 22 56Q26 54 22 48ZM42 48Q38 54 42 56Q46 54 42 48Z",B)),
 ("Soul Tether",man(14,34,1.1,G)+man(50,34,1.1,R)+st("M22 34Q27 26 32 34T42 34",G,3.5)+head(20,34,180,G,6)),
 ("Quiet Ground",el(32,44,24,10,G)+el(32,44,18,6,D)+plus(32,24,9,L)+st("M20 36L44 12",R,4)),]),
"mycelate":("#7b3a5c",[
 ("Walking Colony",shroom(32,24,1.15)+st("M12 46H52M18 46L12 54M28 46V56M38 46L42 55M48 46L54 52",L,2.6)),
 ("Fruiting",shroom(18,40,.8)+shroom(46,40,.8)+shroom(32,30,1.15)+st("M8 54H56",L,3)),
 ("Reconnect",ci(14,32,8,P)+ci(50,32,8,P)+st("M22 32Q27 24 32 32T42 32",L,4)+plus(32,14,5)),
 ("Contagion",man(18,40,1,G)+man(46,22,.9)+man(46,50,.9)+"".join(ci(a,b,2.4,G) for a,b in((28,32),(34,27),(29,44),(35,47)))),
 ("Sporewalk",shroom(16,40,.75)+shroom(48,40,.75)+st("M16 52Q32 62 48 52",G,3,"4 4")+man(32,24,1,G,.6)+st("M20 24Q24 14 30 12",G,2.5)),
 ("Bloom",burst(32,32,10,24,10,G)+ci(32,32,8,"#7b3a5c")+skull(32,32,.55)),]),
"combhold":("#93600f",[
 ("Royal Presence",crown(32,16,.95)+hx(32,40,14)+bug(32,40,.75)),
 ("Royal Jelly",pa("M18 20H46L42 52H22Z",L)+pa("M20 32Q26 28 32 32T44 32L42 50H22Z",Y)+rc(16,14,32,7,W)+ar(32,48,32,34,G,3.5,8)),
 ("Swarm",bug(20,20,.75)+bug(45,18,.65)+bug(46,46,.75)+bug(18,46,.65)+man(32,35,.95)),
 ("Waxen Plate",shield(32,32,1.4)+hr(32,30,6,"#a8741c",2.5)+hr(22,24,5,"#a8741c",2)+hr(42,24,5,"#a8741c",2)),
 ("Seal the Cell",hx(32,32,22)+hx(32,32,17,"#b9781c")+house(32,34,.9)),
 ("Waggle Dance",st("M32 32C20 14 6 24 14 36S26 44 32 32S44 14 52 26S44 46 32 32Z",L,2.6,"4 4")+bug(32,30,.9)),]),
"windhoof":("#8b5a26",[
 ("Momentum",horse(38,34,1.4)+speed(6,32,Y)),
 ("Stampede",horse(18,24,.85)+horse(34,34,1)+horse(48,46,.8)+st("M6 40L14 40M8 50H20",L,3)),
 ("Lasso",f'<ellipse cx="42" cy="20" rx="13" ry="7" fill="none" stroke="{Y}" stroke-width="3.5"/>'+st("M30 24Q18 30 12 54",Y,3.5)+man(42,38,1.1)),
 ("Light Load",wheel(20,46,8)+wheel(46,46,8)+rc(10,32,44,7,W)+rc(18,18,24,13,L)+pa("M46 12Q58 14 56 26Q48 24 46 12Z",B)),
 ("Smoke Camp",tent(32,32,1)+cloud(18,44,.9,L)+cloud(46,46,.85,S)+cloud(40,16,.6,S)),
 ("Pitch Tents",tent(32,28,1.05)+tent(15,46,.65,L)+tent(50,46,.65,L)),]),
"brineguard":("#1c5b78",[
 ("Eight Arms",ci(32,28,9,P)+"".join(st(f"M32 32Q{32+x*.6} {40+abs(y)*.1} {32+x} {32+y}",P,3.5)+ci(32+x,32+y,3,Y) for x,y in((-24,-8),(-22,8),(-12,20),(12,20),(22,8),(24,-8)))+ci(29,27,2,D)+ci(35,27,2,D)),
 ("Ink Cloud",cloud(32,30,1.6,D)+cloud(26,38,.9,"#3b3f55")+st("M16 52L12 58M32 52V58M46 52L50 58",D,4)+ci(26,28,2.5,L)+ci(38,28,2.5,L)),
 ("All Hands",robot(16,36,.9)+robot(48,36,.9)+robot(32,32,1.15,Y)+st("M10 54H54",L,3)),
 ("Borrowed Hands",house(32,28,1.15)+st("M20 42Q10 46 12 56M28 44Q24 50 27 57M36 44Q40 50 37 57M44 42Q54 46 52 56",P,4)),
 ("Hijack",robot(32,36,1.35)+pa("M20 18Q20 4 32 4Q44 4 44 18Q40 22 32 20Q24 22 20 18Z",P)+ci(28,13,2,D)+ci(36,13,2,D)+st("M21 18Q14 24 18 32M43 18Q50 24 46 32",P,3.5)),
 ("Camouflage",rc(8,8,48,48,"#2f7f8f",6)+st("M8 24H56M8 40H56M24 8V24M40 24V40M24 40V56","#1c5b78",2)+el(32,28,11,12,"#3f98a8")+ci(28,28,2.8,L)+ci(36,28,2.8,L)+st("M24 38L20 48M32 40V50M40 38L44 48","#3f98a8",5)),]),
"echoveil":("#4a3564",[
 ("Heartbeat",heart(32,28,1.35)+st("M8 34H22L27 24L34 44L39 34H56",L,3)),
 ("Nosedive",g("rotate(140 34 26)",bird(34,26,1.3,D,V))+st("M46 8L40 14M54 14L46 20",L,3)+burst(20,48,4,10)),
 ("Hush",el(32,32,20,20,"#2a2038")+rc(29,12,7,28,L,3.5)+rc(20,30,24,20,L,8)+st("M14 14L50 50",R,4)),
 ("Perfect Pitch",note(24,32,1.5)+st("M42 22Q48 32 42 42M50 16Q58 32 50 48",V,3)),
 ("Standing Wave",st("M38 8Q30 16 38 24T38 40T38 56",B,5)+ar(8,24,30,30,R,3,7)+ar(30,40,10,48,Y,3,7)),
 ("False Echo",bird(32,40,1.25,D,L)+bird(18,20,.85,D,V)+bird(46,20,.85,D,V)),]),
"facetborn":("#2d6f92",[
 ("Fourth Point",tri(32,34,24,B,.45)+"".join(cry(x,y,.55,L) for x,y in((32,10),(11,46),(53,46)))+cry(32,34,.8,Y)),
 ("Refract",tri(32,32,15,L,.9)+st("M6 38L24 33",Y,3.5)+st("M40 28L58 18",R,3)+st("M41 32L58 32",G,3)+st("M41 36L58 46",B,3)),
 ("Transpose",cry(16,34,1.05)+man(48,36,1.1)+st("M18 14Q32 4 44 14",L,3)+head(46,17,50,L,6)+st("M46 54Q32 62 20 54",L,3)+head(18,51,-130,L,6)),
 ("Shards",cry(32,32,.9)+"".join(g(f"rotate({i*45} 32 32)",pa("M32 4L35 14H29Z",L if i%2 else V)) for i in range(8))),
 ("Shatter",cry(18,20,.75,V,-20)+cry(46,20,.75,V,20)+cry(18,46,.75,V,15)+cry(46,46,.75,V,-15)+st("M32 8V56M10 32H54",L,2,"3 4")),
 ("Resonance",cry(20,32,1.15)+st("M32 22Q38 32 32 42M41 15Q50 32 41 49M50 8Q62 32 50 56",B,3)),]),
"cogwick":("#7d5a1c",[
 ("Field Notes",rc(14,10,30,42,L,2)+st("M20 20H38M20 27H34M20 34H30",D,2.2)+gear(42,42,10)),
 ("Prototype","".join(rc(x,18,14,20,c,2)+f'<text x="{x+7}" y="33" font-family="sans-serif" font-weight="bold" font-size="14" text-anchor="middle" fill="{D}">?</text>' for x,c in((7,L),(25,Y),(43,L)))+gear(32,48,6,S)),
 ("Recall Lever",rc(12,46,26,8,S,2)+st("M25 46L38 20",L,4)+ci(39,17,6,R)+st("M54 46Q56 26 48 18",Y,3)+head(47,15,-130,Y,6)),
 ("Wound Tight",gear(24,36,9,S)+st("M24 36L44 18",Y,4)+ri(48,12,5.5,Y,3.5)+ri(52,22,5.5,Y,3.5)+swirl(24,36,18,L,2)),
 ("Pirouette",man(32,28,1.2)+pa("M18 48L26 34H38L46 48Z",P)+st("M12 40Q8 54 32 56T54 38",L,3)+head(54,35,-80,L,6)),
 ("Wind-Up Army","".join(g(f"translate({x} {y}) scale({k})",el(0,0,11,7,S),ci(-9,-4,4,S),ci(-11,1,1.3,D),st("M11 0Q16 -2 17 4",S,2),rc(0,-13,2,7,Y),rc(-3,-15,8,3.5,Y)) for x,y,k in((22,22,1.05),(44,36,1.05),(22,50,1.05)))),]),
"gorrakai":("#6b3420",[
 ("Witness Me",man(32,36,1.5,G)+"".join(st(f"M{a} {b}L{c} {d}",Y,3) for a,b,c,d in((32,4,32,12),(12,12,18,18),(52,12,46,18),(6,30,14,30),(58,30,50,30)))),
 ("Challenge",sword(24,32,40,1.05)+sword(40,32,-40,1.05)+ri(32,32,25,R,3)),
 ("Bloodroar",pa("M12 16Q32 6 52 16V34Q44 54 32 56Q20 54 12 34Z",G)+pa("M20 28H44Q42 46 32 48Q22 46 20 28Z",D)+pa("M23 28L26 38L29 28ZM35 28L38 38L41 28Z",L)+ci(23,20,2.8,Y)+ci(41,20,2.8,Y)),
 ("Rhythm",g("translate(4 0)",rc(6,40,9,12,L)+rc(20,32,9,20,L)+rc(34,22,9,30,Y)+rc(48,10,9,42,Y))),
 ("War Beat",el(32,30,17,6,L)+pa("M15 30V46Q32 58 49 46V30Q32 40 15 30Z",R)+st("M18 38L26 48L34 40L42 48L47 38",Y,2.5)+st("M14 10L26 26M50 10L38 26",W,4)),
 ("Break the Beat",el(32,40,18,7,L)+pa("M30 10L24 28L34 26L28 46L44 22L34 24L40 10Z",Y)+st("M10 50L6 56M54 50L58 56M8 30H4M56 30H60",L,3)),]),
"blackquill":("#2e3f5a",[
 ("Light Fingers",pa("M10 46Q12 28 26 26L44 18Q50 18 48 23L38 30L52 28Q58 30 53 34L40 40Q34 52 18 54Z",L)+coin(50,14,7)),
 ("Grapple",st("M10 56L42 20",W,3,"5 3")+st("M42 20L50 12M50 12Q58 16 54 26M50 12Q42 8 34 14",S,4.5)),
 ("Everything Not Nailed Down",house(32,38,1.1,S)+bird(18,16,.8)+bird(46,16,.8)+st("M18 22V30M46 22V30",L,2,"2 3")),
 ("Informants",eye(32,24,1.25)+rc(18,40,28,12,W,2)+coin(26,46,4)+coin(38,46,4)),
 ("Counterfeit",coin(24,30,13)+ci(42,38,13,S)+ri(42,38,9,D,1.8)+st("M36 32L48 44M48 32L36 44",R,3)),
 ("Murder of Crows",bird(32,18,1)+bird(17,34,.9)+bird(47,34,.9)+bird(32,48,1)),]),
"gilded":("#6d6a1e",[
 ("Interest",coin(18,46,8)+coin(32,38,9)+coin(48,26,11)+ar(12,28,34,12,G,3.5,8)),
 ("Hostile Offer",man(46,34,1.25,R)+pa("M6 40H22Q28 36 32 40Q34 44 28 45H20V52H6Z",L)+coin(25,28,8)),
 ("Golden Rain","".join(coin(x,y,r) for x,y,r in((16,20,6),(32,12,6),(48,20,6),(22,36,6),(42,36,6)))+st("M16 8V11M48 8V11M32 22V26M22 46V50M42 46V50",Y,2.5)+el(32,54,18,4,Y)),
 ("Bounty",rc(14,8,36,48,"#e8d9b0",2)+man(32,30,1.3,D)+coin(32,48,5)+st("M19 13H45",R,3.5)),
 ("Tongue Lash",ci(16,26,12,G)+ci(12,18,4.5,L)+ci(22,18,4.5,L)+ci(12,18,2,D)+ci(22,18,2,D)+st("M20 32Q36 44 48 34",P,5)+ci(50,32,5,P)+man(52,46,.7)),
 ("Foreclose",house(32,28,1.15,S)+rc(18,38,28,15,L,1.5)+st("M22 43H42M22 48H36",D,2)+coin(48,18,8)),]),
"aeonshell":("#4d6330",[
 ("Long View",clock(22,34,13)+heart(46,24,.8)+st("M36 44H42M46 44H50M54 44H56",R,4)),
 ("Withdraw",pa("M8 44Q8 14 32 14Q56 14 56 44Z","#7d9a4a")+hr(32,30,8,L,2.4)+st("M24 26L14 22M40 26L50 22M28 38L22 44M36 38L42 44",L,2.4)+rc(6,44,52,7,"#c9cf8e",3)),
 ("Yesterday",house(34,34,1.15)+st("M52 44Q58 18 34 10Q16 8 9 24",Y,3.5)+head(8,28,105,Y,8)),
 ("Borrowed Time",pa("M18 10H46V14Q46 24 36 32Q46 40 46 50V54H18V50Q18 40 28 32Q18 24 18 14Z",L)+pa("M22 50Q24 42 32 38Q40 42 42 50Z",Y)+pa("M24 18H40Q38 26 32 29Q26 26 24 18Z",Y)+f'<text x="53" y="24" font-family="sans-serif" font-weight="bold" font-size="14" text-anchor="middle" fill="{R}">x2</text>'),
 ("Rewind",ri(32,32,21,L,3)+pa("M31 22L17 32L31 42ZM46 22L32 32L46 42Z",Y)),
 ("Slow Hour",pa("M8 48Q8 14 32 14Q56 14 56 48Z",B,.45)+st("M8 48Q8 14 32 14Q56 14 56 48Z",B,2.5)+clock(32,34,10)+ar(4,24,16,28,R,2.5,5)),]),
"cinderhoard":("#8a3a12",[
 ("Greed",pa("M8 54Q18 34 32 34Q46 34 56 54Z",Y)+coin(24,46,5)+coin(38,44,5)+eye(32,20,1.05,R,Y)),
 ("Dragonfire",pa("M6 16L22 12L26 22L20 30L6 30Z",R)+ci(16,18,2.2,Y)+pa("M24 24Q42 14 58 30Q48 28 58 42Q46 36 52 54Q38 34 22 30Z","#ff8a2a")+pa("M28 26Q40 24 46 36Q36 32 28 28Z",Y)),
 ("Take Wing",pa("M8 46Q12 14 48 8Q42 18 52 22Q42 26 46 36Q36 32 34 44Q28 34 20 46Z",R)+st("M8 46L48 8M16 40L46 24M14 42L38 38",Y,2)+ar(54,54,54,40,L,3,7)),
 ("Audit",rc(12,12,32,42,L,2)+st("M18 21H36M18 28H32M18 35H36",D,2.2)+coin(44,42,10)+st("M44 37V47M40 43L44 47L48 43",G,2.6)),
 ("Trapwork",rc(8,30,14,5,W)+rc(42,30,14,5,W)+pa("M20 32H44V54H20Z",D)+pa("M21 54L25 40L29 54ZM28 54L32 38L36 54ZM35 54L39 40L43 54Z",L)+man(32,18,.95)),
 ("For the Hoard!",shield(32,30,1.45,Y)+pa("M22 26Q32 16 42 26L38 36L32 42L26 36Z",R)+ci(28,27,1.8,L)+ci(36,27,1.8,L)),]),
"rimefolk":("#3c76a0",[
 ("Imperial Stance",crown(32,14,.8)+g("translate(32 38)",el(0,0,12,16,D),el(0,3,8,12,L),ci(-3.5,-8,1.8,L),ci(3.5,-8,1.8,L),pa("M-3 -5H3L0 -1Z","#ff9a3a"))),
 ("Close Ranks","".join(g(f"translate({x} {y}) scale(.65)",el(0,0,10,15,D),el(0,3,6.5,11,L),pa("M-3 -6H3L0 -2Z","#ff9a3a")) for x,y in((25,24),(39,24),(18,42),(32,42),(46,42)))+ar(4,32,13,32,Y,3,6)+ar(60,32,51,32,Y,3,6)),
 ("Icebreaker",pa("M6 18H58V52H6Z","#bfe6f5")+st("M6 24L20 30L16 38L32 36L36 46L58 42",D,3.5)+st("M20 30L30 22M32 36L42 28",D,2.5)+burst(20,14,3,8)),
 ("Belly Slide",g("rotate(18 32 32)",el(32,32,19,9,D)+el(33,35,16,6,L)+ci(48,28,7,D)+pa("M53 27L61 30L53 32Z","#ff9a3a")+ci(49,26,1.6,L))+st("M6 48L52 60",L,3)+speed(4,20,B)),
 ("Ice Lane",pa("M10 56L26 10H38L54 56Z","#bfe6f5")+st("M22 50L28 18M42 50L36 18",L,2.5)+ar(32,48,32,22,B,4,9)),
 ("Whiteout",snow(32,32,24)+snow(12,14,8,B,2)+snow(52,50,8,B,2)),]),
"pyrekin":("#8f2f12",[
 ("Rekindle",flame(32,26,1.2)+el(32,50,16,4,D)+st("M12 44Q8 26 18 16",Y,3)+head(20,13,-40,Y,6)),
 ("Flashover",flame(46,30,1)+st("M6 24H28M10 32H30M6 40H28",Y,3.5)+flame(20,46,.4)),
 ("Backdraft",flame(32,32,.95)+ar(6,32,20,32,L,3,7)+ar(58,32,44,32,L,3,7)+ar(32,4,32,14,L,3,6)+ar(32,60,32,49,L,3,6)),
 ("Warmth",flame(32,40,.85)+st("M14 28Q10 20 14 12M24 20Q20 13 24 6M40 20Q44 13 40 6M50 28Q54 20 50 12",Y,3)),
 ("Pass the Torch",rc(29,30,6,26,W,2,14)+flame(35,18,.85)+heart(14,24,.55)+plus(52,34,5)),
 ("Firebreak",flame(14,36,.9)+flame(32,34,1.05)+flame(50,36,.9)+st("M6 54H58",D,4)),]),
"gelatinate":("#2f7a4a",[
 ("Room for One More",slimeb(32,32,1.8)+man(24,44,.55,D)+man(40,44,.55,D)),
 ("Swallow",slimeb(24,36,1.4)+pa("M34 30Q46 24 50 32Q46 44 34 42Z",D)+man(50,34,.8)+ar(58,16,44,20,Y,3,6)),
 ("Splat",pa("M4 46Q10 36 20 42Q24 32 32 40Q42 30 46 42Q56 38 60 48Q48 56 32 54Q14 56 4 46Z",G)+ar(32,8,32,30,L,4,9)+ci(27,46,2,D)+ci(37,46,2,D)),
 ("Refined Palate",crown(32,12,.6)+slimeb(32,34,1.15,P)+cry(14,46,.55)+rock(50,46,.55)),
 ("Dissolve",shield(34,34,1.25,S)+pa("M20 12Q30 8 36 14V28Q34 34 32 28V22Q30 30 27 40Q24 44 23 36V24Q18 20 20 12Z",G)+ci(27,50,3,G)+ci(34,42,2.4,G)),
 ("Unmould",slimeb(18,20,.8,P)+slimeb(46,20,.8,P)+slimeb(18,46,.8,P)+slimeb(46,46,.8,P)+st("M32 26V40M25 33H39",L,3)),]),
"ninecourts":("#8a4a63",[
 ("Lands on Feet",cath(32,22,.95)+paw(20,46,.75)+paw(44,46,.75)+st("M8 10Q14 6 18 12",L,2.5)+st("M10 57H54",Y,3)),
 ("Pounce",paw(36,34,1.7)+st("M8 12L18 22M6 26L15 30M20 6L26 16",Y,3.5)),
 ("Knock It Off the Table",rc(6,38,34,6,W)+rc(10,44,5,14,W)+rc(30,44,5,14,W)+paw(20,28,.8)+g("rotate(35 48 40)",pa("M42 32H54L52 48H44Z",B))+st("M34 26Q46 22 50 30",L,2.5,"3 3")),
 ("Tenth Life",heart(32,32,1.7)+f'<text x="32" y="38" font-family="sans-serif" font-weight="bold" font-size="17" text-anchor="middle" fill="{L}">10</text>'),
 ("Black Cat",cath(32,34,1.35,D)+moon(50,14,.6)),
 ("Curiosity",cath(20,42,.95)+st("M34 38Q42 34 44 26",L,2,"3 3")+cloud(46,18,.9,S)+f'<text x="46" y="24" font-family="sans-serif" font-weight="bold" font-size="17" text-anchor="middle" fill="{D}">?</text>'),]),
"masquerade":("#6a2446",[
 ("Encore",mask(32,28,1.2)+st("M12 44Q20 58 38 54",Y,3.5)+head(43,51,-30,Y,7)),
 ("Switcheroo",mask(18,24,.8)+mask(46,42,.8,Y,0)+st("M30 14Q44 12 48 24",L,3)+head(49,28,85,L,6)+st("M34 52Q20 54 16 42",L,3)+head(15,38,-95,L,6)),
 ("House of Mirrors",rc(8,10,15,42,B)+rc(41,10,15,42,B)+man(15,34,.75,L,.6)+man(48,34,.75,L,.6)+man(32,36,1.15)),
 ("Familiar Face",mask(32,30,1.35)+plus(50,50,5)+st("M10 10L16 16M54 10L48 16",Y,3)),
 ("Steal Face",man(40,36,1.6,S)+mask(30,26,.9,Y,1,-12)+ar(24,40,8,50,L,3,7)),
 ("Paranoia",man(32,40,1.2)+eye(14,16,.6,R)+eye(50,16,.6,R)+eye(10,36,.5,R)+eye(54,36,.5,R)+f'<text x="32" y="20" font-family="sans-serif" font-weight="bold" font-size="18" text-anchor="middle" fill="{Y}">?!</text>'),]),
"tempestari":("#35537f",[
 ("Eye of the Storm",cloud(32,18,1.1)+swirl(32,42,14,L,2.5)+ci(32,42,3,Y)),
 ("Gale",st("M6 22H36Q46 22 44 14Q40 8 35 14M6 32H50Q60 32 57 42Q52 48 47 42M6 42H30Q38 42 36 50Q32 55 28 50",L,4)),
 ("Updraft",man(32,20,1.15)+st("M16 54Q32 46 48 54M20 46Q32 40 44 46M24 38Q32 34 40 38",B,3)+ar(10,40,10,18,Y,3,7)+ar(54,40,54,18,Y,3,7)),
 ("Static",ci(32,32,9,B)+"".join(g(f"rotate({i*90+45} 32 32)",bolt(32,11,.55)) for i in range(4))),
 ("Call Down",cloud(32,14,1.1)+bolt(32,36,1.05)+el(32,55,16,4,Y,0)+el(32,55,10,2.2,"#35537f")),
 ("Bottle Me",pa("M8 44Q12 38 22 40H40L56 30Q54 42 44 48Q38 54 28 54Q14 54 8 44Z",Y)+st("M48 28Q38 22 46 14Q52 8 44 4",B,4)+ar(20,12,28,34,L,3,7)),]),
"athenaeum":("#5a4326",[
 ("Take Notes",rc(12,14,32,40,L,2)+st("M18 24H36M18 31H36M18 38H28",D,2.2)+g("rotate(35 46 26)",pa("M43 6H49V34L46 42L43 34Z",Y))),
 ("Silence in the Library",book(32,46,.85)+owlh(32,20,1)+rc(30,22,4,14,L,2)),
 ("Detention",man(32,36,1.3)+st("M14 12V54M23 12V54M32 12V54M41 12V54M50 12V54M10 12H54M10 54H54",Y,2.8)),
 ("Cramming",book(32,50,.75)+book(32,38,.75,L,B)+book(32,26,.75,L,G)+bolt(50,14,.65)),
 ("Copy Homework",rc(10,12,22,30,L,2)+st("M14 20H27M14 26H27M14 32H22",D,2)+rc(32,24,22,30,B,2,0)+st("M36 32H49M36 38H49M36 44H44",D,2)+ar(34,14,46,20,Y,3,6)),
 ("Paper Storm","".join(rc(x,y,13,16,L,1,t) for x,y,t in((8,10,-20),(36,6,25),(24,26,8),(6,36,30),(42,34,-28)))+st("M14 58Q32 50 52 58",B,3)),]),
"larderfolk":("#8a5a1c",[
 ("Second Breakfast",el(32,36,22,12,L)+el(32,35,16,8,"#d8cdb4")+ci(26,34,6,Y)+el(39,36,6,3,R,-20)+f'<text x="50" y="20" font-family="sans-serif" font-weight="bold" font-size="17" text-anchor="middle" fill="{Y}">2</text>'),
 ("Soup's On",cup(32,38,1.05)+st("M22 24Q18 18 22 12M32 22Q28 15 32 8M42 24Q46 18 42 12",L,3)+plus(54,14,4)),
 ("Boiling Over",g("rotate(-38 24 24)",cup(24,24,.85))+pa("M28 24Q44 30 58 54H16Q28 44 28 24Z","#f0a04a")+ci(38,46,3,Y)+ci(46,50,2.4,Y)),
 ("Nobody Notices",man(32,34,1.3,G,.5)+eye(32,22,.9)+st("M16 34L48 10",R,4)+tree(12,48,.5)+tree(52,48,.5)),
 ("Snare",st("M12 56Q8 22 40 14",W,4.5)+el(24,20,7,3.8,G,-35)+el(14,34,7,3.8,G,-70)+st("M40 14V38",L,2.2)+f'<ellipse cx="40" cy="45" rx="14" ry="6" fill="none" stroke="{L}" stroke-width="3"/>'+paw(40,43,.6,Y)+st("M22 56H56",L,3)),
 ("Set the Dogs On","".join(g(f"translate({x} {y}) scale({k})",pa("M-14 0L-6 -5H8L12 -11L18 -6L14 0L10 2L13 11H9L5 4H-5L-10 11H-14L-10 3Z",f)) for x,y,k,f in((28,16,.95,W),(38,34,1,L),(26,52,.95,"#d9a86c")))),]),
"thistledown":("#4f7f3a",[
 ("Head of the Pack",bun(32,32,1.15)+bun(14,48,.6,"#d9c4a0")+bun(50,48,.6,"#d9c4a0")+ar(54,26,54,8,Y,3,7)),
 ("Zigzag",st("M8 50L20 34L30 46L42 24",Y,3.5)+bun(47,20,.75)+st("M4 18H20M8 26H18",R,2.5,"3 3")),
 ("The Great Hop",rock(32,48,1.2)+st("M8 48Q32 -8 54 42",L,3,"4 4")+bun(32,18,.7)+head(55,46,75,L,6)),
 ("Harmless",bun(32,32,1.2)+"".join(ci(x,y,2.6,P)+ci(x+4,y,2.6,L)+ci(x,y+4,2.6,L) for x,y in((10,44),(50,46),(48,12)))),
 ("Go for the Throat",g("translate(32 32)",pa("M-20 -12Q0 -22 20 -12L16 4Q0 -4 -16 4Z",L),pa("M-14 -3L-10 15L-6 -5ZM14 -3L10 15L6 -5Z",L),st("M-12 20Q0 28 12 20",R,4),ci(-9,-10,2.6,R),ci(9,-10,2.6,R))),
 ("Down the Hole",el(32,46,21,9,W)+el(32,46,15,6,D)+st("M26 30V14M38 30V14",L,0)+el(27,34,3.2,10,L)+el(37,34,3.2,10,L)+ar(32,4,32,20,Y,3.5,8)),]),
"lingering":("#2c5560",[
 ("Follow Me",lamp(42,28,1.15)+man(16,44,.95)+st("M24 40Q30 36 33 32",Y,2.5,"3 3")),
 ("Move In",house(36,36,1.2,S)+ghost(20,24,.9)+ar(26,34,34,42,Y,3,6)),
 ("Lights Out",lamp(32,32,0)+pa("M32 8Q46 8 46 22Q46 30 40 36V42H24V36Q18 30 18 22Q18 8 32 8Z","#4a5a66")+rc(25,44,14,8,S,2)+st("M14 10L50 54",R,4)),
 ("Pile of Things",rc(12,38,18,14,W,1,10)+gear(44,44,8,S)+rc(28,24,18,14,"#8a6a4a",1,-14)+ghost(32,16,.65)),
 ("Fling",ghost(14,38,.85)+rock(40,18,.7)+rock(50,34,.6)+rock(34,34,.5)+st("M22 26Q28 16 32 16M26 38L42 40",L,2.5,"3 3")),
 ("Slam the Doors",rc(10,12,20,40,W,1)+rc(34,12,20,40,W,1)+ci(26,32,2.2,Y)+ci(38,32,2.2,Y)+st("M32 6V58",L,3)+burst(32,32,3,8)),]),
"somnari":("#4a3b80",[
 ("Hush Now",moon(30,32,1.35)+z(44,12,8)+z(50,28,5)),
 ("Drowsy",man(32,42,1.15)+z(14,12,10,V)+z(30,8,8,V)+z(44,14,10,V)),
 ("Dream Again",cloud(34,24,1.3,V)+ci(18,42,4,V)+ci(12,52,2.6,V)+man(34,24,.75,L)+plus(52,48,5)),
 ("Don't Look",eye(32,36,1.35,S)+st("M12 36Q32 50 52 36",D,3)+st("M12 14L52 54",R,4)),
 ("Grab",pa("M20 60V38L14 24Q18 20 22 26L24 12Q28 8 30 14V24L34 10Q38 8 39 14L38 26L44 14Q48 14 48 19L44 32L50 28Q54 30 52 34L42 48V60Z",V)),
 ("Everyone's Fear",g("translate(32 28)",pa("M-20 14Q-22 -18 0 -20Q22 -18 20 14L12 8L6 16L0 8L-6 16L-12 8Z",D),ci(-7,-5,4,R),ci(7,-5,4,R))+man(16,52,.6)+man(48,52,.6)),]),
"greyfall":("#3f4a58",[
 ("Quorum","".join(rc(x,y,9,9,S if (x+y)%2 else L,1) for x,y in((17,17),(28,17),(39,17),(17,28),(28,28),(39,28),(17,39),(28,39),(39,39)))+ri(32,32,25,B,3)),
 ("Reshape","".join(rc(6+i%2*8,24+i//2*8,7,7,L,1) for i in range(4))+ar(24,32,36,32,B,3.5,8)+rc(40,14,16,38,S,1)+st("M40 26H56M40 38H56",D,2)),
 ("Motion Carried","".join(rc(x,y,8,8,L,1) for x,y in((6,8),(50,8),(6,48),(50,48)))+rc(20,20,24,24,B,2)+ar(14,16,20,21,L,2.5,5)+ar(50,16,44,21,L,2.5,5)+ar(14,48,20,43,L,2.5,5)+ar(50,48,44,43,L,2.5,5)),
 ("Minority Report","".join(rc(8+i%2*9,36+i//2*9,8,8,S,1) for i in range(4))+rc(42,12,12,12,R,1,20)+st("M28 36L38 27",L,2.5,"3 3")+ar(56,44,56,30,Y,3,7)),
 ("Disassemble",house(26,34,1.15,S)+"".join(rc(x,y,5,5,L,1,t) for x,y,t in((40,14,10),(48,22,30),(46,34,15),(54,42,40),(42,46,0)))+st("M38 30L44 26",R,2)),
 ("Fork",st("M32 56V36L16 16M32 36L48 16",B,5)+rc(10,8,12,12,L,1)+rc(42,8,12,12,L,1)),]),
"fablefolk":("#7a4a1e",[
 ("Foreshadowing",book(32,46,.85)+man(16,20,.8)+st("M25 22H38",Y,2.8,"3 4")+man(48,20,.8,L,.4)),
 ("Meanwhile",rc(6,14,22,34,L,2)+rc(36,14,22,34,L,2)+man(17,32,.9,"#7a4a1e")+man(47,32,.9,"#7a4a1e")+ar(26,54,40,54,Y,3,7)),
 ("But It Was Not So",book(32,38,1.15)+st("M18 32H28M36 32H46M18 38H28M36 38H46",D,2)+st("M14 26L50 48",R,4)+st("M46 16Q32 6 20 14",Y,3)+head(17,17,130,Y,6)),
 ("All Grown Up",pa("M8 34H24L21 48H11Z",W)+st("M9 34Q16 20 23 34",W,2.5)+g("translate(34 34) rotate(15)",rc(-1.5,-10,3,28,W),pa("M-1 -10Q-12 -10 -11 2L-1 -1Z",S))+st("M44 26Q58 34 44 46M44 26V46M42 36H58",L,2.6)),
 ("Off the Path",st("M8 54Q20 40 30 44T44 26",L,3,"2 6")+tree(50,20,.7)+tree(16,20,.6)+"".join(el(x,y,2.6,3.8,Y,t) for x,y,t in((14,46,30),(26,38,60),(38,40,40)))),
 ("What Big Teeth",pa("M6 20L20 14L24 6L32 14H42L56 26L52 34H8Z",S)+pa("M8 34H52L46 50L20 52L8 44Z",R)+pa("M12 34L16 43L20 34ZM24 34L28 44L32 34ZM36 34L40 43L44 34Z",L)+pa("M16 51L20 42L24 51.6ZM30 51L34 42L38 50.6Z",L)+ci(28,23,3,Y)),]),
"signal":("#2b5a5e",[
 ("Now Showing",tv(32,34,1.4)+eye(32,34,.75,L)),
 ("Static",tv(32,34,1.4)+"".join(rc(17+(i*7)%30,24+(i*5)%20,4,3,L if i%2 else D,0) for i in range(16))),
 ("Rerun",tv(28,28,1.1)+st("M50 24Q58 44 40 52H24",Y,3.5)+head(19,52,180,Y,7)),
 ("Earworm",pa("M20 40Q10 14 32 12Q50 12 48 28Q46 36 38 40Q36 52 28 52Q22 52 20 40Z","#e0a985")+st("M28 34Q24 20 34 20Q42 22 38 30",D,2.6)+st("M36 34Q46 32 48 40T58 42",G,4)+ci(58,42,3,G)),
 ("Join In",note(14,22,.95,Y)+man(14,46,.85)+man(32,46,.85)+man(50,46,.85)+note(32,20,.75,B)+note(50,22,.75,B)),
 ("Fade Out",st("M6 32Q10 8 15 32T24 32",L,3.5)+st("M24 32Q28 18 32 32T40 32",L,3,"",.7)+st("M40 32Q43 25 46 32T52 32H60",L,2.5,"",.45)),]),
}
