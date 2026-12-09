# Orijinal kitabın sayfa yüzü (M_Page) ve sayfa kenarı UV yönünü ölçer.
import sys, os; sys.path.insert(0, os.path.join(os.path.dirname(__file__), "..", "book-covers"))
from common import load_book
arm, book = load_book()
m = book.data; uv = m.uv_layers[0].data
for idx, name in ((2, "page"), (1, "edge")):
    pts = []
    for p in m.polygons:
        if p.material_index != idx: continue
        for li in p.loop_indices:
            co = m.vertices[m.loops[li].vertex_index].co
            pts.append((round(co.x, 1), round(co.y, 1), round(co.z, 1), round(uv[li].uv.x, 3), round(uv[li].uv.y, 3)))
    pts = sorted(set(pts))
    print("UV", name, len(pts))
    for q in pts[:: max(1, len(pts) // 14)]: print("  ", q)
