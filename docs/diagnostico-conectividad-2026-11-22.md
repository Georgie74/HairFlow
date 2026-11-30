# Conectividad e integración — 2026-11-22

**Estado vigente:** conexión y pruebas HTTP recuperadas en la comprobación posterior descrita al final. Las secciones iniciales conservan la evidencia del incidente.

## Diagnóstico comprobado
XAMPP está en D:/XAMPP (panel abierto). Inicialmente no había proceso mysqld ni escucha en el puerto configurado. User Secrets HairFlow existe y apunta a bddtproy; HairFlowTests está ausente. No se mostraron credenciales ni se cambiaron secretos. my.ini usa el puerto 3306 y el directorio D:/XAMPP/mysql/data.

Se intentó arranque normal con my.ini, sin opciones de reparación; el proceso terminó. Se repitió con --console para capturar diagnóstico y volvió a terminar. Error final: Failed to initialize multi master structures / Aborting. El archivo multi-master.info tiene 11814 bytes y 52 líneas con marcas de log; MariaDB interpreta líneas de arranque como conexiones, informa usuario de réplica vacío, conexiones en conflicto y fallo al crear master-info con nombres demasiado largos. SHA256 del archivo inspeccionado: 63467c17ca3e6625f34f35ec8626da316fbdc15a9c382682fbfae3e7b2bfe5b0.

Causa inmediata demostrada: metadatos de replicación multifuente inconsistentes impiden el arranque. No se ha determinado cómo se escribió ese contenido ni se ha demostrado daño en las tablas de bddtproy. Tampoco se atribuye a una contraseña de la aplicación: el servidor aborta antes de poder probarla.

Estado final: conexión NO recuperada. No se ejecutó RESET SLAVE, reparación Aria/InnoDB, borrado de ibdata/redo/relay, edición de my.ini, sustitución de data ni cambios SQL. El arranque normal sí genera registros y archivos temporales internos del motor; no se ejecutó INSERT/UPDATE/DELETE de aplicación ni modificación de esquema.

## Intervención pendiente, no ejecutada
Se preguntó si esta instancia usa replicación. Antes de intervenir debe confirmarse que es exclusivamente local. Si existe replicación o se desconoce, revisar con su administrador; no resetear canales.

Si se confirma que no usa replicación: preparar y autorizar respaldo offline completo verificable de data/my.ini y un inventario de metadatos; después proponer aislar únicamente el archivo de índice de replicación inconsistente mediante renombrado reversible, conservando el original y todos los archivos de datos. Reintentar arranque normal y comprobar lecturas. No ejecutar este procedimiento sin confirmar el alcance y la copia; no sustituir tablas mysql ni eliminar archivos de InnoDB como atajo. La ubicación y operaciones de backup/intervención deben concretarse antes de pedir autorización final. Fuente sobre el archivo de conexiones: https://mariadb.com/docs/server/ha-and-performance/standard-replication/multi-source-replication.

## Cambios en la aplicación
- Data/DatabaseErrors.cs clasifica fallos de datos incluso envueltos por InvalidOperationException. No convierte una excepción de programación sin causa BD en fallo de conexión; agregados mixtos se propagan.
- Program.cs utiliza esa clasificación y devuelve 503, texto genérico, no-store, nosniff, CSP restrictiva y Retry-After; no expone excepción/cadena. El runner también devuelve un fallo controlado al no conectar.
- ReservationAction.Motivo reducido a 200, consistente con citas, historial y atenciones.
- AvailabilityService comparte su cálculo con CanConfirmAsync, que excluye solo la cita autorizada y usa su duración original. ReservationService llama a esa comprobación dentro de la transacción Serializable y bloqueo del empleado antes de confirmar. No modifica precio ni intervalo reservado.
- ReservationChecks prepara dos clientes y contextos simultáneos, rechazo de horario ocupado, solicitudes pendientes, permisos ajenos, cambios de oferta sin alterar cita, confirmación impedida por descanso/ausencia, cancelación y atención/historia. Se invoca únicamente desde --crud tras los guardas de destino aislado. Reloj fijo solo en tests, nunca en producción.

## Evidencia real
| Prueba | Resultado |
|---|---|
| dotnet build tests/HairFlow.Checks -o salida temporal --no-restore | APROBADA: 0 errores, 0 advertencias. |
| Runner local dentro de --database | APROBADAS 892 comprobaciones; después BD NO VERIFICADA y salida 1 controlada. |
| Configurar-Conexion.Tests.ps1 por powershell.exe -File | APROBADAS 38 comprobaciones con secretos temporales. |
| database_outage_http.py | APROBADA: /Catalog 503 genérico, sin caché ni detalles internos. |
| security_http.py | APROBADA: rutas públicas, protección anónima, antiforgery 400, rate limit 429, retorno externo descartado. |
| employees_http.py | FALLIDA global: pasan 5 GET privados y 5 POST rechazados; se detiene al exigir catálogo 200. |
| functional_http.py | FALLIDA global: inicio/login/registro 200, /Catalog 503. Los pasos posteriores no se ejecutan. |
| Lecturas reales de catálogo/detalles/roles/perfil | NO EJECUTADAS con éxito: servidor no operativo. |
| --crud y ReservationChecks | NO EJECUTADAS: base aislada inexistente/no configurada y autorización pendiente. |

Servidor propio HTTP/HTTPS 5243/7243 detenido; no se detuvo una instancia ajena. No se presenta la mejora de 500 a 503 como recuperación de MariaDB. Las pruebas de roles con claims/SQL locales no certifican login real de los cuatro roles.

## Entorno aislado y siguientes pasos
SQL sanitizado revisado: 32 tablas, 43 FKs, 10 triggers, sin USE/cambio de destino, bddtproy calificado, DROP/TRUNCATE/GRANT ni cargas externas. Semillas exclusivamente roles/permisos/rolpermisos. Debe importarse con una conexión seleccionada y verificada sobre bddtproy_test, nunca sobre bddtproy. Las operaciones exactas y hash están en preparar-base-pruebas.md. Se solicitó autorización; no se creó/importó nada y el silencio no autoriza.

Una vez operativo el servidor: lecturas reales y HTTP de catálogo/detalles, comprobación de permisos vigentes; luego, si se autoriza, preparar esquema aislado y ejecutar registro/promoción/CRUD de negocios, empleados/agenda y nuevas pruebas de reservas. Cuentas y claves generadas sintéticamente, sin copiar datos personales reales.

Reservas todavía no tiene controlador ni vistas MVC, integración de enlaces con catálogo/disponibilidad/paneles, filtros operativos, vista de solicitudes/historial ni reprogramación. Las correcciones actuales no cierran RF07/RF08. Antes de conectarlo al usuario se deben aprobar pruebas aisladas de concurrencia, rollback, precios, atención, permisos, validaciones y HTTP autenticado; añadir una prueba de rollback por fallo inducido en auditoría, no cubierta todavía por la preparación actual.

## Archivos cambiados
Data/DatabaseErrors.cs y Program.cs: manejo controlado; Services/AvailabilityService.cs y ReservationService.cs: revalidación al confirmar; ViewModels/ReservationForms.cs: longitud real; tests/HairFlow.Checks/Program.cs: clasificación/validación y error controlado; CrudChecks.cs y ReservationChecks.cs: escenarios aislados; tests/database_outage_http.py: contrato HTTP 503; docs/preparar-base-pruebas.md y este informe: operaciones/diagnóstico; docs/impactos-entre-materias.md, SPEC.md, TASKS.md, specs/03, specs/04 y specs/07: trazabilidad y requisitos conservados.


## Comprobación posterior: servidor ya iniciado y pruebas aprobadas
El usuario confirmó que la instalación es exclusivamente local, sin replicación. Reiteró «Solo preparar; autorización pendiente» para la base aislada. No se creó, importó ni configuró HairFlowTests y no se ejecutó --crud.

Antes de intervenir se detectó un proceso mysqld activo (PID observado 19748, inicio local 2026-11-22 15:23:32); multi-master.info ya tenía longitud cero. Ese cambio ocurrió fuera de las acciones del asistente. No se atribuye su reparación al asistente ni se presupone cómo se realizó. No se hizo el respaldo offline previsto, renombrado o reparación, ni se detuvo la instancia activa para hacerlo. Conservar un respaldo verificado sigue siendo una tarea independiente pendiente.

La misma configuración User Secrets permitió conectarse a bddtproy, sin modificar credenciales. Runner --database: 892 verificaciones locales aprobadas, 32 proyecciones de columnas reales en lectura, 10 usuarios activos/10 hashes bcrypt reconocidos. Principales reales cliente/propietario/encargado correctos; asignaciones 6/4/1 respectivamente y cero empleado. Una cuenta puede tener más de un rol; no se suma como número de personas. Login positivo sigue NO VERIFICADO porque no hay credenciales de prueba autorizadas; se comprobó rechazo de contraseña incorrecta y hashes conservados.

Se consultaron catálogo, filtros y dos detalles de barberías; GET autorizados de perfil/panel/negocio/sucursal/empleados/agenda/habilidades y rechazo de negocio ajeno, además de disponibilidad real. Esto no prueba escrituras ni equivale a sesiones HTTP autenticadas.

| Validación posterior | Resultado |
|---|---|
| dotnet build tests/HairFlow.Checks -o salida temporal --no-restore | APROBADA, 0 errores/advertencias. |
| Runner --database | APROBADO para comprobaciones locales y lecturas detalladas arriba; sin --crud. |
| employees_http.py | APROBADA, salida 0: 5 rutas privadas, 5 POST anónimos rechazados, consulta pública de disponibilidad en 3 sucursales y sucursal inexistente rechazada. |
| functional_http.py | APROBADA, salida 0: catálogo 200, dos detalles, filtros, rutas privadas, registro inválido rechazado sin escribir. |
| security_http.py | APROBADA, salida 0: antiforgery 400, límite 429 y retorno externo descartado. |
| database_outage_http.py | No repetida con servidor operativo; conserva aprobación de la fase de caída real. No se detuvo MariaDB para repetirla. |
| Escrituras / ReservationChecks / login positivo | NO EJECUTADOS; autorización de base aislada pendiente. |

Solo se detuvo el servidor MVC temporal propio (7243/5243); MariaDB se conservó operativo. En esta comprobación posterior se modificaron únicamente TASKS.md, este informe y docs/preparar-base-pruebas.md para registrar el estado real y la autorización denegada/pendiente. No se modificaron archivos de MariaDB ni registros o esquema de bddtproy.
