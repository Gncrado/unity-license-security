import csv
import tempfile
import unittest
from pathlib import Path
from review_timer import measure, VARIANTS, HEADER


class TimerTests(unittest.TestCase):
    def test_protocols(self):
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            for v in VARIANTS:
                dll = root / "assemblies" / v / "Assembly-CSharp.dll"
                dll.parent.mkdir(parents=True)
                dll.touch()
            def run(mode, answers):
                measure(root, "P01", "", mode, iter(range(12)).__next__,
                        lambda _: next(answers))
            for mode, n, file in [("pair", 2, "measurements.csv"),
                                  ("six", 6, "measurements_six.csv")]:
                with self.assertRaises(StopIteration):
                    run(mode, iter(["", "", ""]))
                path = root / file
                self.assertEqual(len(path.read_text().splitlines()), 2)
                run(mode, iter([""] * ((n-1)*2+1)))
                run(mode, iter(["3", "0"] + ["2"]*(n-1)))
                run(mode, iter([]))
                with path.open() as stream:
                    header, *rows = csv.reader(stream)
                self.assertEqual(header, HEADER)
                self.assertEqual([r[3] for r in rows], VARIANTS[:n])
                self.assertEqual([r[5] for r in rows], ["0"]+["2"]*(n-1))
                self.assertTrue(all(r[6]=="1.000" for r in rows))
                with self.assertRaises(ValueError):
                    measure(root, "P01", "1234567", mode)
