# Auditoría de bajas e historial — 2026-11-23

## Alcance y evidencia
Código MVC, servicios, modelos, 43 configuraciones FK, scripts y pruebas; lectura de information_schema en DATABASE()=bddtproy. 32 tablas, 43 relaciones RESTRICT y 10 triggers. Snapshot de metadatos (sin datos de negocio): auditoria-bajas-esquema-2026-11-23.json. No se modificaron datos reales, cuentas demo, esquema, triggers ni el respaldo. La conexión normal sigue siendo HairFlow/bddtproy; HairFlowTests solo se usa para lecturas focalizadas con guard de destino y comandos SELECT.

## Inventario de operaciones (antes → corrección)
| Archivo / método | Tabla | Comportamiento y decisión |
|---|---|---|
| Controllers/HabilidadesController.cs / Remove | empleadohabilidades | DELETE físico de enlace + auditoría → bloqueado con 409 tras autorización y existencia; cero DML. No es aún una baja lógica. Se retiró el botón que prometía desvincular. Requiere autorización de esquema. |
| tests/HairFlow.Checks/PaymentChecks.cs / RunAsync | usuarioroles | ExecuteDeleteAsync de rol sintético → sustituido por usuarios.Activo=false para comprobar revocación de acceso sin borrar. El caso de revocación individual de rol queda pendiente. Esta suite de escritura NO se ejecutó en esta auditoría. |
| Controllers/BarberiasController.cs / Edit POST | barberias | Activo según formulario, auditoría; conserva hijos y citas. Reversible. |
| Controllers/SucursalesController.cs / Edit POST | sucursales | Activo según formulario; conserva ofertas, empleados, inventario y citas. Reversible por propietario. |
| Controllers/ServiciosController.cs / Edit POST | servicios | Activo según formulario; conserva ofertas y precios reservados. Reversible. |
| Controllers/OfertasController.cs / Edit POST | sucursalservicios | Activo según formulario, misma identidad de servicio. Nueva selección ahora excluye servicios inactivos, salvo el actual al editar para conservar referencia. |
| Controllers/EmpleadosController.cs / Edit POST | empleados | Activo según formulario; no borra cuenta, agenda, habilidades o citas. Reversible. |
| Controllers/AssignmentsController.cs / Edit POST | encargadossucursal, empleados | Activo y fechas de vigencia; conserva usuarios y usuarioroles. No concede acceso por rol si el vínculo no está vigente. |
| Controllers/InventarioController.cs / ConfirmarDesactivacion | productos | Activo=false, auditoría y existencias intactas. Corrección posterior: Edit no reactivaba; se añadió ConfirmarReactivacion explícita (mismo ID). |
| Controllers/InventarioController.cs / RegistrarMovimiento y Services/InventoryMovementService.cs / RegisterAsync | inventario, movimientosinventario | No borran; antes admitían producto inactivo. Ahora requieren producto/sucursal/barbería activos, con bloqueo transaccional de disponibilidad antes de stock; botón oculto cuando no procede. Historial conserva inactivos. |
| Services/ReservationService.cs / ActAsync | citas, historialestadoscita | Cancelar/rechazar usa estado=cancelada, fecha y motivo; trigger agrega historia. No reabre completadas/canceladas ni cambia precio reservado. |
| Controllers/AgendaController.cs / Edit POST | ausenciasempleado | Estado pendiente/aprobada/rechazada: decisión de solicitud, NO campo genérico de baja. Solo aprobadas bloquean disponibilidad. |
| Controllers/AgendaController.cs / Edit; HorariosSucursalController.cs / Edit | horarioempleado, horariossucursal, descansosempleado, turnosespeciales | Alta/edición; sin endpoint de borrar ni columna de baja. No simular eliminación con horas/fechas inválidas. |
| Services/PaymentService.cs / RegisterAsync, ConfirmAsync | pagos | Solo alta pendiente y confirmación. anulado/devuelto existen en SQL pero no constituyen un flujo implementado de anulación/devolución. No borrar pagos. |
| AccountController / ModelState.Remove | ninguno | Quita datos de validación en memoria; no toca registros. Se conserva. |
| scripts y pruebas PowerShell / Remove-Item | archivos temporales | Limpieza de archivos, no DELETE de BD. No se ejecutó limpieza ni scripts destructivos. |

## Barrera de persistencia
HairFlowContext rechaza cualquier entidad rastreada en EntityState.Deleted en SaveChanges síncrono/asíncrono, antes de enviar SQL, para las 32 entidades. No convierte automáticamente DELETE a UPDATE porque eso omitiría autorización, transiciones y auditoría. No hay filtros globales: las consultas históricas necesitan filas inactivas. La barrera NO intercepta ExecuteDelete, SQL crudo ni clientes externos: se complementa con revisión de código y permisos mínimos del usuario de despliegue. No se cambiaron permisos SQL. Eliminar un principal sin referencias tampoco está impedido por RESTRICT; no afirmar protección total del servidor.

## Disponibilidad frente a historia
- CatalogService, AvailabilityService y creación/confirmación de reservas verifican activos de la cadena negocio/sucursal/servicio/oferta y empleado. Una desactivación no cancela ni borra automáticamente citas existentes. Los triggers NO validan todos estos flags: escritores externos deben respetar estas reglas.
- InventoryMovementService ahora bloquea/valida producto, sucursal y negocio activos antes de crear movimientos. Historial y stock no se filtran por activo.
- ResourceAccessService.HistoricalAppointments añade lectura del propietario por propiedad aunque negocio/sucursal estén inactivos. Usada por listado/detalle de reservas y panel, y por lectura de pagos/comprobantes. La autorización operativa Appointments/Managed queda restringida a activos: el historial no habilita cobros ni confirmaciones nuevas.
- Cliente conserva lectura de sus citas/pagos. Encargado/empleado conservan el alcance operativo vigente existente; no se amplía acceso tras revocación. Definir acceso histórico de exresponsables es decisión pendiente, no se concede automáticamente.
- StatisticsService cuenta historia por propiedad, sin filtrar activos. Canceladas permanecen en frecuencias y en el denominador de resueltas; pagos no se cuentan como clientes. No se alteraron fórmulas.
- Los índices únicos siguen reservando identificadores de registros desactivados: no liberar correo, referencia, par sucursal-servicio ni vínculo empleado-cuenta. Reactivar la fila original donde exista flujo; no recrear para evadir unicidad.

## Las 32 tablas: mecanismo y plan
| Tabla | Mecanismo existente | Decisión |
|---|---|---|
| atencionescita | Sin columna de baja | Histórico: conservar, sin eliminación funcional. |
| auditoria | Sin columna de baja | Histórico: conservar, sin eliminación funcional. |
| ausenciasempleado | estado: enum('pendiente','aprobada','rechazada') | Usar transiciones de negocio, no interpretar cualquier estado como eliminación. |
| barberias | activo | Conservar registro; usar flujo autorizado de desactivación/reactivación. |
| calificaciones | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| calificacionesempleado | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| citas | estado: enum('pendiente','confirmada','completada','cancelada') | Usar transiciones de negocio, no interpretar cualquier estado como eliminación. |
| descansosempleado | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| empleadohabilidades | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| empleados | activo | Conservar registro; usar flujo autorizado de desactivación/reactivación. |
| encargadossucursal | activo | Conservar registro; usar flujo autorizado de desactivación/reactivación. |
| favoritos | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| habilidades | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| historialestadoscita | Sin columna de baja | Histórico: conservar, sin eliminación funcional. |
| horarioempleado | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| horariossucursal | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| inventario | Sin columna de baja | Histórico: conservar, sin eliminación funcional. |
| movimientosinventario | Sin columna de baja | Histórico: conservar, sin eliminación funcional. |
| pagos | estado: enum('pendiente','confirmado','anulado','devuelto') | Usar transiciones de negocio, no interpretar cualquier estado como eliminación. |
| permisos | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| predicciones | Sin columna de baja | Histórico: conservar, sin eliminación funcional. |
| productos | activo | Conservar registro; usar flujo autorizado de desactivación/reactivación. |
| roles | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| rolpermisos | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| servicios | activo | Conservar registro; usar flujo autorizado de desactivación/reactivación. |
| simulaciones | Sin columna de baja | Histórico: conservar, sin eliminación funcional. |
| solicitudesreserva | Sin columna de baja | Histórico: conservar, sin eliminación funcional. |
| sucursales | activo | Conservar registro; usar flujo autorizado de desactivación/reactivación. |
| sucursalservicios | activo | Conservar registro; usar flujo autorizado de desactivación/reactivación. |
| turnosespeciales | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| usuarioroles | Sin columna de baja | Sin baja lógica suficiente; no borrar, propuesta sujeta a autorización. |
| usuarios | activo | Activo disponible; autenticación/sesiones lo exigen. No hay endpoint de baja de usuario; no modificar cuentas demo. |

## Propuestas que NO se aplicaron
1. Prioridad: empleadohabilidades.activo con valor inicial verdadero. Mantener PK y UNIQUE(idEmpleado,idHabilidad); retirar/reactivar con UPDATE y auditoría que identifique empleado Y habilidad. Filtrar solo asociaciones activas en habilidades disponibles y ofrecer histórico separado. Si se requiere cada período de vigencia, definir fechaBaja/fechaReactivacion o historial de eventos antes de decidir columnas. Nunca reutilizar auditoria como estado oculto.
2. Si se habilita retirar favoritos o revocar roles individualmente, aprobar activo en favoritos/usuarioroles (y rolpermisos si hay gestión), preservando claves únicas; actualizar carga de roles/permisos y SessionEvents de manera coordinada. No crear permisos nuevos implícitos.
3. Agenda: definir primero vigencia histórica y retiro de horarios, descansos y turnos. Si se añade activo, cambiar tanto AvailabilityService como triggers que leen esas tablas; cambiar solo C# dejaría validaciones SQL inconsistentes. No falsear fechas/horas para neutralizar una fila.
4. Calificaciones: definir moderación/visibilidad conservando evaluación original y revisar promedios; no borrar ni inventar estados de moderación.
5. No hacen falta cambios de FK (las 43 ya son RESTRICT), ni columnas de baja para pagos, citas, movimientos o auditoría. Para estados anulado/devuelto falta especificar el flujo, no la columna. Una baja de negocio con citas futuras requiere resolver explícitamente su atención/cancelación antes de prometer cierre completo.
Todo ALTER, ajuste de trigger o migración está detenido, pendiente de autorización y respaldo actualizado. No se generó ni ejecutó migración.

## Relaciones verificadas
| Tabla | FK | Referencia | ON DELETE |
|---|---|---|---|
| atencionescita | atencionescita_ibfk_1 | citas | RESTRICT |
| auditoria | auditoria_ibfk_1 | usuarios | RESTRICT |
| ausenciasempleado | ausenciasempleado_ibfk_1 | empleados | RESTRICT |
| barberias | barberias_ibfk_1 | usuarios | RESTRICT |
| calificaciones | calificaciones_ibfk_1 | citas | RESTRICT |
| calificacionesempleado | calificacionesempleado_ibfk_1 | citas | RESTRICT |
| citas | citas_ibfk_1 | usuarios | RESTRICT |
| citas | citas_ibfk_2 | sucursalservicios | RESTRICT |
| citas | citas_ibfk_3 | empleados | RESTRICT |
| descansosempleado | descansosempleado_ibfk_1 | empleados | RESTRICT |
| empleadohabilidades | empleadohabilidades_ibfk_1 | empleados | RESTRICT |
| empleadohabilidades | empleadohabilidades_ibfk_2 | habilidades | RESTRICT |
| empleados | empleados_ibfk_1 | sucursales | RESTRICT |
| empleados | fkEmpleadoUsuario | usuarios | RESTRICT |
| encargadossucursal | encargadossucursal_ibfk_1 | usuarios | RESTRICT |
| encargadossucursal | encargadossucursal_ibfk_2 | sucursales | RESTRICT |
| favoritos | favoritos_ibfk_1 | usuarios | RESTRICT |
| favoritos | favoritos_ibfk_2 | barberias | RESTRICT |
| historialestadoscita | historialestadoscita_ibfk_1 | citas | RESTRICT |
| historialestadoscita | historialestadoscita_ibfk_2 | usuarios | RESTRICT |
| horarioempleado | horarioempleado_ibfk_1 | empleados | RESTRICT |
| horariossucursal | horariossucursal_ibfk_1 | sucursales | RESTRICT |
| inventario | inventario_ibfk_1 | sucursales | RESTRICT |
| inventario | inventario_ibfk_2 | productos | RESTRICT |
| movimientosinventario | movimientosinventario_ibfk_1 | inventario | RESTRICT |
| movimientosinventario | movimientosinventario_ibfk_2 | usuarios | RESTRICT |
| pagos | pagos_ibfk_1 | citas | RESTRICT |
| predicciones | predicciones_ibfk_1 | sucursales | RESTRICT |
| productos | productos_ibfk_1 | barberias | RESTRICT |
| rolpermisos | rolpermisos_ibfk_1 | roles | RESTRICT |
| rolpermisos | rolpermisos_ibfk_2 | permisos | RESTRICT |
| servicios | servicios_ibfk_1 | barberias | RESTRICT |
| simulaciones | simulaciones_ibfk_1 | usuarios | RESTRICT |
| simulaciones | simulaciones_ibfk_2 | sucursales | RESTRICT |
| solicitudesreserva | solicitudesreserva_ibfk_1 | usuarios | RESTRICT |
| solicitudesreserva | solicitudesreserva_ibfk_2 | sucursales | RESTRICT |
| solicitudesreserva | solicitudesreserva_ibfk_3 | citas | RESTRICT |
| sucursales | sucursales_ibfk_1 | barberias | RESTRICT |
| sucursalservicios | sucursalservicios_ibfk_1 | sucursales | RESTRICT |
| sucursalservicios | sucursalservicios_ibfk_2 | servicios | RESTRICT |
| turnosespeciales | turnosespeciales_ibfk_1 | empleados | RESTRICT |
| usuarioroles | usuarioroles_ibfk_1 | usuarios | RESTRICT |
| usuarioroles | usuarioroles_ibfk_2 | roles | RESTRICT |

## Triggers revisados
| Triggers | Interacción con bajas |
|---|---|
| citaAntesInsertar, citaAntesActualizar | Validan rangos, sucursal/empleado, horarios, ausencias aprobadas, descansos y solapamientos; excluyen canceladas del bloqueo. Actualizar fija fechaCancelacion. No hacen DELETE ni consultan todos los flags activo. |
| citaDespuesInsertar, citaDespuesActualizar | Agregan historia; cambio de estado también agrega auditoría. Desactivar catálogo no dispara cambios de citas. |
| movimientoAntesInsertar, movimientoDespuesInsertar | Validan pertenencia y stock; actualizan existencias y agregan auditoría. No comprueban activo; corregido en servicio, sin cambiar trigger. |
| pagoAntesInsertar, pagoAntesActualizar | Suman solo confirmados y rechazan sobrepago; no borran ni ejecutan devoluciones. |
| calificacionEmpleadoAntesInsertar, calificacionEmpleadoAntesActualizar | Requieren cita completada; no definen moderación ni baja. |

## Límites y validación
No se puede afirmar que toda entidad dispone de baja lógica: las asociaciones y calendarios señalados necesitan decisiones y posiblemente esquema. El endpoint físico encontrado queda bloqueado, no transformado ficticiamente. La barrera no protege SQL externo. Se preserva el acceso histórico del propietario sin dar permisos operativos a recursos inactivos. Pruebas, resultados y pendientes se registran en TASKS.md.


## Continuación de ciclos de baja
Diseño, respaldo posterior verificado, cambios sin esquema y propuesta SQL no aplicada: [plan de bajas](plan-bajas-logicas-2026-11-23.md). La retirada de roles efectivos de encargado/empleado reutiliza asignaciones activas/vigentes; no requiere eliminar usuarioroles.
