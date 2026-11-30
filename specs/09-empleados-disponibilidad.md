# Empleados y disponibilidad
Propietario y encargado administran empleados dentro de las sucursales permitidas por ManagementAccess. El empleado solo consulta su ficha y agenda propia; no se autoasigna ni aprueba ausencias. Se conservan cuentas y citas al desactivar empleados. No trasladar empleados con citas existentes: requiere política de conservación de historial antes de habilitarlo.
Disponibilidad: intersección de horario de sucursal con horario laboral o turno especial, menos ausencias aprobadas, descansos y citas no canceladas. Usar duración de sucursalservicios. No inferir requisitos de habilidad del servicio: no existe FK que los relacione.
La disponibilidad no bloquea ni garantiza una reserva. Triggers existentes mantienen validación de escritura; el futuro servicio de reservas debe revalidar dentro de una transacción serializada por empleado y probar dos peticiones simultáneas.
Aceptación pendiente: CRUD aislado, autorización entre sucursales, límites de intervalos, ausencias, citas históricas y concurrencia. No marcar completo solo por compilar.

Los horarios de apertura se administran por sucursal y día existente (lunes 1 a domingo 7). Sin horario de apertura no se ofrece disponibilidad. No se crean calendarios alternativos ni se modifica el historial. Se pueden vincular fichas sin cuenta a una cuenta activa desde Assignments, exclusivamente por propietario; no reemplazar vínculos existentes.

## Límites de esta entrega
La consulta excluye fechas/horas pasadas con TimeProvider y zona America/La_Paz. No se exige habilidad para un servicio porque el esquema no define esa relación. Las habilidades globales solo se crean/reutilizan; retirar una asignación queda bloqueado (HTTP 409) porque empleadohabilidades no tiene baja lógica. Se conserva el vínculo hasta aprobar un cambio de esquema.
Los formularios de agenda permiten alta/edición; no hay baja lógica en esas tablas. No implementar borrado o traslados sin acordar conservación del historial. Cambiar agenda no reprograma ni altera citas existentes.
Verificaciones ejecutadas y pendientes se mantienen en TASKS.md; los escenarios CRUD añadidos al runner están condicionados a HairFlowTests. El funcionamiento por HTTP autenticado y la concurrencia aún no están acreditados.

## Auditoría — 2026-11-22
ReservationService existe parcialmente, sin integración MVC ni pruebas del servicio. Disponibilidad continúa siendo informativa. Hay pruebas aisladas preparadas de agenda/habilidades/ausencia y citas sintéticas, no ejecutadas. Definir tratamiento de conflictos al cambiar agenda con citas existentes antes de completar reservas.


## Ciclos de baja — 2026-11-23
AccountService retira los roles/permisos efectivos de encargado/empleado cuando no queda asignación operativa vigente; conserva usuarioroles y las asignaciones históricas. El diseño de bajas de habilidades y calendarios, coordinación con reservas y propuesta de cambios de dos triggers está en `docs/plan-bajas-logicas-2026-11-23.md`. SQL no aplicado: no mapear activo nuevo ni habilitar bajas de agenda antes de autorización y despliegue coordinado.


## Compatibilidad de lectura ensayada — 2026-11-23
AvailabilityService detecta por metadatos las ocho columnas de la propuesta de bajas. Sin columnas conserva compatibilidad actual; con las ocho filtra activo en horario de sucursal, horario laboral, turnos especiales y descansos. Un esquema parcial provoca rechazo explícito de disponibilidad. La detección se conserva solo durante la instancia scoped y presupone despliegue bajo mantenimiento. CanConfirmAsync reutiliza los mismos criterios y precio/duración reservados.
Los triggers propuestos revalidan además pendiente->confirmada y recursos principales activos. Ensayados en la base sintética, NO aplicados en bddtproy. Faltan bajas/reactivaciones de agenda con auditoría, permisos y bloqueo coordinado por empleado; no se garantizan conflictos de reactivación mediante un simple CHECK 0/1. Ver evidencia y límites en el plan de bajas.


## Integración funcional de bajas — 2026-11-23
Las asociaciones de habilidades, horarios laborales, horarios de sucursal, descansos y turnos especiales cuentan con baja/reactivación a través de LogicalDeletionService y BajasController cuando existen las ocho columnas de la migración. En la base no migrada siguen bloqueadas. Se conservan PK, fechas, horarios, referencias y auditoría; sin DELETE físico ni reasignación de IDs.
HabilidadesController.Remove utiliza el servicio; volver a asignar una habilidad retirada reactiva el mismo vínculo. Los listados operativos de habilidades y calendario excluyen bajas; la pantalla común permite revisar registros activos/inactivos autorizados. Reactivar exige los recursos principales activos. Empleado: consulta su agenda, sin administración de estados; propietario/encargado: solo recursos de sus sucursales autorizadas, comprobados con roles/permisos persistidos.
Protocolo de concurrencia: transacción ReadCommitted, bloqueo de sucursal, luego empleado (o empleados de sucursal en orden ascendente), luego recurso/cita. ReservationService usa el mismo protocolo. Serializar por sucursal es deliberadamente más conservador que solo por empleado; puede reducir paralelismo entre empleados de una misma sucursal.
Tras escribir provisionalmente un estado/edición dentro de la transacción, CalendarSafetyService verifica cobertura de citas pendientes/confirmadas futuras o todavía en curso. Usa intervalos reservados y CalendarCoversAsync; no depende de precio actual, estado actual del catálogo ni de que la hora de inicio esté en el pasado. Si falla cobertura, rollback del cambio y ningún mensaje/auditoría de éxito. No cancela ni reprograma citas automáticamente.
AgendaController y HorariosSucursalController aplican el mismo bloqueo/validación a ediciones, altas y ausencias: no se puede eludir la protección editando horarios en vez de desactivarlos. Bajas/reactivaciones exitosas registran actor, recurso, sucursal/empleado y transición. Los triggers existentes no se modificaron en este bloque.
Evidencia: 99 comprobaciones focalizadas y pruebas HTTPS, incluyendo persistencia de las ocho tablas, permisos, reintentos, moderación, historia/precios y dos carreras reales entre cambios de agenda y confirmación de reservas. No se realizó un ensayo de carga prolongado ni de escritores SQL externos.
