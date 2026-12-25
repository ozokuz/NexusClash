"""Support abilities: one passive (SP) and one cast (S) for every Hero. (hero, slot, name, text, icon)"""
from icons_base import *
from icons_more import *
C="#4a5064"
def crate(x,y,s=1,f=W): return g(f"translate({x} {y}) scale({s})",rc(-11,-10,22,20,f,1.5),st("M-11 -10L11 10M11 -10L-11 10",D,1.8,"",.55),st("M-10 -9H10V9H-10Z",L,1.8,"",.8))
def sack(x,y,s=1,f="#c9a877"): return g(f"translate({x} {y}) scale({s})",pa("M-5 -10H5L4 -6Q14 2 10 12H-10Q-14 2 -4 -6Z",f),st("M-5 -6H5",D,2))
def sprout(x,y,s=1): return g(f"translate({x} {y}) scale({s})",st("M0 12V-2",G,3),el(-6,-4,7,4,G,25),el(6,-7,7,4,G,-25))
def ground(y=54,c=W): return st(f"M8 {y}H56",c,3)
def up(x,y,c=G): return ar(x,y+8,x,y-9,c,3.5,8)
def loop(x,y,r,c=Y): return st(f"M{x-r} {y}A{r} {r} 0 0 1 {x+r*.7:.1f} {y-r*.7:.1f}",c,3)+head(x+r*.8,y-r*.55,60,c,7)+st(f"M{x+r} {y}A{r} {r} 0 0 1 {x-r*.7:.1f} {y+r*.7:.1f}",c,3)+head(x-r*.8,y+r*.55,240,c,7)
def cart(x,y,s=1): return g(f"translate({x} {y}) scale({s})",pa("M-15 -6H15L11 7H-11Z",W),ci(-8,11,5,S),ci(8,11,5,S),st("M15 -6L21 -12",W,3))
def pick(x,y,s=1): return g(f"translate({x} {y}) rotate(40) scale({s})",rc(-2,-12,4,30,W),st("M-14 -8Q0 -20 14 -8",S,5))
def flag(x,y,s=1,f=R): return g(f"translate({x} {y}) scale({s})",rc(-1.5,-16,3,32,L),pa("M1.5 -16H20L15 -9L20 -2H1.5Z",f))
def scroll(x,y,s=1): return g(f"translate({x} {y}) scale({s})",rc(-13,-13,26,26,L,1),rc(-16,-17,32,6,W,3),rc(-16,11,32,6,W,3))
def bell(x,y,s=1): return g(f"translate({x} {y}) scale({s})",pa("M-11 8Q-8 5 -8 -4Q-8 -13 0 -13Q8 -13 8 -4Q8 5 11 8Z",Y),ci(0,11,3,Y))
def deps(y=40,s=1): return tree(14,y,.62*s)+rock(32,y+3,.8*s)+cry(50,y,.75*s)
def drop(x,y,s=1,f=B): return g(f"translate({x} {y}) scale({s})",pa("M0 -13Q10 0 8 6Q5 12 0 12Q-5 12 -8 6Q-10 0 0 -13Z",f))
def horn(x,y,s=1): return g(f"translate({x} {y}) scale({s})",pa("M-14 3L8 -11V15L-14 7Z",Y),rc(-18,1,6,8,W),st("M13 -6Q18 2 13 10M18 -11Q26 2 18 15",L,2.5))
def bubble(x,y,s=1,f=L): return g(f"translate({x} {y}) scale({s})",rc(-14,-12,28,18,f,6),pa("M-6 5L-9 13L3 5Z",f))
A=[]
def a(h,sp,s):
    if sp: A.append((h,"SP",*sp))
    if s: A.append((h,"S",*s))
a("Foreman-01",0,("Double Shift","one building works at double speed for a while, then needs a rest.",house(26,38,1.25,S)+gear(47,20,8)+clock(47,46,8)))
a("Bulwark",("Load Bearer","carries a full load of Goods wherever it walks, and drops it off at any Stockpile it passes.",robot(32,42,.95)+crate(32,14,.85)),
 ("Hold the Door","braces a friendly building. It can't lose health for a few seconds, but it stops working.",house(28,38,1.3,S)+rc(44,18,5,36,Y,1,-18)+shield(49,20,.65,B)))
a("Captain Maren Vale",0,("Many Hands","every nearby Worker drops what it is doing and helps build or repair one chosen building.",house(32,22,1.1)+man(14,48,.85,Y)+man(32,50,.85,Y)+man(50,48,.85,Y)))
a("Archmage Ysolde Tarn",("Wellspring","Mana Wells near her refill faster.",pa("M14 34H50L46 54H18Z",S)+el(32,34,18,6,V)+drop(32,16,.8,V)+up(52,22)),0)
a("Skip Quicktail",0,("Clear-Cut","fells every tree in a small area at once, ready for others to collect.",rc(12,40,40,8,W,4)+ci(52,44,4,"#e6bd86")+rc(8,49,40,8,"#8a5a34",4)+ci(48,53,4,"#e6bd86")+pa("M22 30L44 12L50 20L30 33Z",S)+rc(14,26,20,3.5,W,1,-40)))
a("Ithrenne Rootspeaker",0,("Transplant","lifts a Sapling building out of the ground and plants it somewhere else nearby.",sprout(16,40,1)+sprout(48,40,1.1)+st("M18 22Q32 6 45 20",Y,3,"5 4")+head(47,23,60,Y,7)+ground()))
a("Caelith of the Last Arrow",("Forest Paths","friendly Units walk faster near trees.",tree(14,30,.95)+tree(50,30,.95)+st("M32 56Q26 44 34 34T32 12",Y,4,"6 5")),
 ("Watching Arrow","shoots an arrow into the ground. It gives sight around it until someone pulls it out.",st("M32 52V20",W,3.5)+pa("M32 58L27 48H37Z",S)+pa("M32 26L25 16V8L32 15L39 8V16Z",L)+eye(32,36,.85)))
a("Thane Brunhild Oathanvil",("Clan Pride","dwarves near her dig and build faster.",hammer(28,30,-30,.9)+up(50,22)+ground()),
 ("Raise the Hall","spends Powder to finish the current Depth of one building at once.",house(32,18,1.05,S)+st("M22 36H42M24 44H40M26 52H38",Y,4)+ar(54,32,54,56,L,3,7)))
a("Old Dregg Deepdelver",0,("Prospect","taps the ground and finds a small hidden pocket of Ore.",pick(24,26,.95)+rock(46,46,1,"#c98b55")+burst(34,40,2.5,7,8)))
a("Boss Grizzik",("Magpie","Scrap near him rolls toward his feet, so nobody has to carry it.",gear(32,32,8,S)+rock(12,16,.55)+gear(52,14,5)+rc(8,46,10,6,W,1,20)+ar(18,20,24,26,Y,3,6)+ar(47,19,40,26,Y,3,6)+ar(19,46,25,39,Y,3,6)),
 ("Kick It","cranks every goblin building nearby at once, and for once none of them take damage.",house(24,38,1.1,W)+house(46,42,.75,W)+gear(46,18,9)+st("M54 12L60 6",L,3)))
a("Auntie Fizz",("Tidy Bang","goblin buildings near her leave extra Scrap when they are destroyed.",burst(26,28,8,18,10,R)+gear(46,46,8,S)+plus(50,20,5)),0)
a("Marshal Oswin the Late",("Muster Roll","Graveyards near him supply Remains faster.",doc(24,32,1.05)+skull(46,42,.85)+up(50,16)),
 ("Fatigue Duty","nearby undead haul and build for a while as if they were Workers.",skull(32,18,.95)+hammer(18,40,-30,.65)+crate(46,46,.85)))
a("Sister Pallor",("Last Rites","Remains near her keep for much longer.",skull(26,38,1)+clock(47,20,9)+st("M14 56H40",L,3)),
 ("Collect the Fallen","draws all Remains in an area to one spot.",skull(32,34,.8)+skull(12,14,.45)+skull(52,14,.45)+skull(52,54,.45)+ar(17,18,23,25,Y,3,6)+ar(47,18,41,25,Y,3,6)+ar(48,50,41,43,Y,3,6)))
a("Mother Morel",("Compost","enemies who die near her feed the Mycelium, which spreads where they fell.",skull(32,40,.75)+shroom(16,34,.65)+shroom(48,34,.65)+st("M8 54Q20 48 32 54T56 54",G,3)),
 ("Spore Print","leaves a hidden mushroom that gives sight and lasts until it is found.",shroom(32,40,1.1,"#7a6a8a")+eye(32,14,.8)+st("M12 54H52",W,2.5,"4 4")))
a("Queen Amberlyn IV",0,("Royal Decree","one hive cell counts as touching two more neighbours for a while.",hx(32,36,10)+hr(32,16,9,L)+hr(49,46,9,L)+hr(15,46,9,L)+crown(32,36,.45,D)))
a("Khanra Swiftmane",("Outriders","Units riding with her see further.",horse(22,38,1.15)+eye(46,18,.8)),
 ("Break Camp","one building packs up at once and is ready to roll.",tent(22,22,.85)+cart(38,46,.85)+ar(42,16,52,28,Y)))
a("Mount Aldra",("Bedrock","giants sitting near her work faster.",rock(32,40,1.6)+gear(50,16,7)+up(12,22)),
 ("Shake the Ground","stamps, and nearby Deposits shed loose pieces that anyone can pick up.",rock(32,24,1.3)+rock(12,50,.5)+rock(52,50,.5)+st("M8 40L14 34M56 40L50 34M24 46L20 52M40 46L44 52",Y,3)+rock(32,54,.45)))
a("Pebble",("Picky Eater","gets twice as much out of every Raw resource it eats.",rock(26,40,1.4)+ci(20,38,2.4,D)+ci(30,38,2.4,D)+cry(48,18,.75)+st("M20 47H31",D,2.5)),
 ("Roll Along","rolls downhill or along a path, carrying Goods with it at great speed.",rock(26,34,1.4)+crate(26,30,.55)+st("M44 24H56M46 34H60M44 44H56",L,3)+ground()))
a("Admiral Octavia Inkwell",("Fleet Memory","pilots near her learn from fights they only watched.",el(26,34,11,12,P)+ci(22,33,2,D)+ci(30,33,2,D)+book(46,18,.6)+up(50,44)),
 ("Spare Suit","builds one simple suit on the spot, out of whatever is lying around.",ci(32,18,10,B)+rc(20,28,24,22,S,4)+rc(14,30,6,14,S,3)+rc(44,30,6,14,S,3)+plus(32,39,5,Y)))
a("Doctor Mimsy",0,("House Call","squeezes into any friendly building and repairs it from the inside.",house(32,34,1.5)+el(32,41,6,7,P)+ci(30,40,1.3,D)+ci(34,40,1.3,D)+plus(52,14,6)))
a("Duchess Noctelle",("Night Map","places a pulse has shown stay visible for longer.",ri(32,32,8,L,2.5)+ri(32,32,16,L,2)+ri(32,32,24,L,1.6,"4 5")+clock(48,48,8)),
 ("Hang the Lantern","leaves a sleeping bat under a Cliff edge or roof. It pulses on its own until it is found.",rc(10,8,44,6,W)+pa("M32 14L44 32L36 28L32 40L28 28L20 32Z",S)+st("M16 40Q32 58 48 40",B,3)+st("M22 36Q32 48 42 36",B,2.5)))
a("Brother Sonar",0,("Listen Closely","chooses one place on the Map and hears everything there for a few seconds.",st("M22 44Q14 34 18 22Q24 10 36 14Q46 18 42 30Q38 36 34 40Q32 50 25 49",L,4)+st("M27 28Q30 20 35 26",L,3)+st("M50 14Q58 26 50 40",B,3)))
a("Vertex",("Perfect Cut","Crystal gathered near Vertex goes a little further.",cry(24,34,1.35)+plus(46,20,6)+cry(46,46,.6)),
 ("Seed Crystal","grows a new, small Crystal Deposit.",cry(22,38,.8)+cry(34,32,1.2)+cry(46,40,.7)+ground()+plus(52,14,5)))
a("The Flawed One",("Leave a Piece","splinters it sheds turn into a little Crystal.",cry(26,24,1.1,"#8a5fc4")+cry(46,44,.5)+cry(30,52,.45)+cry(14,48,.45)+ar(48,16,48,32,Y,3,7)),
 ("Bud","draws a new person out of any Crystal Deposit nearby, held or not.",cry(20,36,1.35)+man(46,42,1.1)+ar(29,24,39,28,Y,3,7)))
a("Tilda Tock",("Clockwork Manners","machines and buildings near her never slow down for want of a full crew.",gear(24,34,10)+house(46,40,.8)+clock(46,16,8)),
 ("Toy Couriers","clockwork mice carry Goods between two buildings for a while.",house(14,24,.7)+house(50,24,.7)+el(32,46,9,6,S)+ci(24,42,3,S)+ci(36,37,2,Y)+st("M41 47Q50 50 54 44",S,2)+st("M22 24H42",Y,3,"4 4")))
a("Warmother Ursha",("Oath-Keeper","broken Oaths weaken the orcs for less time while she lives.",scroll(26,34,.95)+st("M18 32L25 39L36 26",G,4)+clock(49,16,8)),
 ("Swear It Loud","changes the current Oath for another of the three, once.",scroll(32,34,1.05)+loop(32,34,9,R)))
a("Skarn One-Drum",("Work Song","nearby Workers and builders keep time and get more done.",el(22,42,11,5,W)+rc(11,30,22,12,R,1)+el(22,30,11,5,L)+note(46,22,1.05,Y)+hammer(46,46,-30,.45)),
 ("Sound the Moot","friendly Units anywhere hear the call and hurry to him.",horn(28,24,.95)+man(14,50,.7)+man(32,50,.7)+man(50,50,.7)))
a("Baron Bogsworth",0,("Pull Strings","the board of Mercenaries changes at once, and he sees it first.",rc(10,12,36,30,W,2)+man(20,28,.75)+man(35,28,.75)+loop(47,45,9)))
a("Lady Croakwell",("Fine Print Reader","contracts signed near her last longer.",doc(24,34,1.1)+ri(42,38,9,L,3)+st("M48 45L56 54",W,4)+clock(48,15,7)),0)
a("Elder Mossback",("Good Credit","the Side can carry more Debt before production freezes.",coin(20,42,8)+coin(20,34,8)+coin(20,26,8)+st("M34 18H54",R,3,"4 4")+up(44,38)),0)
a("Tempest Tock-Tock",("Head Start","Units and buildings ordered near her arrive with a little of the work already done.",clock(26,34,14)+ar(44,34,58,34,Y)+st("M44 22H50M44 46H50",L,3)),
 ("Sooner","spends Sand to finish whatever one building is making.",pa("M16 10H44L32 31L44 54H16L28 31Z",L)+pa("M22 18H38L30 28Z",Y)+pa("M20 50L30 40L40 50Z",Y)+bolt(51,32,.8)))
a("Vexarra, the Waking Dream",("Dragon's Nose","smells where every other Side keeps its richest Stockpile.",pa("M10 40Q14 22 34 22L52 30Q56 36 50 42L30 46Q16 48 10 40Z",R)+ci(47,33,2,D)+ci(26,30,3,Y)+coin(52,14,6)+st("M50 22Q44 16 47 10",L,2.2)),
 ("Airlift","carries one building's worth of Goods from anywhere straight to the Hoard.",sack(32,42,1)+pa("M32 26Q20 10 6 16Q18 18 20 28Z",R)+pa("M32 26Q44 10 58 16Q46 18 44 28Z",R)))
a("Skitch the Taxman",0,("Tax Season","every kobold building pays a small sum into the Hoard at once.",house(12,18,.55)+house(32,14,.55)+house(52,18,.55)+ar(14,28,24,38,Y,3,7)+ar(32,24,32,36,Y,3,7)+ar(50,28,40,38,Y,3,7)+coin(26,50,7)+coin(38,50,7)))
a("Emperor Augustin",("Cold Storage","Ice melts more slowly in Stockpiles near him.",crate(28,38,1.2,B)+snow(28,38,8,L,2)+clock(49,16,8)),
 ("Deep Freeze","freezes a wide patch of ground, ready to build and slide on.",el(32,42,24,12,B)+el(32,40,18,8,L)+snow(32,18,11,L)))
a("Pip Snowdrift",("Fresh Tracks","sees which way enemies went by the marks they leave on ice.",el(32,38,24,16,B,-10)+paw(20,44,.5,D)+paw(32,34,.5,D)+paw(45,26,.5,D)+eye(48,12,.6)),0)
a("Ashka Neverout",("Pilot Light","new flames near her start with more to burn.",flame(24,38,1.1)+flame(48,42,.6)+plus(48,18,5)),
 ("Controlled Burn","turns a tree or an unwanted building into Ash at once.",tree(20,34,1)+flame(20,40,.7)+ar(33,34,42,34,L,3,7)+pa("M42 52Q44 38 50 38Q57 40 60 52Z",S)+ground()))
a("Old Hearth",("Gather Round","new arrivals come sooner while he sits still.",flame(32,30,1.1)+man(12,46,.8)+man(52,46,.8)+up(52,18)),
 ("Bank the Coals","he and the flames near him rest. They don't burn down, but they can't act.",flame(32,34,.85)+pa("M10 52Q32 38 54 52Z",S)+z(42,10,7)+z(52,20,5)))
a("Big Glorp",("Drip","leaves small puddles that friendly slimes can eat instead of a Good.",slimeb(28,28,1.15)+el(16,52,7,3,G)+el(36,54,9,3.5,G)+el(52,48,5,2.5,G)),
 ("Haul","swallows a whole load of Goods and spits it out at a Stockpile.",slimeb(32,32,1.55)+crate(32,48,.5)))
a("Duchess Aspic",("Table Manners","slimes near her change jobs without any waste. Half of the Good is returned.",cup(28,36,.95)+loop(49,16,8)),
 ("Second Course","one slime nearby changes to any job without eating at all.",slimeb(18,42,.8)+slimeb(47,42,.8,P)+ar(27,30,39,30,Y)+st("M20 14Q32 6 44 14",L,3)))
a("Matriarch Velisse",0,("Spin","fills the nearest building with fresh Silk.",ci(32,32,14,L)+st("M20 26Q32 34 44 26M19 33Q32 42 45 33M23 41Q32 46 41 41",S,2)+st("M44 40Q56 46 54 58",L,2.5)))
a("Dapper Longlegs",("After You","friendly spiders glide faster on Cables near him.",st("M6 14L58 28",L,2.5)+el(30,34,9,7,V)+st("M30 27V21M22 34L14 42M38 34L46 42M24 38L18 48M36 38L42 48",V,2.5)+st("M8 32H15M6 39H13",Y,3)),0)
a("Lord Whiskerton the Ninth",("Cat Nap","cats near him need only half as much sleep.",cath(28,38,1.15,S)+z(42,12,9)+z(53,24,6)),
 ("Land on the Roof","climbs any building in sight and looks out from it, seeing far.",house(32,46,1.3)+cath(32,20,.75,S)+eye(52,18,.6)))
a("Granny Marmalade",0,("Read the Cards","shows what every other Side is building right now.",rc(12,18,16,26,L,2,-14)+rc(36,18,16,26,L,2,14)+rc(24,14,16,28,V,2)+cry(32,28,.6,Y)+eye(32,52,.65)))
a("The Impresario",("Dress Rehearsal","putting on a disguise near him costs no Mask.",mask(24,34,1.1)+mask(44,28,.8,Y,0,12)+st("M46 50L56 40M46 40L56 50",G,3.5)),
 ("Set Change","one friendly building takes on the look of another kind, even while enemies watch.",house(16,38,.85)+rook(48,38,.85,Y)+ar(26,18,40,18,L)+st("M8 56H56",R,3)))
a("Nobody",("Among Them","sees what is happening inside any enemy building it stands next to.",house(24,36,1.25,S)+eye(24,42,.55)+man(50,42,1,V)),
 ("Day Job","works in an enemy building for a while, and its wages go to your Stockpile.",man(18,40,1.1,V)+hammer(38,28,-20,.7)+coin(51,48,7)))
a("Conductor Marguerite Squeak",("Good Connections","trains near her wait for Units who are nearly there.",train(24,40,.9)+man(52,40,.9)+clock(46,14,8)),0)
a("Big Tony Threetails",("Fair Wages","buildings near him never lose crew, and work on through a raid.",house(24,34,1.2,W)+man(48,42,.9)+coin(50,18,7)),0)
a("Zephyrine of the Open Sky",("Tailwind","friendly Units walking the way the wind blows are faster.",man(18,40,1)+st("M28 22H46Q54 22 52 15Q48 11 45 16M28 32H56M28 42H44Q52 43 50 50Q46 53 43 49",L,3)),
 ("Gather Clouds","draws a new small cloud out of the air.",cloud(32,26,1.4)+ar(12,52,22,42,Y,3,7)+ar(52,52,42,42,Y,3,7)))
a("Thunder-Uncle Bazhir",("Good Conductor","Charge near him doesn't fade.",ci(32,34,16,C)+bolt(32,34,1.1)+st("M12 12H24M40 12H52",Y,3)+plus(52,52,4)),
 ("Bring the Rain","one cloud pours. Fires go out, and crops and trees under it grow faster.",cloud(32,18,1.3)+st("M20 32L17 40M31 32L28 40M42 32L39 40",B,3)+sprout(32,50,.65)))
a("Headmistress Strixelle",0,("Pop Quiz","a friendly Scribe finishes what it is studying at once.",doc(26,34,1.1)+st("M44 18Q44 10 51 10Q58 11 57 18Q55 23 51 25V29",Y,3.5)+ci(51,36,2.4,Y)))
a("Hoot the Unready",("Late Returns","the library holds one more design while he lives.",rc(12,16,8,32,R)+rc(22,12,8,36,B)+rc(32,18,8,30,Y)+rc(42,16,8,32,G)+rc(8,48,48,4,W)+plus(54,12,4.5)),
 ("Sneak a Look","flies over an area and sketches it. It stays on your Map as it was then.",scroll(28,36,1)+st("M20 42L26 34L31 39L38 29",D,2.5)+owlh(49,14,.6)))
a("The Unmaker",("Aftertaste","Deposits it devours give a little more Void.",ci(26,34,14,D)+ri(26,34,14,V,3)+rock(26,34,.7)+plus(48,18,6,V)),
 ("Unbuild","turns a friendly building back into everything it cost.",g("translate(32 24)",pa("M-15 6L0 -12L15 6Z",V,.7),rc(-11,6,22,8,V,0))+crate(18,48,.65)+crate(34,48,.65)+coin(49,48,6)))
a("Little Nothing",("Secret Way","small friendly Units step through Rifts near it without the pause.",el(18,36,9,17,V)+el(18,36,5,12,D)+man(42,38,1)+ar(36,16,24,16,Y)),
 ("Hide and Seek","closes a Rift and opens it again somewhere it can see.",el(16,40,8,14,S)+el(16,40,5,10,D)+el(48,28,9,16,V)+el(48,28,5.5,11,D)+st("M18 18Q28 6 38 14",Y,3,"4 4")))
a("Chef Odo Butterbarrow",("Good Smells","new halflings arrive sooner while his cauldron is hot.",cup(26,42,.95)+st("M18 24Q14 18 19 12M27 24Q23 18 28 12",L,3)+man(52,40,.85)+up(52,16)),
 ("Change the Menu","swaps the next Feast for another, right up to the last minute.",rc(14,10,28,38,L,2)+st("M20 20H36M20 28H36M20 36H30",D,2.5)+loop(46,45,9)))
a("Rosie Underhedge",("Forager","gathers berries and minerals by herself as she walks.",sack(24,40,1.15)+ci(44,18,5,R)+ci(52,26,5,R)+ci(42,29,5,R)+sprout(48,10,.4)),
 ("Hedge Row","grows a line of hedge that hides whoever stands behind it.",man(32,26,.95)+"".join(ci(x,39,8,"#5e9a4c") for x in (16,27,37,48))+rc(8,40,48,14,"#5e9a4c",4)+ci(18,46,2,R)+ci(32,43,2,R)+ci(45,48,2,R)))
a("General Clover Longstride",("Many Paws","Workers near him build and gather faster the more of them there are.",bun(14,42,.6)+bun(30,42,.6)+bun(46,42,.6)+hammer(46,16,-30,.5)+up(14,14)),
 ("Follow Me Home","leads every rabbit on the Map back to the nearest Warren at a run.",pa("M34 54V34Q34 24 45 24Q56 24 56 34V54Z",D)+st("M34 54V34Q34 24 45 24Q56 24 56 34V54",W,3.5)+bun(17,42,.75)+ar(10,16,28,16,Y)+ground()))
a("Hazelnut the Dread",("Nobody Digs Here","Warrens near her can't be found by enemies.",pa("M8 50Q32 12 56 50Z","#6a8a45")+ci(32,42,7,D)+eye(48,14,.7)+st("M40 22L56 6",R,3.5)),0)
a("Mother Terracotta",0,("Slip and Score","joins two small golems into one larger one, or splits one into two.",jar(14,18,.5)+jar(14,46,.5)+ar(25,24,33,29,Y,3,6)+ar(25,42,33,37,Y,3,6)+jar(47,34,.85)))
a("Crackle",("Kiln-Warm","Kilns near him need no Wood.",pa("M12 50V34Q12 18 26 18Q40 18 40 34V50Z","#a8552f")+flame(26,40,.65)+tree(51,28,.65)+st("M43 40L59 18",R,3.5)),
 ("Mend with Gold","fills the cracks of a damaged building. It ends up a little stronger than new.",house(32,36,1.6,"#b8623a")+st("M22 24L30 34L26 42L34 50M38 28L34 36",Y,3)))
a("The Lady in the Lamp",("Light in the Window","haunted places near her earn Dread faster.",house(22,38,1.2,S)+rc(18,40,8,8,Y,0)+ghost(48,24,.8)+up(50,50)),0)
a("Old Clatter",("Bump in the Night","empty buildings near him work slowly by themselves.",house(24,36,1.3,S)+gear(46,18,7)+st("M42 34L50 32M43 42L52 43",Y,3)),0)
a("The Lullaby",("Sweet Dreams","Sleep builds up faster while it sings near the HQ.",moon(26,30,1.2)+note(46,38,.95)+up(52,14)),
 ("Deeper","changes how deep the Sleeper sleeps at once, without the usual wait.",moon(18,20,.8)+z(32,14,9)+z(36,30,7)+z(40,44,5)+ar(54,14,54,52,B)))
a("The Thing Under the Bed",("Night Shift","buildings near it keep working while their crews sleep.",house(28,40,1.3)+moon(48,16,.75)+gear(28,45,4.5,Y)),
 ("Hide the Good Things","takes a building's Goods under with it. No one can steal or destroy them until it lets go.",rc(8,22,48,8,W)+rc(9,30,5,24,W)+rc(50,30,5,24,W)+crate(32,46,.7)+ci(22,37,2,Y)+ci(42,37,2,Y)))
a("Consensus",0,("Show of Hands","moves Mass from every building at once into the one being made.",rc(24,24,16,16,B,1)+"".join(rc(x,y,8,8,S,1) for x,y in((8,8),(48,8),(8,48),(48,48)))+ar(17,17,23,23,Y,3,6)+ar(47,17,41,23,Y,3,6)+ar(17,47,23,41,Y,3,6)+ar(47,47,41,41,Y,3,6)))
a("Dissent",("Go It Alone","grinds Raw resources into Mass by itself wherever it stands.",rock(22,44,1)+gear(30,24,10,S)+rc(44,40,9,9,B,1)+ar(36,38,43,42,Y,3,6)),
 ("Leave the Room","dissolves a building anywhere and brings its Mass back here.",house(18,22,.9,S)+rc(27,34,5,5,S,0)+rc(34,40,5,5,S,0)+rc(42,44,6,6,S,0)+rc(46,51,9,7,B,1)+st("M34 18Q52 18 52 34",Y,3,"4 4")))
a("The Black Queen",("Long Diagonal","sees along straight and diagonal lines much further than other pieces.",pawn(32,34,.9)+st("M8 8L20 20M56 8L44 20M8 56L20 46M56 56L44 46M32 4V12",Y,3)+eye(32,56,.45)),
 ("Raise a Pawn","one Pawn anywhere on the Map learns the work of another piece until it moves.",pawn(18,42,.85)+rook(47,40,.85,Y)+ar(26,18,40,18,L)))
a("The King's Fool",("Extra Turn","Pawns near him finish building and gathering a little early.",pawn(20,40,1)+clock(44,40,10)+ar(12,12,30,12,Y)),
 ("Sleight of Hand","swaps the Goods in two Stockpiles, his own or anyone's he can see.",crate(16,36,.85)+sack(48,36,.85)+st("M18 18Q32 8 44 16",Y,3)+head(47,19,45,Y,7)+st("M46 54Q32 62 20 54",Y,3)+head(17,51,225,Y,7)))
a("Red",("Knows the Woods","never loses her way. Friendly Units with her see through trees.",tree(16,36,1)+tree(48,36,1)+eye(32,44,.8)),
 ("A Basket for Grandmother","brings a gift to any building. It works faster for the rest of the Act.",pa("M14 32H46L42 52H18Z",W)+st("M18 32Q30 6 42 32",W,3.5)+ci(24,29,5,R)+ci(35,29,5,Y)+up(54,24)))
a("The Rider",("Steady Hands","the shared health flows between the two Monoliths twice as fast.",heart(14,34,.8)+heart(50,34,.8)+ar(24,27,40,27,L,3,7)+ar(40,41,24,41,L,3,7)),
 ("Far Pasture","sends the Strider to a chosen Deposit, to eat it whole.",skullbeast(20,38,.85)+tree(50,42,.75)+st("M18 14Q34 6 46 22",Y,3,"5 4")+head(48,25,60,Y,7)))
a("The Hatchling",("Growing Appetite","Antibodies near it bring back more Biomass.",drop(24,34,1.3,R)+skullbeast(48,46,.45)+plus(48,18,6)),
 ("Dig a Nest","makes a small hollow where Antibodies can be grown away from the Cradle.",pa("M8 40H56Q52 58 32 58Q12 58 8 40Z",W)+el(32,40,24,7,D)+el(23,37,6,8,L)+el(35,35,6,8,L)+el(45,38,5,7,L)))
a("Channel Zero",0,("Broadcast","shows every Side the same place on the Map. You choose what they look at.",tv(32,40,1)+st("M12 14Q32 -2 52 14",Y,3)+eye(32,40.5,.55,L)))
a("The Hum",0,("Tune In","moves a hidden Relay to another building without giving it away.",house(14,40,.75)+house(50,40,.75)+ri(14,18,5,V,2.5)+ri(50,18,5,V,2.5)+ar(23,18,42,18,Y)))
a("Yesterday's Anya",("Muscle Memory","Echoes near her use up fewer Moments.",man(20,40,1.1)+man(32,40,1.1,B,.6)+man(44,40,1.1,B,.35)+clock(50,14,8)),
 ("Edit the Tape","cuts the last few seconds from a running loop, or adds a few.",ri(20,30,11,L,3)+ri(44,30,11,L,3)+ci(20,30,3.5)+ci(44,30,3.5)+st("M20 41H44",L,3)+st("M26 56L38 46M26 46L38 56",R,3)))
a("Tomorrow's Anya",("Already Planned","buildings she has walked past are finished sooner.",house(26,38,1.3,B)+st("M18 40L24 46L36 32",L,4)+clock(49,16,8)),0)
a("Counsellor Malphas",("Read Before Signing","shows what every rival is about to pay for next.",scroll(26,34,1)+ri(42,40,9,L,3)+st("M48 47L56 56",W,4)+eye(46,12,.6)),0)
a("Temptation",("Word Gets Around","more Imps come to work while she is alive.",bubble(24,20,1,R)+ci(17,17,2)+ci(24,17,2)+ci(31,17,2)+man(16,50,.7,R)+man(32,50,.7,R)+man(48,50,.7,R)+up(52,20)),
 ("Sample","borrows one Good from another Side's Stockpile. They get it back later, with a little extra.",sack(20,40,1)+pa("M34 44L46 40Q58 40 58 46L48 54H36Z",L)+ar(30,18,48,18,Y)+coin(50,32,5)))
SUP={x[2]:x[4] for x in A}
