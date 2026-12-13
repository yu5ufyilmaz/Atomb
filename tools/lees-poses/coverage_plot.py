"""Lees saklanma kapsaması: Temp/lees-hiding-coverage.txt (Unity 'Kapsamayı Doğrula' menüsü) kroki üstüne çizilir.
Kırmızı nokta: o noktanın bir halini gören ama hiçbir alanın kapsamadığı yer. Çıktı: outputs/lees-poses-2026-12-13/kapsama.png
Çalıştır: python -E -X utf8 tools/lees-poses/coverage_plot.py (proje kökünden)"""
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
import matplotlib.patches as P

PLAN = "Temp/lees-library-plan.txt"  # LeesRoomPlanDump çıktısı (mobilya kutuları); yoksa mobilyasız çizilir
lines = open("Temp/lees-hiding-coverage.txt", encoding="utf-8").read().splitlines()
spots = []
for l in filter(None, lines[1:]):
    p = l.split("|")
    name = p[1] if p[0] in ("ANCHOR", "ZONE") else p[0]
    if name not in spots:
        spots.append(name)
furniture = []
try:
    for l in open(PLAN, encoding="utf-8"):
        p = l.strip().split("|")
        if p[0] == "OBJ" and p[1].startswith(("SM_BookCase", "SM_Library", "turing", "handle")):
            a, b = [float(v) for v in p[2].split(",")], [float(v) for v in p[3].split(",")]
            furniture.append((a[0], a[2], b[0] - a[0], b[2] - a[2]))
except FileNotFoundError:
    pass

fig, axes = plt.subplots(2, 3, figsize=(21, 14), dpi=80)
for ax, spot in zip(axes.flat, spots):
    for x, z, w, h in furniture:
        ax.add_patch(P.Rectangle((x, z), w, h, fc="#ddd", ec="k", lw=.8))
    for l in filter(None, lines[1:]):
        p = l.split("|")
        if p[0] == "ZONE" and p[1] == spot:
            x0, z0, x1, z1 = map(float, p[3:7])
            ax.add_patch(P.Rectangle((x0, z0), x1 - x0, z1 - z0, fc="#29a8e0", alpha=.12, ec="#29a8e0", ls="--"))
        elif p[0] == "ANCHOR" and p[1] == spot:
            ax.plot(float(p[3]), float(p[4]), "ko", ms=6)
        elif p[0] == spot:
            ax.plot(float(p[2]), float(p[3]), "s", color="#d1495b", ms=3)
    ax.set_title(spot, fontsize=12, weight="bold")
    ax.set_xlim(9.3, 23.7); ax.set_ylim(-2.5, 11.3); ax.set_aspect("equal"); ax.grid(alpha=.3)
for ax in list(axes.flat)[len(spots):]:
    ax.axis("off")
fig.suptitle(lines[0], fontsize=14)
plt.tight_layout()
plt.savefig("outputs/lees-poses-2026-12-13/kapsama.png", facecolor="white")
print("ok")
