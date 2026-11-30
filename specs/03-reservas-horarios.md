# Reservas y horarios
El cliente selecciona sucursal, servicio, barbero, fecha y franja horaria disponible. Estados y transiciones deben concordar con MySQL.
Rechazar citas fuera de horario, ausencias, turnos no válidos y franjas ocupadas. Evitar solapamientos incluso ante dos solicitudes simultáneas, utilizando mecanismo transaccional/serialización apropiado en la BD real.
Permitir cambios, cancelaciones, confirmaciones y finalización de acuerdo a permisos.
Criterios: dos usuarios no pueden reservar el mismo barbero en horarios superpuestos; historial consistente tras cancelar/modificar; precios reservados no se alteran arbitrariamente.
**Pendiente:** confirmar estados y restricciones exactas del esquema existente.

## Contrato de implementación
- Estados SQL: pendiente, confirmada, completada, cancelada. Nueva cita pendiente bloquea su intervalo; crea solicitudesreserva(resultado=reservada,idCita). No existe solicitud pendiente independiente con campos de fecha/empleado/servicio.
- Cliente con reservarCitas: crea y consulta propias; cancela pendiente/confirmada futura sin atención iniciada, con motivo. No se acepta precio ni idUsuario del navegador.
- Propietario/encargado con alcance vigente: confirma pendiente futura; rechaza pendiente mediante cancelada con motivo; cancela confirmada futura sin atención. No reapertura de canceladas ni cambios sobre completadas. Se muestra filtro por fecha, empleado y estado e historial por cita autorizada.
- Empleado con verMisTurnos: consulta exclusivamente propias; inicia confirmada el mismo día y desde la hora prevista, sin otra atención abierta. Finaliza una atención abierta y completa cita atómicamente. No introduce tiempos desde navegador. Administración no puede inventar una finalización sin atención.
- Hora local America/La_Paz. Cancelaciones permitidas antes del inicio previsto; no se inventa plazo comercial adicional. Estas reglas conservadoras hacen explícitos los casos antes no definidos; cualquier ampliación requiere actualizar esta especificación.
- Compatibilidad servicio/empleado: activos, misma sucursal y servicio de la misma barbería; sin relación habilidad-servicio en SQL no se inventa correspondencia por texto.
- Reutilizar AvailabilityService; transacción Serializable con SELECT FOR UPDATE del empleado antes de consultar disponibilidad, bloquear oferta y leer precio/duración vigentes. Todos los escritores de reservas de HairFlow deben usar este servicio. SQL externo que eluda este protocolo no queda protegido por él.
- Reprogramación: cliente o administración pueden cambiar fecha/hora de cita pendiente/confirmada futura sin atención, conservando empleado, servicio, duración y precio originales; vuelve a pendiente para revisión. Revalidar disponibilidad excluyendo solo esa cita. Registrar auditoría aun si no cambia estado. No modificar citas históricas ni copiar precios nuevos a citas existentes.
- Triggers conservan validaciones e historial; completar IdUsuarioCambio del evento generado sin duplicarlo. Atenciones, estado, solicitud y auditoría se guardan en la misma transacción cuando corresponda. Manejar conflictos de negocio/deadlock sin exponer SQL.
- sinCupo solo tras intentar un recurso válido en fecha futura. No registrar navegación como abandono. Las solicitudes rechazadas conservan resultado reservado porque ya generaron cita; rechazo visible como cita cancelada y motivo.
- Aceptación: escritura aislada, dos contextos concurrentes/mismo empleado, límites/descansos/ausencias, propiedad, historia/precios, tiempos reales y antiforgery. Compilación y lecturas no acreditan esos escenarios.

## Auditoría de implementación — 2026-11-22
Contrato anterior define objetivo, no evidencia de finalización. Existen ReservationService y ReservationForms registrados/compilados; faltan controlador, vistas, filtros y reprogramación. Ninguna prueba invoca ReservationService ni simula carreras con dos contextos. Motivo acepta 255 y SQL 200; confirmar no revalida agenda. Corregir y probar en base aislada antes de habilitar flujos. No se ejecutaron escrituras.

## Correcciones de integración posteriores a auditoría
Motivo limitado a 200 caracteres. Confirmar revalida AvailabilityService dentro del bloqueo/transacción, excluyendo solo su propia cita y usando su duración reservada aunque la oferta haya cambiado. Compilado y validaciones locales probadas; aceptación con BD pendiente. ReservationChecks prepara carrera entre dos clientes/contextos, confirmación, descanso/ausencia, precio/duración, cancelación y atención. No ejecutado; controlador/vistas/reprogramación aún pendientes.
