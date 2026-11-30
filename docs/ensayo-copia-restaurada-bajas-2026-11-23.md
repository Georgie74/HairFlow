# Migraci?n sobre copia restaurada real ? 2026-11-23

## Estado comprobado
Destino ?nico: `hairflow_restore_bddtproy_20261123_0816`. **Migraci?n no aplicada; autorizaci?n expresa pendiente.** No se abrieron conexiones a producci?n ni a otras bases de pruebas en este bloque.

El usuario inform? la restauraci?n integral. El preflight local la contrast? con `%LOCALAPPDATA%/HairFlow/Backups/bddtproy-20261123T121149Z-75d20c9c.sql` y su manifiesto: SHA-256 y tama?o correctos; todas las filas id?nticas, incluyendo contrase?as hasheadas, cuatro demos e historiales; 14 usuarios, 32 tablas InnoDB, 43 relaciones locales RESTRICT y 10 triggers. Columnas, ?ndices, AUTO_INCREMENT y cuerpos de triggers coinciden. No se imprimieron datos personales. Esta evidencia sustituye la limitaci?n hist?rica ?restauraci?n real no ensayada? de los documentos anteriores para este respaldo concreto.

85 comprobaciones de preflight aprobadas; ocho comprobaciones est?ticas sobre las nuevas variantes aprobadas. Build aislado MVC/Razor/checks: cero errores y cero advertencias. No se repitieron suites sint?ticas ni pruebas HTTP.

## Compatibilidad y correcci?n preparada
El guard del SQL general no admit?a el nombre de la copia restaurada. Se crearon variantes que solo admiten ese destino y requieren `@HairFlowAutorizarCopiaRestaurada=1`; el resto del SQL ejecutable es id?ntico al ensayado. Los scripts generales no cambiaron.

Las ocho columnas y nombres CHECK est?n disponibles. DEFAULT 1 conserva el comportamiento de todos los registros existentes; no exige convertir ni borrar valores anteriores. No cambia ?ndices ?nicos, claves externas, precios ni estados de citas existentes. Los dos cuerpos de reversi?n coinciden exactamente con los triggers restaurados. Los nuevos filtros afectan operaciones futuras, no reescriben citas hist?ricas.

DEFINER de los diez triggers coincide con CURRENT_USER() sin divulgar la cuenta. Contexto de creaci?n verificado: SQL_MODE `NO_ZERO_IN_DATE,NO_ZERO_DATE,NO_ENGINE_SUBSTITUTION`; charset `utf8mb4`; collation `utf8mb4_unicode_ci`. El ejecutor deber? fijar y verificar ese contexto antes del reemplazo; una sesi?n con otros valores no es equivalente.

## Operaciones exactas sometidas a autorizaci?n
1. Repetir preflight de solo lectura y comprobar SHA de los scripts contra la evidencia, destino exacto y ausencia de escritores sobre la copia. Detenerse si cambia cualquier condici?n.
2. Abrir exclusivamente la copia; confirmar SELECT DATABASE(). Establecer en esa sesi?n SQL_MODE y SET NAMES utf8mb4 COLLATE utf8mb4_unicode_ci seg?n contexto comprobado; definir @HairFlowDestino con el nombre exacto y @HairFlowAutorizarCopiaRestaurada=1.
3. Ejecutar secuencialmente `docs/migraciones/2026-11-23-bajas-copia-restaurada.sql`, abortando al primer error: guard, ocho ALTER TABLE (activo en empleadohabilidades, favoritos, horarioempleado, horariossucursal, descansosempleado y turnosespeciales; visible en calificaciones y calificacionesempleado), ocho CHECK 0/1 y reemplazo de citaAntesActualizar/citaAntesInsertar. Sin DML de negocio.
4. Verificar 32/43/10, ocho flags NOT NULL DEFAULT 1 y CHECK, todos los valores originales de todas las filas, usuarios/demos/historial, ?ndices y FKs, contexto de los diez triggers, ocho cuerpos intactos y los dos cuerpos nuevos previstos. Las comparaciones posteriores proyectar?n solo columnas originales; los nuevos estados deben valer 1.
5. Comprobar lecturas espec?ficas de integraci?n con el esquema migrado; no modificar registros restaurados ni repetir las suites sint?ticas ya aprobadas. Registrar resultados y detenerse.

DDL tiene commits impl?citos: no hay rollback transaccional integral. Ante error, detener e identificar el paso; nunca continuar con --force. La variante de reversi?n se prepara por seguridad, pero **no se ejecuta autom?ticamente ni forma parte de la autorizaci?n solicitada**. Solo es admisible antes de usar bajas, con guard de no uso y revisi?n adicional; no borra registros, pero retira las columnas nuevas.

## Archivos y evidencia
- Dos variantes `docs/migraciones/*copia-restaurada.sql`: destino cerrado de migraci?n/reversi?n.
- `tests/HairFlow.Checks/RestoredCopyPreflight.cs` y selector en Program.cs: verificador exclusivamente de lectura, sin ruta de aplicaci?n SQL. El volcado comparativo permanece en memoria; archivo temporal de conexi?n privado retirado al terminar.
- `tests/restored_bajas_sql_static.py`: equivalencia del SQL y restricciones del destino.
- `docs/resultado-preflight-copia-bajas-2026-11-23.json`: resultados agregados, contexto y SHA de scripts; sin datos personales.
- Este documento, impactos entre materias, plan y TASKS.md: estado verificable y autorizaci?n pendiente.

## Pendientes
No se acredita a?n la ejecuci?n de la migraci?n sobre esta copia real ni sus verificaciones posteriores. Est? preparada para solicitar autorizaci?n de ensayo; **todav?a no se declara lista para producci?n**. Producci?n requiere una autorizaci?n independiente, respaldo vigente y ventana sin escrituras. No se cambi? configuraci?n normal, interfaz, cuentas demo ni otras bases.
