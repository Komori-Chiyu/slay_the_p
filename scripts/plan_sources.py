"""Compile the seven TeaParty move lists against the probe's private forecast model.
No base game source or art is used in this step. Only tests/Engine calls this script.
"""
from pathlib import Path
import sys
root = Path(__file__).resolve().parents[1]
generated = Path(sys.argv[1])
generated.mkdir(exist_ok=True,parents=True)
for name in "Nano Komori Rin Aine Oto Uru Shiori".split():
    live=(root/"src"/f"{name}.cs").read_text(encoding="utf-8")
    assert live.count("namespace Tea;")==1
    # Each independent search branch needs a fresh list for mutable effects.
    pure=live.replace("namespace Tea;", "namespace TeaForecast;").replace("readonly List<","List<")
    (generated/f"{name}.g.cs").write_text("#nullable enable\n"+pure,encoding="utf-8")
