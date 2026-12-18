# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT OR GPL-3.0-or-later

"""The Somme, July 1916. Original miniatures, facing -Z, in map cells.
blender -b --factory-startup --python-exit-code 1 --python art/ordnance.py
"""
from functools import lru_cache
from math import cos, sin, pi, tau
from pathlib import Path
import sys
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from scenery import Scene, TURN, WOOD, CLOTH, PAINT, IRON, EARTH, TEAM, wheel
from workshop import helmet, linear, export

# UV.y motion channels in Ordnance.gdshaderinc. One draw per occupied position.
MAXIM, BELT, CASE, FLASH, GUNNER, FEEDER = range(10, 16)
TUBE, BLOCK, FLAME, CRADLE, LEFT, RIGHT, LOADER, SHELL, HANDWHEEL, LAYER, STORES = range(16, 27)
STEEL, BLACK, BRASS, WALNUT = '424443', '222327', 'd4a854', '81472a'
HELMET = lru_cache(None)(helmet)


def cylinder(m, a, b, diameter, colour=STEEL, mat=IRON):
    m.link(a, b, diameter, colour, mat, sides=m.n)


def oval(m, center, size, colour, mat=CLOTH):
    x,y,z = center
    w,h,d = size
    n = (5,8,14)[m.level]
    slices = [(-.93,.36),(0,1),(.93,.36)] if not m.level else [
        (-.97,.23),(-.69,.75),(-.22,.98),(.25,.97),(.74,.69),(.98,.21)]
    m.loft([[((x+w*r*sin(t),y+h*u,z+d*r*cos(t)),.93+.09*u)
             for t in (tau*i/n for i in range(n))] for u,r in slices],linear(colour),mat)


def crew(m, blue, foot, yaw, hands, group=TURN, kneel=False, cap=False, scale=.00265):
    """Pose a miniature about its feet. Hands are given in weapon space.
    Keep the headgear profiles of the infantry rigs, including the rolled rim.
    """
    skin, shadow = ('ca916e','935e46') if cap else ('daa581','9e7055')
    coat, trouser, web = ('867044','6f5c39','bda479') if blue else ('63716a','505a53','513627')
    x0,y0,z0 = foot
    c,s = cos(yaw),sin(yaw)
    def p(x,y,z):
        return Vector((x0+scale*(x*c+z*s), y0+scale*y, z0+scale*(z*c-x*s)))
    def box(pos, size, colour, mat=CLOTH, **kw):
        m.bar(p(*pos),tuple(scale*a for a in size),colour,mat,yaw=yaw,**kw)
    def seam(a,b,w,col,mat=CLOTH):
        m.link(p(*a),p(*b),scale*w,col,mat)
    def limb(a,b,w,col,mat=CLOTH):
        m.link(a,b,scale*w,col,mat,sides=(4,7,12)[m.level])
    hip = 52 if kneel else 92
    m.group = TURN
    for side in (-1,1):
        if not kneel:
            m.group = LEFT if side<0 else RIGHT
        up = kneel and side==-1
        knee = p(side*(20 if up else 12),hip-4 if up else (10 if kneel else 49),-38 if up else -7)
        ankle = (side*(21 if up else 12),9,-29 if up else (31 if kneel else 4))
        limb(p(side*10,hip+3,1),knee,21,trouser)
        limb(knee,p(*ankle),15,'594c38' if blue else '42372c')
        box((ankle[0],6,ankle[2]-6),(14,12,27),'352920',PAINT,edge=.009)
        if m.fine and (up or not kneel):
            for i in range(1,7 if blue else 3):
                a = p(*ankle).lerp(knee,i*.126)
                limb(a,a+Vector((0,.004,0)),15.8,'706144' if blue else '33281d')
    m.group = group
    torso = len(m.points)
    # Fitted tunic, overhanging hem, stand collar and webbing.
    n = (7,14,24)[m.level]
    profile = [(-7,22,16),(15,18,14),(37,22,15),(49,20,12),(55,9,8)]
    def ring(v,w,d):
        return [(p(w*sin(t),hip+v,d*cos(t)-v*.17),.95+.06*sin(6*t+v))
                for t in (tau*i/n for i in range(n))]
    m.loft([ring(*a) for a in profile],linear(coat),CLOTH)
    m.loft([ring(14,19,15),ring(21,20,15.7)],linear(web),PAINT)
    limb(p(0,hip+49,-9),p(0,hip+65,-12),17,shadow)
    limb(p(0,hip+51,-9),p(0,hip+56,-10),22,trouser)
    if m.level:
        for i in (-1,1):
            seam((i*14,hip+19,8),(i*14,hip+39,6),4,web)
            seam((i*14,hip+39,6),(i*11,hip+52,-7),4,web)
            seam((i*11,hip+52,-7),(i*13,hip+43,-20),4,web)
            seam((i*13,hip+43,-20),(i*13,hip+20,-16),4,web)
            box((i*7,hip+34,-19),(9,11,3),trouser,edge=.002)
            box((i*7,hip+38,-21),(10,4,2),coat,edge=.002)
            box((i*14,hip+16,-16),(10,12,6),web,PAINT,edge=.003)
            box((i*14,hip+20,-19),(10.7,4,1.8),trouser)
        box((0,hip+17,-19),(8,5,2),BRASS,IRON)
        box((-14,hip+8,12),(16,19,10),'887753',edge=.005)
        seam((-22,hip+14,17),(-7,hip+14,17),2.6,web)
        if m.fine:
            for v in (25,31,37,43):
                box((0,hip+v,-15-.17*v),(1.6,1.6,1.2),'a08956',IRON)
    head = hip+68
    oval(m,p(0,head,-13),(9.2*scale,12.5*scale,10*scale),skin,EARTH)
    if m.level:
        for i in (-1,1):
            oval(m,p(i*9,head-1,-12),(2*scale,3.8*scale,2.4*scale),shadow,EARTH)
            seam((i*9,head+3,-12),(i*4.5,head-9,-18),1.4,'453122',PAINT)
            if m.fine:
                box((i*4,head,-22),(3.1,1.2,1.2),'392826',EARTH)
                seam((i*2,head+2,-23),(i*6.4,head+2.6,-21),1.1,'693e26')
        box((0,head-2,-22),(3.1,5,4),skin,EARTH,edge=.003)
        box((0,head-6,-21),(6,.8,1),'74372a',EARTH)
    if cap:
        limb(p(0,head+2,-13),p(0,head+6,-13),21,'63382d')
        limb(p(0,head+6,-13),p(0,head+12,-13),26,coat)
        box((0,head+5,-24),(2.8,2.8,1),'d5bfa2',IRON)
    else:
        hat = HELMET(m.level,blue,assemble=True)
        start = len(m.points)
        for (x,z,y),rgb in zip(hat.points,hat.colours,strict=True):
            m.vertex(p(x,y-161+head,-z-11),rgb[:3])
        for face,(material,smooth) in zip(hat.faces,hat.styles,strict=True):
            m.face([start+i for i in face],IRON if material==4 else PAINT,smooth)
    if group==LOADER:
        for index in range(torso,len(m.points)):
            m.colours[index] = (*m.colours[index][:3],.16)
    for i,hand in zip((-1,1),hands,strict=True):
        arm = len(m.points)
        wrist = Vector(hand)
        shoulder = p(i*20,hip+45,-7)
        elbow = shoulder.lerp(wrist,.49)+p(i*6,-13,6)-p(0,0,0)
        limb(shoulder,elbow,16,coat)
        limb(elbow,wrist,13,coat)
        if m.level:
            oval(m,shoulder,Vector((8.5,8.5,8.5))*scale,coat)
            oval(m,elbow,Vector((7.7,7.7,7.7))*scale,coat)
            limb(elbow.lerp(wrist,.69),elbow.lerp(wrist,.87),14,trouser)
            # AIF sleeve patches at Pozières only. The heavy battery is
            # represented as British support, even on the Australian map.
            if blue and not m.name.startswith('Heavy'):
                center = shoulder.lerp(elbow,.28)
                outer = p(i*7.7,0,0)-p(0,0,0)
                def patch(y,z):
                    return center+outer+p(0,y,z)-p(0,0,0)
                if kneel:
                    m.link(patch(1,-5),patch(1,5),.004,'416838',25,depth=.009)
                    for direction in (1,-1):
                        m.link(patch(-4,-direction*4),patch(-1,direction*4),.003,BRASS,25)
                else:
                    a,b,c1,d = patch(3,-5),patch(3,5),patch(-3,5),patch(-3,-5)
                    for triangle,col in [((a,b,d),'a13f2e'),((b,c1,d),'263050')]:
                        m.face([m.vertex(v,linear(col)) for v in triangle],25)
        oval(m,wrist,Vector((5.3,5.6,7.3))*scale,skin,EARTH)
        if group==LOADER:
            # Bake the reach weight into the otherwise unused tint alpha.
            # The elbow follows halfway. Buttons and helmet stay rigid.
            for index in range(arm,len(m.points)):
                x,z,y = m.points[index]
                point = Vector((x,y,-z))
                joint = min((shoulder,elbow,wrist), key=lambda q:(point-q).length_squared)
                weight = 1 if joint is wrist else .54 if joint is elbow else .16
                m.colours[index] = (*m.colours[index][:3],weight)
    m.group = TURN


def emplacement(m, blue, wreck):
    b = m.bar
    b((0,.002,0),(.971,.073,.96),'674c34',EARTH,roundness=m.n*2)
    count = (6,10,14)[m.level]
    for i in range(count):
        x = ((i+.5)/count-.5)*.81
        b((x,.039,0),(.79/count,.023,2*(.19-x*x)**.5),('895832','805132','68462b')[i%3])
    rings = []
    count = (24,48,96)[m.level]
    for i in range(count+1):
        a = 5.2*(i/count-.5)
        height = .123 if blue else .156
        if wreck and -1.32<a<.89:
            height = .049
        h = height+.008*cos(a*14)
        rings.append([((-r*sin(a),y,-r*cos(a)),light)
                      for r,y,light in [(.355,-.03,.67),(.362,h,.84),(.466,h,1.08),
                                        (.491+.008*sin(41*a),h*.63,.93),(.525+.016*sin(23*a),.03,.81),
                                        (.541,-.03,.68)]])
    m.loft(rings,linear('6d5038'),EARTH)
    for i in range(-4,5):
        a = i*.581
        height = .123 if blue else .156
        if wreck and -2<=i<=1:
            height = .049
        x,z = -.427*sin(a),-.427*cos(a)
        if not blue:
            b((x*.88,height*.51,z*.88),(.233,height,.024),'674128',yaw=a)
            b((x*.84,height*.56,z*.84),(.025,height*1.14,.026),'513625',yaw=a)
        if wreck and -2<=i<=1:
            m.sack(x*1.06,.067,z*.96,a+.4,3+i,.203,.13,.087)
            continue
        for row in range(2 if abs(i)<4 else 1):
            t = a+.21*row+(.04*sin(i*3) if blue else 0)
            m.sack(-.429*sin(t),height+.027+.069*row+.008*cos(i*4),-.429*cos(t),
                   t,i+row,.265,.136,.085)
    b((0,.065,.411),(.131,.017,.066),'daf2ee',TEAM)
    if m.fine:
        for i in range(32):
            t = i*2.39
            b((.511*sin(t),.041,.507*cos(t)),(.058,.035,.044),
              ('80634a','654734','523d2d')[i%3],EARTH,pitch=.31,yaw=t,roll=.287*sin(3*t))


def mount(m, blue):
    frame = '736845' if blue else '56645b'
    if blue:
        for x,z in [(-.22,-.191),(.22,-.191),(0,.247)]:
            cylinder(m,(0,.241,0),(x,.058,z),.023,frame,PAINT)
            m.bar((x,.058,z),(.048,.014,.047),STEEL,IRON)
            if m.level:
                cylinder(m,(0,.241,0),(.6*x,.131,z*.6),.028,frame)
        cylinder(m,(0,.217,0),(0,.302,0),.049,frame)
        cylinder(m,(0,.224,0),(0,.247,0),.084,BRASS)
        cylinder(m,(0,.17,.106),(0,.313,.107),.014)
        cylinder(m,(0,.237,.106),(0,.246,.106),.073,frame)
    else:
        for s in (-1,1):
            x=s*.133
            m.link((x,.066,-.212),(x,.066,.213),.026,frame,PAINT)
            m.link((x,.066,-.21),(x,.088,-.235),.025,frame,PAINT)
            m.link((x,.068,.207),(x,.264,-.073),.027,frame,PAINT)
            m.link((x,.068,-.2),(x,.209,.017),.029,frame,PAINT)
            m.bar((x,.082,.038),(.051,.031,.131),'614532',edge=.009)
            if m.level:
                m.bar((x,.126,-.035),(.059,.081,.099),frame,PAINT,edge=.008)
                cylinder(m,(x,.261,-.071),(x+s*.021,.261,-.071),.037)
        for y,z in [(.072,-.188),(.072,.203),(.257,-.072)]:
            m.link((-.137,y,z),(.137,y,z),.024,frame,PAINT)
        cylinder(m,(0,.242,-.072),(0,.308,-.072),.049,frame)
    for s in (-1,1):
        m.link((0,.282,0 if blue else -.072),(s*.039,.333,-.041),.024,frame,PAINT)


def burst(m, z, y, radius, group):
    m.group = group
    # Keep the unshaded construction preview free of muzzle flashes.
    for i in range(5 if m.level else 3):
        t = i*tau/5
        r = radius*.1
        length = 3.8 if i==0 else 1.6+.64*sin(3*t)
        m.loft([[((r*(a*cos(t)+w*sin(u)),y+r*(a*sin(t)+w*cos(u)),z-r*d),light)
                 for u in (tau*j/5 for j in range(5))]
                for a,w,d,light in [(0,.12,0,1),(.29,.48,.85,.85),(1,.028,length,.37)]],
               linear('ffb42c'),22)
    m.group = TURN


def machine_gun(level, blue, wreck):
    m = Scene('Nest'+('Blue' if blue else 'Gold')+('Ruin' if wreck else ''),level)
    emplacement(m,blue,wreck)
    m.group = TURN
    if wreck:
        m.debris(2,.76,floor=.042)
        m.crate(.198,.09,.16,.107)
    start = len(m.points)
    mount(m,blue)
    if not wreck:
        m.group = MAXIM
    b = m.bar
    b((0,.338,.039),(.061,.074,.189),BLACK,IRON,edge=.005)
    b((0,.381,.042),(.065,.013,.196),STEEL,IRON,edge=.004)
    b((0,.356,-.027),(.09,.021,.039),'967139' if blue else STEEL,IRON)
    for s in (-1,1):
        x = s*.042
        cylinder(m,(x,.308,.135),(x,.377,.135),.021,WALNUT,WOOD)
        m.link((x,.372,.135),(0,.372,.122),.013,STEEL,IRON)
        if m.level:
            for i in range(4):
                cylinder(m,(s*.027,.327,.105-.045*i),(s*.034,.327,.105-.045*i),.008)
    for z,end,d,colour in [(-.049,-.307,.06,'585642' if blue else '3b4141'),
                            (-.05,-.068,.068,STEEL),(-.294,-.314,.067,BRASS if blue else STEEL),
                            (-.314,-.364,.024,BLACK),(-.356,-.382,.033,STEEL),(-.382,-.384,.02,'100f0d')]:
        cylinder(m,(0,.344,z),(0,.344,end),d,colour)
    if blue and level:
        for j in range(14):
            a = tau*j/14
            x,y = .029*sin(a),.344+.029*cos(a)
            m.link((x,y,-.078),(x,y,-.284),.006,'686349',IRON,sides=6)
    if level:
        b((0,.388,-.286),(.009,.031,.014),BLACK,IRON)
        b((0,.397,.077),(.032,.023,.011),STEEL,IRON)
        cylinder(m,(0,.366,-.094),(0,.383,-.094),.017,BRASS)
    if wreck:
        m.points[start:] = [(x+y*.22,-.08+y*.88,.04+.42*z-.23*y) for x,y,z in m.points[start:]]
        m.finish()
        return
    m.group = TURN
    m.crate(.165,.102,-.112,.144)
    if blue:
        b((-.217,.119,.051),(.097,.143,.113),'75643d',PAINT,edge=.011)
        b((-.217,.199,.07),(.064,.021,.014),STEEL,IRON,edge=.006)
        cylinder(m,(-.217,.186,.018),(-.217,.208,.018),.029,BRASS)
        tube = [(-.021,.336,-.278),(-.086,.266,-.274),(-.134,.136,-.192),
                (-.208,.113,-.1),(-.219,.208,.018)]
        for a,end in zip(tube,tube[1:]):
            cylinder(m,a,end,.011,'3d3026',CLOTH)
    else:
        m.crate(-.218,.09,.077,.113)
    m.group = BELT
    def feed(t):
        return (.026+.123*t,.356-.184*t*t,-.027-.082*t*t)
    for i in range(11 if level else 3):
        n = 11 if level else 3
        a,end = feed(i/n),feed((i+1)/n)
        m.link(a,end,.012,'b5995f',CLOTH,depth=.033)
        if level:
            x,y,z = a
            m.link((x,y+.006,z+.024),(x,y+.006,z-.023),.008,BRASS,IRON,sides=6)
            m.link((x,y+.006,z-.023),(x,y+.006,z-.033),.005,'8f542b',IRON,sides=5)
    m.group = CASE
    cylinder(m,(-.014,.303,.021),(.013,.303,.021),.009,BRASS)
    burst(m,-.384,.344,.034,FLASH)
    crew(m,blue,(0,.052,.283),0,[(-.043,.338,.137),(.043,.338,.137)],GUNNER,True,scale=.00284)
    crew(m,blue,(.249,.052,.096),1.05,[(.092,.296,-.044),(.156,.196,-.108)],FEEDER,True,not blue,.00277)
    m.finish()


# The two carriages in each class share the wheel radius and trunnion
# height for animation. Tube lengths, shields and trails differ by pattern.
GUNS = {
    #                 tyre   pivot  bore   length   elevation   track/2   enamel
    'LightBlue':     (.144,  .254,  .051,   .431,      .131,     .204,   '797049'),  # QF 18-pdr
    'LightGold':     (.144,  .254,  .047,   .391,      .112,     .201,   '596658'),  # FK 96 n.A.
    'FieldBlue':     (.171,  .302,  .078,   .314,      .314,     .221,   '786b42'),  # 4.5-in Mk I
    'FieldGold':     (.171,  .302,  .069,   .284,      .265,     .228,   '65705c'),  # lFH 98/09
    'HeavyBlue':     (.194,  .353,  .107,   .401,      .412,     .256,   '676442'),  # 6-in 26 cwt
    'HeavyGold':     (.194,  .353,  .102,   .354,      .373,     .248,   '4d5b50'),  # sFH 13 L/14
}


def rotate_tube(m, start, height, pitch):
    # Blender coordinates, positive Y towards the muzzle.
    for i in range(start,len(m.points)):
        x,y,z = m.points[i]
        u,v = y-.033,z-height
        m.points[i] = (x,.033+u*cos(pitch)-v*sin(pitch),height+u*sin(pitch)+v*cos(pitch))


def barrel(m, name):
    _,h,d,length,angle,_,paint = GUNS[name]
    top = name=='LightBlue'
    heavy = name.startswith('Heavy')
    start = len(m.points)
    m.group = TUBE
    def sleeve(z1,z2,w,colour,dy=0):
        cylinder(m,(0,h+dy,z1),(0,h+dy,z2),w,colour,PAINT)
    # Turned steel, reinforcing jacket, breech ring, blackened bore.
    mouth = -.033-length
    sleeve(mouth,.028,d,paint)
    sleeve(-.54*length,.06,1.19*d,paint)
    sleeve(-.38*length,.069,1.27*d,paint)
    sleeve(.034,.079,1.44*d,STEEL)
    sleeve(mouth,mouth+.014,1.06*d,STEEL)
    cylinder(m,(0,h,mouth-.002),(0,h,mouth),.66*d,'0d0e0e',EARTH)
    if m.level:
        for z in (-.54*length,-.38*length,.031):
            sleeve(z,z+.006,1.30*d,'4a483c')
        sleeve(.044,.051,1.49*d,'978159')
    m.group = BLOCK
    if name in ('LightBlue','HeavyBlue'):
        sleeve(.078,.106,1.14*d,'635a47')
    else:
        m.bar((0,h,.087),(1.54*d,d,.039),'494840',IRON,edge=.005)
    m.link((0,h,.109),(.071,h+.018,.114),.009,BRASS,IRON)
    cylinder(m,(.066,h+.018,.114),(.069,h+.056,.114),.013,BLACK)
    # 18-pdr recuperator above the bore. The other five sit in a lower cradle.
    m.group = CRADLE
    dy = (1 if top else -1)*(.5*d+.025)
    end = mouth+(.061 if top else .084)
    if heavy:
        m.bar((0,h+dy,-.116),(.132,.065,.388),paint,PAINT,edge=.013)
        for side in (-1,1):
            x = .044*side
            cylinder(m,(x,h+dy,end),(x,h+dy,.047),.055,paint)
            cylinder(m,(x,h+dy,end-.009),(x,h+dy,end),.04,STEEL)
    else:
        sleeve(end,.043,.051 if top else .063,paint,dy)
        sleeve(end-.014,end,.043,BRASS if top else STEEL,dy)
        for z in (end+.025,-.093):
            m.bar((0,h+dy*.57,z),(.054,abs(dy)+.035,.023),paint,PAINT,edge=.005)
            sleeve(z-.014,z+.014,.061 if top else .067,paint,dy)
    cylinder(m,(-.099,h,-.033),(.099,h,-.033),.044,STEEL)
    if m.level:
        for side in (-1,1):
            m.link((side*.048,h-.037,-.023),(side*.037,h+dy,-.163),.013,paint,PAINT)
            m.bar((side*.076,h+.011,-.027),(.021,.027,.049),paint,PAINT,edge=.005)
    burst(m,mouth-.002,h,d*.94,FLAME)
    rotate_tube(m,start,h,angle)


def shield(m, name):
    if name=='HeavyBlue':
        return
    r,h,_,_,_,track,paint = GUNS[name]
    light = name.startswith('Light')
    blue = name.endswith('Blue')
    heavy = name=='HeavyGold'
    # Tall split upper plate on the British field gun, folding German
    # wings, lower cutaway for wheels, open central slot for elevation.
    top = {'LightBlue':.41,'LightGold':.354,'FieldBlue':.441,
           'FieldGold':.393,'HeavyGold':.48}[name]
    slit = .081 if heavy else .054
    width = track+(.07 if blue else .058)
    z = -.127 if light else -.139
    def plate(x,w,bottom,upper,z,yaw=0):
        m.bar((x,(bottom+upper)/2,z),(w,upper-bottom,.014),paint,PAINT,yaw=yaw,edge=.003)
        m.bar((x,upper,z),(w+.003,.008,.019),'494836',IRON,yaw=yaw)
        if m.level:
            for i in (-1,1):
                u = x+i*(w*.5-.014)
                for v in (bottom+.017,upper-.018):
                    cylinder(m,(u,v,z-.011-(u-x)*sin(yaw)),(u,v,z+.011-(u-x)*sin(yaw)),.008)
    for s in (-1,1):
        inside = track-.048
        plate(s*(inside+slit)/2,inside-slit,.089,top-.073,z)
        plate(s*(width+slit)/2,width-slit,top-.073,top,z+.004,-s*.035 if not blue else 0)
        if name=='FieldBlue' or heavy:
            plate(s*(inside+slit)/2,inside-slit,.048,.095,z-.006)
        if m.level:
            m.link((s*(inside-.016),top-.051,z+.01),(s*.124,r,.023),.013,paint,PAINT)
            m.bar((s*(inside-.017),.213,z-.009),(.017,.168,.006),'4b4e3e',PAINT)
            if light:
                m.bar((s*.115,top-.073,z-.013),(.055,.016,.018),STEEL,IRON,edge=.004)
        if not blue and not heavy:
            # Fold-down seats ahead of the shield, conspicuous on the 98/09.
            x = s*(inside+slit)*.5
            m.bar((x,r+.028,z-.061),(inside-slit,.013,.105),paint,PAINT,edge=.005)
            m.link((x,r-.061,z-.006),(x,r+.027,z-.096),.015,STEEL,IRON)
            if m.level:
                for i in (-1,0,1):
                    m.bar((x+.022*i,r+.036,z-.059),(.009,.003,.065),'303327',IRON)
    if name!='LightBlue':
        plate(0,slit*2,.09,.158,z)


def carriage(m, name, wreck):
    r,h,_,_,_,track,paint = GUNS[name]
    wide = name.startswith('Heavy')
    b = m.bar
    m.group = TURN
    cylinder(m,(-track,r,-.033),(track,r,-.033),.061,STEEL)
    if name=='LightBlue':
        cylinder(m,(0,r,-.033),(0,.037,.465),.047,paint,PAINT)
        cylinder(m,(0,.074,.29),(0,.051,.413),.054,STEEL)
    else:
        for s in (-1,1):
            m.link((s*.114,r,-.06),(s*.052,.037,.433),.037,paint,PAINT,depth=.072)
            if m.level:
                m.link((s*.117,r+.039,-.062),(s*.052,.07,.433),.042,paint,PAINT,depth=.009)
                m.link((s*.117,r-.039,-.062),(s*.052,.008,.433),.043,STEEL,IRON,depth=.008)
        for z in (.14,.32,.404):
            b((0,r+(.028-r)*(z+.04)/.473,z),(.18-.11*z,.026,.046),paint,PAINT)
        if name=='FieldBlue':
            b((.101,.142,.258),(.073,.092,.166),'694633',WOOD,edge=.009)
            for z in (.212,.3):
                b((.101,.143,z),(.077,.095,.014),STEEL,IRON)
            cylinder(m,(-.119,.174,.098),(-.082,.071,.395),.011,WALNUT,WOOD)
    b((0,.032,.432),(.195 if wide else .156,.081,.025),STEEL,IRON,pitch=-.36,edge=.005)
    b((0,.075,.383),(.105,.014,.049),'e7dfb3',TEAM,pitch=.2)
    for s in (-1,1):
        x = .092*s
        b((x,(r+h)/2,-.026),(.035,h-r+.069,.141),paint,PAINT,edge=.009)
        cylinder(m,(x,h,-.033),(x+s*.031,h,-.033),.059,paint)
        cylinder(m,(x+s*.027,h,-.033),(x+s*.035,h,-.033),.027,BRASS)
        if m.level:
            m.link((x,r,.093),(x,h,-.047),.027,paint,PAINT)
            for j in range(4):
                b((x+s*.019,r+.019,-.082+j*.031),(.009,.012,.012),STEEL,IRON)
    # Dial sight, handwheel and crank.
    cylinder(m,(-.119,h,.009),(-.119,h+.094,.009),.021,STEEL)
    cylinder(m,(-.119,h+.088,-.007),(-.119,h+.088,.034),.028,BLACK)
    m.group = TURN if wreck else HANDWHEEL
    n = (8,14,24)[m.level]
    ring = [(-.134,h-.052+.044*cos(i*tau/n),.059+.044*sin(i*tau/n)) for i in range(n)]
    for i,point in enumerate(ring):
        m.link(ring[i-1],point,.009,BRASS,IRON)
        if i%(n//4)==0:
            m.link((-.134,h-.052,.059),point,.007,STEEL,IRON)
    cylinder(m,(-.134,h-.052,.103),(-.162,h-.052,.103),.012,WALNUT)
    m.group = TURN
    shield(m,name)
    barrel(m,name)
    for s in (-1,1):
        m.group = TURN if wreck else 9
        start = len(m.points)
        wheel(m,s*track,r,-.033,r,s)
        if wreck and s==-1:
            for i in range(start,len(m.points)):
                x,y,z = m.points[i]
                m.points[i] = (x-(z-r)*.93,y,.067+(z-r)*.27+(x+track)*.93)
    m.group = TURN


def round_of_ammunition(m,x,y,z,d,along=(0,0,1)):
    def point(t):
        return Vector((x,y,z))+Vector(along)*t
    cylinder(m,point(.055),point(-.015),d,BRASS)
    cylinder(m,point(-.015),point(-.052),d*.9,'565331')
    cylinder(m,point(-.052),point(-.064),d*.54,'af854d')


def detachment(m, name):
    _,h,d,_,_,_,_ = GUNS[name]
    blue = name.endswith('Blue')
    heavy = name.startswith('Heavy')
    # Layer at the sight, loader on the opposite side, third man at stores.
    crew(m,blue,(-.212,0,.213),-.48,[(-.151,h+.056,.036),(-.16,h-.052,.103)],LAYER)
    crew(m,blue,(.185,0,.279),.82,[(.113,h-.049,.231),(.137,h-.034,.156)],LOADER)
    crew(m,blue,(.368,0,.161),2.46,[(.383,.195,.322),(.283,.211,.292)],cap=not blue)
    round_of_ammunition(m,.335,.204,.307,d*.48,(.94,-.15,.28))
    if not name.startswith('Light'):
        # Observer with field glasses, clear of the wheel.
        crew(m,blue,(-.378,0,.105),0,[(-.417,.403,.017),(-.339,.403,.017)],cap=not blue)
        for side in (-1,1):
            x = -.378+.016*side
            cylinder(m,(x,.421,-.012),(x,.421,.047),.03,BLACK)
            cylinder(m,(x,.421,-.018),(x,.421,-.008),.035,STEEL)
        m.link((-.407,.416,.01),(-.349,.416,.01),.013,BLACK,IRON)
    if heavy:
        crew(m,blue,(.383,0,-.151),.19,[(.305,.247,-.245),(.384,.255,-.27)])
        cylinder(m,(.238,.243,-.233),(.431,.263,-.284),.023,WALNUT,WOOD)
        cylinder(m,(.205,.239,-.224),(.26,.246,-.239),.051,'534936',CLOTH)
    m.group = SHELL
    round_of_ammunition(m,.128,h-.033,.194,d*.5)
    m.group = STORES
    m.crate(.308,.057,.333,.161)
    if m.level:
        for i in range(3):
            round_of_ammunition(m,.253+i*.054,.109+d*.24,.329,d*.46)


def gun(level, name, wreck):
    m = Scene(name+('Ruin' if wreck else ''),level)
    carriage(m,name,wreck)
    if wreck:
        # Tilt the carriage onto its shattered wheel and bury the muzzle.
        m.points = [(x-.04,y,.013+.64*z+.31*x-.43*y) for x,y,z in m.points]
        m.debris(2,.92,seed=len(name))
        m.crate(-.26,.051,.203,.124)
    else:
        detachment(m,name)
    m.finish()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for lod in range(3):
        for destroyed in (False,True):
            for allied in (True,False):
                machine_gun(lod,allied,destroyed)
            for pattern in GUNS:
                gun(lod,pattern,destroyed)
    export("Ordnance.glb")
