# Draws the fonts that come with the menu (Settings > Menu > Font):  python make-fonts.py ../Menu/fonts
# Every letter is drawn here. ART is made of squares: 7 high, with 2 more below the line. LINES is made of pen strokes on
# the same grid, so one set of letters gives several fonts, each with its own pen.
import math
import os
import sys

import numpy as np
from contourpy import contour_generator
from fontTools.fontBuilder import FontBuilder
from fontTools.pens.ttGlyphPen import TTGlyphPen

ART = r"""
A .XXX./X...X/X...X/XXXXX/X...X/X...X/X...X
B XXXX./X...X/X...X/XXXX./X...X/X...X/XXXX.
C .XXX./X...X/X..../X..../X..../X...X/.XXX.
D XXXX./X...X/X...X/X...X/X...X/X...X/XXXX.
E XXXXX/X..../X..../XXXX./X..../X..../XXXXX
F XXXXX/X..../X..../XXXX./X..../X..../X....
G .XXX./X...X/X..../X.XXX/X...X/X...X/.XXX.
H X...X/X...X/X...X/XXXXX/X...X/X...X/X...X
I XXX/.X./.X./.X./.X./.X./XXX
J ....X/....X/....X/....X/....X/X...X/.XXX.
K X...X/X..X./X.X../XX.../X.X../X..X./X...X
L X..../X..../X..../X..../X..../X..../XXXXX
M X...X/XX.XX/X.X.X/X.X.X/X...X/X...X/X...X
N X...X/XX..X/X.X.X/X.X.X/X..XX/X...X/X...X
O .XXX./X...X/X...X/X...X/X...X/X...X/.XXX.
P XXXX./X...X/X...X/XXXX./X..../X..../X....
Q .XXX./X...X/X...X/X...X/X.X.X/X..X./.XX.X
R XXXX./X...X/X...X/XXXX./X.X../X..X./X...X
S .XXXX/X..../X..../.XXX./....X/....X/XXXX.
T XXXXX/..X../..X../..X../..X../..X../..X..
U X...X/X...X/X...X/X...X/X...X/X...X/.XXX.
V X...X/X...X/X...X/X...X/X...X/.X.X./..X..
W X...X/X...X/X...X/X.X.X/X.X.X/XX.XX/X...X
X X...X/X...X/.X.X./..X../.X.X./X...X/X...X
Y X...X/X...X/.X.X./..X../..X../..X../..X..
Z XXXXX/....X/...X./..X../.X.../X..../XXXXX
a ...../...../.XXX./....X/.XXXX/X...X/.XXXX
b X..../X..../X.XX./XX..X/X...X/X...X/XXXX.
c ...../...../.XXX./X...X/X..../X...X/.XXX.
d ....X/....X/.XX.X/X..XX/X...X/X...X/.XXXX
e ...../...../.XXX./X...X/XXXXX/X..../.XXX.
f ..XX/.X../XXXX/.X../.X../.X../.X..
g ...../...../.XXXX/X...X/X...X/X...X/.XXXX/....X/.XXX.
h X..../X..../X.XX./XX..X/X...X/X...X/X...X
i X/./X/X/X/X/X
j ...X/..../...X/...X/...X/...X/...X/X..X/.XX.
k X.../X.../X..X/X.X./XX../X.X./X..X
l X./X./X./X./X./X./.X
m ...../...../XX.X./X.X.X/X.X.X/X.X.X/X...X
n ...../...../XXXX./X...X/X...X/X...X/X...X
o ...../...../.XXX./X...X/X...X/X...X/.XXX.
p ...../...../XXXX./X...X/X...X/X...X/XXXX./X..../X....
q ...../...../.XXXX/X...X/X...X/X...X/.XXXX/....X/....X
r ..../..../X.XX/XX../X.../X.../X...
s ...../...../.XXXX/X..../.XXX./....X/XXXX.
t .X../.X../XXXX/.X../.X../.X../..XX
u ...../...../X...X/X...X/X...X/X...X/.XXXX
v ...../...../X...X/X...X/X...X/.X.X./..X..
w ...../...../X...X/X...X/X.X.X/X.X.X/.X.X.
x ...../...../X...X/.X.X./..X../.X.X./X...X
y ...../...../X...X/X...X/X...X/X...X/.XXXX/....X/.XXX.
z ...../...../XXXXX/...X./..X../.X.../XXXXX
0 .XXX./X...X/X..XX/X.X.X/XX..X/X...X/.XXX.
1 ..X../.XX../..X../..X../..X../..X../XXXXX
2 .XXX./X...X/....X/...X./..X../.X.../XXXXX
3 .XXX./X...X/....X/..XX./....X/X...X/.XXX.
4 ...X./..XX./.X.X./X..X./XXXXX/...X./...X.
5 XXXXX/X..../XXXX./....X/....X/X...X/.XXX.
6 ..XX./.X.../X..../XXXX./X...X/X...X/.XXX.
7 XXXXX/....X/...X./..X../.X.../.X.../.X...
8 .XXX./X...X/X...X/.XXX./X...X/X...X/.XXX.
9 .XXX./X...X/X...X/.XXXX/....X/...X./.XX..
! X/X/X/X/X/./X
" X.X/X.X/.../.../.../.../...
# .X.X./.X.X./XXXXX/.X.X./XXXXX/.X.X./.X.X.
$ ..X../.XXXX/X..../.XXX./....X/XXXX./..X..
% X...X/X..X./...X./..X../.X.../.X..X/X...X
& .XX../X..X./.XX../.XX.X/X..X./X..X./.XX.X
' X/X/././././.
( ..X/.X./X../X../X../.X./..X
) X../.X./..X/..X/..X/.X./X..
* .../X.X/.X./X.X/.../.../...
+ ...../..X../..X../XXXXX/..X../..X../.....
, ../../../../../.X/.X/X.
- ..../..../..../XXXX/..../..../....
. ./././././X/X
/ ....X/...X./...X./..X../.X.../.X.../X....
: ./X/X/././X/X
; ../.X/.X/../../.X/.X/X.
< ...X/..X./.X../X.../.X../..X./...X
= ..../..../XXXX/..../XXXX/..../....
> X.../.X../..X./...X/..X./.X../X...
? .XXX./X...X/....X/...X./..X../...../..X..
@ .XXX./X...X/X.XXX/X.X.X/X.XXX/X..../.XXXX
[ XXX/X../X../X../X../X../XXX
\ X..../.X.../.X.../..X../...X./...X./....X
] XXX/..X/..X/..X/..X/..X/XXX
^ ..X../.X.X./X...X/...../...../...../.....
_ ...../...../...../...../...../...../...../XXXXX
` X./.X/../../../../..
{ ..XX/.X../.X../X.../.X../.X../..XX
| X/X/X/X/X/X/X
} XX../..X./..X./...X/..X./..X./XX..
~ ...../...../.X..X/X.XX./...../...../.....
"""

# "x,y x,y ..." is one stroke. Its corners are rounded, except after a !. z closes it, and one point alone is a dot.
BOWL = "0,0 0,5 3.6,5 3.6,0 z"
LINES = {
    "A": "0,0 2.1,7! 4.2,0 | 0.8,2.3 3.4,2.3", "B": "0,3.7! 0,7! 3.7,7 3.7,3.7 z | 0,0! 0,3.7! 4,3.7 4,0 z", "C": "4,5.5 4,7 0,7 0,0 4,0 4,1.5",
    "D": "0,0! 0,7! 4,7 4,0 z", "E": "3.7,7 0,7! 0,0! 3.7,0 | 0,3.6 3.1,3.6", "F": "3.7,7 0,7! 0,0 | 0,3.5 3.1,3.5",
    "G": "4,5.5 4,7 0,7 0,0 4,0 4,3.3! 2.3,3.3", "H": "0,0 0,7 | 4,0 4,7 | 0,3.6 4,3.6", "I": "0,0 2.2,0 | 0,7 2.2,7 | 1.1,0 1.1,7",
    "J": "3.4,7 3.4,0 0,0 0,1.8", "K": "0,0 0,7 | 3.9,7 0,2.7 | 1.5,4.3 4,0", "L": "0,7 0,0! 3.6,0", "M": "0,0 0,7! 2.5,2.6! 5,7! 5,0",
    "N": "0,0 0,7! 4,0! 4,7", "O": "0,0 0,7 4.2,7 4.2,0 z", "P": "0,0 0,7! 4,7 4,3.1 0,3.1", "Q": "0,0 0,7 4.2,7 4.2,0 z | 2.7,1.6 4.6,-0.7",
    "R": "0,0 0,7! 4,7 4,3.2 0,3.2 | 2,3.2 4.1,0", "S": "3.9,5.8 3.9,7 0,7 0,3.6 4,3.6 4,0 0,0 0,1.2", "T": "0,7 4.4,7 | 2.2,7 2.2,0",
    "U": "0,7 0,0 4,0 4,7", "V": "0,7 2.1,0! 4.2,7", "W": "0,7 1.5,0! 3,5! 4.5,0! 6,7", "X": "0,0 4,7 | 0,7 4,0", "Y": "0,7 2.1,3.3! 4.2,7 | 2.1,3.3 2.1,0",
    "Z": "0,7 4,7! 0,0! 4,0",
    "a": BOWL + " | 3.6,5 3.6,0", "b": BOWL + " | 0,7 0,0", "c": "3.4,3.9 3.4,5 0,5 0,0 3.4,0 3.4,1.1", "d": BOWL + " | 3.6,7 3.6,0",
    "e": "0.1,2.6 3.6,2.6! 3.6,5 0,5 0,0 3.4,0 3.4,0.9", "f": "2.9,7 1,7 1,0 | 0,4.7 2.6,4.7", "g": BOWL + " | 3.6,5 3.6,-2 0.2,-2",
    "h": "0,7 0,0 | 0,2.6 0,5 3.6,5 3.6,0", "i": "0,0 0,5 | 0,7", "j": "1.5,5 1.5,-2 0,-2 | 1.5,7", "k": "0,0 0,7 | 3.2,5 0,1.8 | 1.2,3 3.4,0",
    "l": "0,7 0,0 1.1,0", "m": "0,0 0,5 | 0,2.6 0,5 2.9,5 2.9,0 | 2.9,2.6 2.9,5 5.8,5 5.8,0", "n": "0,0 0,5 | 0,2.6 0,5 3.6,5 3.6,0", "o": BOWL,
    "p": BOWL + " | 0,5 0,-2", "q": BOWL + " | 3.6,5 3.6,-2", "r": "0,0 0,5 | 0,2.2 0,5 2.5,5", "s": "3.2,4.2 3.2,5 0,5 0,2.6 3.3,2.6 3.3,0 0,0 0,0.8",
    "t": "1,6.7 1,0 2.8,0 | 0,4.8 2.6,4.8", "u": "0,5 0,0 3.6,0 3.6,2.4 | 3.6,5 3.6,0", "v": "0,5 1.8,0! 3.6,5", "w": "0,5 1.25,0! 2.55,3.7! 3.85,0! 5.1,5",
    "x": "0,0 3.4,5 | 0,5 3.4,0", "y": "0,5 0,0 3.6,0 3.6,2.4 | 3.6,5 3.6,-2 0.2,-2", "z": "0,5 3.4,5! 0,0! 3.4,0",
    "0": "0,0 0,7 3.8,7 3.8,0 z", "1": "0.2,5.4 1.9,7! 1.9,0 | 0.2,0 3.6,0", "2": "0,5.6 0,7 3.9,7 3.9,3.8 0,0! 3.9,0",
    "3": "0,5.9 0,7 3.7,7 3.7,3.7 1.3,3.7 | 1.3,3.7 3.9,3.7 3.9,0 0,0 0,1.1", "4": "3,0 3,7! 0,2! 4.2,2", "5": "3.6,7 0.2,7! 0.2,4.1! 3.9,4.1 3.9,0 0,0 0,1.1",
    "6": "3.6,6 3.6,7 0,7 0,0 3.9,0 3.9,4 0,4", "7": "0,7 3.9,7! 1.3,0", "8": "0.2,3.7 0.2,7 3.7,7 3.7,3.7 z | 0,0 0,3.7 3.9,3.7 3.9,0 z",
    "9": "0.3,1 0.3,0 3.9,0 3.9,7 0,7 0,3 3.9,3",
    "!": "0,7 0,2.4 | 0,0", '"': "0,7 0,5.3 | 1.7,7 1.7,5.3", "#": "1.1,0.6 1.8,6.4 | 3.1,0.6 3.8,6.4 | 0.1,2.3 4.5,2.3 | 0.4,4.7 4.8,4.7",
    "$": "3.9,5.4 3.9,6.4 0,6.4 0,3.5 4,3.5 4,0.6 0,0.6 0,1.6 | 2,7.7 2,-0.7", "%": "0.7,0 4.7,7 | 0,5.1 0,7 1.7,7 1.7,5.1 z | 3.7,0 3.7,1.9 5.4,1.9 5.4,0 z",
    "&": "4.4,0 0.5,5 0.5,7 3.1,7 3.1,4.9 0,2.8 0,0 3.4,0 4.3,2.7", "'": "0,7 0,5.3", "(": "1.4,8 0,6 0,1 1.4,-1", ")": "0,8 1.4,6 1.4,1 0,-1",
    "*": "1.6,7.2 1.6,3.8 | 0.1,6.35 3.1,4.65 | 0.1,4.65 3.1,6.35", "+": "2,1.1 2,5.3 | 0,3.2 4,3.2", ",": "0.6,0.3 0,-1.5", "-": "0,3 2.6,3", ".": "0,0",
    "/": "0,-0.5 3,7.5", ":": "0,0.3 | 0,4.5", ";": "0.6,4.5 | 0.6,0.3 0,-1.5", "<": "3.2,6 0,3.2! 3.2,0.4", "=": "0,2.1 3.6,2.1 | 0,4.5 3.6,4.5",
    ">": "0,6 3.2,3.2! 0,0.4", "?": "0,5.7 0,7 3.6,7 3.6,4.2 1.8,3.6 1.8,2.4 | 1.8,0", "@": "4.1,1.8 4.1,4.9 1.8,4.9 1.8,1.8 6,1.8 6,7 0,7 0,-0.7 5.2,-0.7",
    "[": "1.4,8 0,8! 0,-1! 1.4,-1", "\\": "0,7.5 3,-0.5", "]": "0,8 1.4,8! 1.4,-1! 0,-1", "^": "0,4.8 1.6,7! 3.2,4.8", "_": "0,-1.2 4,-1.2", "`": "0,7.4 1.1,6",
    "{": "2,8 1,8 1,3.5 0,3.5 | 0,3.5 1,3.5 1,-1 2,-1", "|": "0,8 0,-1", "}": "0,8 1,8 1,3.5 2,3.5 | 2,3.5 1,3.5 1,-1 0,-1", "~": "0,2.6 0,4 2.1,4 2.1,2.6 4.2,2.6 4.2,4",
}

UNIT, TOP = 128, 7          # font units in one square; squares above the line


def outlines(squares):
    """The outer edges of the drawing, so squares next to each other become one shape."""
    edges = {}
    for x, y in squares:
        for (dx, dy), a, b in (((0, 1), (x, y + 1), (x + 1, y + 1)), ((1, 0), (x + 1, y + 1), (x + 1, y)),
                               ((0, -1), (x + 1, y), (x, y)), ((-1, 0), (x, y), (x, y + 1))):
            if (x + dx, y + dy) not in squares:
                edges.setdefault(a, []).append(b)
    while edges:
        start = at = next(iter(edges))
        points, way = [], None
        while True:
            choices = edges[at]
            # Where two squares only touch at a corner, turn right: that keeps them two shapes
            if way and len(choices) > 1:
                right = (at[0] + way[1], at[1] - way[0])
                to = right if right in choices else choices[0]
            else:
                to = choices[0]
            choices.remove(to)
            if not choices:
                del edges[at]
            step = (to[0] - at[0], to[1] - at[1])
            if step != way:
                points.append(at)
            way, at = step, to
            if at == start:
                break
        yield points


def squares_of(art):
    return {(x, TOP - 1 - y) for y, row in enumerate(art) for x, c in enumerate(row) if c == "X"}


def pixels():
    drawn = {}
    for line in ART.strip().split("\n"):
        letter, art = line[0], line[2:].split("/")
        assert len({len(r) for r in art}) == 1 and len(art) <= 9, line
        drawn[letter] = art
    return drawn


def polygon(pen, points):
    pen.moveTo(points[0])
    for p in points[1:]:
        pen.lineTo(p)
    pen.closePath()


def plain(art):
    pen = TTGlyphPen(None)
    for points in outlines(squares_of(art)):
        polygon(pen, [(x * UNIT, y * UNIT) for x, y in points])
    return pen.glyph(), (len(art[0]) + 1) * UNIT


def path(stroke, radius, cut):
    """The points of a stroke, with its corners rounded (or cut off straight)."""
    closed = stroke.endswith("z")
    points = [(tuple(float(v) for v in p.rstrip("!").split(",")), p.endswith("!")) for p in stroke.replace("z", "").split()]
    if len(points) == 1:
        return [points[0][0]]
    out, n = [], len(points)
    for i, (p, sharp) in enumerate(points):
        if sharp or (not closed and i in (0, n - 1)):
            out.append(p)
            continue
        ends = []
        for j in (i - 1, i + 1):
            (qx, qy), far = points[j % n][0], math.dist(p, points[j % n][0])
            whole = points[j % n][1] or (not closed and j in (0, n - 1))      # nothing else is rounded on that side
            d = min(radius, far * (0.92 if whole else 0.5))
            ends.append((p[0] + (qx - p[0]) * d / far, p[1] + (qy - p[1]) * d / far))
        (ax, ay), (bx, by) = ends
        for t in ((0, 1) if cut else np.linspace(0, 1, 9)):
            # a cubic that is a quarter circle on a square corner
            c, k = 1 - t, 0.5523
            q1, q2 = (ax + (p[0] - ax) * k, ay + (p[1] - ay) * k), (bx + (p[0] - bx) * k, by + (p[1] - by) * k)
            out.append(tuple(c ** 3 * a + 3 * c * c * t * m + 3 * c * t * t * l + t ** 3 * b for a, m, l, b in ((ax, q1[0], q2[0], bx), (ay, q1[1], q2[1], by))))
    return out + out[:1] if closed else out


def thinned(points, close=0.012):
    """Fewer points for the same shape."""
    if len(points) < 3:
        return points
    a, b = points[0], points[-1]
    length = math.dist(a, b)
    off = [abs((b[0] - a[0]) * (a[1] - p[1]) - (a[0] - p[0]) * (b[1] - a[1])) / length if length > 1e-9 else math.dist(a, p) for p in points]
    far = max(range(len(points)), key=lambda i: off[i])
    if off[far] < close:
        return [a, b]
    return thinned(points[:far + 1], close)[:-1] + thinned(points[far:], close)


def pen_font(half, radius, wide=1.0, slant=0.0, cut=False, square=False, dot=1.2, gap=1.1, shaky=0.0):
    def draw(letter):
        strokes = [path(s.strip(), radius, cut) for s in LINES[letter].split("|")]
        if shaky:
            seed = ord(letter)
            turn = 0.05 * math.sin(seed * 2.4)
            strokes = [[(x + shaky * math.sin(y * 1.3 + seed) - turn * y, y + shaky * math.sin(x * 1.7 + seed * 1.9) + turn * x) for x, y in dense(s)] for s in strokes]
        strokes = [[(x * wide + y * slant, y) for x, y in s] for s in strokes]
        xs, ys = [x for s in strokes for x, _ in s], [y for s in strokes for _, y in s]
        edge, step = half * dot + 0.3, 0.04
        gx, gy = np.arange(min(xs) - edge, max(xs) + edge, step), np.arange(min(ys) - edge, max(ys) + edge, step)
        X, Y = np.meshgrid(gx, gy)
        field = np.full(X.shape, 99.0)
        for s in strokes:
            if len(s) == 1:
                dx, dy = X - s[0][0], Y - s[0][1]
                field = np.minimum(field, (np.maximum(abs(dx), abs(dy)) if square else np.hypot(dx, dy)) - half * dot)
            ways = [math.atan2(b[1] - a[1], b[0] - a[0]) for a, b in zip(s, s[1:])]
            for i, ((ax, ay), (bx, by)) in enumerate(zip(s, s[1:])):
                length = math.dist((ax, ay), (bx, by))
                if length < 1e-6:
                    continue
                ux, uy = (bx - ax) / length, (by - ay) / length
                along, side = (X - ax) * ux + (Y - ay) * uy, abs((Y - ay) * ux - (X - ax) * uy)
                over = np.maximum(np.maximum(-along, along - length), 0)
                shape = np.hypot(over, side)
                if square:      # straight ends and right angles; the cut corners in between stay smooth
                    for end, beyond in ((i, along < 0), (i + 1, along > length)):
                        whole = s[0] == s[-1] and end in (0, len(s) - 1)
                        turn = abs(math.sin(ways[0 if whole else end] - ways[end - 1])) if whole or 0 < end < len(s) - 1 else 1
                        if turn > 0.99:
                            shape = np.where(beyond, np.maximum(over, side), shape)
                field = np.minimum(field, shape - half)
        left = min(x for s in strokes for x, y in s if len(strokes) > 0) - half * (dot if letter in ".:!i" else 1)
        move = gap / 2 - left if not slant else gap / 2 + half - min(0, min(x - y * slant for s in strokes for x, y in s))
        pen = TTGlyphPen(None)
        for line in contour_generator(X, Y, -field).lines(0):
            shape = thinned([tuple(p) for p in line[:len(line) // 2 + 1]])[:-1] + thinned([tuple(p) for p in line[len(line) // 2:]])[:-1]
            points = [(round((x + move) * UNIT), round(y * UNIT)) for x, y in shape]
            if len(points) > 2:
                polygon(pen, points[::-1])
        right = max(x - y * slant for s in strokes for x, y in s) + half + move + gap / 2
        return pen.glyph(), round(right * UNIT)
    return draw


def dense(points):
    out = points[:1]
    for a, b in zip(points, points[1:]):
        n = max(1, int(math.dist(a, b) / 0.4))
        out += [(a[0] + (b[0] - a[0]) * i / n, a[1] + (b[1] - a[1]) * i / n) for i in range(1, n + 1)]
    return out


def save(folder, name, letters):
    empty = TTGlyphPen(None).glyph()
    glyphs, widths, names = {".notdef": empty, "space": empty}, {".notdef": (4 * UNIT, 0), "space": (4 * UNIT, 0)}, {32: "space", 160: "space"}
    assert set(letters) == {chr(c) for c in range(33, 127)}
    for letter, (glyph, width) in letters.items():
        key = f"uni{ord(letter):04X}"
        glyph.recalcBounds(None)
        glyphs[key], names[ord(letter)], widths[key] = glyph, key, (width, glyph.xMin)
    font = FontBuilder(8 * UNIT, isTTF=True)
    font.setupGlyphOrder(list(glyphs))
    font.setupCharacterMap(names)
    font.setupGlyf(glyphs)
    font.setupHorizontalMetrics(widths)
    font.setupHorizontalHeader(ascent=8 * UNIT, descent=-2 * UNIT)
    font.setupNameTable({"familyName": "Hydralum " + name, "styleName": "Regular"})
    font.setupOS2(sTypoAscender=8 * UNIT, sTypoDescender=-2 * UNIT, usWinAscent=8 * UNIT, usWinDescent=2 * UNIT, sCapHeight=7 * UNIT, sxHeight=5 * UNIT)
    font.setupPost()
    font.font["head"].created = font.font["head"].modified = 0      # the same file every time
    font.font.recalcTimestamp = False
    font.save(os.path.join(folder, name + ".ttf"))


def main(folder):
    save(folder, "Minecraft", {letter: plain(art) for letter, art in pixels().items()})
    for name, draw in (("Rounded", pen_font(0.42, 2.0)), ("Bubble", pen_font(0.82, 2.2, wide=1.18, dot=1.15, gap=0.75)),
                       ("Sci-Fi", pen_font(0.4, 1.1, wide=1.22, cut=True, square=True, dot=1.15)), ("Doodle", pen_font(0.36, 1.9, shaky=0.13, dot=1.35, slant=0.06, gap=1.0))):
        save(folder, name, {letter: draw(letter) for letter in LINES})


main(sys.argv[1])
