# Ciclos de baja lógica — continuación del 23/11/2026

## Seguridad y evidencia previa
No se repitió la auditoría completa: se parte de `auditoria-bajas-2026-11-23.md` y de los metadatos reales en `auditoria-bajas-esquema-2026-11-23.json`. Se confirmó `SELECT DATABASE() = bddtproy` con configuración normal. No se cambió ningún registro ni esquema de producción ni las cuentas demo.

Respaldo posterior verificado: `C:\Users\PC\AppData\Local\HairFlow\Demo-20261123\bddtproy-after-demo.sql`. Se contrastó su SHA-256 con el manifiesto local, todas las filas contra un volcado lógico actual de solo lectura, las 32 definiciones de tablas y los 10 triggers. Incluye las cuatro cuentas demo; las 43 FKs permanecen RESTRICT. La comparación no equivale a una restauración ensayada. No se versionaron datos, contraseñas ni el respaldo. Antes de una futura migración se debe renovar esta verificación: puede haber nuevas escrituras normales desde esta comprobación.

## Implementado sin cambiar esquema
- Productos: GET `Reactivar` y POST antiforgery `ConfirmarReactivacion`, permiso de inventario más propiedad/asignación, barbería activa, mismo ID, auditoría en el mismo SaveChanges y sin tocar stock/movimientos. Repetir sobre un producto ya activo no agrega auditoría. Editar nombre/unidad no reactiva silenciosamente. Se corrigió esa afirmación en la auditoría previa.
- Ofertas: activar requiere servicio principal, sucursal y barbería activos. Servicio bloqueado dentro de transacción durante validación/guardado; búsqueda limitada a la barbería autorizada. Una oferta histórica puede conservar la referencia a un servicio inactivo y desactivarse; no puede habilitarse mientras sus ancestros estén inactivos. Desactivar un servicio no reescribe todas sus ofertas: la disponibilidad efectiva sigue exigiendo la cadena activa.
- Roles efectivos: `AccountService` mantiene `usuarioroles`, pero encargado solo recibe ese rol y sus permisos con alguna asignación activa y vigente a sucursal/barbería activa; empleado requiere ficha activa vinculada a sucursal/barbería activa. La revocación de una asignación no afecta las de otras sucursales. `SessionEvents` reconstruye permisos en cada petición. Cliente/propietario conservan su comportamiento. No se cambiaron asignaciones ni credenciales guardadas.
- Se conserva la barrera de SaveChanges contra estados Deleted y el acceso histórico del propietario del bloque anterior. No se añaden filtros globales que oculten citas históricas o sesguen estadísticas.

## Diseño pendiente de autorización de esquema
Todas las columnas propuestas son TINYINT(1), NOT NULL, DEFAULT 1, con CHECK que admite exclusivamente 0 y 1. Los registros existentes permanecen activos/visibles, sin inferencias ni bajas automáticas. No se cambian claves, relaciones, índices únicos ni valores de fechas existentes.

| Tabla / mecanismo | Dependencias y lectura activa | Retirada / reactivación y permiso |
|---|---|---|
| empleadohabilidades.activo | empleados, habilidades; listado y selector de habilidades | UPDATE de la misma asociación, auditoría con empleado/habilidad. Propietario/encargado de sucursal autorizada. UNIQUE existente impide duplicar el par; alta sobre vínculo inactivo ofrece reactivar. Remove sigue devolviendo 409 hasta migración e integración. |
| usuarioroles, sin columna nueva | usuarios, roles, permisos; vigencia real en encargadossucursal/empleados | Retirada de asignación desactiva el vínculo laboral, no borra el rol guardado. Reactivación vigente restaura rol efectivo. Revocación independiente de cliente/propietario requiere decisión funcional adicional; no se simula como baja de asignación ni se cambia globalmente una cuenta. |
| favoritos.activo | usuarios, barberias | Titular marca/desmarca el mismo par; listas personales usan activo, catálogo exige además barbería disponible. Retener fecha de eventos en auditoría; no reutilizar ID. Interfaz todavía pendiente. |
| horarioempleado.activo | empleados; AvailabilityService y ambos triggers previos de cita | Desactivar/reactivar intervalo con auditoría de valores anteriores/nuevos. Propietario/encargado autorizado. Empleado solo consulta. |
| horariossucursal.activo | sucursales; disponibilidad y ambos triggers | Misma regla, necesaria para que sucursal y empleado tengan criterios consistentes. |
| descansosempleado.activo | empleados; disponibilidad y ambos triggers | Un descanso desactivado deja de bloquear nuevas reservas; no se cambia su fecha para esconderlo. Reactivación que colisiona con citas futuras debe bloquearse. |
| turnosespeciales.activo | empleados; disponibilidad y ambos triggers | Turno inactivo no habilita nuevas reservas. No reemplazar fechas ni crear duplicados para simular baja. |
| calificaciones.visible | citas; consultas de calificación pública | Ocultar/restaurar conserva puntuación/comentario/fecha e ID. Excluir ocultas de promedio y denominador público. Política de moderación y actor autorizado pendientes; no conceder al propietario permiso para ocultar críticas por defecto. |
| calificacionesempleado.visible | citas; dos triggers de validación de cita completada | Igual moderación; se mantienen validaciones existentes. No usar ausencia de calificación visible para habilitar una segunda valoración de la misma cita. |

Ausencias ya tienen estado; usar transición válida (aprobada/rechazada/pendiente según esquema), no DELETE ni borrar fechas. Habilidades globales carecen de retiro general y no se inventa esa función. Catálogos de roles/permisos no se borran. Usuarios, reservas, pagos, atenciones, stock, movimientos y auditoría permanecen íntegros.

Las bajas/reactivaciones de agenda deben serializarse por empleado (y, para horario de sucursal, empleados afectados en orden estable) con el mismo orden de bloqueos de ReservationService. Dentro de esa transacción comprobar si citas futuras pendientes/confirmadas perderían cobertura o quedarían dentro de un descanso. En ese caso rechazar y pedir resolución explícita de esas citas por los flujos existentes; nunca cancelarlas/reprogramarlas automáticamente. Historial completado/cancelado se conserva, sin recalcular precioReservado. Las ediciones deben auditar intervalos anteriores y nuevos; un indicador activo solo no constituye un historial de versiones. Mantener payload dentro de auditoria.detalle(255); no truncar IDs/fechas necesarios para reconstruir el evento.

No se añaden índices sobre booleanos aislados: conservar índices actuales y medir planes después del ensayo. Unicidad existente se respeta también para inactivos; reactivar en lugar de reinserción. No usar auditoría como fuente oculta del estado activo.

## SQL propuesto, NO aplicado en producción (ensayo aislado actualizado abajo)
- `migraciones/2026-11-23-bajas-propuesta.sql`: ocho columnas y reemplazo de `citaAntesInsertar`/`citaAntesActualizar` para filtrar activo en cuatro consultas de calendario. Añade también revalidación pendiente->confirmada y cadena activa de barbería/sucursal/servicio/oferta/empleado; conserva el resto de reglas y los otros ocho triggers.
- `migraciones/2026-11-23-bajas-reversion-propuesta.sql`: restaura los cuerpos originales y retira solamente las ocho columnas añadidas, exclusivamente antes de usar cualquier ciclo de baja/moderación. No contiene DELETE/TRUNCATE de registros.

Los scripts requieren destino explícito, confirmación de autorización de sesión, 32 tablas/43 FKs RESTRICT/10 triggers y estado de columnas esperado. Son propuestas para revisión, no un instalador. Se ensayaron en las bases nuevas autorizadas; ver resultado actualizado al final. Ejecutar por cliente batch que aborte al primer error; PROHIBIDO --force o continuar manualmente tras un fallo. No se deben ejecutar desde el arranque de la aplicación.

Procedimiento antes de autorizar: revisar diferencia de esquema y SHOW CREATE TRIGGER actuales, SQL_MODE, charset y DEFINER original; preservar ese contexto de seguridad o acordar una cuenta con privilegios mínimos equivalentes. La propuesta no fija un DEFINER ni credenciales. Ensayar en base aislada autorizada con datos sintéticos, copia de esquema y pruebas de reactivación/solapamiento. Parar escrituras y aplicación, verificar respaldo renovado y su restaurabilidad, aplicar columnas + triggers, verificar conteos y comparar todos los IDs/datos previos, desplegar C# compatible y probar antes de reabrir. DDL tiene commits implícitos: no prometer rollback transaccional en MariaDB 10.4. Ante fallo parcial, mantener mantenimiento, inventariar objetos realmente cambiados y preparar reparación específica; no repetir el script ni restaurar producción sobre datos nuevos sin autorización.

Reversión: exige además `@HairFlowSinUsoConfirmado=1`, ocho columnas presentes y todas a 1. Ese chequeo técnico no demuestra que nunca se usaron: debe confirmarse con auditoría y operación detenida. Si hubo bajas aunque luego se reactivaran, conservar columnas y corregir hacia adelante; eliminarlas perdería significado del historial. No poner valores a 1 para forzar reversión. Restaurar aplicación anterior mientras existen bajas también es inseguro porque ignoraría sus estados.

Referencias técnicas: [bloques anónimos MariaDB](https://mariadb.com/docs/server/reference/sql-statements/programmatic-compound-statements/using-compound-statements-outside-of-stored-programs), [commits implícitos DDL](https://mariadb.com/docs/server/reference/sql-statements/transactions/start-transaction), [contexto de creación de triggers](https://mariadb.com/docs/server/reference/sql-statements/administrative-sql-statements/show/show-create-trigger).

## Archivos C# y Razor pendientes después de autorizar
- Models/EmpleadoHabilidad.cs, Favorito.cs, HorarioEmpleado.cs, HorarioSucursal.cs, DescansoEmpleado.cs, TurnoEspecial.cs, Calificacion.cs y CalificacionEmpleado.cs; Data/HairFlowContext.cs y mapeos: añadir propiedades/columnas solo coordinadamente con despliegue del esquema.
- Controllers/HabilidadesController.cs + Views/Habilidades/Index.cshtml: baja/reactivación real, confirmación, auditoría, filtro activo e historial.
- Controllers/AgendaController.cs, HorariosSucursalController.cs + Views/Agenda/{Index,Edit}.cshtml y Views/HorariosSucursal/{Index,Edit}.cshtml: acciones de baja/reactivación, conflictos y confirmaciones.
- Services/AvailabilityService.cs y ReservationService.cs: filtros activos, revalidación de confirmación y bloqueos coordinados; ajustar ViewModels de disponibilidad y agenda sin ocultar citas históricas.
- Favoritos: implementar controlador/vistas del titular usando el modelo existente; no existen todavía acciones de baja verificadas.
- Calificaciones: autorización de moderación aprobada antes de crear endpoints. Actualizar consultas de catálogo/mapa/resumen y denominadores de calificaciones visibles. StatisticsService de citas NO debe filtrar citas por visibilidad de una calificación o vigencia de su empleado.
- Tests focalizados: calendario y triggers consistentes, reactivación sin duplicar UNIQUE, dos reservas concurrentes frente a baja de agenda, autorización entre propietarios/sucursales, auditoría y precio histórico inalterados.

## Validación del bloque anterior / límites históricos
Compilación aislada y resultados exactos en TASKS.md. 139 comprobaciones de protección contra DELETE/historial aprobadas con lecturas de bddtproy_test. 13 comprobaciones nuevas de ciclo aprobadas; SaveChanges suprimido y comandos restringidos a SELECT: reactivación preparada, auditoría preparada, repetición, autorización, antiforgery y vigencia de rol/permisos. No es prueba de persistencia ni HTTP. Caso oferta con servicio inactivo pendiente porque no existía fixture de lectura adecuado; no se alteró una fila para fabricarlo.

No se ejecutaron scripts SQL, suites destructivas, pruebas de migración/reversión, restauración del respaldo ni comprobación visual en navegador. Las ocho tablas no tienen aún una baja funcional desplegada. No afirmar que el sistema completo de bajas está terminado hasta autorizar, integrar y probar esta parte.


## Archivos de esta continuación
- Controllers/InventarioController.cs; Views/Inventario/Index.cshtml y Reactivar.cshtml: flujo explícito de reactivación.
- Controllers/OfertasController.cs: validación de cadena activa y bloqueo del servicio.
- Services/AccountService.cs: roles/permisos efectivos según vigencia.
- tests/HairFlow.Checks/LifecycleChecks.cs y Program.cs: runner focal de solo lectura; LogicalDeletionChecks.cs ya preparado en el bloque anterior y ejecutado ahora.
- tests/logical_deletion_sql_static.py: comparación reproducible de las propuestas de triggers.
- docs/migraciones/2026-11-23-bajas-propuesta.sql y 2026-11-23-bajas-reversion-propuesta.sql: propuestas NO aplicadas.
- docs/plan-bajas-logicas-2026-11-23.md, docs/auditoria-bajas-2026-11-23.md, docs/impactos-entre-materias.md, specs/09-empleados-disponibilidad.md, specs/04-pagos-inventario.md y TASKS.md: diseño, corrección de afirmación previa, impactos y evidencias.


## Ensayo de compatibilidad y restauración — resultado actualizado 23/11/2026
El usuario autorizó expresamente dos bases nuevas: `hairflow_bajas_test_20261123` y `hairflow_bajas_restore_20261123`. Se comprobó que ambas NO existían antes de crearlas. No se reutilizó ni migró bddtproy_test. Se importó exclusivamente docs/hairflow-tests-estructura.sql (esquema y roles/permisos técnicos), sin copia de datos reales. Las filas sintéticas no tienen contraseña utilizable conocida: hash de un valor aleatorio descartado, correo example.invalid. Los dos entornos se conservaron; no se eliminaron filas/tablas/bases para repetir pruebas.

### Compatibilidad comprobada
- MariaDB real 10.4.32. Antes de migrar, columnas, índices, 43 FKs y cuerpos de los 10 triggers de la importación coinciden con producción, normalizando únicamente saltos de línea vacíos en la comparación de cuerpos.
- Migración: ocho columnas y ocho CHECK 0/1 creados; 32 tablas, 43 relaciones RESTRICT, índices originales y 10 triggers conservados. Todas las filas anteriores mantienen sus campos originales y los nuevos estados empiezan en 1. No se agrega un índice booleano ni se cambia una clave UNIQUE.
- Reversión ANTES de utilizar bajas ejecutada: columnas y cuerpos/contexto de triggers originales recuperados, todas las filas sintéticas intactas. Repetición de migración, reversión sin declaración de no uso y reversión con una baja existente se rechazaron.
- Inserción y confirmación rechazan horario de sucursal/empleado desactivado, recursos principales inactivos, descanso activo y solapamiento. Descanso inactivo no bloquea; turno especial inactivo no habilita. Reactivar cita cancelada sin cobertura se rechaza. Precio histórico 37.50 conservado.
- CHECK rechaza estado 2 en las ocho tablas. Unicidad sigue impidiendo duplicar favorito (incluso inactivo), habilidad y horario de sucursal. Una baja no libera la clave: reactivar la misma fila.
- Restauración: mysqldump de la base sintética migrada, sin USE/CREATE DATABASE/DROP/DELETE, importado en la segunda base vacía mediante cliente batch. Coinciden todas las filas, columnas, índices, FKs y definiciones/contexto de triggers. Favorito inactivo y calificación oculta permanecen así; no se reactivaron por restaurar.

### Correcciones realizadas y fallos del ejecutor
1. El lector de SQL inicialmente suprimió líneas vacías dentro de dos triggers. Falló comparación textual antes de migrar; lectura posterior confirmó diferencia solo de formato. Lector corregido, comparación conservadora de líneas vacías; se continuó el mismo entorno creado en esta tarea, verificando ausencia de datos funcionales.
2. MySqlConnector necesitaba AllowUserVariables para los guards SQL de sesión. Se corrigió únicamente la conexión del ensayo. Los datos sintéticos ya sembrados se conservaron y se verificaron por conteos/identidad antes de retomar, sin reinserción ni borrado.
3. El proveedor devuelve TINYINT(1) como booleano: la comparación textual con "0" falló después de que toda la restauración ya coincidiera. Se reemplazó por COUNT con predicado de estado y se verificó sin reimportar.
4. La verificación separada con conexión abierta de Pomelo necesitaba AllowUserVariables=True y UseAffectedRows=False. Corregido; la transacción interrumpida se revirtió.
5. Se reprodujo el defecto funcional de AvailabilityService ignorando horario inactivo. Corregido: detecta una vez por instancia scoped las ocho columnas; esquema original (0) conserva consultas anteriores, esquema migrado (8) filtra activo en los cuatro calendarios, esquema parcial se rechaza. Usa SQL fijo con EF para esos filtros sin añadir propiedades que rompan la base no migrada. CanConfirmAsync reutiliza estos filtros.

La ejecución inicial no terminó de una sola vez: hubo las interrupciones descritas. El verificador posterior `--verify-bajas` terminó correctamente con **33 comprobaciones**, sin DDL ni nueva siembra; los cambios sintéticos de disponibilidad se revirtieron. Evidencia estructurada en `resultado-ensayo-bajas-2026-11-23.json`. Las pruebas SQL anteriores sí ejecutaron migración/reversión/restauración; no confundirlas con las 16 comprobaciones estáticas del archivo Python.

### Pendientes al cerrar el ensayo anterior (resueltos parcialmente en la integración siguiente)
- La migración NO se aplicó en bddtproy. Respaldo `bddtproy-after-demo.sql` revalidado antes y después del ensayo: SHA-256, filas actuales, 32 tablas y 10 triggers coincidentes, cuatro demos incluidas.
- No se restauró el respaldo completo de producción: contiene datos personales/hashes reales que no están autorizados para copiar a pruebas. La restauración sintética acredita el procedimiento y esquema ensayados, no la restaurabilidad integral de ese archivo real. Preparar un proceso privado autorizado de recuperación si se exige esa certificación.
- No están implementadas aún las operaciones de baja/reactivación auditadas de las ocho tablas. Habilidades.Remove continúa bloqueado. Un CHECK booleano no valida permisos ni conflictos de agenda. Antes de habilitar esas operaciones, deben bloquear la misma fila de empleado que ReservationService y rechazar pérdida de cobertura/reactivación de descansos sobre citas futuras; los dos triggers de citas no validan un UPDATE directo del calendario. No está certificada esa concurrencia.
- CatalogService (consulta general y mapa) todavía no filtra visible al calcular calificaciones. No habilitar moderación ni desplegar la migración como sistema completo hasta integrar estos filtros y el actor autorizado. StatisticsService calcula sobre citas y no usa calificaciones: no debe excluir historia por las nuevas bajas.
- Disponibilidad acepta ambos esquemas; las vistas de agenda, habilidades, favoritos y moderación requieren mapeos/acciones/filtros e indicación explícita de estado. No presentar un registro inactivo como editable/operativo sin aclarar su estado.
- SQL_MODE, charset/collation y DEFINER coincidieron durante el ensayo local. Para otro servidor/usuario se deben comprobar y preservar antes del reemplazo de triggers. Los scripts no contienen credenciales ni fijan un DEFINER de producción.
- DDL no atómico: mantenimiento obligatorio y detenerse ante cualquier error. Reversión comprobada solo antes de uso; una vez registradas bajas/moderación, conservar estados y corregir hacia adelante.

### Archivos de este ensayo
Services/AvailabilityService.cs; tests/HairFlow.Checks/BajasMigrationChecks.cs y Program.cs; tests/logical_deletion_sql_static.py; ambos SQL propuestos; este plan; docs/resultado-ensayo-bajas-2026-11-23.json; docs/impactos-entre-materias.md; docs/preparar-base-pruebas.md; specs/09-empleados-disponibilidad.md; TASKS.md.


## Integración de código — resultado definitivo de este bloque, 2026-11-23
**Integración funcional de las ocho tablas implementada y validada en hairflow_bajas_test_20261123. Ningún SQL ni escritura aplicado a bddtproy o bddtproy_test.** No se repitieron auditoría, migración/restauración ni comprobaciones estáticas no afectadas. No se crearon bases ni se borraron fixtures; cada ejecución añadió un grupo sintético independiente y conservó los anteriores. La base de restauración del ensayo previo no se modificó.

### Flujos y autorizaciones
| Recurso | Operación y autorización | Conservación |
|---|---|---|
| empleadohabilidades | Propietario/encargado de sucursal; retirar, reactivar y reasignar vínculo retirado sin insertarlo otra vez | Misma PK/par UNIQUE, habilidad global intacta, auditoría |
| favoritos | Cliente titular; retirar/reactivar con barbería activa para reactivar | Mismo favorito, referencias y auditoría |
| horarioempleado | Propietario/encargado; baja/reactivación protegida por cobertura y bloqueos | Día/horas/ID y citas intactos |
| horariossucursal | Propietario/encargado; validar cobertura de toda la sucursal | Día/horas/ID y citas intactos |
| descansosempleado | Propietario/encargado; no reactivar descanso sobre citas comprometidas | Fecha/intervalo/ID y auditoría |
| turnosespeciales | Propietario/encargado; retirar solo si las citas conservan otra cobertura | Fecha/intervalo/ID y auditoría |
| calificaciones | Autor, propietario o encargado autorizado; ocultar/restaurar con motivo obligatorio | Puntuación, comentario, cita, fecha e ID intactos |
| calificacionesempleado | Misma política explícitamente autorizada | Igual conservación y filtro público disponible |

No se concede administración al empleado por su rol; los derechos de un rol cliente adicional siguen limitados a datos propios. LogicalDeletionService reconstruye el principal desde usuario/roles/permisos persistidos, por lo que claims fabricados no habilitan operaciones. Identificadores de tablas/columnas provienen de una lista cerrada; valores son parámetros. No hay filtros globales que oculten historia.

La pantalla Estados e historial muestra registros activos e inactivos de alcance autorizado, nombres de sucursal/empleado, paginación y confirmación con antiforgery. El historial cronológico de cambios se conserva en auditoria; el listado no se presenta como un nuevo visor completo de auditoría. Motivo de calificaciones obligatorio (máximo 140), auditoría atómica con actor/ID/alcance/antes/después, reintentos idempotentes y rechazo de formularios obsoletos. La política de visibilidad es común a los actores autorizados: no se inventó un estado adicional de sanción editorial.

### Coherencia con el esquema anterior
LogicalDeletionSchema detecta las ocho columnas y centraliza lecturas visibles. Con cero columnas, los listados existentes mantienen su comportamiento y las nuevas escrituras de baja se rechazan; con estado parcial, operación bloqueada. Las nuevas columnas se consumen por consultas parametrizadas/acotadas y DTOs, sin añadir propiedades EF obligatorias que rompan la aplicación antes de migrar. Los 32 modelos y sus FKs no se cambiaron.
AvailabilityService excluye los cuatro calendarios inactivos. CatalogService excluye calificaciones ocultas en búsqueda y mapa, tanto del promedio como del número de opiniones. Se ofrece consulta centralizada de calificaciones de empleado visibles. StatisticsService de citas no fue modificado ni reduce su población histórica.

### Concurrencia e historial
CalendarSafetyService y ReservationService comparten bloqueo sucursal->empleado->recurso/cita en transacción ReadCommitted. Un cambio de agenda comprueba, dentro de su transacción, que citas pendientes/confirmadas futuras o en curso conserven apertura, turno, ausencia y descanso compatibles. Se revierte un cambio incompatible sin tocar citas, precios ni dejar auditoría de éxito. Las ediciones normales de AgendaController/HorariosSucursalController pasan por la misma protección; no se permite eludir la baja mediante edición de intervalos.
Se ensayaron conexiones/contextos independientes iniciados simultáneamente: retirar horario vs confirmar cita, y reactivar descanso vs confirmar cita de mediodía. En ambos casos la confirmación quedó persistida y el cambio incompatible se rechazó/revirtió, conservando cobertura, precio y estados históricos. No se afirma cobertura de todos los posibles intercalados ni una prueba de carga; escritores externos deben respetar el mismo protocolo. El bloqueo por sucursal reduce paralelismo, una decisión conservadora por consistencia.

### Evidencia ejecutada
- Build aislado de aplicación/Razor/pruebas: **0 errores y 0 advertencias**.
- `--bajas-integration`: **99 comprobaciones aprobadas**. Persistencia de baja/reactivación en las ocho tablas; misma identidad; auditoría con actor/transición; no duplicación por repetición; permisos entre propietarios, sucursales y clientes; empleado denegado; claims falsificados; motivo requerido; estados obsoletos; calificaciones visibles en catálogo/mapa; conservación de comentario y precio histórico; dos carreras de confirmación/agenda; rollback de edición conflictiva.
- Caso antes pendiente de oferta con servicio inactivo: fixture sintética creada y comportamiento rechazado verificado; precio/duración de oferta intactos. Se restauró únicamente el estado del servicio sintético de esa ejecución para continuar pruebas.
- HTTPS real en proceso temporal independiente con conexión de entorno exclusiva a hairflow_bajas_test_20261123: login sintético, listado 200, baja/reactivación con 302 y comprobación posterior en MariaDB/auditoría, POST sin antiforgery 400 y ID ajeno 404. El proceso temporal se cerró; no se reinició el servidor normal. Credenciales no se imprimieron ni guardaron en el repositorio.
- Seis renders de HTML real de MVC con tokens retirados: listado y confirmación a **360, 768 y 1440 px reales**; sin desbordamiento de página, tabla móvil con desplazamiento interno, fondo oficial y componentes existentes. Revisión visual de capturas móvil/escritorio. Datos exclusivamente sintéticos; no reemplaza una auditoría integral de accesibilidad ni ensayo en dispositivos físicos.
- Evidencias: resultado-integracion-bajas-2026-11-23.json y resultado-visual-bajas-2026-11-23.json. Capturas/HTML sin tokens en carpeta temporal indicada en esos archivos.

Los primeros builds señalaron EF1002 por interpolación de identificadores fijos; se separó explícitamente SQL de la lista cerrada y parámetros de valores, sin desactivar analizadores. En el ensayo visual, el modo CLI no respetó 360 px reales y la comprobación inicial consultó el fondo de body en vez de html; se corrigió el ejecutor para medir viewport real y el elemento que define el fondo. La revisión automática bloqueó temporalmente un render por límite de uso; tras la indicación de continuar, el mismo control aprobó el reintento y la verificación final terminó correctamente.

### Archivos modificados / creados
- Services/LogicalDeletionService.cs (nuevo): operaciones, autorización persistida y auditoría.
- Services/LogicalDeletionSchema.cs (nuevo): detección compatible y filtros de visibilidad.
- Services/CalendarSafetyService.cs (nuevo): bloqueos y conservación de cobertura.
- Services/AvailabilityService.cs: cobertura física reutilizable y detección compartida.
- Services/ReservationService.cs: mismo protocolo de bloqueo y aislamiento compatible.
- Services/CatalogService.cs: calificaciones visibles en búsqueda/mapa.
- Controllers/BajasController.cs (nuevo); ViewModels/LogicalDeletionViewModels.cs (nuevo); Views/Bajas/Index.cshtml y Cambiar.cshtml (nuevos): flujo MVC común.
- Controllers/HabilidadesController.cs: retirada y reasignación lógica; solo asignaciones activas en listado.
- Controllers/AgendaController.cs y HorariosSucursalController.cs: listados operativos y protección de ediciones.
- Views/Habilidades/Index.cshtml, Views/Agenda/Index.cshtml, Views/HorariosSucursal/Index.cshtml y Views/Shared/_Layout.cshtml: acceso al flujo de estados.
- Program.cs: registro del servicio.
- tests/HairFlow.Checks/LogicalIntegrationChecks.cs, LogicalHttpChecks.cs (nuevos) y Program.cs: pruebas focalizadas de persistencia/concurrencia/MVC.
- tests/verify_bajas_layout.mjs (nuevo): render visual sintético reproducible con perfil temporal.
- specs/05-calificaciones-favoritos.md, specs/09-empleados-disponibilidad.md, docs/impactos-entre-materias.md, este plan, TASKS.md y los dos JSON de evidencia: SDD y resultados.
No se modificaron SQL de migración/reversión, triggers, esquema, cuentas demo ni dependencias del proyecto en este bloque.

### Preparación para aplicar a bddtproy
Código y migración ensayada quedan preparados para un despliegue coordinado de esta integración, **no aplicados ni autorizados automáticamente**. Antes: autorización explícita del usuario para producción, renovar respaldo/verificación (podrían existir cambios normales desde el último respaldo), mantener plan de recuperación aprobado, detener escrituras, comprobar DEFINER/SQL_MODE/charset, aplicar el SQL ya revisado y desplegar este código conjuntamente, verificar metadatos y lecturas de producción antes de reabrir. No ejecutar EnsureCreated/Migrate ni probar escribiendo registros reales.
La restauración integral del respaldo con datos reales sigue sin ensayarse por la restricción de no copiar información personal a pruebas; el ensayo previo restauró solamente datos sintéticos. No presentar este bloque como certificación de recuperación ante desastres ni finalización de otros módulos de HairFlow.


## Copia real restaurada ? actualizaci?n 2026-11-23
La restauraci?n integral informada por el usuario qued? contrastada por 85 comprobaciones de solo lectura: hairflow_restore_bddtproy_20261123_0816 conserva todas las filas y definiciones del respaldo privado bddtproy-20261123T121149Z-75d20c9c.sql (14 usuarios, cuatro demos, 32/43/10). Esto actualiza el pendiente hist?rico de restauraci?n real. Migraci?n sobre esa copia a?n NO autorizada ni ejecutada. Ver docs/ensayo-copia-restaurada-bajas-2026-11-23.md para variantes de destino ?nico, contexto de triggers, procedimiento exacto, evidencia y l?mites. Producci?n sigue intacta y requiere autorizaci?n independiente.
