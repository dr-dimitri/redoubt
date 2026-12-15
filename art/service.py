# SPDX-FileCopyrightText: 2026 dr-dimitri
# SPDX-License-Identifier: MIT OR GPL-3.0-or-later

"""Blender library of original officer and medical costume pieces, in centimetres."""
from math import cos, sin, tau
from pathlib import Path
import sys
import bpy

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from workshop import Model, export, linear

CLOTH, CANVAS, LEATHER, METAL = 0, 1, 2, 4
BRASS, HIDE, LINEN = "e7c780", "603c28", "f1eada"


def strap(m, tone, level):
    m.bar((0,129,-15.7),(4.2,46,1.9),tone,LEATHER,roll=-.685,edge=.46)
    m.bar((0,129,14.4),(4.1,46,2),tone,LEATHER,roll=-.685,edge=.45)
    m.bar((14,145,0),(4.3,3.8,29),tone,LEATHER,edge=.7)
    if level:
        m.bar((5,135,-16.9),(5.5,4.2,1.1),BRASS,METAL,roll=-.685,edge=.33)
        m.bar((5,135,-17.6),(3.8,2.7,.5),tone,LEATHER,roll=-.685)


def officer(level, allied, grade):
    team = "Blue" if allied else "Gold"
    m = Model(f"Officer{team}G{grade}L{level}")
    strap(m, HIDE, level)
    # Folded map case and flap. The rank marks follow the slope of each shoulder.
    m.bar((0,108,18),(27,23,7),"795237",LEATHER,edge=2)
    m.bar((0,115,21.5),(27.5,10,2.4),"906546",LEATHER,edge=1.1)
    m.bar((0,109,23),(3,10,1.4),HIDE,LEATHER,edge=.4)
    m.bar((0,107,24),(1.6,1.5,1.2),BRASS,METAL)
    for side in (-1,1):
        m.bar((15.2*side,147.2,0),(13,1.8,6.6),"745633" if allied else "b2b5ae",
              CLOTH,roll=-.26*side,edge=.55)
        if level:
            for z in (-3,3):
                m.bar((15.2*side,148,z),(12.8,.56,.52),BRASS if allied else "4a4b49",
                      CANVAS,roll=-.26*side)
        count = grade+int(allied)
        for i in range(count):
            x = 15.2+(i-(count-1)*.5)*3.9
            y = 148.57-(x-15.2)*.266
            for angle in (0,.785):
                m.bar((x*side,y,0),(2.65,.88,2.65),BRASS if allied else "94642e",
                      METAL,yaw=angle,roll=-.26*side,edge=.18)
    m.finish()


def medic(level):
    m = Model(f"Satchel{level}")
    strap(m,"ad9162",level)
    m.bar((0,119,21),(32,30,14),"a58454",CANVAS,edge=3)
    m.bar((0,127,25),(33,16,9),"c3a773",CANVAS,edge=2)
    m.bar((0,134,21),(29,3,13),LINEN,CANVAS,edge=.8)
    for s in (-1,1):
        m.bar((s*10,120,29),(3.6,22,2),HIDE,LEATHER,edge=.52)
        if level:
            m.bar((s*10,116,30),(4.8,4,1),BRASS,METAL,edge=.3)
            m.bar((s*10,116,30.6),(3,2.4,.4),HIDE,LEATHER)
            m.bar((s*16,116,21),(4,16,10),"bda57d",CANVAS,edge=1)
    m.finish()
    # An original dark S on undyed linen. No protected emblem.
    m = Model(f"Armband{level}")
    n = (12,20,36)[level]
    rings = []
    for t in (.235,.255,.67,.69):
        x,y,z = -19.52-5.15*t,138.53-23.82*t,-.61+2.22*t
        r = 7.8-t*.8
        rings.append([((x+r*cos(a),y-1.42*cos(a)+.67*sin(a),z+(r+.55)*sin(a)),1)
                      for a in (i*tau/n for i in range(n))])
    m.loft(rings,linear(LINEN),CANVAS)
    for i in range(3):
        m.bar((-29.42-.56*i,131.9-2.85*i,.43),(.75,1,5.3),"31494c",CLOTH,roll=-.21)
    for i in range(2):
        m.bar((-29.55-.59*i,130.5-2.85*i,.43+(2.2 if i else -2.2)),(.82,3.6,1),
              "31494c",CLOTH,roll=-.21)
    m.finish()


def prop(level):
    # Small, non-functional silhouette for the shared hand pose.
    m = Model(f"Sidearm{level}")
    m.bar((16.7,89,-26),(3,11,4),"4f3a2a",LEATHER,pitch=-.23,edge=.6)
    m.bar((16.7,95,-30),(3.8,4.6,17),"434849",METAL,edge=.86)
    if level:
        m.bar((16.7,97,-30),(2.7,.8,16),"646662",METAL,edge=.29)
    m.finish()


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for lod in range(3):
        for blue in (False,True):
            for rank in range(3):
                officer(lod,blue,rank)
        medic(lod)
        prop(lod)
    export("Service.glb")
