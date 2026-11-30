# Aplicación autorizada: detenida antes del primer cambio

Destino exclusivo: `hairflow_restore_bddtproy_20261123_0816`. Se ejecutó una sola vez `--apply-authorized-restored-bajas` tras autorización expresa.

Preflight renovado: **85 comprobaciones aprobadas**, respaldo íntegro, todas las filas idénticas, 32 tablas, 43 relaciones, 10 triggers, 14 usuarios y cuatro demos conservados. SHA del SQL autorizado coincidente.

**Detenida en Preflight; cero pasos SQL de migración completados.** information_schema.PROCESSLIST detectó al menos una conexión adicional en la copia. No se registraron identidad ni cantidad exacta, solo que el conteo no era cero. No se ejecutaron configuración de sesión de migración, guard SQL, ALTER ni reemplazos de triggers. Sin reintentos, reversión, DELETE o DML.

El preflight utiliza pooling: Dispose puede conservar su sesión física y el control posterior interpretarla como otra conexión. Es una posible causa deducida del código, **no una identificación comprobada**. También podría existir un cliente externo. Se detuvo sin más consultas a MariaDB ni cierre de sesiones ajenas. Pendiente identificar sesiones mediante lectura y corregir pooling si corresponde, manteniendo el control de escritores externos. Esperar continuación expresa para reintentar y conservar esta evidencia.

Archivos: RestoredCopyApply.cs (ejecutor fijo, SHA, registro por paso, sin reintentos ni sobrescritura de evidencia previa), Program.cs de checks (selector), impactos y TASKS.md. Evidencia: resultado-preflight-copia-bajas-2026-11-23.json renovado y resultado-migracion-copia-bajas-2026-11-23.json con estado Detenida y pasos vacíos.

Build aislado MVC/Razor/checks: **0 errores / 0 advertencias**. Scripts SQL autorizados intactos. Verificaciones posteriores de filas, índices, columnas, CHECK, triggers, cobertura AvailabilityService y lecturas EF: **preparadas pero no ejecutadas**. Sin repetir suites generales.

**No se declara lista para producción:** falta aplicar y verificar en la copia. Sin conexión a bddtproy, bddtproy_test u otras bases. Sin modificaciones de demos ni configuración normal. Producción requiere autorización independiente.
