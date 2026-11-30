# Barberías, sucursales, empleados y servicios
Permitir gestión de múltiples barberías y sucursales bajo los permisos definidos. Incorporar empleados, especialidades, servicios, precios y duración según sucursal.
Búsqueda por ubicación, servicios y calificación. Validar pertenencia a sucursal antes de editar.
Criterios: solo el responsable autorizado modifica datos; cada servicio de una reserva corresponde a la sucursal; no se mezclan datos entre propietarios.
**Pendiente:** mapear columnas reales de MySQL y definir campos de ubicación disponibles.

## Bloque de gestión y catálogo
Propietario: crear, listar, editar y activar/desactivar sus barberías, sucursales y servicios. Encargado: editar datos de sucursal asignada vigente y ofertas precio/duración; no cambiar propiedad, barbería matriz ni crear negocios/sucursales de otro propietario. Empleado y cliente no administran catálogo.
Servicios globales pertenecen a barbería; ofertas pertenecen a sucursal y servicio de esa misma barbería. Precio decimal no negativo, máximo 99999999.99 y dos decimales; duración positiva. Cambiar la oferta no modifica citas.precioReservado. Evitar ofertas duplicadas con la clave única existente. Desactivación sin eliminación física ni cascadas, con acción reversible y confirmación explícita en formulario.
Búsqueda pública de negocios activos por nombre, ciudad/zona/dirección, servicio y calificación mínima; mostrar solo sucursales/ofertas/servicios activos. Calificación calculada desde calificaciones -> citas -> sucursalservicios -> sucursales, sin duplicar votos al unir servicios. Mostrar ausencia de valoraciones, nunca una puntuación inventada. Paginación y validación de filtros en servidor.
Criterios: dos propietarios no acceden al negocio del otro; encargado con asignación vencida no escribe; servicio de otra barbería se rechaza; validaciones mantienen datos y mensajes; cambios se auditan. Verificar CRUD en esquema aislado existente antes de marcar módulo completo.
