"""Source for the Redoubt prototype meshes. Run with Blender in background mode.
Author in (east, up, south) like the game. Convert only on entering Blender.
"""
from pathlib import Path
from math import sin, cos, exp, pi, tau, copysign
from random import Random
import bpy
import bmesh
from mathutils import Vector, Matrix

ROOT = Path(__file__).resolve().parents[1]
OUT = ROOT / "Game" / "Workshop"
OUT.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)


def linear(hex_colour):
    return tuple(((v/255+.055)/1.055)**2.4 if v>10 else v/3294.6
                 for v in bytes.fromhex(hex_colour))


def power(value, e):
    return copysign(abs(value)**e, value)


class Model:
    def __init__(self, name):
        self.name = name
        self.points = []
        self.colours = []
        self.faces = []
        self.styles = []

    def vertex(self, xyz, rgb, light=1):
        x, y, z = xyz
        self.points.append((x, -z, y))
        self.colours.append((*[min(1, c*light) for c in rgb], 1))
        return len(self.points)-1

    def face(self, indices, material, smooth=False):
        self.faces.append(indices)
        self.styles.append((material, smooth))

    def loft(self, rings, dye, material, smooth=True):
        """Join closed, consistently ordered sections with end caps."""
        first = prev = None
        for ring in rings:
            ids = [self.vertex(p, dye, light) for p, light in ring]
            if prev is None:
                first = ids
            else:
                for i in range(len(ids)):
                    self.face((prev[i-1],prev[i],ids[i],ids[i-1]), material, smooth)
            prev = ids
        self.face(first[::-1], material)
        self.face(prev, material)

    def bar(self, at, size, colour, mat=0, pitch=0, yaw=0, roll=0, edge=0, roundness=0):
        """Cut stock along its longest axis. The other axes form its cross-section."""
        center = Vector(at)
        basis = (Matrix.Rotation(yaw,3,'Y') @ Matrix.Rotation(pitch,3,'X') @
                 Matrix.Rotation(roll,3,'Z'))
        axis = 1 if roundness else size.index(max(size))
        i, j = (axis+1)%3, (axis+2)%3
        c = min(edge,size[i]*.32,size[j]*.32)
        a, b = size[i]*.5, size[j]*.5
        if roundness:
            shape = [(a*cos(t*tau/roundness), b*sin(t*tau/roundness)) for t in range(roundness)]
        elif c:
            shape = [(a-c,b),(-a+c,b),(-a,b-c),(-a,-b+c),(-a+c,-b),(a-c,-b),(a,-b+c),(a,b-c)]
        else:
            shape = [(a,b),(-a,b),(-a,-b),(a,-b)]
        rings = []
        for sign in (-1, 1):
            ring = []
            for x, y in shape:
                p = Vector((0,0,0))
                p[axis],p[i],p[j] = sign*size[axis]*.5, x, y
                ring.append((center + basis @ p, 1.))
            rings.append(ring)
        self.loft(rings, linear(colour), mat, bool(roundness))

    def finish(self):
        mesh = bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.points, [], self.faces)
        mesh.update()
        assert not mesh.validate(), self.name
        # Both coordinate systems are right handed. Orient each separate
        # shell outwards before deriving per-face grain coordinates.
        bm = bmesh.new()
        bm.from_mesh(mesh)
        bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
        bm.to_mesh(mesh)
        bm.free()
        mesh.update()
        colours = mesh.color_attributes.new(name="Tint", type='FLOAT_COLOR', domain='POINT')
        colours.data.foreach_set("color", [v for c in self.colours for v in c])
        mesh.color_attributes.active_color = colours
        uv = mesh.uv_layers.new(name="Surface")
        for face, (material,smooth) in zip(mesh.polygons,self.styles,strict=True):
            face.use_smooth = smooth
            if not self.name.startswith("Cabin"):
                # Cloth uses local coordinates in the game. Keep shared vertices
                # on the smooth parts instead of splitting every quad at a UV seam.
                for loop in face.loop_indices:
                    uv.data[loop].uv = (material+.5, .5)
                continue
            # UV.x integer part selects the finish. Leave room for half-float
            # rounding on import. Grain runs along the longest face edge.
            vs = [mesh.vertices[v].co for v in face.vertices]
            tangent = max((p-vs[i-1] for i,p in enumerate(vs)),key=lambda v:v.length_squared).normalized()
            across = face.normal.cross(tangent)
            span = max((p-vs[0]).length for p in vs)
            for loop, point in zip(face.loop_indices,vs):
                d = point-face.center
                u = max(-.46, min(.46, d.dot(tangent)*.86/span))
                uv.data[loop].uv = (material+.5+u, .5+d.dot(across)*.86/span)
        obj = bpy.data.objects.new(self.name,mesh)
        bpy.context.collection.objects.link(obj)
        print(self.name, len(mesh.vertices), "vertices", flush=True)


def sack(level):
    """Folded mouth, compressed middle and a standing seam around each side."""
    asset = Model("Sack"+str(level))
    n = (10, 16, 24)[level]
    rows = (7, 11, 17)[level]
    rings = []
    for j in range(rows):
        z = -1+2*j/(rows-1)
        w = .45+.06*cos(z*2.7) - .055*exp(-((z-.83)*9)**2)
        h = .46*(1-.56*z*z) * (1-.24*exp(-((z-.81)*9)**2))
        if abs(z)==1:
            h = .042
        ring = []
        for k in range(n):
            angle = tau*k/n
            x, y = power(cos(angle),.64), power(sin(angle),.68)
            seam = exp(-(y*7)**2)
            pull = exp(-((abs(z)-.77)*5)**2)
            fold = sin(17*x+2*z)+.61*sin(31*x-4*z)
            lift = .08*cos(4*x-1.6*z) + .051*fold*pull + .036*sin(9*z+x*3)
            p = (x*(w+.026*seam), y*h*(1+lift)+.04*x*z, z*(.47+.034*x*x))
            light = (.85+.16*y+.12*lift+.06*fold*pull) * (1-.34*seam)
            ring.append((p,light))
        rings.append(ring)
    asset.loft(rings,(1,1,1),0)
    asset.finish()


# Material numbers here match Cabin.gdshader.
WOOD, ROOF, IRON, GLASS, PAINT, SIGN, LIGHT, STONE = range(8)


def cabin(level, loss):
    m = Model(f"Cabin{level}_{loss}")
    bar = m.bar
    fine = level == 2
    near = level != 0
    random = Random(2319)
    timber = ('77563d', '87654a', '886647', '977459', '775e4b', '836147', '876346')
    bevel = .0018 if fine else 0
    count = (5,5,4,2,0)[loss]
    # Plinth, floorboards, deep interior and timber sills. Local +Z faces the entrance.
    bar((0,.003,0),(.928,.083,.614),'665a4d',STONE,edge=bevel)
    bar((0,.048,0),(.91,.028,.608),'463829')
    if near:
        for i in range(13):
            bar(((i-6)*.069,.063,0),(.067,.009,.585),random.choice(timber),edge=bevel)
        for side in (-1,1):
            for i in range(12):
                bar(((i-5.5)*.076,.005,side*.308),(.074,.064,.019),
                    random.choice(('776e5c','63584a','56493e')),STONE,edge=bevel)
    for i in range(5):
        x = (i-2)*.176
        if i >= count:
            for z in (-.27,.27):
                bar((x,.093,z),(.173,.061,.025),'403229',roll=random.uniform(-.14,.14))
            continue
        if i!=2:
            bar((x,.195,0),(.168,.258,.49),'281e19')
        for side in (-1,1):
            z = side*.278
            door = i==2 and side==1
            if door:
                bar((x,.193,z-.044),(.166,.25,.016),'211911')
                bar((0,.328,z),(.177,.055,.022),'866242')
                continue
            # Clapboards lap over the one below. Window glass is inset under a drip ledge.
            courses = 11 if near else 1
            for row in range(courses):
                y = .058+(row+.5)*.302/courses
                bar((x,y,z),(.176,.302/courses+.001,.017),
                    random.choice(timber),pitch=-side*.11 if near else 0,edge=bevel)
            bar((x,.223,z+side*.014),(.14,.155,.012),'35281e')
            bar((x,.225,z+side*.022),(.116,.124,.006),'48585b',GLASS)
            for s in (-1,1):
                bar((x+s*.062,.222,z+side*.032),(.009,.141,.02),'c4af86',PAINT,edge=bevel)
                bar((x,.222+s*.067,z+side*.033),(.134,.01,.018),'b7a681',PAINT)
                if near:
                    bar((x,.225+s*.021,z+side*.031),(.119,.004,.007),'b7ab8e',PAINT)
            bar((x,.225,z+side*.031),(.005,.128,.01),'b7ae93',PAINT)
            bar((x,.145,z+side*.033),(.152,.011,.043),'b39b74',edge=bevel)
            if near:
                bar((x,.303,z+side*.029),(.151,.013,.044),'786045',pitch=side*.19,edge=bevel)
        for side in (-1,1):
            # The first damaged bay loses a roof sheet but retains its rafters.
            bar((x-.081,.443,side*.15),(.015,.023,.369),'493321',pitch=side*.456)
            if loss and i==count-1 and side==1:
                continue
            # Corrugated sheets with a real folded profile, ridge and uneven lower lip.
            pitch = .456
            ribs = [3,7,10][level]
            steps = (1,4,6)[level]*ribs
            roof = random.choice(('5a6260','545c5c','4b5455','666661'))
            if not near:
                bar((x,.455,side*.166),(.176,.021,.379),roof,ROOF,pitch=side*pitch)
            else:
                ids = []
                for k in range(steps+1):
                    t = k/steps
                    corr = .0048*cos(tau*t*ribs)
                    ids.append([m.vertex((x+.176*(t-.5),.544-.488*z+corr,
                                          side*(z+.42*corr)),linear(roof),.9+.1*cos(t*tau*ribs))
                                for z in (0,.336)])
                    if k:
                        a,b = ids[k-1],ids[k]
                        m.face((a[0],b[0],b[1],a[1]) if side==-1 else
                               (a[1],b[1],b[0],a[0]), ROOF,True)
                if fine:
                    for k in range(1,10,3):
                        for d in (.073,.27):
                            bar((x+.0176*(k-5),.55-d*.488,side*d),(.005,.005,.005),
                                '373731',IRON,roundness=6)
            bar((x,.372,side*.328),(.177,.022,.026),'71533c',edge=bevel)
        bar((x,.549,0),(.178,.019,.05),'67716e',ROOF,edge=.005)
    for i in range(count+1):
        for side in (-1,1):
            bar((-.44+i*.176,.21,side*.29),(.017,.322,.03),'584332',edge=bevel)
    for end in (-1,1):
        if not count or end==1 and count<5:
            continue
        x = end*.438
        # A continuous gable with tight vertical boards and a louvred attic vent.
        boards = 21 if near else 9
        for j in range(boards):
            z = ((j+.5)/boards-.5)*.56
            top = .534-.49*abs(z)
            bar((x,(.055+top)/2,z),(.021,top-.055,.56/boards),
                random.choice(timber),edge=bevel)
        bar((x+end*.015,.223,0),(.014,.326,.022),'533c29')
        bar((x+end*.022,.386,0),(.027,.096,.14),'241e1b')
        for j in range(4 if near else 2):
            bar((x+end*.039,.353+.022*j,0),(.022,.009,.126),'988266',roll=-.3*end)
        for d in (-1,1):
            bar((x+end*.018,.449,d*.16),(.027,.028,.37),'aa9171',pitch=d*.456,edge=bevel)
            if near:
                bar((x+end*.019,.211,d*.14),(.012,.025,.386),'64503b',pitch=d*.79)
        bar((x+end*.016,.321,0),(.018,.021,.591),'634937',edge=bevel)
    if count>=3:
        entrance(m, level)
    if count:
        stores(m, level)
    if loss:
        # Keep the remaining debris inside the playable cell, including the ruin.
        for i in range(7*loss):
            x = random.uniform(-.41+count*.15,.38)
            bar((x,.069+random.random()*.057,random.uniform(-.29,.29)),
                (.16,.018,.036),random.choice(('34271e','654936','7b6143')),
                roll=random.uniform(-.6,.6),yaw=random.uniform(-pi,pi))
    m.finish()


def entrance(m, level):
    bar = m.bar
    # Open leaf, iron straps, shallow steps and a narrow rain hood.
    bar((0,.199,.241),(.153,.254,.015),'201a16')
    for s in (-1,1):
        bar((s*.071,.19,.301),(.021,.259,.039),'bc9a6e',edge=.002)
    for i in range(3):
        bar((0,.06-.021*i,.331+.049*i),(.21,.024,.056),'825d3e',edge=.002)
    for i in range(5):
        bar((.065+.008*i,.184,.314+.023*i),(.023,.226,.014),'775539',yaw=-1.24,edge=.001)
    for s in (-1,1):
        bar((.093,.184+s*.081,.354),(.114,.012,.008),'3c3630',IRON,yaw=-1.24)
    # Put the team sign on the front rail of the rain hood. Its slight
    # upward pitch keeps it readable from the tactical camera.
    z = .423 if level else .325
    bar((0,.343,z),(.177,.059,.014),'ffffff',SIGN,pitch=-.29)
    for i in (-1,0,1):
        for s in (-1,1):
            bar((.046*i+s*.01,.344,z+.011),(.028,.009,.005),'fff2d6',PAINT,pitch=-.29,roll=-s*.53)
    if level:
        bar((0,.37,.354),(.222,.012,.125),'455354',ROOF,pitch=.21)
        bar((0,.353,.413),(.22,.011,.014),'856447')
        for s in (-1,1):
            bar((s*.095,.33,.352),(.011,.013,.124),'916a47',pitch=-.44)
        bar((-.082,.271,.339),(.022,.042,.022),'fed18b',LIGHT,roundness=8)
        for y in (.248,.294):
            bar((-.082,y,.339),(.031,.01,.031),'403b33',IRON,roundness=8)


def stores(m, level):
    bar = m.bar
    sides = (7,10,16)[level]
    bar((-.294,.524,-.13),(.044,.30,.044),'433b33',IRON,roundness=sides)
    for y in (.51,.621,.665):
        bar((-.294,y,-.13),(.05,.009,.05),'63564a',IRON,roundness=sides)
    bar((-.294,.682,-.13),(.073,.021,.073),'352e28',IRON,roundness=sides)
    for i in range(2 if level else 1):
        x, y = -.31+i*.014, .065+i*.129
        bar((x,y,.394),(.165,.118,.121),'836544',edge=.005)
        for s in (-1,1):
            bar((x+s*.065,y,.394),(.013,.127,.133),'564838',IRON)
            bar((x,y+s*.049,.458),(.16,.014,.013),'b49972')
        if level:
            bar((x,y,.46),(.171,.014,.008),'a8895f',roll=.53)
    bar((.337,.076,.399),(.118,.17,.118),'735239',roundness=sides)
    for y in (.024,.125,.158):
        bar((.337,y,.399),(.124,.012,.124),'423e37',IRON,roundness=sides)
    if level==2:
        for i in range(14):
            a = i*tau/14
            bar((.337+.058*sin(a),.077,.399+.058*cos(a)),(.023,.157,.005),
                ('8e7054','6f523c','9c7951')[i%3],yaw=a)
        bar((.352,.166,.39),(.014,.006,.014),'352f26',roundness=8)



def infantry(level, blue):
    """Fitted coat and field pack in centimetres. Use the existing rig's
    belt line, shoulder width and attachment points for the webbing.
    """
    m = Model(("Khaki" if blue else "Grey")+str(level))
    n = (12,24,48)[level]
    dye = linear('856645' if blue else '616b62')
    waist = [(99,20.43,14.1), (105,18.6,13.2), (110,17,12), (113,16.7,11.8),
             (115,17,12.35), (117,18.45,13), (119,18.15,13), (124,18.94,13.46),
             (132,20.35,14.28), (137,21.32,13.16), (141,21.3,11.26),
             (144,19.5,9.85), (146,14.4,8.35), (148.5,6.45,5.48)]
    cut = [(86,21.77,14.65),(91,21.4,14.5)] if blue else [
        (45,26.35,17.55),(61,25.64,16.75),(81,23.2,14.87)]
    profile = cut+waist
    rings = []
    iters = (1,2,4)[level]
    for k, (y0,w0,d0) in enumerate(profile):
        y1,w1,d1 = profile[min(k+1,len(profile)-1)]
        for j in range(iters if y1!=y0 else 1):
            t = j/iters
            y,w,d = y0+(y1-y0)*t, w0+(w1-w0)*t, d0+(d1-d0)*t
            hang = min(1,max(0,(109-y)/20))
            ring = []
            for i in range(n):
                a = i*tau/n
                # Folds hang under the belt, bunch under the arms, and
                # taper near pockets and webbing to prevent clipping.
                front = max(0,cos(a))
                side = sin(a)
                fan = cos(7*a+.014*y) + .43*cos(13*a+.027*y)
                fold = .061*hang*fan - .14*hang*exp(-((a-pi)/.15)**2)
                gather = exp(-((y-120)/6)**2) + .86*exp(-((y-104)/5)**2)
                ridges = sin(y*.98+3.1*cos(2*a)+1.2*sin(5*a))
                fold += (.014+.039*gather)*ridges + .026*sin(9*a-y*.1)
                r = 1+fold*(1-.79*front)
                p = (power(side,.85)*w*r, y+hang*.7*sin(a*3),
                     -power(cos(a),.85)*d*r-max(0,min(1,(y-125)/14))*.73)
                shadow = .99-.25*exp(-((y-111)/4.3)**2)-.17*exp(-((y-143)/5)**2)
                shadow -= .22*exp(-((abs(side)-.62)/.12)**2)*front
                light = shadow + .81*fold + .09*gather*ridges - .16*hang
                ring.append((p,light))
            rings.append(ring)
    m.loft(rings,dye,0)
    # Soft gussets, reinforced flap, rawhide edging and two bellows pockets.
    top, base, half = (131,115,12.27) if blue else (137,111,15.18)
    strap = 'b29970' if blue else '50392a'
    rings = []
    for y, w, d in ((base,.88,4.2),(base+1.6,1,5.52),(top-4,1,5.4),(top,.94,4.43)):
        ring = []
        for i in range(n):
            a = tau*i/n
            p = (half*w*power(cos(a),.32), y+.43*cos(3*a),
                 17.45+d*power(sin(a),.32)+.28*sin(8*a))
            ring.append((p,.75+.22*(y-base)/(top-base)+.067*cos(4*a)))
        rings.append(ring)
    m.loft(rings,linear('746047'),1)
    m.bar((0,top-3.1,22.58),(2*half,8.12,2.52),'8f7650',1,edge=.8)
    m.bar((0,top+.12,18.43),(2*half-1,2.3,10.6),'8f7650',1,edge=.65)
    m.bar((0,top-6.86,23.95),(2*half-.8,.57,.53),'53402b',2)
    if not blue:
        roll = []
        for x in (-17.6,-16.3,-13,-9,0,9,13,16.3,17.6):
            r = 5.61-.8*exp(-((abs(x)-9)/2)**2)
            roll.append([((x,top+5+sin(a)*r,16+cos(a)*r),.93+.09*cos(5*a))
                         for a in (i*tau/n for i in range(n))])
        m.loft(roll,dye,0)
    for s in (-1,1):
        # A pair of small webbing satchels, curved around the belt. The
        # attachment sits above the hip pivot for both kneeling and walking.
        web = '998059' if blue else '503d30'
        for i in range(2):
            x, z = (6.8,-14.1) if i==0 else (12.9,-11.2)
            turn = -(i+.55)*.49*s
            m.bar((x*s,114,z),(6.1,10.8,5.5),web,1,yaw=turn,edge=.82)
            if level:
                m.bar(((x+.32)*s,117,z-.64),(6.4,4.1,6.45),strap,1,yaw=turn,edge=.56)
                m.bar(((x-3.68*sin(turn)*s)*s,114,z-3.68*cos(turn)),
                      (1.65,5.8,.72),'675139',2,yaw=turn,edge=.16)
        if level:
            m.bar((s*(half-1.6),base+5.1,22.48),(1.24,10.2,1.3),'604932',2)
        m.bar((s*(6.46 if blue else 9.09),base+6,23.69),(2.45,14,1.04),strap,1,edge=.25)
        if level:
            m.bar((s*(half+.5),base+6,17.8),(3.86,11.5,7.88),'736146',1,edge=1.1)
            m.bar((s*(half+.94),base+10,18.05),(4.38,4,8.23),'958264',1,edge=.94)
            m.bar((s*(half+3),base+9.3,18.35),(.55,1.38,1.36),'81623e',4)
    if level==2:
        for i in range(-10,11):
            m.bar((i*1.1,top-6.2,23.94),(.69,.17,.19),'dbc399',1)
        if not blue:
            for s in (-1,1):
                for i in reversed(range(3)):
                    r = 1.15+1.65*i
                    m.bar((s*(17.84-i*.09),top+5,16),(2*r,.42,2*r),
                          ('635d49','403e32','514d3b')[i],0,roll=pi/2,roundness=16)
    m.finish()


for lod in range(3):
    for state in range(5):
        cabin(lod,state)
    sack(lod)
    for allied in (False,True):
        infantry(lod,allied)

result = bpy.ops.export_scene.gltf(
    filepath=str(OUT/"Models.glb"), export_format='GLB', export_yup=True,
    export_materials='NONE', export_vertex_color='ACTIVE',
    export_active_vertex_color_when_no_material=True, export_animations=False,
    export_cameras=False, export_lights=False)
assert 'FINISHED' in result
print("WORKSHOP",len(bpy.context.scene.objects),"meshes")
