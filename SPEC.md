# HairFlow — Especificación general v1

## Objetivo
Construir un sistema web completo de gestión de barberías con múltiples sucursales, reservas, pagos, inventario, estadísticas y controles de seguridad, integrando Programación, Base de Datos y Probabilidad/Estadística.

## Tecnología
C#; ASP.NET Core MVC .NET 10; Razor; MySQL en XAMPP. EF Core 9 con Pomelo 9 y MySqlConnector 2.6.1 sobre net10.0; MariaDB 10.4.32. Conexión y consultas de lectura reales verificadas; escrituras pendientes de prueba aislada.

## Actores
Cliente, propietario, encargado y empleado/barbero: los cuatro roles existentes del SQL inspeccionado. No existe un rol administrador en esta base; las referencias anteriores a ese panel quedan pendientes de definición, sin crear un quinto rol. Un cliente puede convertirse en propietario sin duplicar su cuenta; el flujo de promoción está implementado, pendiente de pruebas de escritura aisladas. Roles y permisos se resuelven mediante roles, usuarioroles, permisos y rolpermisos, junto con propiedad y asignación vigente por recurso.

## Alcance obligatorio (sin recortes)
RF01 Autenticación, perfiles y recuperación de acceso.
RF02 Roles, permisos y separación por propietario/sucursal.
RF03 Barberías y sucursales, creación y administración.
RF04 Empleados, competencias, turnos, ausencias y disponibilidad.
RF05 Servicios, duración, precios y servicios por sucursal.
RF06 Búsqueda de barberías por ubicación, calificación y servicios.
RF07 Reservas: crear, consultar, modificar, cancelar, confirmar y completar.
RF08 Evitar solapamiento de citas y reservas fuera de horarios.
RF09 Pagos, comprobantes e historial.
RF10 Calificaciones de barberos/sucursales y favoritos.
RF11 Inventario, existencias y movimientos.
RF12 Paneles por tipo de usuario.
RF13 Estadísticas descriptivas y modelos acordados con Prob/Est.
RF14 Auditoría y trazabilidad de modificaciones importantes.
RF15 Seguridad, control de acceso y pruebas automatizadas.
RF16 Identidad visual «Elegante oscuro», componentes compartidos, diseño responsive y accesibilidad conforme a `specs/08-diseno-interfaz.md`.

## Diseño visual obligatorio
- Fondo #151515, dorado #C6A667 para acciones principales, enlaces destacados y elementos activos, texto #FFFFFF y superficies secundarias #303030.
- Botones principales dorados con texto oscuro; paneles y formularios oscuros, con texto legible y foco visible.
- Variables en `wwwroot/css/variables.css`, componentes en `wwwroot/css/site.css` e integración en `Views/Shared/_Layout.cshtml`.
- Aplicar a inicio, acceso y registro, perfiles, cliente, propietario, encargado, empleado, administrador, barberías, sucursales, reservas, servicios, pagos, inventario, calificaciones, favoritos, estadísticas y auditoría.
- Incluir estados interactivos, error, confirmación, vacío y carga, navegación clara y adaptación a computadora, tablet y celular.
- El panel de encargado usa los permisos de rolpermisos y la asignación activa y vigente de encargadossucursal. El diseño no concede permisos.
- Requisitos obligatorios en todos los prompts posteriores. Complementan RF01–RF15 sin reemplazarlos; cada módulo valida su interfaz al implementarse.

## Restricciones de integración
- La BD existente es la fuente de verdad del esquema. Se inspeccionó `docs/bddtproyMod2.sql` (32 tablas, MariaDB 10.4.32); la ruta solicitada `docs/base-datos/` no existe. Su correspondencia con el servidor real queda pendiente de consultas de solo lectura.
- No usar SQLite del ejemplo de clase.
- No usar datos en memoria como almacenamiento definitivo.
- No se permite pérdida de registros existentes.
- Cada módulo debe tener criterios de aceptación y pruebas antes de considerarse terminado.

## Documentación por módulo
Ver `specs/`. Los detalles de campos, FKs y restricciones se completarán al recibir la exportación vigente de la BD.


## Estado auditado y decisiones docentes — 2026-11-22
La clasificación vigente está en docs/auditoria-2026-11-22.md y TASKS.md. No confundir entidades mapeadas con módulos funcionales: reservas solo tiene servicio parcial, y pagos/inventario/calificaciones/favoritos/estadísticas carecen de flujo MVC completo. Las verificaciones históricas no sustituyen pruebas actuales; hoy MariaDB no fue accesible.

Leaflet es la herramienta aprobada para el mapa (specs/10-mapa-leaflet.md); se usarán las coordenadas existentes de sucursales, sin cambios de esquema. Tailwind CSS se evaluará de forma incremental con compilación local, prefijo y sin reset global (specs/11-tailwind-css.md), conservando Razor, variables.css, site.css y la identidad visual. Ambos pendientes de implementación y aceptación.

El SQL exportado y los 32 modelos/43 relaciones están contrastados localmente; falta verificar metadatos completos del servidor vivo. No existe quinto rol administrador: las menciones visuales históricas no autorizan crearlo. Recuperación de acceso, publicación y aceptación integral siguen abiertas.

## Requisitos conservados para entrega completa
Además de RF01–RF16: Leaflet/búsqueda geográfica; evaluación de Tailwind compatible con Razor; pagos e inventario; comprobante interno PDF enviado al correo registrado tras una nueva confirmación comprometida, mediante SMTP configurable; calificaciones/favoritos; modelos de Probabilidad y Estadística aprobados; publicación HTTPS y base alojada en internet. La entrega de correo requiere configurar el proveedor y credenciales fuera del repositorio. No hay estado persistido de entrega ni reenvíos automáticos: una falla de correo no revierte ni repite el pago, y una falla o interrupción después del commit puede dejar el comprobante sin enviar. Posible integración fiscal boliviana se analiza por separado: no llamar factura oficial al comprobante interno ni inventar autorización/campos fiscales. No se integra pasarela/fiscalidad hasta definir proveedores, reglas y alcance. Los cuatro roles y Elegante oscuro se mantienen.
