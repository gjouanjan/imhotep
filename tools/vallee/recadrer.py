"""Recadre les captures 1600 × 900 des chambres funéraires en illustrations de 340 × 132 pixels."""
import sys
from pathlib import Path

from PIL import Image

source, sortie = Path(sys.argv[1]), Path(sys.argv[2])
sortie.mkdir(parents=True, exist_ok=True)
for f in sorted(source.glob("*.png")):
    Image.open(f).convert("RGB").crop((460, 235, 1140, 499)).resize((340, 132), Image.BOX).save(sortie / f.name)
