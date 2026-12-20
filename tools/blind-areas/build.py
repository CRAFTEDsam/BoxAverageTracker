import sys, math, json
from collections import defaultdict, deque

# Builds the Call of the Dead blind-area grid from walked recordings.
# Each cell (CELL units square) that a recording passes within BUFFER of is
# blind; cells fully enclosed by one recording's walked cells are blind too.
# Heights per cell: the floors walked there, from half a player below to 2.5
# players above, cut off at the next floor up.
CELL = 32
BUFFER = 64           # extra room around the walked path
HOLE_Z_RADIUS = 200   # an enclosed cell takes the heights walked this close
PLAYER = 72
BELOW, ABOVE = PLAYER * 0.5, PLAYER * 2.5
FLOOR_GAP = 60        # heights further apart than this are separate floors
SKIP = {"stam hut"}   # one point by mistake (re-recorded as "stam hut correct")

src, out_cs, out_json = sys.argv[1], sys.argv[2], sys.argv[3]
areas = defaultdict(list)
order = []
for line in open(src, encoding="utf-8"):
    f = line.rstrip("\n").split("\t")
    if not f or f[0].startswith("#") or len(f) < 5:
        continue
    name = f[0]
    if name in SKIP:
        continue
    if name not in areas:
        order.append(name)
    areas[name].append((float(f[2]), float(f[3]), float(f[4])))

def cell(v):
    return int(math.floor(v / CELL))

cellz = defaultdict(list)   # (cx, cy) -> heights
per_area_cells = {}
reach = int(math.ceil(BUFFER / CELL)) + 1
for name in order:
    pts = areas[name]
    marked = defaultdict(list)
    for (x, y, z) in pts:
        cx, cy = cell(x), cell(y)
        for dx in range(-reach, reach + 1):
            for dy in range(-reach, reach + 1):
                gx, gy = cx + dx, cy + dy
                # nearest point of the cell to (x, y)
                nx = min(max(x, gx * CELL), gx * CELL + CELL)
                ny = min(max(y, gy * CELL), gy * CELL + CELL)
                if (nx - x) ** 2 + (ny - y) ** 2 <= BUFFER ** 2:
                    marked[(gx, gy)].append(z)
    # enclosed cells: not reachable from outside the bounding box
    xs = [c[0] for c in marked]; ys = [c[1] for c in marked]
    x0, x1, y0, y1 = min(xs) - 1, max(xs) + 1, min(ys) - 1, max(ys) + 1
    seen = set(); q = deque([(x0, y0)]); seen.add((x0, y0))
    while q:
        cx, cy = q.popleft()
        for nx, ny in ((cx + 1, cy), (cx - 1, cy), (cx, cy + 1), (cx, cy - 1)):
            if x0 <= nx <= x1 and y0 <= ny <= y1 and (nx, ny) not in seen and (nx, ny) not in marked:
                seen.add((nx, ny)); q.append((nx, ny))
    holes = 0
    for gx in range(x0, x1 + 1):
        for gy in range(y0, y1 + 1):
            if (gx, gy) in marked or (gx, gy) in seen:
                continue
            mx, my = gx * CELL + CELL / 2, gy * CELL + CELL / 2
            zs = [z for (x, y, z) in pts if (x - mx) ** 2 + (y - my) ** 2 <= HOLE_Z_RADIUS ** 2]
            if not zs:
                best = min(pts, key=lambda p: (p[0] - mx) ** 2 + (p[1] - my) ** 2)
                zs = [best[2]]
            marked[(gx, gy)] = zs
            holes += 1
    per_area_cells[name] = set(marked)
    for c, zs in marked.items():
        cellz[c].extend(zs)
    print(f"{name}: {len(pts)} points, {len(marked)} cells ({holes} enclosed)", file=sys.stderr)

def intervals(zs):
    zs = sorted(zs)
    floors = [[zs[0], zs[0]]]
    for z in zs[1:]:
        if z - floors[-1][1] > FLOOR_GAP:
            floors.append([z, z])
        else:
            floors[-1][1] = z
    out = []
    for i, (lo, hi) in enumerate(floors):
        a, b = lo - BELOW, hi + ABOVE
        if i + 1 < len(floors):
            b = min(b, floors[i + 1][0])   # stop at the floor above
        if out and a <= out[-1][1]:
            out[-1][1] = max(out[-1][1], b)
        else:
            out.append([a, b])
    return [(int(math.floor(a)), int(math.ceil(b))) for a, b in out]

cells = {c: intervals(zs) for c, zs in cellz.items()}

# Rows: "cy:cx0-cx1=z0~z1/z0~z1" runs of equal heights along x.
rows = defaultdict(list)
for (cx, cy), iv in cells.items():
    rows[cy].append((cx, iv))
runs = []
for cy in sorted(rows):
    r = sorted(rows[cy])
    start, prev, piv = r[0][0], r[0][0], r[0][1]
    for cx, iv in r[1:] + [(None, None)]:
        if cx is not None and cx == prev + 1 and iv == piv:
            prev = cx
            continue
        runs.append(f"{cy}:{start}-{prev}=" + "/".join(f"{a}~{b}" for a, b in piv))
        if cx is not None:
            start, prev, piv = cx, cx, iv
data = ";".join(runs)
print(f"{len(cells)} cells, {len(runs)} runs, {len(data)} chars", file=sys.stderr)

lines = ["// Generated from the walked recordings (AreaRecording.txt, 2026-12-20) by",
         "// areas/build.py: cell " + str(CELL) + ", buffer " + str(BUFFER) + " around the walked path,",
         "// enclosed cells filled, heights half a player below to 2.5 above each floor,",
         "// cut off at the floor above. Rows are \"cy:cx0-cx1=z0~z1/z0~z1\".",
         "namespace BoxAverageTracker",
         "{",
         "    public static partial class CotdBlindGrid",
         "    {",
         f"        public const int Cell = {CELL};",
         "        private const string Data ="]
chunk = 110
parts = [data[i:i + chunk] for i in range(0, len(data), chunk)]
for i, p in enumerate(parts):
    lines.append("            \"" + p + "\"" + (" +" if i + 1 < len(parts) else ";"))
lines += ["    }", "}"]
open(out_cs, "w", encoding="utf-8").write("\n".join(lines) + "\n")
json.dump({"cell": CELL, "areas": {n: sorted(list(map(list, s))) for n, s in per_area_cells.items()},
           "points": {n: areas[n] for n in order},
           "cells": {f"{c[0]},{c[1]}": v for c, v in cells.items()}}, open(out_json, "w"))
