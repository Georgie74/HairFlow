# Auditoría HairFlow — 2026-11-22

## Alcance y evidencia
Auditoría del proyecto existente; sin implementar módulos, instalar paquetes, crear/importar bases, migrar ni escribir en MariaDB. Fecha de referencia del usuario: 2026-11-22, America/La_Paz. Se revisaron AGENTS, SPEC, TASKS, las nueve especificaciones previas, configuración, 15 controladores, 9 servicios, 10 archivos ViewModels, 38 vistas, 32 modelos y 32 configuraciones EF. No hay repositorio .git en esta carpeta; no se puede acreditar historial de commits ni un diff Git.

Las evidencias de 2026-11-16 permanecen como históricas. Hoy MariaDB no resulta accesible con la configuración existente; no se confirmó su versión, esquema instalado, roles efectivos ni datos actuales. No se arrancó XAMPP ni se modificó la configuración privada para forzar las pruebas.

## Estado por módulo

| Módulo | Clasificación | Evidencia y límite |
|---|---|---|
| Estructura MVC, compilación y mapeo del SQL exportado | Terminadas y verificadas, en este alcance técnico | net10.0, Razor y runner compilan; 32 entidades, 43 FKs, tipos/PK/índices contrastados con exportación. No acredita esquema vivo. |
| Paleta y hojas globales | Terminadas y verificadas, inspección estática | Variables y layout; sin colores hex fuera de variables.css. Accesibilidad/responsive en navegador siguen pendientes. |
| Login/logout, registro, perfil y promoción | Implementadas pero pendientes de pruebas integrales | bcrypt, cookies, antiforgery, campos permitidos y transacciones; faltan login positivo y escrituras aisladas. RF01 parcial: recuperación/verificación/cambio de correo o contraseña ausentes. |
| Roles y asignaciones | Implementadas pero pendientes de pruebas integrales | Cuatro roles, permisos y alcance por propiedad/asignación vigente. Claims sin recursos no conceden administración. Revocación concurrente y sesiones reales pendientes. |
| Barberías, sucursales y servicios/ofertas | Implementadas pero pendientes de pruebas de escritura | CRUD con bajas lógicas; precios/duración por sucursal; sin pruebas aisladas ejecutadas. |
| Empleados, habilidades, horarios y disponibilidad | Parcialmente implementadas | Alta/edición/desactivación, vinculación de cuenta, habilidades, agenda, disponibilidad; sin traslados ni retirada de filas de agenda. Validaciones locales sí; CRUD no. |
| Catálogo y calificaciones agregadas de lectura | Implementadas pero pendientes de revalidación actual | Filtros/paginación reales; evidencia de lectura histórica. Hoy falla por conexión. No crea valoraciones. |
| Reservas RF07/RF08 y atención | Parcialmente implementadas | ReservationService y formularios compilados, sin controlador/vistas ni llamadas desde UI. Sin pruebas directas del servicio o concurrencia. |
| Paneles cuatro roles | Parcialmente implementadas | Listas/detalles de citas y sucursales y enlaces a gestión; no dashboards completos de todos los módulos. |
| Pagos e inventario | No implementadas como módulos funcionales | Modelos/configuraciones y triggers SQL existen; no servicios/controladores/vistas del flujo. |
| Calificar, favoritos | No implementadas | Solo entidades/mapeos y lectura de promedios en catálogo. |
| Estadísticas, predicciones y simulaciones | No implementadas | Entidades y specs generales; faltan indicadores/fórmulas aprobados, consultas y vistas. |
| Auditoría | Parcialmente implementada | Escrituras de eventos en operaciones y triggers; sin consulta/gestión autorizada de auditoría. |
| Seguridad/publicación | Parcialmente implementada | Buenas bases HTTP, bcrypt y scope; faltan pruebas autenticadas, recuperación, despliegue y revisión de soporte. |
| Leaflet / Tailwind | No implementadas | Viabilidad documentada en specs/10 y specs/11. No se instalaron. |

No se declara terminado ningún módulo de negocio completo solo por compilar.

## Pruebas realizadas ahora

| Comando/comprobación | Resultado |
|---|---|
| dotnet build tests/HairFlow.Checks -o "$env:TEMP/HairFlow-audit-20261122" --no-restore | Correcto, 0 errores/advertencias; incluye aplicación y Razor. |
| HairFlow.Checks.dll --database | Pasan 884 verificaciones locales; luego falla la conexión. Repetido fuera del sandbox con el mismo resultado. El proceso termina con excepción InvalidOperationException que envuelve MySqlException. |
| powershell.exe -NoProfile -ExecutionPolicy Bypass -File tests/Configurar-Conexion.Tests.ps1 | 38 comprobaciones correctas, User Secrets temporales, sin conexión BD. No acredita por separado el nuevo selector HairFlowTests. |
| tests/security_http.py | Correcto: 200 públicos, 302 privados, antiforgery 400, rate limit 429 y retorno externo descartado. |
| tests/employees_http.py | Pasan 5 GET privados y 5 POST anónimos rechazados; falla al exigir catálogo 200. Suite NO aprobada. |
| tests/functional_http.py | Inicio/login/registro GET 200; /Catalog devuelve 500. Suite NO aprobada; pasos posteriores no ejecutados. |
| dotnet list HairFlow.csproj package --vulnerable --include-transitive | Consulta NuGet exitosa fuera del sandbox: sin vulnerabilidades reportadas por la fuente actual. No demuestra ausencia de vulnerabilidades ni soporte vigente. |
| Inspección SQL de pruebas | 32 CREATE TABLE, 43 FK, 10 CREATE TRIGGER; solo INSERT de catálogos roles/permisos/rolpermisos fuera de cuerpos de triggers. No se ejecutó. |

Servidor propio temporal HTTPS 7243/HTTP 5243 detenido al terminar. Certificado omitido únicamente por los clientes de pruebas localhost; confianza del navegador no certificada. No se ejecutó --crud, ni importación, ni pruebas de login válidas con datos reales.

## Dependencias y configuración
- SDK detectado 10.0.401; TargetFramework net10.0.
- Pomelo.EntityFrameworkCore.MySql 9.0.0; EF Core/Relational/Abstractions/Analyzers 9.0.0 transitivos. .NET 10 no implica EF Core 10.
- MySqlConnector 2.6.1; BCrypt.Net-Next 4.0.3.
- Node v24.15.0 y npm 11.12.1 disponibles; no package.json ni Tailwind/Leaflet instalados en el proyecto.
- MariaDB 10.4.32 está fijado en Program y declarado por el SQL; no confirmado en servidor hoy.
- appsettings sin cadenas de conexión; UserSecrets HairFlow presente, HairFlowTests ausente; sin overrides ConnectionStrings__HairFlow/Tests en el entorno inspeccionado. No se mostraron valores.
- Sin global.json ni packages.lock.json: falta fijar toolchain/restauración para reproducibilidad.
- Pomelo 9 compila con este stack. No actualizar EF a otra major sin comprobar proveedor y pruebas. El repositorio oficial actual remite versiones posteriores a otro proveedor: requiere decisión explícita, no cambio automático.
- EF9 dejó de recibir soporte el 2026-11-10 según Microsoft; MariaDB 10.4 terminó mantenimiento comunitario en junio 2024. Planificar una combinación soportada antes de publicación, con backup, autorización y pruebas, conservando por ahora el stack solicitado.

Fuentes: [Pomelo](https://github.com/PomeloFoundation/Pomelo.EntityFrameworkCore.MySql), [soporte EF9](https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-9.0/whatsnew), [MariaDB](https://mariadb.org/about/).

## Mapeo y relaciones
32 modelos y configuraciones explícitas, sin propiedades sombra, 43 FKs y DeleteBehavior.Restrict contrastados por el runner. Relaciones: usuarios ↔ roles ↔ permisos mediante tablas puente; propietario → barberías → sucursales; servicios de barbería → sucursalservicios; empleados → sucursal y opcional usuario; habilidades por puente; horarios/descansos/ausencias/turnos por empleado. Citas → usuario, empleado y oferta de sucursal; atención única por cita; historial/solicitudes/pagos/calificaciones referencian citas. Inventario → sucursal/producto con movimientos; estadísticas por sucursal.

Los modelos no ejecutan DDL. Motor, collation, defaults, CHECK y definiciones de triggers del servidor deben contrastarse cuando vuelva a estar accesible; las 884 comprobaciones no certifican todos ellos. Varias tablas del dump omiten ENGINE y dependen del motor predeterminado; confirmar InnoDB antes de ensayar transacciones. Hay referencias de triggers con distinta capitalización (por ejemplo historialEstadosCita/turnosEspeciales frente a tablas minúsculas), riesgo de despliegue Linux.

## Roles y permisos definidos en el SQL

| Rol | Permisos del catálogo |
|---|---|
| cliente | reservarCitas |
| propietario | administrarBarberias, administrarSucursal, registrarPagos, gestionarInventario, verReportes, asignarEncargado |
| encargado | administrarSucursal, registrarPagos, gestionarInventario, verReportes |
| empleado | verMisTurnos |

AccountService resuelve joins, no usa usuarios.rol legado para conceder permisos. SessionEvents revalida cuenta activa, huella de contraseña y claims. ManagementAccess administra recursos propios/asignados; ResourceAccessService limita lectura operativa a sucursales/negocios activos. Las diferencias de alcance para propietario sobre recursos inactivos permiten mantenimiento y deben mantenerse explícitas. Permisos de pagos/inventario/reportes están definidos, pero sus módulos no existen. Una cuenta puede tener varios roles: probar la unión legítima de permisos, no asumir un único rol.

El empleado registra atención en el servicio parcial usando verMisTurnos y pertenencia, porque no existe permiso específico de atención; confirmar esa política con el docente. La matriz efectiva del servidor no se verificó hoy. Evidencia anterior: cero usuarios asignados a empleado; no se presupone que siga igual.

## Hallazgos por gravedad

### Alta: impiden certificar publicación o reservas
1. No hay entorno de escritura autorizado/configurado; concurrencia, rollback, login positivo, cookies autenticadas y precios históricos no están acreditados.
2. Reservas inaccesibles desde MVC: falta controlador, vistas, filtro operativo e integración catálogo/paneles; reprogramación figura en spec pero no existe en servicio.
3. Datos identificativos y hashes están presentes en docs/bddtproyMod2.sql. No se observó exposición pública, pero no debe publicarse ese dump ni copiarse a pruebas. Falta separar respaldo privado y esquema sanitizado antes de compartir el repositorio; no se borró el archivo.
4. Dependencias/servidor con ciclos de soporte terminados (EF9, MariaDB10.4). La auditoría NuGet limpia no resuelve ese riesgo.
5. Confirmar una cita pendiente solo cambia estado; no reconsulta disponibilidad. El trigger valida agenda al cambiar horario/recurso o reabrir cancelada, no al pasar pendiente a confirmada. Tras editar agenda/ausencias podría confirmarse una cita ya incompatible. Reproducir en base aislada y corregir antes de exponer el endpoint.

### Media: correcciones concretas y verificables
6. ReservationAction.Motivo admite 255 caracteres; citas.motivoCancelacion, historial.motivo y atenciones.observacion son varchar(200). Con 201–255 puede fallar escritura/truncarse según SQL_MODE; ajustar al menor límite sin alterar esquema.
7. Caída de MariaDB produce InvalidOperationException envolviendo MySqlException; el filtro de errores de Program y el runner no capturan ese caso. Observado /Catalog 500 y runner abortado, aunque se pretendía mensaje de servicio no disponible. No se filtró una cadena de conexión al navegador en estas pruebas.
8. Triggers SQL dependen de nombres no uniformes en mayúsculas y motor por defecto en algunas tablas. Validar plataforma destino sin modificar tablas en esta fase.
9. Agenda permite cambios retroactivos y ausencias que afectan citas vigentes sin reprogramarlas ni advertir conflictos; conserva citas pero puede dejar inconsistencias operativas. Faltan regla de conflictos y pruebas de edición simultánea agenda/reserva.
10. OfertaForm admite duración hasta int.MaxValue, mientras AvailabilityService descarta >=1440 minutos. Homogeneizar requisito de duración y mensaje de validación; no inventar soporte nocturno.
11. SucursalForm valida rangos por separado, pero acepta solo una coordenada. Exigir ambas o ninguna al integrar mapa; no convertir null en (0,0).
12. Publicación aún sin configuración documentada de proxy confiable, forwarded headers, AllowedHosts específico, persistencia de Data Protection, cuenta BD con privilegio mínimo, backups/restauración y límites distribuidos. El rate limiter actual es local por IP y comparte login/registro.
13. Preparar casos de fechas mínimas/inválidas en AssignmentForm (Required sobre DateOnly no valida rango SQL), conflictos/deadlocks en promoción y mensajes sin detalles internos.

### Baja / mantenibilidad y documentación
14. Reglas de ámbito de empleado repetidas en Agenda, Habilidades, Empleados, Availability y servicios de acceso: extraer cuidadosamente después de fijar pruebas. Formateo comprimido dificulta revisión; no se justifica reescritura masiva.
15. Varias especificaciones todavía describían registro/promoción/mapeo como inexistentes aunque hay código; corrección documental separa implementación de aceptación.
16. Sin prueba visual integral, contraste calculado no certifica WCAG ni navegación teclado/móvil. No se ha verificado Leaflet con la CSP real.

## Reservas: lo que sí existe y lo que falta
ReservationService está registrado por DI. CreateAsync valida rol+permiso, ids, recurso activo y disponibilidad; abre Serializable, bloquea empleado y oferta con FOR UPDATE, captura precio/duración del servidor, crea cita pendiente y solicitud reservada; registra sinCupo para selección válida no disponible. ActAsync controla propiedad/gestión/empleado, transiciones y atención; cancelar exige motivo y futuro sin atención. Completar exige atención abierta. Los triggers generan historia y se completa su actor; no se agrega una segunda fila de historia desde el servicio.

No hay llamadas desde controladores, vistas de reservas, reprogramación, API de filtros ni pantalla de historial/solicitudes. No existen tests que invoquen ReservationService. CrudChecks sí prepara citas sintéticas y prueba precio histórico/disponibilidad, pero escribe entidades directamente: no acredita el servicio ni dos peticiones simultáneas. Bloqueo y aislamiento son diseño inspeccionado, no garantía empírica. Todo escritor de citas debe seguir el mismo protocolo; triggers sin ese bloqueo no demuestran exclusión ante otros clientes SQL.

El estado pendiente pertenece a citas; solicitudesreserva solo admite reservada/sinCupo/abandonada y no guarda horario/servicio/empleado. Compatibilidad por habilidad con un servicio no es representable con las relaciones actuales; usar pertenencia/activo, sin inventar FK o comparar nombres.

## Orden recomendado
1. Recuperar conectividad local y robustecer manejo de indisponibilidad; revisar el esquema vivo en solo lectura.
2. Revisar SQL sanitizado y obtener autorización explícita para base aislada; configurar HairFlowTests con cuenta restringida. Mantener la negativa previa a crear/importar mientras no cambie.
3. Ejecutar CRUD/login/roles previos y corregir defectos; añadir pruebas de ReservationService, carreras, conservación de precio, historia, cancelación y atención.
4. Corregir y terminar reservas MVC, reprogramación y paneles de solicitudes; cerrar aceptación antes de anunciar reservas operativas.
5. Incorporar Leaflet sobre coordenadas existentes; integrar enlace real de reservas. Evaluar Tailwind en una vista acotada con regresión visual.
6. Pagos e inventario; calificaciones y favoritos; auditoría consultable; estadísticas/modelos aprobados y paneles completos.
7. Revisar soporte/dependencias para publicación; pruebas de seguridad y accesibilidad, backups/restauración, despliegue de ensayo y guion de presentación con datos sintéticos aislados.
