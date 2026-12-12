# -*- coding: utf-8 -*-
"""Export EN keys from gen_loc.py into packages/i18n/en.json for mobile/desktop bridges."""
from __future__ import annotations

import json
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(Path(__file__).resolve().parent))

from gen_loc import EN  # type: ignore

out = ROOT / "packages" / "i18n" / "en.json"
out.parent.mkdir(parents=True, exist_ok=True)
out.write_text(json.dumps(EN, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
print(f"wrote {out} ({len(EN)} keys)")
