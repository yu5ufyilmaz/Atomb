import sys, os; sys.path.insert(0, os.path.dirname(__file__))
from common import *
arm, book = load_book()
m = book.data
def bounds(idx, cond=lambda v: True):
    vs = {i for p in m.polygons if p.material_index == idx for i in p.vertices}
    co = [m.vertices[i].co for i in vs if cond(m.vertices[i].co)]
    if not co: return None
    return [tuple(round(min(c[k] for c in co), 3) for k in range(3)), tuple(round(max(c[k] for c in co), 3) for k in range(3)), len(co)]
for idx, name in enumerate(["cover", "pageEffect", "page"]):
    print("B", name, "all", bounds(idx), "L", bounds(idx, lambda v: v.x < -2), "R", bounds(idx, lambda v: v.x > 2), "mid", bounds(idx, lambda v: abs(v.x) <= 2))
# weights summary for cover verts by x
g = {vg.index: vg.name for vg in book.vertex_groups}
import collections
cnt = collections.Counter()
for p in m.polygons:
    if p.material_index != 0: continue
    for i in p.vertices:
        v = m.vertices[i]
        w = sorted(((g[e.group], round(e.weight, 2)) for e in v.groups), key=lambda t: -t[1])
        cnt[(round(v.co.x / 10) * 10, tuple(w[:2]))] += 1
for k, c in sorted(cnt.items())[:40]: print("W", k, c)
print("UVB", [tuple(round(x,3) for x in l.uv) for l in list(m.uv_layers[0].data)[:0]])
