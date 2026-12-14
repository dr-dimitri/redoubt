"""Regenerate the printable key reference from the same data as the F1 view."""
from pathlib import Path

from reportlab.lib.colors import HexColor
from reportlab.lib.pagesizes import A4
from reportlab.pdfbase.pdfmetrics import stringWidth
from reportlab.pdfgen.canvas import Canvas

root = Path(__file__).resolve().parents[1]
sections = (root / "Game/Tasten.txt").read_text(encoding="utf-8").strip().split("\n\n")
dest = root / "output/pdf/Redoubt-Tastenbelegung.pdf"
dest.parent.mkdir(parents=True, exist_ok=True)
pdf = Canvas(str(dest), pagesize=A4, invariant=True)
pdf.setTitle("Redoubt | Tastenbelegung für macOS")
pdf.setAuthor("Redoubt")
width, height = A4
ink, gold, green, grey, rule = map(HexColor, ["#19282A", "#EBBE79", "#255D58", "#485D60", "#CDD7D4"])
white = HexColor("#FFFFFF")


def label(x, top, value, size, color=ink, bold=False, limit=None):
    face = "Helvetica-Bold" if bold else "Helvetica"
    if limit:
        size = min(size, size * limit / max(1, stringWidth(value, face, size)))
    assert size > 8, value
    pdf.setFillColor(color)
    pdf.setFont(face, size)
    pdf.drawString(x, height-top, value)


def line(x1, y1, x2, y2, color, weight=0.5):
    pdf.setLineWidth(weight)
    pdf.setStrokeColor(color)
    pdf.line(x1, height-y1, x2, height-y2)


pdf.setFillColor(ink)
pdf.rect(0, height-88, width, 88, fill=1, stroke=0)
label(29, 29, "R E D O U B T     /     SOMME 1916", 10, gold, True)
label(28, 66, "Tastenbelegung", 29, white, True)
label(width-142, 35, "macOS", 12, gold, True)
label(width-142, 57, "F1 öffnet die Übersicht", 10, white)
line(0, 88, width, 88, gold, 3)
line(width/2, 110, width/2, 751, rule)
for column, groups in enumerate(((0, 1, 4), (2, 3, 5))):
    x = 28 + column*283
    y = 116
    for index in groups:
        title, *rows = sections[index].splitlines()
        label(x, y, title, 13.5, green, True)
        line(x, y+7, x+255, y+7, green, 1)
        y += 3
        for row in rows:
            key, action = row.split("|")
            y += 17.3
            w = max(24, stringWidth(key, "Helvetica-Bold", 9.2)+12)
            dx = 99 if index in (1, 3, 4) else 88
            assert w < dx-3, key
            pdf.setFillColor(HexColor("#EDF1EF"))
            pdf.roundRect(x, height-y-5, w, 16, 3, stroke=0, fill=1)
            label(x+(w-stringWidth(key, "Helvetica-Bold", 9.2))/2, y, key, 9.2, ink, True)
            label(x+dx, y, action, 9.6, ink, limit=255-dx)
        y += 35
    assert y-35 < 752

line(28, 769, width-28, 769, rule, 1)
label(28, 788, "Cmd = Befehlstaste     /     Alt = Wahltaste     /     Shift = Umschalt     /     Ctrl + Klick = Rechtsklick", 9.2, grey, True)
label(28, 810, "Unter F2 wechselt Tab zwischen Vorgabe und Auswahl. Bau und Ausbildung bleiben bei dir.", 9.3, grey)
label(width-55, 810, "1 / 1", 9, grey, True)
pdf.showPage()
pdf.save()
