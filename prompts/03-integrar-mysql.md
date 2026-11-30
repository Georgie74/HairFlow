# Prompt 03 — Integración MySQL existente
Antes de escribir código, lee AGENTS.md, SPEC.md, docs/esquema-mysql.md y la exportación SQL verificada.
Si no existe el esquema, DETENTE e indica qué información falta.
Propón modelos y mapeos EF Core usando nombres exactos de tablas/columnas, sin renombrarlos ni aplicar migraciones.
Aísla secretos de conexión fuera del repositorio. Primero entrega plan; después de aprobación implementa conexión y consultas de solo lectura verificables.
No ejecutes `database update`, `EnsureCreated`, `DropDatabase` ni cambios de estructura.
