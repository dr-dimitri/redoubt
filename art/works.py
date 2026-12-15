# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT OR GPL-3.0-or-later

"""Redoubt trench fittings, field props and debris. Run with Blender in background mode."""
from math import atan2, cos, pi, sin, tau
from pathlib import Path
from random import Random
import sys
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from workshop import Model, export, linear, power
from scenery import Scene, WOOD, CLOTH, IRON, EARTH, CORD, SHARD

# Banks.gdshader uses a compact finish palette for its instanced timber.
UPRIGHT, CROSSWISE, STUD, BINDING = range(4)


def duckboard(level):
    """One transverse slat. Local +Z follows the sampled trench path."""
    m = Scene("Duckboard",level)
    c = .004 if level else 0
    m.bar((0,0,0),(.52,.034,.11),'f2e8d8',CROSSWISE,edge=c)
    for s in (-1,1):
        m.bar((s*.173,-.024,0),(.048,.026,.153),'9c8d75',UPRIGHT,edge=c)
        if level:
            for z in (-.028,.028):
                x = s*(.173+z*.13)
                m.bar((x,.017,z),(.011,.004,.011),'53463c',STUD,roundness=5 if m.fine else 0)
                if m.fine:
                    m.bar((x,.019,z),(.005,.002,.006),'928574',STUD,roundness=5)
        if m.fine:
            # Broken fibres, short side splinters and a water-darkened split.
            m.bar((s*.21,.017,.007*s),(.099,.0009,.0023),'806f58',CROSSWISE,yaw=s*.041)
            m.bar((s*.254,-.003,.026),(.035,.019,.016),'d0b894',CROSSWISE,yaw=.13,pitch=.06)
    m.finish()


def wall(level):
    """A short section of revetment. Local +Z points into the bank."""
    m = Scene("Revetment",level)
    c = .0032 if level else 0
    for i,colour in enumerate(('896446','74523c','997655')):
        x = (i-1)*.091
        h = (.382,.404,.37)[i]
        m.bar((x,.163,.004),(.089,h,.037),colour,pitch=.17,edge=c)
        if m.fine:
            # Narrow splits follow the lean of the board.
            for j in range(3):
                y = .317-.023*j
                m.bar((x+.024*sin(7*i+j*4),y,(y-.163)*.172-.0145),
                      (.0019,.053,.0016),'462e22',pitch=.17,roll=.03*cos(7*i+j*2))
            m.bar((x-.022,.152,-.019),(.007,.31,.011),'a07a54',pitch=.17)
    m.bar((0,.273,-.018),(.283,.039,.037),'916b45',CROSSWISE,edge=c)
    if level:
        m.bar((0,.083,-.048),(.28,.029,.036),'5c4532',CROSSWISE,edge=c)
        for x in (-.092,.092):
            m.link((x,.273,-.041),(x,.273,-.035),.012,'504740',STUD,sides=7 if m.fine else 0)
    m.bar((.013,.185,-.062),(.048,.437,.056),'634931',pitch=.139,edge=c)
    if m.fine:
        for i in range(3):
            m.bar((.013,.255+i*.009,-.052),(.056,.007,.066),'574b3e',BINDING,
                  pitch=.15,roll=.04*sin(i),edge=.002)
        m.link((.004,.391,-.026),(.016,.407,-.021),.016,'a88962')
        m.bar((.012,.219,-.085),(.002,.17,.002),'412819',pitch=.139)
    m.finish()


def ladder(level):
    """The foot is the origin. Inclined rails and treads move as one object."""
    m = Scene("Ladder",level)
    angle = atan2(.232,.516)
    c = .005 if level else 0
    for s in (-1,1):
        x = s*.143
        m.bar((x,.258,.116),(.043,.593,.046),'a57545' if s>0 else 'af804d',pitch=angle,edge=c)
        if level:
            for y in (.05,.493):
                m.bar((x,y,y*.45),(.048,.023,.051),'514639',STUD,pitch=angle,edge=c)
        if m.fine:
            for i in range(4):
                y = .467 + i*.009
                m.bar((x,y,y*.45),(.05,.008,.055),'917354' if i%2 else 'b1966a',
                      BINDING,pitch=angle,roll=.073*s,edge=.002)
            m.bar((x-.009,.25,.087),(.002,.4,.003),'6e4728',UPRIGHT,pitch=angle)
    for i in range(5):
        y = .091*(i+1)
        z = .45*y-.019
        m.bar((0,y,z),(.342,.033,.049),('c29b67','b68b53','cca66c')[i%3],
              CROSSWISE,edge=c,roll=.009*sin(i*7))
        if level:
            for s in (-1,1):
                m.link((s*.143,y,z-.029),(s*.143,y,z-.021),.012,'483d32',STUD,
                       sides=8 if m.fine else 0)
        if m.fine:
            for j in range(3):
                m.bar((.027*sin(i+3*j),y+.016,z+.009*(j-1)),(.127,.002,.003),
                      'b98e56',CROSSWISE,roll=.009*sin(i*7),yaw=.016*cos(j))
    m.finish()


def lump(m, center, size, colour, finish, seed, n=8, rough=.13):
    """Uneven closed shape, used for lumps of earth and soft clothing."""
    rings = []
    for u in (-1,-.64,0,.66,1):
        ring = []
        for i in range(n):
            t = i*tau/n
            k = sin(5*t+u*3+seed)*.6 + cos(3*t-.7*u+seed)*.4
            r = (1+rough*k)*(.93-.64*u*u)
            p = (center[0]+size[0]*r*cos(t),center[1]+size[1]*(u+rough*.5*k),
                 center[2]+size[2]*r*sin(t))
            ring.append((p,.92+.16*u+.09*k))
        rings.append(ring)
    m.loft(rings,linear(colour),finish,smooth=rough<.08)


def breach(level):
    # A single closed fill per lost tile, including the previous wall's
    # buried ends. Cover adjacent corners but keep the centre walkable.
    m = Scene("Breach",level)
    # Depress the walkable centre to the same grade as BattleView.Ground.
    rings = []
    for r,h in ((.42,-.408),(.739,-.29),(.708,-.171),(.559,-.079),(.42,-.064),
                (.29,-.048),(.152,-.063),(.049,-.07)):
        band = []
        for i in range(10+level*6):
            t = tau*i/(10+level*6)
            k = .052*sin(t*4+r*14)+.04*cos(t*5-r*8)
            d = r*(1+k)
            band.append(((d*cos(t),h+k*min(.65,r*1.6),d*sin(t)),.91+1.6*k))
        rings.append(band)
    m.loft(rings,linear('70563e'),EARTH)
    rng = Random(865)
    for i in range((12,23,41)[level]):
        angle = i*2.4
        r = rng.uniform(.26,.55)
        x,z = r*cos(angle),r*sin(angle)
        h = rng.uniform(.063,.117)
        lump(m,(x,-.078+.018*cos(7*i),z),(.145,h,.137),('775c41','947559','846345')[i%3],
             EARTH,i,5+2*level,.21)
    for i in range(5+3*level):
        x,z = .37*cos(i*4.8),.37*sin(i*4.8)
        m.bar((x,.023,z),(.216,.037,.053),'533c29' if i%2 else '745138',
              yaw=i*1.1,roll=.41*sin(2*i+1),edge=.003 if level else 0)
    for i in (-1,1):
        m.sack(.36*i,.033,.118,.63*i,i,thick=.09)
    m.finish()


def post(m, p):
    x,z = p.x,p.z
    m.bar((x,.144,z),(.041,.407,.045),'795439',WOOD,roll=-.021,edge=.004 if m.level else 0)
    if m.level:
        m.bar((x+.005,.349,z),(.041,.009,.045),'ad8a5d',WOOD,roll=.087)
        for i in range(3):
            y = .095+i*.102
            m.bar((x+.002,y,z),(.052,.012,.054),'453c33',IRON,roll=.044*cos(i*4),edge=.003)
            if m.fine:
                m.bar((x+.002,y+.009,z),(.05,.006,.052),'776353',IRON,roll=-.056,edge=.002)
        if m.fine:
            m.bar((x+.005,.316,z-.022),(.002,.066,.002),'412817',roll=-.09)
            m.bar((x-.009,.126,z+.022),(.003,.166,.003),'50402d',roll=.01)


def strands(m, at, branch):
    """Strong silhouettes at map scale, flecks and twisted highlights close up."""
    spans = 1 if branch else 2
    steps = spans*(3,6,12)[m.level]
    for row in range(3):
        def line(t):
            sag = sin(t*pi*spans)**2
            return at(t) + Vector((0,.095+.102*row-(.018+.004*row)*sag,0))

        for i in range(steps):
            a,b = line(i/steps),line((i+1)/steps)
            tangent = (b-a).normalized()
            cross = Vector((-tangent.z,0,tangent.x))
            m.link(a,b,(.018,.012,.008)[m.level],'504a43',IRON,sides=5 if m.fine else 0)
            if m.fine:
                shift = .004*cross*(-1 if i%2 else 1)
                m.link(a+shift,b-shift,.0045,'9f8c77',IRON)
        count = spans*(2,3,4)[m.level]
        for j in range(count):
            t = (j+.42+.12*sin(5*j+row))/count
            axis = (at(t+.01)-at(t-.01)).normalized()
            side = Vector((-axis.z,0,axis.x))
            tip = line(t)
            v = axis*.019+side*.021*cos(j*2.7+row)
            for s in (-1,1):
                d = Vector((0,.024*s,0))+v
                m.link(tip-d,tip+d,.009 if not m.level else .0057,'837261' if s>0 else 'a29583',IRON)
            if m.fine:
                m.link(tip-axis*.009,tip+axis*.009,.019,'635242',IRON,sides=7)


def wall_bags(m, at, branch, straight):
    count = 2 if branch else 5 if straight else 4
    for row in range(4):
        offset = row%2
        for n in range(count+offset):
            lo = max(0,(n-.5*offset)/count)
            hi = min(1,(n+1-.5*offset)/count)
            if branch:
                lo,hi = .18+.82*lo,.18+.82*hi
            axis = at(hi)-at(lo)
            a = atan2(-axis.z,axis.x)
            center = at((hi+lo)/2)
            d = .012*cos(row*5+n)
            m.sack(center.x+d*sin(a),.029+.077*row,center.z+d*cos(a),
                   a+.042*sin(3*row+n),n+row*7,axis.length+.024,.154,.101)


def barrier(level, mask, wire):
    """One surface per mask. At a shared edge only the positive half owns the post."""
    m = Scene(("Wire" if wire else "Sandbags")+str(mask)+"L",level)
    arms = [Vector(v) for i,v in enumerate(((.5,0,0),(0,0,.5),(-.5,0,0),(0,0,-.5)))
            if mask & (1<<i)]
    if not arms:
        arms.append(Vector((0,0,.46)))
    if len(arms)==1:
        arms.append(-arms[0].normalized()*.46)
    branch = len(arms)>2
    if wire:
        for p in arms:
            if p.x+p.z>0 or p.length<.49:
                post(m,p)
        post(m,Vector((0,0,0)) if branch else .25*(arms[0]+arms[1]))
    elif branch:
        for row in range(4):
            m.sack(0,.029+.077*row,0,row*pi/2,4+row,.207,.185,.103)
    for end in (arms if branch else arms[1:]):
        def at(t):
            return end*t if branch else arms[0]*(1-t)**2+end*t*t
        if wire:
            strands(m,at,branch)
        else:
            wall_bags(m,at,branch,arms[0].dot(end)<0)
    m.finish()


# Field.gdshader moves the envelope and basket together. The tether has its
# own motion group so that only its upper end follows the basket.
ALOFT, TETHER = 2, 3
WICKER, ROUNDEL, CROSS = 6, 7, 8
ALTITUDE, BOTTOM = 2.37, 1.42


def basket(m, blue):
    n = (12,24,40)[m.level]
    y = BOTTOM

    def ring(h,w,d):
        return [((w*power(cos(t),.51),y+h,-.105+d*power(sin(t),.51)),.94+.08*cos(4*t))
                for t in (tau*i/n for i in range(n))]
    m.loft([ring(0,.08,.096),ring(.018,.084,.095),ring(.138,.098,.111),
            ring(.138,.087,.10),ring(.018,.071,.081)],linear("916139"),WICKER)
    m.loft([ring(.13,.096,.11),ring(.135,.105,.119),ring(.149,.104,.118),
            ring(.15,.087,.10),ring(.132,.085,.099)],linear("634633"),WICKER)
    if m.level:
        for i in range(16):
            p = ring(.01,.084,.096)[i*n//16][0]
            q = ring(.14,.099,.112)[i*n//16][0]
            m.link(p,q,.006,'694829',CORD,sides=5 if m.fine else 0)
    if m.fine:
        for i in range(9):
            h = .018+.013*i
            w,d = .085+.00155*i,.096+.00179*i
            m.loft([ring(h,w,d),ring(h+.004,w,d)],linear('b28250' if i%2 else '87552e'),WICKER)
    # A small bundled figure leaning over the upper edge.
    coat = '856742' if blue else '687572'
    hat = '786947' if blue else '515b5c'
    lump(m,(0,y+.112,-.132),(.059,.09,.045),coat,CLOTH,5,m.n,.037)
    for s in (-1,1):
        m.link((.041*s,y+.174,-.133),(.066*s,y+.157,-.203),.034,coat,CLOTH,sides=m.n)
        m.link((.066*s,y+.157,-.203),(.047*s,y+.162,-.227),.024,'835338',sides=m.n)
    lump(m,(0,y+.208,-.139),(.029,.035,.031),'ab7957',WOOD,1,m.n,.024)
    lump(m,(0,y+.235,-.135),(.036,.024,.038),hat,IRON,3,m.n,.018)
    m.bar((0,y+.226,-.136),(.094 if blue else .077,.008,.093),hat,IRON,roundness=m.n)


def balloon(level, blue):
    m = Scene("BalloonBlue" if blue else "BalloonGold",level)
    frame = '736744' if blue else '465356'
    for i in range(-2,3):
        m.bar((.096*i,.039,0),(.091,.049,.42),'88633e',edge=.003 if level else 0)
    for s in (-1,1):
        for d in (-1,1):
            m.link((s*.13,.067,d*.13),(s*.13,.159,0),.033,frame,IRON)
        m.link((.081*s,.151,0),(.102*s,.151,0),.166,frame,IRON,sides=m.n)
    m.link((-.14,.15,0),(.14,.15,0),.112,'493c33',IRON,sides=m.n)
    if level:
        for i in range(-6,7):
            m.link((i*.012-.004,.15,0),(i*.012+.004,.15,0),.126,'7f6951',CORD,sides=m.n)
    m.crate(.308,.082,.125)
    m.group = TETHER
    m.link((0,.15,0),(0,BOTTOM,-.105),.009 if level else .019,'473d2e',CORD,sides=6)
    m.group = ALOFT

    def hull(t,a,extra=0):
        z = .98*sin(t)
        panel = abs(cos(10*a))**9
        r = .364*max(.0003,cos(t))**.67*(1-.092*z)*(1-.015*panel)+extra
        return (r*cos(a),ALTITUDE+.973*r*sin(a)-.161*z,z)

    def tail(t,a,extra=0):
        r = .127*(1-.51*t)*(1+.031*sin(43*t))+extra
        along = .34+r*sin(a)
        return (r*cos(a),ALTITUDE-.435+along*cos(t*2.47),.704+along*sin(t*2.47)-.286*t)

    def loop(fn, ts, n, colour, finish, extra=0):
        m.loft([[(fn(t,a,extra),.96+.088*sin(a)+.045*cos(10*a))
                 for a in (i*tau/n for i in range(n))] for t in ts],linear(colour),finish)

    rings = (20,38,64)[level]
    n = (30,60,120)[level]
    loop(hull,[(i/rings-.5)*pi for i in range(rings+1)],n,
         'c4a372' if blue else 'a29e82',ROUNDEL if blue else CROSS)
    loop(tail,[i/rings for i in range(rings+1)],m.n,'ae8c5c' if blue else '87856e',CLOTH)
    if level:
        for j in range(1,7):
            loop(tail,[j/6-.012,j/6],m.n,'776547',CORD,.002)
    hoops = (4,7,11)[level]
    for i in range(hoops):
        t = -1.16+2.33*i/(hoops-1)
        loop(hull,[t-.006,t+.006],n//2,'7b6349' if i%3==0 else '97805d',CORD,.004)
    for s in (-1,1):
        knot = (.105*s,1.777,-.106)
        a = -.56 if s==1 else pi+.56
        for i in range(-2,3):
            tie = hull(i*.392-.093,a)
            m.link(tie,knot,.0065 if level else .012,'594631',CORD,sides=5)
            if level:
                lump(m,tie,(.015,.019,.015),'705334',CORD,i,6,.053)
        for j in (-1,1):
            m.link(knot,(.094*s,1.56,-.105+j*.103),.008,'594631',CORD,sides=5)
        m.link(knot,tail(1,0 if s==1 else pi),.0076,'594631',CORD,sides=5)
        if m.fine:
            for i in range(-9,9):
                m.link(hull(i*.129,a,.004),hull((i+1)*.129,a,.004),.008,'806846',CORD,sides=5)
    basket(m,blue)
    m.finish()


def remains(level, kind):
    m = Scene(kind+"Ruin",level)
    lump(m,(0,.005,0),(.486,.056,.402),'504030',EARTH,8,m.n,.103)
    if kind not in ('Wire','Sandbags'):
        m.debris(2,.89,seed=len(kind),floor=.012)
    if kind in ('Balloon','Wire'):
        m.bar((-.18,.081,-.078),(.044,.2,.032),'513723',roll=.38)
        m.link((-.404,.04,-.25),(.125,.097,.282),.014,'554537',IRON,sides=m.n)
        m.link((.333,.052,-.191),(-.13,.069,.243),.012,'705e41',IRON,sides=m.n)
    if kind=='Balloon':
        for i in range(5+3*level):
            lump(m,(-.23+.065*i,.052,.21*sin(i*.7)),(.096,.034,.114),
                 '8c7355' if i%2 else 'a68f69',CLOTH,i,m.n,.21)
    if kind in ('Sandbags','Outpost'):
        for i in range(-2,3):
            m.sack(i*.154,.054,-.21+.113*cos(i*2.1),i*.44,i*3,.212,.12,.092)
    m.finish()


def chips():
    m = Model("Splinter")
    m.bar((0,0,0),(.126,.015,.031),'65442f',edge=.002)
    m.bar((.051,.002,-.009),(.055,.007,.008),'976a42',roll=.13)
    m.finish()
    m = Model("BrickChip")
    m.bar((0,0,0),(.07,.031,.038),'995941',edge=.005)
    m.bar((-.012,.016,0),(.041,.003,.026),'a39476')
    m.finish()
    m = Model("Clod")
    lump(m,(0,0,0),(.53,.46,.54),'ffffff',EARTH,9,6,.22)
    m.finish()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for lod in range(3):
        duckboard(lod)
        wall(lod)
        ladder(lod)
        breach(lod)
        for mask in range(16):
            for wire in (False,True):
                barrier(lod,mask,wire)
        for blue in (True,False):
            balloon(lod,blue)
        for kind in ("Wire","Sandbags","Balloon","Outpost"):
            remains(lod,kind)
    chips()
    export("Works.glb")
