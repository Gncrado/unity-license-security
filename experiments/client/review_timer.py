"""Offline review timer. Run from the repository with Python 3.9+."""
import argparse
import csv
import os
import re
import tempfile
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parent
VARIANTS = "plain renamed strings-constants control-flow proxy-decoys full".split()
HEADER = "participant_id,source_commit,unity_editor_version,build_variant,review_order,correct_conditions,elapsed_seconds".split(",")


def save(path, rows):
    with tempfile.NamedTemporaryFile("w", dir=path.parent, encoding="utf-8",
                                     newline="", delete=False) as tmp:
        writer = csv.writer(tmp, lineterminator="\n")
        writer.writerow(HEADER)
        writer.writerows(rows)
    try:
        os.replace(tmp.name, path)
    finally:
        Path(tmp.name).unlink(missing_ok=True)


TOOL_VARIANTS = {
    "custom": "plain renamed strings-constants control-flow proxy-decoys full".split(),
    "obfuscar": "plain renamed reuse-names strings unicode-names full".split(),
    "confuserex": "plain renamed constants control-flow constants-control-flow full".split(),
}


def measure(root, participant, commit, mode, clock=time.perf_counter, ask=input, tool="custom"):
    tool_variants = TOOL_VARIANTS[tool]
    variants = tool_variants if mode == "six" else tool_variants[:2]
    suffix = "" if tool == "custom" else f"_{tool}"
    path = root / (f"measurements_six{suffix}.csv" if mode == "six" else f"measurements{suffix}.csv")
    rows = []
    if path.exists():
        with path.open(encoding="utf-8-sig", newline="") as src:
            reader = csv.reader(src)
            if next(reader, None) != HEADER:
                raise ValueError("CSV başlığı beklenenden farklı.")
            rows = list(reader)
    if any(len(row) != len(HEADER) for row in rows):
        raise ValueError("Eksik sütun içeren kayıt var.")
    past = [row for row in rows if row[0] == participant]
    if len(past) > len(variants) or any(
        row[1:5] != [commit, "6000.3.11f1", variants[i], str(i+1)]
        for i, row in enumerate(past)
    ):
        raise ValueError("Katılımcının önceki kaynak veya sıra bilgisi farklı.")
    for index in range(len(past), len(variants)):
        variant = variants[index]
        dll = root / "assemblies" / tool / variant / "Assembly-CSharp.dll"
        if not dll.is_file():
            dll = root / "assemblies" / variant / "Assembly-CSharp.dll"
        if not dll.is_file():
            raise FileNotFoundError(dll)
        print(f"\n{index+1}/{len(variants)}  {dll}")
        print("Dosyayı seçin. Enter ile süreyi başlatıp hemen dosyayı açın.")
        print("Yanıtınızı ayrı bir yere yazın. Kesinleştiğinde tekrar Enter'a basın.")
        ask("Başlat > ")
        start = clock()
        ask("Durdur > ")
        duration = clock() - start
        if duration < 0.001:
            raise ValueError("Ölçüm geçersiz.")
        rows.append([participant, commit, "6000.3.11f1", variant, str(index+1),
                     "", f"{duration:.3f}"])
        save(path, rows)
        print(f"{duration:.3f} sn kaydedildi.")
    print("Süreler tamamlandı. Değerlendirici puanları girebilir.")
    for row in rows:
        if row[0] != participant or row[5]:
            continue
        score = ask(f"{row[3]} puanı (0/1/2, ertelemek için Enter): ").strip()
        while score not in ("", "0", "1", "2"):
            score = ask("0, 1, 2 veya Enter: ").strip()
        if not score:
            break
        row[5] = score
        save(path, rows)
    print(path)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("participant", help="Anonim kod, ör. P01")
    parser.add_argument("--mode", choices=["six", "pair"], default="six")
    parser.add_argument("--tool", choices=["custom", "obfuscar", "confuserex"], default="custom")
    parser.add_argument("--source", default="", help="Doğrulanmış Unity kaynak commit'i")
    args = parser.parse_args()
    if not re.fullmatch(r"[A-Za-z][A-Za-z0-9_-]{0,23}", args.participant):
        parser.error("Geçerli bir anonim kod girin.")
    if args.source and not re.fullmatch(r"[0-9a-fA-F]{7,40}", args.source):
        parser.error("Kaynak commit biçimi geçersiz.")
    try:
        measure(ROOT, args.participant, args.source, args.mode, tool=args.tool)
    except (KeyboardInterrupt, EOFError):
        print("\nÖnceki kayıtlar korundu. Yarım kalan süre kaydedilmedi.")
    except (ValueError, OSError, csv.Error) as error:
        parser.exit(1, str(error) + "\n")
