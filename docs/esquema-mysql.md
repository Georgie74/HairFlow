# Esquema MariaDB inspeccionado

Fuente provisional: `docs/bddtproyMod2.sql` (la ruta docs/base-datos no existe). Base `bddtproy`, exportación MariaDB 10.4.32. 32 tablas, 43 FKs, 10 triggers. Archivo leído, nunca ejecutado. Pendiente contrastar SHOW CREATE TABLE con servidor real.

## Diccionario y relaciones

### atencionescita → AtencionCita
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idAtencion | int(11) | No |
| idCita | int(11) | No |
| inicioReal | datetime | No |
| finReal | datetime | Sí |
| observacion | varchar(200) | Sí |
PK autoincremental: `idAtencion`.
- FK `idCita` → `citas.idCita` (1:1); sin cascada declarada.

### auditoria → Auditoria
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idAuditoria | int(11) | No |
| idUsuario | int(11) | Sí |
| tabla | varchar(60) | No |
| accion | varchar(30) | No |
| detalle | varchar(255) | Sí |
| fecha | datetime | No |
PK autoincremental: `idAuditoria`.
- FK `idUsuario` → `usuarios.idUsuario` (N:1); sin cascada declarada.

### ausenciasempleado → AusenciaEmpleado
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idAusencia | int(11) | No |
| idEmpleado | int(11) | No |
| fechaInicio | date | No |
| fechaFin | date | No |
| motivo | varchar(150) | No |
| estado | enum('pendiente','aprobada','rechazada') | No |
PK autoincremental: `idAusencia`.
- FK `idEmpleado` → `empleados.idEmpleado` (N:1); sin cascada declarada.

### barberias → Barberia
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idBarberia | int(11) | No |
| idPropietario | int(11) | No |
| nombre | varchar(100) | No |
| descripcion | varchar(255) | Sí |
| fechaRegistro | datetime | Sí |
| activo | tinyint(1) | No |
PK autoincremental: `idBarberia`.
- FK `idPropietario` → `usuarios.idUsuario` (N:1); sin cascada declarada.

### calificaciones → Calificacion
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idCalificacion | int(11) | No |
| idCita | int(11) | No |
| puntuacion | tinyint(4) | No |
| comentario | varchar(500) | Sí |
| fechaCalificacion | datetime | Sí |
PK autoincremental: `idCalificacion`.
- FK `idCita` → `citas.idCita` (1:1); sin cascada declarada.

### calificacionesempleado → CalificacionEmpleado
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idCalificacionEmpleado | int(11) | No |
| idCita | int(11) | No |
| puntuacion | tinyint(4) | No |
| comentario | varchar(500) | Sí |
| fechaCalificacion | datetime | Sí |
PK autoincremental: `idCalificacionEmpleado`.
- FK `idCita` → `citas.idCita` (1:1); sin cascada declarada.

### citas → Cita
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idCita | int(11) | No |
| idUsuario | int(11) | No |
| idSucursalServicio | int(11) | No |
| idEmpleado | int(11) | No |
| fecha | date | No |
| horaInicio | time | No |
| horaFin | time | No |
| precioReservado | decimal(10,2) | No |
| estado | enum('pendiente','confirmada','completada','cancelada') | No |
| fechaCreacion | datetime | Sí |
| fechaCancelacion | datetime | Sí |
| motivoCancelacion | varchar(200) | Sí |
PK autoincremental: `idCita`.
- FK `idUsuario` → `usuarios.idUsuario` (N:1); sin cascada declarada.
- FK `idSucursalServicio` → `sucursalservicios.idSucursalServicio` (N:1); sin cascada declarada.
- FK `idEmpleado` → `empleados.idEmpleado` (N:1); sin cascada declarada.

### descansosempleado → DescansoEmpleado
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idDescanso | int(11) | No |
| idEmpleado | int(11) | No |
| fecha | date | No |
| horaInicio | time | No |
| horaFin | time | No |
PK autoincremental: `idDescanso`.
- FK `idEmpleado` → `empleados.idEmpleado` (N:1); sin cascada declarada.

### empleadohabilidades → EmpleadoHabilidad
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idEmpleadoHabilidad | int(11) | No |
| idEmpleado | int(11) | No |
| idHabilidad | int(11) | No |
PK autoincremental: `idEmpleadoHabilidad`.
- FK `idEmpleado` → `empleados.idEmpleado` (N:1); sin cascada declarada.
- FK `idHabilidad` → `habilidades.idHabilidad` (N:1); sin cascada declarada.

### empleados → Empleado
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idEmpleado | int(11) | No |
| idSucursal | int(11) | No |
| nombre | varchar(80) | No |
| apellido | varchar(80) | No |
| especialidad | varchar(100) | Sí |
| telefono | varchar(20) | Sí |
| activo | tinyint(1) | No |
| idUsuario | int(11) | Sí |
PK autoincremental: `idEmpleado`.
- FK `idSucursal` → `sucursales.idSucursal` (N:1); sin cascada declarada.
- FK `idUsuario` → `usuarios.idUsuario` (1:1); sin cascada declarada.

### encargadossucursal → EncargadoSucursal
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idEncargadoSucursal | int(11) | No |
| idUsuario | int(11) | No |
| idSucursal | int(11) | No |
| fechaInicio | date | No |
| fechaFin | date | Sí |
| activo | tinyint(1) | No |
PK autoincremental: `idEncargadoSucursal`.
- FK `idUsuario` → `usuarios.idUsuario` (N:1); sin cascada declarada.
- FK `idSucursal` → `sucursales.idSucursal` (N:1); sin cascada declarada.

### favoritos → Favorito
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idFavorito | int(11) | No |
| idUsuario | int(11) | No |
| idBarberia | int(11) | No |
PK autoincremental: `idFavorito`.
- FK `idUsuario` → `usuarios.idUsuario` (N:1); sin cascada declarada.
- FK `idBarberia` → `barberias.idBarberia` (N:1); sin cascada declarada.

### habilidades → Habilidad
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idHabilidad | int(11) | No |
| nombre | varchar(80) | No |
PK autoincremental: `idHabilidad`.

### historialestadoscita → HistorialEstadoCita
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idHistorial | int(11) | No |
| idCita | int(11) | No |
| estadoAnterior | varchar(20) | Sí |
| estadoNuevo | varchar(20) | No |
| idUsuarioCambio | int(11) | Sí |
| fechaCambio | datetime | No |
| motivo | varchar(200) | Sí |
PK autoincremental: `idHistorial`.
- FK `idCita` → `citas.idCita` (N:1); sin cascada declarada.
- FK `idUsuarioCambio` → `usuarios.idUsuario` (N:1); sin cascada declarada.

### horarioempleado → HorarioEmpleado
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idHorarioEmpleado | int(11) | No |
| idEmpleado | int(11) | No |
| diaSemana | tinyint(4) | No |
| horaInicio | time | No |
| horaFin | time | No |
PK autoincremental: `idHorarioEmpleado`.
- FK `idEmpleado` → `empleados.idEmpleado` (N:1); sin cascada declarada.

### horariossucursal → HorarioSucursal
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idHorario | int(11) | No |
| idSucursal | int(11) | No |
| diaSemana | tinyint(4) | No |
| horaApertura | time | No |
| horaCierre | time | No |
PK autoincremental: `idHorario`.
- FK `idSucursal` → `sucursales.idSucursal` (N:1); sin cascada declarada.

### inventario → Inventario
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idInventario | int(11) | No |
| idSucursal | int(11) | No |
| idProducto | int(11) | No |
| stock | int(11) | No |
| stockMinimo | int(11) | No |
PK autoincremental: `idInventario`.
- FK `idSucursal` → `sucursales.idSucursal` (N:1); sin cascada declarada.
- FK `idProducto` → `productos.idProducto` (N:1); sin cascada declarada.

### movimientosinventario → MovimientoInventario
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idMovimiento | int(11) | No |
| idInventario | int(11) | No |
| tipo | enum('entrada','salida') | No |
| cantidad | int(11) | No |
| motivo | varchar(150) | Sí |
| fecha | datetime | No |
| idUsuario | int(11) | Sí |
PK autoincremental: `idMovimiento`.
- FK `idInventario` → `inventario.idInventario` (N:1); sin cascada declarada.
- FK `idUsuario` → `usuarios.idUsuario` (N:1); sin cascada declarada.

### pagos → Pago
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idPago | int(11) | No |
| idCita | int(11) | No |
| monto | decimal(10,2) | No |
| metodoPago | enum('efectivo','qr','transferencia') | No |
| estado | enum('pendiente','confirmado','anulado','devuelto') | No |
| referencia | varchar(100) | Sí |
| fechaPago | datetime | No |
PK autoincremental: `idPago`.
- FK `idCita` → `citas.idCita` (N:1); sin cascada declarada.

### permisos → Permiso
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idPermiso | int(11) | No |
| nombre | varchar(80) | No |
| descripcion | varchar(200) | Sí |
PK autoincremental: `idPermiso`.

### predicciones → Prediccion
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idPrediccion | int(11) | No |
| idSucursal | int(11) | No |
| metodo | enum('binomial','poisson','regresionLineal','empirica') | No |
| indicador | varchar(60) | No |
| fechaCalculo | datetime | No |
| periodoInicio | date | No |
| periodoFin | date | No |
| valorEstimado | decimal(12,4) | No |
| valorReal | decimal(12,4) | Sí |
| parametros | text | Sí |
| interpretacion | varchar(500) | Sí |
PK autoincremental: `idPrediccion`.
- FK `idSucursal` → `sucursales.idSucursal` (N:1); sin cascada declarada.

### productos → Producto
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idProducto | int(11) | No |
| idBarberia | int(11) | No |
| nombre | varchar(100) | No |
| unidad | varchar(30) | No |
| activo | tinyint(1) | No |
PK autoincremental: `idProducto`.
- FK `idBarberia` → `barberias.idBarberia` (N:1); sin cascada declarada.

### roles → Rol
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idRol | int(11) | No |
| nombre | varchar(40) | No |
PK autoincremental: `idRol`.

### rolpermisos → RolPermiso
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idRolPermiso | int(11) | No |
| idRol | int(11) | No |
| idPermiso | int(11) | No |
PK autoincremental: `idRolPermiso`.
- FK `idRol` → `roles.idRol` (N:1); sin cascada declarada.
- FK `idPermiso` → `permisos.idPermiso` (N:1); sin cascada declarada.

### servicios → Servicio
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idServicio | int(11) | No |
| idBarberia | int(11) | No |
| nombre | varchar(100) | No |
| descripcion | varchar(255) | Sí |
| activo | tinyint(1) | No |
PK autoincremental: `idServicio`.
- FK `idBarberia` → `barberias.idBarberia` (N:1); sin cascada declarada.

### simulaciones → Simulacion
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idSimulacion | int(11) | No |
| idUsuario | int(11) | No |
| idSucursal | int(11) | No |
| metodo | varchar(50) | No |
| parametros | text | No |
| resultado | decimal(12,4) | No |
| fechaSimulacion | datetime | No |
PK autoincremental: `idSimulacion`.
- FK `idUsuario` → `usuarios.idUsuario` (N:1); sin cascada declarada.
- FK `idSucursal` → `sucursales.idSucursal` (N:1); sin cascada declarada.

### solicitudesreserva → SolicitudReserva
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idSolicitud | int(11) | No |
| idUsuario | int(11) | Sí |
| idSucursal | int(11) | No |
| fechaSolicitud | datetime | No |
| resultado | enum('reservada','sinCupo','abandonada') | No |
| idCita | int(11) | Sí |
PK autoincremental: `idSolicitud`.
- FK `idUsuario` → `usuarios.idUsuario` (N:1); sin cascada declarada.
- FK `idSucursal` → `sucursales.idSucursal` (N:1); sin cascada declarada.
- FK `idCita` → `citas.idCita` (N:1); sin cascada declarada.

### sucursales → Sucursal
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idSucursal | int(11) | No |
| idBarberia | int(11) | No |
| nombre | varchar(100) | No |
| direccion | varchar(200) | No |
| zona | varchar(100) | Sí |
| ciudad | varchar(80) | No |
| latitud | decimal(10,7) | Sí |
| longitud | decimal(10,7) | Sí |
| telefono | varchar(20) | Sí |
| activo | tinyint(1) | No |
PK autoincremental: `idSucursal`.
- FK `idBarberia` → `barberias.idBarberia` (N:1); sin cascada declarada.

### sucursalservicios → SucursalServicio
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idSucursalServicio | int(11) | No |
| idSucursal | int(11) | No |
| idServicio | int(11) | No |
| precio | decimal(10,2) | No |
| duracionMinutos | int(11) | No |
| activo | tinyint(1) | No |
PK autoincremental: `idSucursalServicio`.
- FK `idSucursal` → `sucursales.idSucursal` (N:1); sin cascada declarada.
- FK `idServicio` → `servicios.idServicio` (N:1); sin cascada declarada.

### turnosespeciales → TurnoEspecial
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idTurnoEspecial | int(11) | No |
| idEmpleado | int(11) | No |
| fecha | date | No |
| horaInicio | time | No |
| horaFin | time | No |
PK autoincremental: `idTurnoEspecial`.
- FK `idEmpleado` → `empleados.idEmpleado` (N:1); sin cascada declarada.

### usuarioroles → UsuarioRol
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idUsuarioRol | int(11) | No |
| idUsuario | int(11) | No |
| idRol | int(11) | No |
PK autoincremental: `idUsuarioRol`.
- FK `idUsuario` → `usuarios.idUsuario` (N:1); sin cascada declarada.
- FK `idRol` → `roles.idRol` (N:1); sin cascada declarada.

### usuarios → Usuario
| Columna | Tipo SQL | Nullable |
|---|---|---|
| idUsuario | int(11) | No |
| nombre | varchar(80) | No |
| apellido | varchar(80) | No |
| correo | varchar(120) | No |
| telefono | varchar(20) | Sí |
| contrasena | varchar(255) | No |
| rol | enum('cliente','propietario') | No |
| fechaRegistro | datetime | Sí |
| activo | tinyint(1) | No |
PK autoincremental: `idUsuario`.

## Hallazgos y límites
- usuarios.rol solo contiene cliente/propietario; roles + usuarioroles contienen los cuatro roles. No crear administrador ni asignar roles por ID fijo.
- empleados.idUsuario es nullable y ?nico: empleados sin cuenta no pueden iniciar sesión como empleados.
- encargadossucursal exige vínculo activo y fecha de vigencia; barberias.idPropietario define propiedad.
- 10 contraseñas exportadas con formato bcrypt; valores y datos personales no se reproducen en documentación. Validación real con cuenta conocida pendiente; no se sobreescriben hashes.
- Triggers comprueban citas, pagos, calificaciones de empleado y movimientos; no duplicar sus escrituras de historial o stock. Los COUNT previos no demuestran exclusión bajo concurrencia; se requieren pruebas y bloqueo transaccional al desarrollar esos módulos.
- No aparecen CHECK declarados en la exportación: validar rangos en servidor; no inferir restricciones ausentes.
- Referencias de triggers mezclan mayúsculas/minúsculas (p. ej. turnosEspeciales): comprobar lower_case_table_names antes de despliegue fuera de Windows.
- Varias sentencias CREATE no especifican ENGINE/charset: contrastar metadatos reales. El mapeo usa la collation predominante de la exportación, pendiente confirmar para esas tablas.
- Fechas DATE → DateOnly; TIME → TimeSpan; tinyint(4) → sbyte; tinyint(1) → bool; DECIMAL → decimal con precisión exacta; ENUM → string con tipo SQL explícito.
- No se importan INSERT, no se generan migraciones ni se ejecutan cambios de estructura.

## Proveedor
Pomelo.EntityFrameworkCore.MySql 9.0.0 / EF Core 9 sobre net10.0. Compatibilidad .NET 8+ declarada por https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql ; MariaDB 10.4 no pertenece a su matriz CI actual. Versión de servidor fijada explícitamente a 10.4.32, sin AutoDetect ni conexiones de inicio. Validación contra servidor pendiente.
