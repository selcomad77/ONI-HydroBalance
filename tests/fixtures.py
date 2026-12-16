"""Expand anonymous numeric replay inputs and generate four scheduling controls."""
from pathlib import Path

folder = Path(__file__).resolve().parent / "replay"
for src in folder.glob("*.rle"):
    with src.with_suffix(".txt").open("w") as out:
        for line in src.read_text().splitlines():
            count, values = line.split(" ", 1)
            assert len(values.split()) == 9 and 0 < int(count) < 100000
            out.write((values + "\n") * int(count))

# Same 300 physical steps and initial state, interleaved with different zero steps.
for label,gap in [('slow',22),('medium',6),('fast',0),('switch',None)]:
    with (folder/(label+'.txt')).open('w') as f:
        for step in range(300):
            f.write('0.2 5 4.179 295 0 0.03125 310 0.03125 5\n')
            n=gap if gap is not None else (0,1,22,0,6,0,0,1)[step%8]
            for i in range(n):f.write('0 5 4.179 295 0 0 0 0 5\n')
