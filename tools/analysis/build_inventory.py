"""Read-only inventory of SlappyBird builds. Run with Python 3.9+."""
import csv
import hashlib
from pathlib import Path

VARIANTS = "plain renamed strings-constants control-flow proxy-decoys full".split()
DLL = Path("SlappyBird_Data/Managed/Assembly-CSharp.dll")


def inventory(root):
    for variant in VARIANTS:
        path = root / "builds" / variant / DLL
        try:
            data = path.read_bytes()
        except FileNotFoundError:
            yield variant, "missing", "", ""
            continue
        status = "present" if data.startswith(b"MZ") else "unexpected_header"
        yield variant, status, len(data), hashlib.sha256(data).hexdigest()


def main():
    root = Path(__file__).resolve().parents[2]
    rows = list(inventory(root))
    output = root / "experiments/attack/build_inventory.csv"
    output.parent.mkdir(parents=True, exist_ok=True)
    with output.open("w", encoding="utf-8", newline="") as stream:
        writer = csv.writer(stream)
        writer.writerow(["variant", "status", "bytes", "sha256"])
        writer.writerows(rows)
    for variant, status, size, _ in rows:
        print(variant, status, size)
    print(output)
    return int(any(row[1] != "present" for row in rows))


if __name__ == "__main__":
    raise SystemExit(main())
