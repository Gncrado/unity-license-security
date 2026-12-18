"""Regenerate the static comparison from the four checked-in CSV tables."""
import csv
from pathlib import Path
from html import escape

base = Path(__file__).resolve().parent
names = ["plain", "renamed", "strings-constants", "control-flow", "proxy-decoys", "full"]


def read(path):
    with (base / path).open(encoding="utf-8-sig", newline="") as source:
        rows = list(csv.DictReader(source))
    index = {row["variant"]: row for row in rows}
    if len(rows) != len(names) or set(index) != set(names):
        raise ValueError(f"Missing, duplicate or unknown variant in {path}")
    return [index[name] for name in names]


meta = read("../client/assembly_metrics.csv")
il = read("il_stats.csv")
calls = read("call_stats.csv")
strings = read("string_metrics.csv")
for a, b, c in zip(il, strings, calls):
    if a["ldstr"] != b["loads"] or sum(int(c[k]) for k in ("call", "callvirt", "calli")) != int(c["total_calls"]):
        raise ValueError("Inconsistent totals for " + a["variant"])

panels = [
    ("DLL boyutu (KiB)", meta, "bytes"),
    ("IL komutları", il, "instructions"),
    ("Metotlar", meta, "methods"),
    ("Çağrı komutları", calls, "total_calls"),
    ("switch komutları", il, "switch"),
    ("Metin yüklemeleri (ldstr)", il, "ldstr"),
]
svg = ['<svg xmlns="http://www.w3.org/2000/svg" width="1200" height="1040" viewBox="0 0 1200 1040">',
       '<title>SlappyBird sürümlerinin altı statik ölçümü</title>',
       '<rect width="1200" height="1040" fill="#edf3f7"/>',
       '<g font-family="DejaVu Sans, sans-serif" fill="#153049">']


def label(x, y, value, size=18, weight=400, anchor="start"):
    svg.append(f'<text x="{x}" y="{y}" font-size="{size}" font-weight="{weight}" text-anchor="{anchor}">{escape(value)}</text>')


label(32, 48, "SlappyBird  /  Altı sürümün karşılaştırması", 32, 700)
label(32, 83, "Her grafik sıfırdan başlar ve kendi en yüksek değerine göre ölçeklenir.", 20)
for j, (heading, data, key) in enumerate(panels):
    x, y = 28 + 580 * (j % 2), 110 + 303 * (j // 2)
    svg.append(f'<rect x="{x}" y="{y}" width="562" height="286" rx="14" fill="white"/>')
    label(x+20, y+37, heading, 22, 700)
    values = [int(row[key]) for row in data]
    for i, (name, value) in enumerate(zip(names, values)):
        top = y + 60 + i*36
        label(x+20, top+16, name, 18)
        width = 282 * value / max(1, max(values))
        color = {"plain": "#536b85", "full": "#bf4a1c"}.get(name, "#087e78")
        svg.append(f'<rect x="{x+192}" y="{top}" width="{width:.2f}" height="19" fill="{color}"/>')
        number = f"{value/1024:.1f}".replace(".", ",") if key == "bytes" else f"{value:,}".replace(",", ".")
        label(x+542, top+16, number, 18, 700, "end")

svg.append("</g></svg>")
(base / "comparison.svg").write_text("\n".join(svg)+"\n", encoding="utf-8")
