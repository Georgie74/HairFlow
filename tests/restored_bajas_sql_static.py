"""Verifica solamente las variantes nuevas; no abre conexiones."""
from pathlib import Path
import re

root = Path(__file__).resolve().parents[1] / "docs/migraciones"
target = "hairflow_restore_bddtproy_20261123_0816"
checks = 0
for old, new in (
    ("2026-11-23-bajas-propuesta.sql", "2026-11-23-bajas-copia-restaurada.sql"),
    ("2026-11-23-bajas-reversion-propuesta.sql", "2026-11-23-bajas-reversion-copia-restaurada.sql"),
):
    original = (root / old).read_text(encoding="utf-8-sig")
    variant = (root / new).read_text(encoding="utf-8-sig")
    assert re.search(r"@HairFlowDestino NOT IN \('" + target + r"'\)", variant)
    checks += 1
    def executable(text):
        return "\n".join(line for line in text.splitlines() if not line.lstrip().startswith("--"))
    expected = original.replace("@HairFlowAutorizarBajas", "@HairFlowAutorizarCopiaRestaurada").replace(
        "('bddtproy','bddtproy_test','hairflow_bajas_test_20261123','hairflow_bajas_restore_20261123')", "('" + target + "')")
    assert executable(expected) == executable(variant)
    checks += 1
    assert not re.search(r"\b(?:DELETE FROM|TRUNCATE|DROP TABLE|DROP DATABASE|USE)\b", executable(variant), re.I)
    checks += 1
    assert executable(variant).count("CREATE OR REPLACE TRIGGER") == 2
    checks += 1
print(f"Variantes copia restaurada: {checks} comprobaciones aprobadas; ningún SQL ejecutado.")
