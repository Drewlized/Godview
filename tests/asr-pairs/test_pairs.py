"""Run with the same pinned P0-02 scorer as compare.py."""
from contextlib import redirect_stdout
from io import StringIO
import unittest

from compare import CASES, compare


def fixture():
    rows = []
    for guarded in (False, True):
        for name in CASES:
            rows.append(f"PCM {name} sha256 {'a'*64} frames 16000")
        rows.append("Padding pre/post ms: 0 0")
        for name, ref in CASES.items():
            rows.append(f"sample={name} frames=16000 peak=0")
            if guarded and ref:
                rows.append(f"primary ms=10 transcript={ref}")
                if ref in ("mute", "unmute"):
                    rows.append(f"verification ms=5 primary={ref} secondary={ref}")
        for name, ref in CASES.items():
            rows.append(f"{name} {15 if guarded else 10} 0 {ref}")
    return "\n".join(rows)


class Comparison(unittest.TestCase):
    def run_pair(self, text):
        with redirect_stdout(StringIO()):
            compare(StringIO(text))

    def test_positive(self):
        self.run_pair(fixture())

    def test_identity(self):
        data = fixture()
        for bad in (data.replace("a"*64, "b"*64, 1),
                    data.replace("awb00.pcm", "awb01.pcm", 1),
                    data.replace("0 0\n", "0 200\n", 1),
                    data.replace("frames=16000", "frames=15999", 1),
                    data.rsplit("\n", 1)[0]):
            with self.assertRaises(ValueError):
                self.run_pair(bad)

    def test_polarity(self):
        for word in ("mute", "unmute"):
            with self.assertRaisesRegex(SystemExit, "no correct " + word):
                self.run_pair(fixture().replace("15 0 " + word + "\n", "15 1 \n"))
        with self.assertRaisesRegex(SystemExit, "wrong guarded"):
            self.run_pair(fixture().replace("15 0 unmute", "15 1 mute", 1))


if __name__ == "__main__":
    unittest.main()
