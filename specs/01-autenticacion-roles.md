# Autenticación y roles
Registrar usuarios, iniciar/cerrar sesión, recuperar acceso y administrar perfiles.
Un cliente puede pasar a propietario conservando su identidad. Rol y propiedad de cada recurso se verifican en servidor.
Contraseñas: utilizar hash seguro del framework (no texto plano ni hash casero).
Criterios de aceptación: un cliente no puede gestionar barberías ajenas; sesiones y solicitudes no autorizadas se rechazan; recuperación no revela existencia de cuentas.
**Pendiente:** contrastar nombres exactos de tablas/campos de usuarios y roles con MySQL real.

## Bloque de integración MariaDB — 2026-11-16
- Mapeo inspeccionado en docs/bddtproyMod2.sql: usuarios, roles, usuarioroles, permisos y rolpermisos. Cuatro roles: cliente, propietario, encargado y empleado. usuarios.rol es legado limitado a cliente/propietario; no usarlo para conceder permisos.
- Hashes exportados: diez bcrypt. Verificar mediante BCrypt.Net-Next, sin texto plano ni rehash automático. No alterar contrasena. Comprobar cuenta conocida localmente antes de declarar acceso real verificado.
- Cookies HttpOnly, Secure, SameSite=Lax, expiración de 30 minutos; revalidar activo, credencial, roles y permisos en cada petición. Logout solo POST con antiforgery. Limitar intentos de login y permitir únicamente ReturnUrl local.
- Perfil propio: editar nombre, apellido y teléfono con validación en servidor y auditoría atómica. No aceptar IDs, rol, activo, correo ni contraseña desde el formulario.
- Propietario: barberias.idPropietario; encargado: encargadossucursal activa con fechas vigentes en America/La_Paz; empleado: empleados.idUsuario vinculado y activo. Comprobar sucursal/barbería activa y permiso de operación, además del rol.
- Cliente consulta solo citas.idUsuario propio; empleado solo citas.idEmpleado propio dentro de su sucursal. Acceso directo por ID usa el mismo filtro y devuelve 404 si no está autorizado.
- Registro, recuperación, cambio de correo/contraseña y promoción a propietario siguen pendientes: no se considera RF01 completo. Los paneles iniciales permiten lectura de citas y sucursales, sin declarar implementado el CRUD completo.

## Aceptación del bloque
Probar con cuentas reales: credenciales válidas/incorrectas, cuenta inactiva, revocación de permisos, asignación vencida, IDs ajenos, perfil sin sobreasignación, contraseña intacta tras guardar y rollback de perfil si falla auditoría. Pruebas estáticas/HTTP sin BD no sustituyen estos casos.

## Bloque de cuentas y asignaciones
Registro público exclusivamente como cliente. Contraseña nueva de al menos 12 caracteres y máximo 72 bytes UTF-8 y confirmación; hash bcrypt coste 12. Correo único según la collation existente; duplicados y carreras deben devolver error de formulario sin modificar cuentas existentes.
El cliente puede activar su perfil de propietario conservando cliente y su identidad, según el objetivo original. Roles se obtienen por nombre, nunca por IDs fijos. No existe selector libre para asignarse encargado/empleado.
El propietario con permiso asignarEncargado administra asignaciones de encargado en sus sucursales; con administrarBarberias gestiona el vínculo de empleado de su negocio. Se requiere cuenta activa y correo exacto; no ofrecer listado global de usuarios. No trasladar ni tomar vínculos de empleados de otro propietario. Revocar una asignación significa desactivarla; los roles globales conservados no dan acceso sin vínculo activo. No permitir revocar roles de terceros sin una regla funcional explícita.
Todas las escrituras llevan antiforgery, autorización en servidor y auditoría. La promoción y las asignaciones son idempotentes y transaccionales; el perfil mantiene su lista de campos permitidos. El registro y la promoción no confirman por sí mismos identidad/correo: verificar correo y recuperación siguen pendientes para el despliegue público.
