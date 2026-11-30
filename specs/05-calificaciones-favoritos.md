# Calificaciones y favoritos
Un usuario puede guardar barberías favoritas y dejar calificación tras servicio completado según reglas confirmadas.
Evitar valoraciones duplicadas para la misma cita si así lo define el diseño de BD; no permitir puntuar citas ajenas.
Criterios: calificaciones visibles en búsqueda; no se alteran otras cuentas.
**Pendiente:** comprobar claves y campos de tablas de citas, calificaciones y favoritos.


## Bajas y visibilidad integradas — 2026-11-23
Sobre el esquema de bajas aprobado y ensayado: favoritos.activo y calificaciones/calificacionesempleado.visible. La baja no elimina filas ni libera claves únicas. Reactivar reutiliza la misma PK y conserva puntuación, comentario, fecha y cita.
Política confirmada expresamente por el usuario: el cliente autor, el propietario y el encargado vigente de la sucursal pueden ocultar/restaurar una calificación. Motivo obligatorio, máximo 140 caracteres; actor, recurso, transición y motivo quedan auditados atómicamente. El empleado no recibe ese permiso por su rol. Un usuario con rol cliente adicional conserva sus derechos como autor. Un solo estado de visibilidad: cualquiera de los actores autorizados puede restaurar; no existe un estado separado de suspensión editorial.
Favoritos: únicamente el cliente titular retira/reactiva. La reactivación exige barbería activa. No concede al propietario permiso de modificar favoritos ajenos.
CatalogService usa calificaciones visibles para promedio Y denominador, tanto búsqueda como mapa. LogicalDeletionSchema centraliza asimismo la consulta de calificaciones de empleados visibles. No se usan las calificaciones ocultas para inferir ausencia ni se modifican las estadísticas de citas.
Interfaz común Bajas/Index y confirmación Bajas/Cambiar, con estado, nombres de sucursal/empleado, autenticación, revalidación de permisos persistidos, antiforgery, control de formulario obsoleto y auditoría sin duplicar reintentos. Es gestión de estados de registros existentes; no constituye implementación del flujo de alta de opiniones/favoritos.
