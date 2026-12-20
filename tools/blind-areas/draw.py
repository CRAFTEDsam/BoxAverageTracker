import json, sys
import matplotlib
matplotlib.use("Agg")
import matplotlib.pyplot as plt
from matplotlib.patches import Rectangle
g = json.load(open(sys.argv[1])); C = g["cell"]
cols = ["#7BE08A","#F2A33A","#6FB7E8","#C59BFF","#F08A8A","#E8D36F","#5DCAA5","#ED93B1","#AFA9EC","#97C459","#F0997B","#85B7EB","#FAC775","#D4537E","#1D9E75"]
fig, ax = plt.subplots(figsize=(13, 13), dpi=110)
fig.patch.set_facecolor("#0B0D0E"); ax.set_facecolor("#0B0D0E")
handles = []
for i, (name, cells) in enumerate(g["areas"].items()):
    c = cols[i % len(cols)]
    for cx, cy in cells:
        ax.add_patch(Rectangle((cx*C, cy*C), C, C, facecolor=c, alpha=0.28, edgecolor="none"))
    pts = g["points"][name]
    ax.plot([p[0] for p in pts], [p[1] for p in pts], color=c, lw=0.9)
    handles.append(plt.Line2D([], [], color=c, lw=3, label=name))
for (x, y, n) in [(-70,2835,"Stam box"),(-663,800,"PHD box"),(-2050,699,"Spawn box"),(-549,-957,"Power box"),(131,1599,"Lighthouse box"),(2217,-2716,"Mule box")]:
    ax.plot(x, y, "w+", ms=10); ax.text(x+40, y+40, n, color="#C9CFCD", fontsize=9)
ax.set_aspect("equal"); ax.autoscale_view()
ax.tick_params(colors="#8A9290"); [s.set_color("#33393C") for s in ax.spines.values()]
ax.legend(handles=handles, loc="upper left", fontsize=8, facecolor="#15191B", edgecolor="#33393C", labelcolor="#C9CFCD")
ax.set_title("Call of the Dead blind areas, top-down (walked path = line, blind cells = shading incl. 64-unit buffer)", color="#E8ECEB", fontsize=11)
plt.savefig(sys.argv[2], facecolor=fig.get_facecolor(), bbox_inches="tight")
