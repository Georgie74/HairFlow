"""Revisa propuestas sin abrir conexiones ni ejecutar SQL."""
import json
import re
from pathlib import Path

root = Path(__file__).resolve().parents[1]
snapshot = json.loads((root / "docs/auditoria-bajas-esquema-2026-11-23.json").read_text(encoding="utf-8-sig"))
up = (root / "docs/migraciones/2026-11-23-bajas-propuesta.sql").read_text(encoding="utf-8")
down = (root / "docs/migraciones/2026-11-23-bajas-reversion-propuesta.sql").read_text(encoding="utf-8")
assert len(re.findall(r"^ALTER TABLE .* ADD COLUMN", up, re.M)) == 8
assert len(re.findall(r"^ALTER TABLE .* DROP COLUMN", down, re.M)) == 8
assert len(re.findall(r"^CREATE OR REPLACE TRIGGER", up, re.M)) == 2
assert len(re.findall(r"^CREATE OR REPLACE TRIGGER", down, re.M)) == 2
for trigger in snapshot["Triggers"]:
    if trigger["trigger_name"] not in ("citaAntesInsertar", "citaAntesActualizar"):
        continue
    pattern = rf"CREATE OR REPLACE TRIGGER `{trigger['trigger_name']}`[^\n]+\n(.*?)\$\$"
    body = re.search(pattern, up, re.S)[1]
    original = re.search(pattern, down, re.S)[1]
    assert original == trigger["action_statement"].replace("\r\n", "\n")
    assert body.count("WHERE activo=1 AND ") == 4
    assert "AND ss.activo=1 AND s.activo=1 AND b.activo=1 AND sv.activo=1 AND e.activo=1" in body
    body = re.sub(r"    -- HF_BAJAS_ACTIVOS:.*?    -- HF_BAJAS_ACTIVOS_FIN\n", "", body, flags=re.S)
    body = body.replace(" OR\n    (OLD.estado='pendiente' AND NEW.estado='confirmada')", "")
    for old in ("turnosEspeciales", "descansosEmpleado", "ausenciasEmpleado"):
        body = body.replace(old.lower(), old)
    assert body.replace("activo=1 AND ", "") == original
assert not re.search(r"\b(?:DELETE FROM|TRUNCATE|DROP TABLE)\b", up + down, re.I)
assert len(re.findall(r"ADD CONSTRAINT `ck_bajas_", up)) == 8
assert len(re.findall(r"DROP CONSTRAINT `ck_bajas_", down)) == 8
assert "(OLD.estado='pendiente' AND NEW.estado='confirmada')" in up
print("SQL propuesto: 16 comprobaciones estaticas aprobadas; no se ejecuto SQL.")
