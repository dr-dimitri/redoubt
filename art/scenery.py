# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT OR GPL-3.0-or-later

"""Original miniatures for Redoubt. blender -b --factory-startup --python art/scenery.py"""
from math import atan2, cos, hypot, pi, sin, tau
from pathlib import Path
from random import Random
import sys
import bpy
from mathutils import Vector

sys.dont_write_bytecode = True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from workshop import Model, export, linear, power

# UV.x is the surface in Field.gdshader, UV.y the moving part.
WOOD, CLOTH, PAINT, IRON, EARTH, CORD = range(6)
WING, BODY, TAIL = 9, 11, 13
GRASS, BRICK, LIME, TILE, ZINC, SIDING, GLASS, SHARD, LAMP = range(14,23)
TEAM = 24
FIXED, TURN, AIR, PROP, SOCK, PANE = 0, 1, 4, 5, 6, 8


class Scene(Model):
    def __init__(self, asset, level, loss=None):
        super().__init__(asset+str(level)+('' if loss is None else '_'+str(loss)))
        self.group = FIXED
        self.level = level
        self.fine = level == 2
        self.n = (7,12,22)[level]

    def face(self, indices, material, smooth=False):
        super().face(indices,(material,self.group),smooth)

    def link(self, a, b, w, colour, mat=WOOD, depth=None, sides=0):
        a,b = Vector(a),Vector(b)
        up = (b-a).normalized()
        across = up.cross(Vector((0,0,1)) if abs(up.z)<.95 else Vector((0,1,0))).normalized()
        normal = up.cross(across)
        angles = [tau*i/sides for i in range(sides)] if sides else []
        rim = [(cos(t),sin(t)) for t in angles] or [(-1,-1),(1,-1),(1,1),(-1,1)]
        self.loft([[(p+across*(x*w*.5)+normal*(y*(depth or w)*.5),1) for x,y in rim]
                   for p in (a,b)],linear(colour),mat,bool(sides))

    def sack(self, x, y, z, angle, seed, length=.26, width=.145, thick=.108):
        n = (6,10,16)[self.level]
        rings = []
        for u in ((-1,-.74,.74,1) if not self.level else (-1,-.89,-.63,-.18,.35,.76,.96,1)):
            scale = 1-.27*abs(u)**4
            ring = []
            for i in range(n):
                t = i*tau/n
                a = u*length*.52
                b = width*.52*power(cos(t),.67)*scale
                h = thick*.52*power(sin(t),.71)*scale
                kink = sin(5*t+u*6+seed)
                p = (x+a*cos(angle)+b*sin(angle),y+h+.004*kink,z-a*sin(angle)+b*cos(angle))
                ring.append((p,.94+.15*sin(t)+.071*kink-.13*abs(u)))
            rings.append(ring)
        self.loft(rings,linear(('a08860','908063','967951','ad966b')[seed%4]),CLOTH)
        if self.fine:
            # One fine line along the upper seam, pinched at the tied ends.
            def thread(u):
                v = width*.493*(1-.27*abs(u)**4)
                return (x+u*length*.52*cos(angle)+v*sin(angle),y+.015+.004*sin(6*u+seed),
                        z-u*length*.52*sin(angle)+v*cos(angle))
            for i in range(8):
                self.link(thread(i*.25-1),thread(i*.25-.75),.003,'705839',CORD)

    def crate(self,x,y,z,w=.18):
        self.bar((x,y,z),(w,.69*w,.74*w),'805633',edge=.004)
        for s in (-1,1):
            self.bar((x+s*.395*w,y,z),(.086*w,.745*w,.79*w),'59462f',IRON)
            self.bar((x,y+s*.276*w,z+.39*w),(w,.108*w,.063*w),'bf985d')
        if self.level:
            self.link((x-w*.36,y-w*.24,z+.388*w),(x+w*.36,y+w*.24,z+.388*w),
                      w*.085,'c09b69',depth=.052*w)
            self.bar((x,y+w*.35,z),(.32*w,.006,.23*w),'d9c596',CLOTH)
        if self.fine:
            for s in (-1,1):
                for d in (-1,1):
                    self.bar((x+s*.396*w,y+d*.27*w,z+.427*w),(.008,.008,.006),'433424',IRON)

    def lamp(self,x,y,z):
        self.bar((x,y,z),(.032,.046,.032),'fcca7b',LAMP,roundness=self.n)
        for s in (-1,1):
            self.bar((x,y+.027*s,z),(.047,.011,.047),'3e362e',IRON,roundness=self.n)
            if self.level:
                self.bar((x+s*.017,y,z),(.003,.051,.003),'392e23',IRON)
        self.bar((x,y+.038,z),(.026,.02,.026),'715031',IRON,roundness=self.n)

    def debris(self, loss, scale=1, seed=0, floor=0):
        rng = Random(197+seed)
        for i in range(loss*(7,16,30)[self.level]):
            r = rng.random()**.5
            t = rng.uniform(0,tau)
            x = (.30-.068*loss)+(.17+.061*loss)*r*cos(t)
            z = .08+.334*r*sin(t)
            height = .021+(.025*loss)*(1-r)*rng.random()
            if loss==4:
                height *= min(1,.17+3.1*abs(x))
            self.bar((x*scale,floor+height,z*scale),
                     (rng.uniform(.03,.121)*scale,.018+rng.random()*.032,.054*scale),
                     ('98846b','713a29','9a6143','625c50','523827','342f27')[i%6],SHARD,
                     pitch=rng.uniform(-.57,.57),yaw=t,roll=rng.uniform(-.66,.66))
        for i in range(loss*(1+self.level)):
            self.bar(((.19+.078*sin(19*i))*scale,floor+.058+.035*cos(i),.212*sin(7*i)*scale),
                     (.32*scale,.027,.039),'4b3823',yaw=2.1*i,roll=.186*sin(i))

    def window(self, x,y,z, yaw, w,h, trim, shutters=None, opens=False):
        # The dark recess stays in place. The glass and casement disappear
        # together when the game places an occupant in the opening.
        def part(u,v,d,a,b,c,colour,finish=WOOD):
            self.bar((x+u*cos(yaw)+d*sin(yaw),y+v,z-u*sin(yaw)+d*cos(yaw)),
                     (a,b,c),colour,finish,yaw=yaw)
        part(0,0,.005,w+.018,h+.018,.018,'241c17')
        if opens:
            self.group = PANE
        part(0,0,.016,w,h,.006,'526368',GLASS)
        if self.level:
            part(0,0,.021,.008,h,.009,trim)
            for i in (-1,1):
                part(0,i*h/6,.021,w,.007,.009,trim)
        self.group = FIXED
        for s in (-1,1):
            part(s*(w+.014)/2,0,.018,.016,h+.028,.027,trim)
            part(0,s*(h+.016)/2,.022,w+.041,.016,.045 if s>0 else .058,trim)
            if shutters:
                u = s*(.697*w+.025)
                part(u,0,.012,.39*w,h+.016,.02,shutters,SIDING)
                if self.level:
                    for sign in (-1,1):
                        part(u,sign*.339*h,.026,.39*w,.013,.012,'392f26',IRON)
                    if self.fine:
                        for i in range(-2,3):
                            part(u,i*.031,.023,.34*w,.005,.006,'392e22')

    def roof(self,x,y,z, width,depth,rise, colour, loss, metal=False, hip=0):
        """Gabled or hipped roof. Torn cladding reveals the roof trusses."""
        angle = atan2(rise,depth)
        length = hypot(rise,depth)
        finish = ZINC if metal else TILE
        count = (1,5,9)[self.level] if not loss else (4,7,10)[self.level]
        for s in (-1,1):
            for i in range(count):
                d = (i+.5)/count
                span = width-2*hip*(1-d)
                stop = (1,.82,.59,.32)[loss] if s==1 else (1,1,.92,.72)[loss]
                if loss:
                    stop = min(1,stop+.092*sin(i*13.8+s)*loss/2)
                if s<0 and loss==3 and i<count//2:
                    continue
                self.bar((x+(stop-1)*span/2,y+rise*(1-d),z+s*depth*d),
                         (span*stop,.028,length/count+.011),colour,finish,pitch=s*angle)
                if self.fine and not metal:
                    self.bar((x+(stop-1)*span/2,y+rise*(1-d)+.009,z+s*(depth*d+depth/count*.49)),
                             (span*stop,.008,.009),colour,TILE,pitch=s*angle)
            for side in (-1,1):
                if loss and side==1 and s==1:
                    continue
                a = (x+side*(width/2-hip),y+rise+.012,z)
                b = (x+side*width/2,y,z+s*depth)
                self.link(a,b,.029,'594337',depth=.046)
            if self.level:
                for i in range(1,8):
                    distance = i/8-.5
                    if loss and distance>0 and i%2:
                        continue
                    a = (x+(width-2*hip)*distance,y+rise-.026,z)
                    b = (x+width*distance,y-.018,z+s*depth)
                    self.link(a,b,.021,'916e48',depth=.032)
                    if metal and self.fine and not loss:
                        self.link(Vector(a)+Vector((0,.047,0)),Vector(b)+Vector((0,.039,0)),
                                  .011,'4d4a3e',IRON)
            self.bar((x,y-.024,z+s*depth),(width,.041,.027),'65432d')
        self.bar((x-width*loss*.036,y+rise+.015,z),
                 ((width-2*hip)*(1-.096*loss),.042,.057),'62574a' if metal else colour,finish,edge=.008)

    def gable(self,x,y,z,w,d,rise,colour,mat):
        self.loft([[((x+w*s/2,y,z-d),1),((x+w*s/2,y+rise,z),.87),
                    ((x+w*s/2,y,z+d),1)] for s in (-1,1)],linear(colour),mat,False)

    def chimney(self,x,y,z):
        self.bar((x,y-.112,z),(.087,.25,.085),'94452e',BRICK)
        self.bar((x,y+.013,z),(.114,.028,.113),'ae9378',SHARD)
        if self.level:
            for s in (-1,1):
                self.bar((x+.023*s,y+.047,z),(.037,.045,.04),'a75a3a',BRICK,roundness=self.n)
                self.bar((x+.023*s,y+.071,z),(.028,.004,.032),'29231b',SHARD,roundness=self.n)


def ensign(m):
    """The cloth carries local (u,v) in its colour channel, from the top of
    the hoist. Godot paints the appropriate flag and animates the folds."""
    x,z = -.796,.303
    m.bar((x,.68,z),(.026,1.479,.026),'7d542d',roundness=m.n)
    m.bar((x,1.421,z),(.046,.068,.046),'bd9351',IRON,roundness=m.n)
    if m.level:
        for i in (-1,1):
            m.link((x,.32,z),(x+i*.018,1.384,z+.012),.005,'dac291',CORD)
        for y in (.22,.42,.965,1.39):
            m.bar((x,y,z),(.039,.015,.039),'453727',IRON,roundness=m.n)
    m.banner(m.level,x,1.387,z)


def headquarters(level,loss):
    m = Scene("Staff",level,loss)
    b = m.bar
    # Plinth, wrap-around veranda, projecting map room and a recessed entrance.
    b((0,-.076,0),(1.85,.221,1.54),'695746',SHARD,edge=.026)
    b((0,.042,.098),(1.73,.047,1.44),'755538',WOOD)
    if level:
        for i in range(17):
            b(((i-8)*.098,.068,.596),(.094,.014,.446),('926c44','84603b','9e7951')[i%3])
    if loss<4:
        w = (1.42,1.42,1.31,1.01)[loss]
        x = -.71+w/2
        y = (.611,.611,.603,.532)[loss]
        b((x,y/2,-.198),(w,y,.884),'845338',SIDING)
        for edge in (-1,1):
            if edge<0 or loss<2:
                m.gable(x+edge*(w/2-.022),y,-.198,.044,.442,.242,'885739',SIDING)
        if loss:
            b((x,y+.009,-.198),(w,.022,.841),'433327',SIDING)
            for i in range(5):
                x0 = -.63+i*.286
                if x0>=x+w/2:
                    continue
                b((x0,y+.024,-.193),(.034,.051,.864),'583820')
                m.link((x0,y+.019,-.606),(x0,y+.224,-.198),.034,'4a3022')
        m.roof(0,y,-.198,1.573,.514,.264,'5e625e',loss,True)
        for s in (-1,1):
            if s==-1 or loss<2:
                m.window(.711*s,.361,-.19,s*pi/2,.281,.211,'c6af84','49605a')
                if level:
                    m.window(s*.394,.342,-.641,pi,.217,.196,'b69f78')
                for t in (-1,1):
                    b((s*.715,.348,-.198+t*.432),(.055,.614,.056),'503423')
                    if level:
                        m.link((s*.749,.469,-.198+t*.427),(s*.749,.725,-.198+t*.067),
                               .026,'60462b')
        for h in (.113,.559):
            b((x,h,.251),(w+.041,.055,.038),'593623')
        if level:
            for i in range(1,11):
                h = .073+.048*i
                b((x,h,.246),(w,.009,.012),'553721')
                b((-.714,h,-.198),(.011,.01,.87),'684528')
                if loss<2:
                    b((.714,h,-.198),(.011,.01,.87),'684528')
        # Left return with a large, mullioned map window.
        b((-.425,.297,.392),(.481,.506,.422),'765035',SIDING)
        m.window(-.425,.336,.602,0,.313,.218,'ddc297')
        for s in (-1,1):
            b((-.425+s*.222,.301,.602),(.038,.511,.047),'533522')
        b((-.425,.576,.435),(.572,.045,.505),'706858',ZINC,pitch=.208)
        b((-.425,.52,.686),(.594,.039,.037),'56361f')
        # Door, lintel and steps.
        b((.047,.286,.266),(.245,.438,.038),'302319')
        b((.052,.273,.292),(.188,.395,.019),'536257',SIDING)
        b((.05,.375,.308),(.125,.124,.014),'384a4b',GLASS)
        for s in (-1,1):
            b((.047+s*.116,.292,.301),(.023,.447,.052),'b08c60')
            b((.06+s*.196,.298,.631),(.033,.464,.036),'62462b')
            if level:
                m.link((.06+s*.196,.372,.628),(.06+s*.096,.5,.628),.024,'a47748')
        b((.06,.542,.461),(.501,.036,.49),'746952',ZINC,pitch=.174)
        b((.06,.488,.643),(.446,.069,.032),'724d2a')
        b((.06,.488,.665),(.24,.062,.015),'e2cc9c')
        for s in (-1,1):
            b((.06+s*.078,.488,.675),(.046,.037,.006),'433425')
        if level:
            b((.05,.375,.318),(.008,.122,.01),'c9ae80')
            b((.05,.375,.318),(.123,.008,.01),'c9ae80')
            b((-.015,.243,.315),(.02,.022,.03),'c59952',IRON)
            m.lamp(.219,.401,.61)
        if loss<=1:
            m.window(.449,.302,.244,0,.241,.205,'ceb58a','4c5f55')
            m.chimney(.456,.94,-.382)
            if level:
                # A shallow dormer, flashing and a stovepipe.
                b((.246,.747,.061),(.262,.161,.233),'735337',SIDING)
                b((.246,.851,.074),(.306,.032,.285),'4a5051',ZINC,pitch=.29)
                m.window(.246,.748,.179,0,.168,.104,'c8b487')
                b((-.612,.806,-.36),(.055,.36,.055),'514034',IRON,roundness=m.n)
                b((-.612,.988,-.36),(.086,.024,.086),'3b352e',IRON,roundness=m.n)
        if loss<3:
            # Telegraph mast, porcelain knobs and sagging lead.
            b((.81,.535,-.517),(.041,1.151,.041),'715038',roundness=m.n)
            for h in (1.03,.928):
                b((.81,h,-.517),(.333,.027,.039),'60442d')
                for i in (-1,1):
                    b((.81+i*.139,h+.036,-.517),(.029,.053,.029),'d0c6a9',GLASS,roundness=m.n)
            if level:
                for s in (-1,1):
                    def wire(t):
                        return (.81+s*.139-.476*t,1.08-.242*t-.096*sin(pi*t),-.517+.053*t)
                    for i in range(8):
                        m.link(wire(i/8),wire((i+1)/8),.004,'312e26',CORD)
        ensign(m)
        m.crate(.547,.149,.509,.218)
        m.crate(.749,.132,.356,.169)
        if m.fine:
            m.crate(.512,.273,.482,.139)
            for i in range(7):
                b((.043,.089,.415+i*.053),(.265,.023,.049),'b89365')
    else:
        for s in (-1,1):
            b((s*.692,.133,-.236),(.066,.306,.882),'4f3927',SIDING)
            b((s*.62,.189,-.635),(.082,.42,.083),'4e3324',roll=s*.078)
        b((-.116,.18,-.611),(1.32,.225,.064),'614332',SIDING)
        b((-.135,.164,.081),(1.176,.04,.48),'5a5447',ZINC,pitch=.312,roll=-.089)
        b((-.684,.205,.27),(.041,.61,.038),'3c2a1c',roll=1.1)
    for s in (-1,1):
        for i in range(3 if loss<4 else 1):
            for j in range(2):
                m.sack(s*(.391+.276*j+.035*sin(5*i+2*j)),.098+.102*i,.771+.017*sin(3*j+i),
                       .075*sin(i*7+j),i+j,.316,.171)
                if i<2:
                    m.sack(s*.849,.085+.101*i,.603-.249*j,pi/2,i+3*j,.31,.158)
    if loss:
        m.debris(loss,1.83,floor=.068)
    m.finish()



def house(level,style,loss):
    m = Scene(f"House{style}L",level,loss)
    b = m.bar
    eave = (.487,.548,.521,.537)[style]
    rise = (.223,.252,.293,.216)[style]
    wall = ('a15438','d5bf92','954a35','b5b2a1')[style]
    frame = ('ead1a2','dbcba3','a98558','ccbea2')[style]
    shutter = ('576856','47726e',None,'4e6170')[style]
    clay = ('585a5f','ae5031','935039','55585d')[style]
    mat = LIME if style%2 else BRICK
    barn = style==2
    b((0,-.041,0),(.841,.201,.663),'8a7660',SHARD)
    if loss<4:
        # Keep the wall at each playable opening even when the roof caves in.
        h = min(eave,.436 if loss==3 else .65)
        b((0,h/2,0),(.76,h,.581),wall,mat)
        b((0,.086,.291),(.792,.077,.022),'866453',BRICK)
        for side in (-1,1):
            b((side*.38,h/2,0),(.028,h,.58),wall,mat)
            m.window(side*.395,.306,0,side*pi/2,.161,.188,frame,shutter,True)
            if loss<2 or side<0:
                m.gable(.367*side,h,0,.043,.292,rise,wall,mat)
                if level:
                    m.window(.389*side,h+.078,0,side*pi/2,.073,.067,frame)
            x = .113 if barn else .244
            m.window(x*side,.307,.307 if barn else .292,0,.133 if barn else .148,
                     .168 if barn else .19,frame,shutter,True)
            if level:
                for s in (-1,1):
                    b((side*.373,h/2,s*.284),(.039,h,.039),'583923' if barn else 'b18061',
                      WOOD if barn else BRICK)
            if style==3:
                b((side*.367,h/2,.31),(.039,h,.039),'4f4235')
        m.window(0,.307,-.293,pi,.159,.18,frame,shutter,True)
        if barn:
            for s in (-1,1):
                b((s*.115,.224,.299),(.222,.39,.022),'96603b',SIDING)
                for k in (-1,1):
                    b((s*(.116+.105*k),.219,.319),(.017,.391,.019),'593524')
                m.link((s*.02,.079,.32),(s*.21,.201,.32),.022,'583c25')
                if level:
                    for j in range(1,6):
                        b((s*j*.037,.144,.312),(.004,.139,.005),'532e18')
            b((0,.443,.317),(.541,.053,.065),'533520')
        else:
            b((0,.219,.299),(.16,.364,.02),'3f3023')
            b((0,.218,.314),(.125,.343,.016),shutter,SIDING)
            b((0,.071,.362),(.218,.044,.125),'a9947a',SHARD)
            b((0,.035,.416),(.248,.038,.071),'87775c',SHARD)
            for s in (-1,1):
                b((s*.079,.219,.322),(.019,.375,.029),frame)
                if level:
                    for y in (.16,.295):
                        b((s*.031,y,.327),(.046,.095,.009),'35504a' if style==1 else '453c34',SIDING)
            b((0,.413,.321),(.205,.035,.055),frame)
            if level:
                b((-.042,.218,.34),(.014,.016,.018),'b79764',IRON)
                if style==1 and not loss:
                    b((0,.461,.331),(.27,.036,.142),'4c5a5f',ZINC,pitch=.19)
                    for s in (-1,1):
                        m.link((s*.1,.386,.333),(s*.1,.434,.395),.011,'382f23',IRON)
                if m.fine and style!=3:
                    for i in range(4):
                        b((-.171+i*.024,.419,.303),(.019,.042,.016),'beac92',BRICK)
        m.roof(0,h,0,.897,.36,rise,clay,loss)
        if loss<3:
            m.chimney(-.303,h+rise+.112,-.099)
        if level and loss<2:
            for s in (-1,1):
                b((.355*s,h*.5,.34),(.016,h,.016),'665547',IRON,roundness=m.n)
            b((0,h-.031,.36),(.892,.031,.032),'59493a',IRON,roll=0,edge=.008)
            if style==3:
                b((.104,h+.106,.15),(.139,.091,.133),'674931')
                m.window(.104,h+.101,.217,0,.093,.069,frame)
                b((.104,h+.174,.167),(.19,.02,.154),'4e5154',TILE,pitch=.286)
    else:
        for i in range(8):
            x = -.326+i*.093
            h = .073+.118*(1+sin(i+style))
            b((x,h/2,-.276),(.093,h,.077),wall,mat)
            if i%2:
                b((-.365,h/2,x*.81),(.065,h*.9,.166),wall,mat)
        b((.286,.084,.093),(.114,.162,.433),'55473a',SHARD,roll=.41)
    if loss:
        m.debris(loss,seed=style,floor=.048)
    m.finish()


def yard_flag(m,x,z):
    m.bar((x,.474,z),(.016,.966,.016),'735136',roundness=m.n)
    m.bar((x,.954,z),(.027,.036,.027),'d0a259',IRON,roundness=m.n)
    m.banner(m.level,x,.926,z,.58)


def factory(level,loss):
    """Industrial hall with an open, centred gate on the positive Z side."""
    m = Scene("Factory",level,loss)
    b = m.bar
    brick, iron, trim = 'a45738','354142','d8b381'
    b((0,-.045,0),(.988,.132,.985),'706256',EARTH)
    b((0,.019,.012),(.682,.022,.962),'776f5c',SHARD)
    for s in (-1,1):
        b((s*.19,.032,.012),(.022,.008,.957),'46413b',IRON)
    if loss<4:
        yard_flag(m,-.447,.421)
        # Side walls, pilasters, divided windows and the sliding gate track.
        b((0,.326,-.399),(.86,.61,.05),'643728',BRICK)
        for s in (-1,1):
            x = s*.405
            b((x,.314,-.053),(.057,.61,.716),brick,BRICK)
            for i in range(4):
                z = -.408+i*.239
                b((x,.313,z),(.093,.62,.048),'88432d',BRICK)
                b((x,.094,z),(.11,.144,.069),'726451',SHARD)
                if i<3 and (loss<2 or s<0):
                    m.window(s*.436,.381,z+.118,s*pi/2,.132,.219,iron)
            b((s*.372,.329,.32),(.086,.608,.057),'614831',SIDING)
            b((s*.324,.329,.354),(.027,.608,.028),iron,IRON)
            if level:
                for j in range(5):
                    b((s*.367,.081+.114*j,.353),(.095,.014,.017),'a58252',IRON)
                m.lamp(s*.378,.54,.388)
        b((0,.618,.337),(.906,.082,.062),iron,IRON)
        b((0,.585,.375),(.897,.012,.016),trim,IRON)
        m.gable(0,.633,-.053,.852,.352,.141,brick,BRICK)
        m.roof(0,.64,-.053,.936,.412,.153,'536062',loss,metal=True)
        if loss<3:
            b((.039,.79,-.054),(.503,.082,.161),'655341',SIDING)
            b((.039,.846,-.054),(.548,.031,.199),'506162',ZINC)
            if level:
                for s in (-1,1):
                    for j in range(7):
                        b((-.17+j*.07,.796,-.054+s*.082),(.061,.055,.01),'8fb2af',GLASS)
        if level:
            m.crate(.385,.08,-.09,.125)
            for j in range(6):
                b((0,.557,-.318+j*.112),(.714,.022,.024),'634f38')
        # A tall banded chimney distinguishes the factory in the overview.
        h = (1.11,1.04,.93,.58)[loss]
        b((.316,h/2,-.282),(.139,h,.139),brick,BRICK,roundness=m.n)
        for y in (.22,.48,.72,h-.045,h):
            if y<=h:
                b((.316,y,-.282),(.164,.028,.164),iron,IRON,roundness=m.n)
        b((.316,h+.015,-.282),(.108,.007,.108),'251f1b',SHARD,roundness=m.n)
        if m.fine:
            for j in range(9):
                b((-.393+j*.098,.626,.371),(.013,.013,.008),trim,IRON)
    else:
        for i in range(8):
            h = .12+.096*cos(i*2)
            b((-.392,h/2,-.36+i*.1),(.083,h,.096),brick,BRICK)
        b((.26,.089,-.121),(.148,.641,.148),brick,BRICK,pitch=1.44,roundness=m.n)
        b((-.069,.085,-.156),(.49,.026,.467),'514d42',ZINC,roll=.263)
    if loss:
        m.debris(loss,seed=17,floor=.036)
    # A two by two footprint, centred between the four board cells.
    m.points = [(x*1.94,y*1.94,z*1.32) for x,y,z in m.points]
    m.finish()


def hangar(level,loss):
    m = Scene("Hangar",level,loss)
    b = m.bar
    b((0,-.049,0),(.996,.142,.988),'807745',GRASS)
    b((-.069,.029,-.209),(.766,.042,.514),'725031')
    if loss<4:
        yard_flag(m,-.451,-.393)
        if level:
            for i in range(12):
                b((-.41+.062*i,.054,-.212),(.059,.013,.502),('805431','906640','715033')[i%3])
        b((-.068,.203,-.448),(.74,.324,.033),'745838',SIDING)
        m.loft([[((-.428,.35,z),1),((-.069,.48,z),.87),((.291,.35,z),1)]
                for z in (-.461,-.442)],linear('745536'),SIDING,False)
        # Trusses run across the open space, with folded canvas at the entry.
        for s in (-1,1):
            x = -.069+s*.359
            if s==-1 or loss<2:
                b((x,.206,-.216),(.019,.33,.447),'ab9063',CLOTH)
                m.link((x+s*.017,.066,.005),(x+s*.017,.356,-.419),.019,'584124')
                for i in range(3+2*level):
                    u = -.069+s*(.372-.025*i/(3+2*level))
                    b((u,.201,.034+.011*(i%2)),(.021,.321,.036),
                      'cbb27d' if i%2 else '91825c',CLOTH,edge=.006)
            for i in range(4 if level else 2):
                z = .012-.451*i/(3 if level else 1)
                if s==1 and loss>1 and i==0:
                    continue
                b((x,.209,z),(.028,.336,.032),'704823')
                m.link((x,.359,z),(-.069,.49,z),.023,'684528')
                if level:
                    m.link((x,.24,z),(x-s*.108,.357,z),.018,'84522e')
        for z in (-.43,.016):
            b((-.069,.362,z),(.762,.034,.029),'593822')
            b((-.069,.422,z),(.019,.134,.028),'815537')
        # Broad, curved cotton roof hanging between the trusses.
        for s in (-1,1):
            columns = (5,10,20)[level]
            steps = (6,15,30)[level]
            for j in range(steps+1):
                v = j/steps
                for i in range(columns+1):
                    u = i/columns
                    sag = .012*sin(v*pi*3)**2
                    p = (-.069+.406*u*s,.522-.137*u-sag+.003*sin(u*31),
                         -.49+.558*v)
                    k = m.vertex(p,linear("b99c6b"),1-sag*12-.095*u)
                    if i and j and (not loss or s<0 or v+.51*u < 1.65-loss*.386+.071*sin(i)):
                        m.face((k-columns-2,k-1,k,k-columns-1),CLOTH,True)
            if level:
                for i in range(4):
                    z = -.488+i*.185
                    if s<0 or not loss or i<4-loss:
                        m.link((-.069,.524,z),(-.069+s*.405,.389,z),.008,'796342',CORD)
        b((-.069,.329,.046),(.218,.068,.025),'e7dcb3')
        b((-.069,.329,.062),(.204,.054,.009),'f5edda',TEAM)
        if level:
            for s in (-1,1):
                m.link((-.069+s*.069,.33,.069),(-.069,.34,.069),.01,'eee3c5')
            b((-.069,.33,.071),(.012,.036,.009),'fef2db')
            m.crate(-.314,.108,-.276,.151)
            m.lamp(-.412,.348,.084)
        b((.348,.268,.025),(.013,.532,.013),'554735',IRON,roundness=m.n)
        m.group = SOCK
        for i in range(5):
            def ring(j):
                r = .042-.0039*j
                return [((.349+j*.036,.487+r*sin(t)-j*j*.002,.025+r*cos(t)),1)
                        for t in (tau*k/m.n for k in range(m.n))]
            m.loft([ring(i),ring(i+1)],linear('bc4827' if i%2==0 else 'edd8a8'),CLOTH)
        m.group = FIXED
        for i in range(2):
            z = -.146-i*.148
            b((.398,.101,z),(.128,.174,.128),'645442',PAINT,roundness=m.n)
            for h in (.036,.136,.186):
                b((.398,h,z),(.134,.009,.134),'332e23',IRON,roundness=m.n)
    else:
        for i in range(4):
            h = .16+.079*cos(i*3)
            b((-.423,h/2,-.42+.127*i),(.029,h,.028),'4a3825',roll=.15)
        b((-.201,.111,-.164),(.461,.052,.428),'6b583e',CLOTH,roll=-.265)
    if loss:
        m.debris(loss,seed=9,floor=.037)
    m.finish()


def dugout(level):
    m = Scene("Shelter",level)
    b = m.bar
    b((0,.157,-.059),(.495,.341,.062),'221910')
    for s in (-1,1):
        b((s*.241,.203,0),(.068,.441,.16),'835933',edge=.007)
        m.link((s*.214,.278,.068),(s*.119,.394,.068),.035,'a77c49',depth=.052)
        if level:
            for y in (.078,.319):
                b((s*.241,y,.085),(.074,.042,.018),'564637',IRON)
                b((s*.241,y,.098),(.013,.013,.014),'a18c73',IRON,roundness=m.n)
    b((0,.409,.022),(.662,.079,.221),'946837',edge=.008)
    for i in range(-4,5):
        b((i*.081,.45,-.199),(.077,.059,.601),('79512c','6a472d','926642')[i%3],edge=.006)
    for i in range(4):
        b((0,.024-i*.013,.202-i*.066),(.42,.033,.062),'977546',edge=.004)
    b((0,.409,.141),(.224,.064,.017),'d8c99a')
    b((0,.409,.152),(.07,.022,.009),'403124')
    if level:
        m.lamp(.236,.235,.117)
        for i in range(5):
            b((-.166+.029*i,.168,-.016),(.027,.326,.032),'47311d',SIDING)
        if m.fine:
            for i in range(6):
                b((-.069+.027*i,.391,.153),(.021,.005,.005),'655237')
    m.finish()



def plane(level,allied):
    m = Scene("BiplaneBlue" if allied else "BiplaneGold",level)
    b = m.bar
    m.group = AIR
    fabric = '80733c' if allied else '788472'
    body = '83733f' if allied else 'ae7943'
    trim = '534329' if allied else '3b4e47'
    # Tapered hull, cockpit coaming and a recessed seat.
    rings = []
    for z,rx,ry,h in [(-.519,.079,.081,.002),(-.439,.104,.104,0),(-.32,.104,.115,0),
                      (-.104,.097,.097,.001),(.038,.094,.1,0),(.21,.081,.092,0),
                      (.37,.062,.071,.004),(.588,.033,.049,.008),(.747,.009,.021,.011)]:
        row = []
        for i in range(m.n*2):
            t = tau*i/(m.n*2)
            profile = .72 if allied else .97
            row.append(((rx*power(sin(t),profile),h+ry*power(cos(t),profile),z),
                        .875+.117*cos(t)+.037*sin(5*t)))
        rings.append(row)
    m.loft(rings,linear(body),BODY+int(not allied))
    for z,r,length,paint in [(-.482,.111,.134,trim),(-.546,.103,.015,'a39b79'),
                             (-.559,.087,.015,'302e25'),(-.413,.113,.012,'b6a37d')]:
        b((0,0,z),(r*2,length,r*2),paint,PAINT,pitch=pi/2,roundness=m.n*2)
    if level:
        for i in range(m.n*2):
            t = tau*i/(m.n*2)
            b((.095*cos(t),.095*sin(t),-.555),(.005,.007,.005),'54452e',IRON)
        for s in (-1,1):
            for i in range(7):
                b((s*.106,.018,-.376+i*.018),(.008,.066,.007),'372c20',PAINT,pitch=.21)
            m.link((s*.097,.028,-.394),(s*.098,.055,-.127),.016,'885137',IRON,sides=m.n)
    for h,w,d,c in [(.094,.145,.198,'492b1c'),(.102,.121,.173,'231f18')]:
        b((0,h,.067),(w,.024,d),c,CLOTH,roundness=m.n*2)
    b((0,.121,.089),(.079,.041,.067),'503a25',CLOTH,edge=.022)
    b((0,.165,.075),(.068,.065,.068),'6e412a',CLOTH,roundness=m.n)
    b((0,.198,.075),(.065,.019,.066),'5d3823',CLOTH,edge=.008)
    b((0,.163,.044),(.058,.024,.021),'d69860',CLOTH,edge=.006)
    if level:
        for s in (-1,1):
            b((s*.014,.17,.031),(.024,.012,.024),'29302e',GLASS,pitch=pi/2,roundness=m.n)
        b((0,.132,-.023),(.1,.057,.007),'739193',GLASS,pitch=.34)
    # Continuous cambered surfaces with rounded tips. Rib stations line up
    # with the paint pattern in Field.gdshader.
    for top in (True,False):
        span = .929 if top else (.822 if allied else .794)
        h = .231 if top else -.071
        z = -.198 if top else -.123
        chord = .338 if top else .303
        sections = (12,32,64)[level]
        rings = []
        for i in range(sections+1):
            u = 2*i/sections-1
            x = u*span
            wingtip = max(0,(abs(u)-.857)/.143)
            width = chord*(1-.056*u*u-.52*wingtip**2.87)
            center = z+(0 if allied else .029)*abs(x)
            cy = h+.032*abs(x)
            ring = []
            for j in range(m.n*2):
                t = tau*j/(m.n*2)
                v = cos(t)
                arch = (.013-.006*v)*sin(t)+.011*(1-v*v)
                p = (x,cy+arch*(1-.28*wingtip),center+v*width/2)
                ring.append((p,.941+.062*sin(t)))
            rings.append(ring)
        m.loft(rings,linear(fabric),WING+int(not allied))
        if m.fine:
            for i in range(-14 if top else -12,15 if top else 13):
                x = i*tau/108.33
                center = z+(0 if allied else .029)*abs(x)
                for j in range(6):
                    def rib(k):
                        t = .16+(pi-.32)*k/6
                        v = cos(t)
                        return (x,h+.032*abs(x)+(.013-.006*v)*sin(t)+.011*(1-v*v),
                                center+v*chord*.5*(1-.056*(x/span)**2))
                    m.link(rib(j),rib(j+1),.0029,fabric,WING+int(not allied))
    # Tail surfaces and fabric trim.
    b((0,.032,.611),(.574,.018,.258),fabric,CLOTH,roundness=m.n*2)
    b((0,.106,.65),(.232,.02,.218),'e2ddc7' if allied else body,TAIL if allied else BODY+1,
      roll=pi/2,roundness=m.n*2)
    for s in (-1,1):
        for x in ((.224,.502,.719) if allied else (.196,.593)):
            for forward in (True,False):
                a = (x*s,-.067+.032*x,-.23 if forward else -.031)
                c = ((x+.028)*s,.228+.032*x,-.311 if forward else -.083)
                m.link(a,c,.013,'875029',WOOD,depth=.022)
                if level:
                    q = ((x-.174)*s,.221+.032*x,c[2])
                    m.link(a,q,.003,'383126',CORD)
                    if m.fine:
                        m.link(c,(q[0],a[1],a[2]),.0028,'3f392d',CORD)
        m.link((s*.075,.076,-.086),(s*.177,.233,-.115),.012,trim,PAINT)
        m.link((s*.075,.081,-.299),(s*.177,.233,-.305),.012,trim,PAINT)
        m.link((s*.075,-.061,-.398),(s*.179,-.221,-.248),.017,trim,PAINT)
        m.link((s*.075,-.071,-.034),(s*.179,-.221,-.248),.017,trim,PAINT)
        for dx,r,c in [(0,.089,'29251e'),(.012,.066,fabric),(.018,.021,'ab956e')]:
            b((s*(.179+dx),-.221,-.248),(r*2,.031,r*2),c,PAINT,roll=pi/2,roundness=m.n*2)
        if level:
            m.link((s*.253,.033,.61),(0,.164,.637),.003,'3b392d',CORD)
            m.link((s*.231,.03,.627),(s*.023,-.038,.564),.006,trim,PAINT)
            m.link((s*.014,.031,.672),(s*.256,.035,.651),.004,'423122',CORD)
    b((0,-.224,-.248),(.361,.019,.021),'745032',PAINT)
    m.link((0,-.024,.546),(0,-.127,.701),.015,'554431',WOOD)
    m.group = PROP
    for s in (-1,1):
        rings = []
        for u,w in [(0,.017),(.11,.031),(.19,.035),(.231,.027),(.247,.012)]:
            rings.append([((s*(u),s*(w*cos(t)+u*.27),-.586+.013*sin(t)+u*.025*cos(t)),1)
                          for t in (tau*k/m.n for k in range(m.n))])
        m.loft(rings,linear("aa602a"),WOOD)
        if level:
            b((s*.219,s*.059,-.586),(.018,.06,.029),'d0b989',PAINT,roll=.263,edge=.006)
    for z,r,c in [(-.582,.043,'453c2c'),(-.607,.028,'b68e59')]:
        b((0,0,z),(r*2,.046,r*2),c,IRON,pitch=pi/2,roundness=m.n)
    m.finish()



def wheel(m,x,y,z,r,side):
    # Carved spokes, inset colours and a dark rim on the tabletop model.
    n = m.n*2
    for radius,edge,colour,finish in [(r,.065,'37332d',IRON),(r-.01,.07,'956138',WOOD)]:
        rings = []
        for j in range(n+1):
            t = tau*j/n
            rings.append([((x+a,y+(radius+b)*cos(t),z+(radius+b)*sin(t)),.96+.054*cos(3*t))
                          for a,b in [(-edge/2,0),(edge/2,0),(edge/2,-.019),(-edge/2,-.019)]])
        m.loft(rings,linear(colour),finish,False)
    for i in range(12):
        t = i*pi/6
        m.link((x,y,z),(x,y+(r-.021)*cos(t),z+(r-.021)*sin(t)),.016,
               ('885631','b3814c','76522e')[i%3],depth=.024)
        if m.fine:
            m.bar((x+side*.036,y+(r-.019)*cos(t),z+(r-.019)*sin(t)),
                  (.008,.011,.011),'504233',IRON,roll=pi/2,roundness=7)
    for d,w,c in [(0,.106,'633f26'),(.012,.087,'4a4332'),(.022,.058,'a08049')]:
        m.bar((x+side*d,y,z),(w,.101,w),c,PAINT,roll=pi/2,roundness=m.n)


def platform(m,level):
    b = m.bar
    count = (6,9,13)[level]
    b((0,.004,0),(.941,.106,.918),'644a35',EARTH,roundness=m.n*2)
    for i in range(count):
        x = ((i+.5)/count-.5)*.81
        b((x,.063,0),(.8/count,.031,2*(.186-x*x)**.5),('895832','805132','68462b')[i%3])
    for row in range(3):
        for i in range(9):
            a = (i-4)*.596+.18*(row%2)
            m.sack(-.414*sin(a),.103+.086*row,-.414*cos(a),a,i+row,.29,.151,.117)
    if level:
        m.crate(.263,.126,.256,.139)
        m.crate(-.273,.123,.241,.124)
        if m.fine:
            for i in range(23):
                t = i*2.39
                b((.475*sin(t),.037+.007*sin(t*5),.44*cos(t)),(.058,.024,.044),
                  ('80634a','654734','523d2d')[i%3],EARTH,pitch=.31,yaw=t,roll=.287*sin(3*t))


def post(level,name):
    """Only the fixed nest keeps the planked base. Wheels use motion group 9."""
    m = Scene(name,level)
    b = m.bar
    size = ("Nest","Light","Field","Heavy").index(name)
    nest = size==0
    if nest:
        platform(m,level)
    m.group = TURN
    paint = ('4c5447','77724e','666749','545437')[size]
    r = (.063,.144,.171,.194)[size]
    cy = .08+r
    height = (.401,.305,.352,.411)[size]
    if nest:
        b((0,.241,.026),(.086,.314,.09),'453828',PAINT,roundness=m.n)
        b((0,.147,.396),(.174,.089,.028),'eadbbd',TEAM)
        b((0,.36,.069),(.239,.066,.213),'69563e',PAINT,edge=.017)
        b((.122,.351,.058),(.108,.113,.156),'676543',PAINT,edge=.014)
        b((.122,.351,.14),(.083,.068,.011),'f8ead2',TEAM)
    else:
        for s in (-1,1):
            m.group = 9
            wheel(m,s*(.168+.019*size),cy,-.033,r,s)
            m.group = TURN
            m.link((s*.128,cy,-.108),(s*.047,.104,.387),.053,paint,PAINT,depth=.073)
            b((s*.075,cy+.026,-.036),(.051,.121,.257),paint,PAINT,edge=.016)
            if size==2:
                b((s*.139,.354,-.185),(.185,.273,.036),paint,PAINT,yaw=-s*.129,edge=.012)
                b((s*.148,.49,-.185),(.162,.018,.052),'413c2e',IRON)
                if level:
                    for i in range(4):
                        b((s*.206,.256+i*.066,-.166),(.012,.012,.014),'c1a779',IRON)
            if size==3:
                b((s*.091,.326,-.028),(.052,.213,.206),paint,PAINT,edge=.013)
                b((s*.113,.383,-.037),(.118,.027,.118),'a38b5d',IRON,roll=pi/2,roundness=m.n)
        b((0,cy,-.037),(.43,.079,.077),'433c2b',IRON,edge=.014)
        b((0,.143,.304),(.159,.033,.081),'e7dfb3',TEAM,pitch=.42)
    angle = (.04,.108,.174,.383)[size]
    width = (.057,.083,.113,.166)[size]
    for d,l,w,c in [(-.138,.524,width,paint),(.141,.154,width*1.22,'655635'),
                     (-.176,.04,width*1.17,'403d2e'),(-.409,.049,width*1.12,'827656'),
                     (-.436,.006,width*.78,'282421')]:
        b((0,height-d*sin(angle),d*cos(angle)),(w,l,w),c,PAINT,
          pitch=pi/2+angle,roundness=m.n*2)
    if level:
        for d in (-.391,-.157,.081,.164):
            w = width*(1.245 if d>0 else 1.15)
            b((0,height-d*sin(angle),d*cos(angle)),(w,.012,w),'3e3628',IRON,
              pitch=pi/2+angle,roundness=m.n*2)
        b((0,height-.15*sin(angle),.202),(.048,.016,.049),'b79652',IRON,
          pitch=pi/2+angle,roundness=m.n)
    if not nest:
        m.points = [(x,y,z-.08) for x,y,z in m.points]
    m.finish()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for lod in range(3):
        for state in range(5):
            headquarters(lod,state)
            hangar(lod,state)
            factory(lod,state)
            for style in range(4):
                house(lod,style,state)
        dugout(lod)
        for allied in (False,True):
            plane(lod,allied)
        for name in ("Nest","Light","Field","Heavy"):
            post(lod,name)
    export("Scenery.glb")
