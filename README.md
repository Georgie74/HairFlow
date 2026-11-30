# HairFlow

Sistema integral para barberías construido con C#, ASP.NET Core MVC, .NET 10 y MySQL.

## Ejecutar el inicio MVC
1. Instalar SDK .NET 10 y C# Dev Kit en VS Code.
2. Abrir **esta carpeta HairFlow** en VS Code.
3. Ejecutar `dotnet restore`.
4. Configurar la conexión local con `powershell -File scripts/Configurar-Conexion.ps1` (contraseña oculta, User Secrets).
5. Ejecutar `dotnet run --launch-profile https`.
6. Abrir `https://localhost:7143`. El perfil activa Development y redirige desde `http://localhost:5143`.

**Estado actual (2026-11-16):** MVC net10.0, identidad Elegante oscuro, 32 entidades y mapeos EF Core, acceso bcrypt, perfil propio y paneles de lectura para los cuatro roles. Compilación correcta; 849 comprobaciones sin BD y controles HTTP ejecutados. Conexión real, autenticación con cuentas existentes y guardado de perfiles pendientes de configurar y verificar; los módulos funcionales completos siguen en TASKS.md. Consultar `docs/conexion-desarrollo.md` y `docs/esquema-mysql.md`.

## Regla de integración
No generar ni aplicar migraciones sobre la base existente. El SQL inspeccionado es `docs/bddtproyMod2.sql`, base `bddtproy`, MariaDB 10.4.32; falta contrastarlo con el servidor real. El asistente no importa SQL ni comprueba credenciales. Las cookies requieren HTTPS; confiar el certificado de desarrollo local si el navegador lo solicita.

## Desarrollo con SDD
Leer `AGENTS.md`, `SPEC.md`, `TASKS.md`, `specs/` y `prompts/` antes de cambios. Las funciones se construyen por módulos, con alcance completo, pruebas y sin descartar funciones.


Bloque funcional: registro, promoción a propietario, asignaciones de equipo y gestión de barberías/sucursales/servicios/ofertas implementados en código. Catálogo público y consultas por propietario comprobados sobre MariaDB real. Las pruebas de escritura requieren una base aislada configurada; consultar TASKS.md para no confundir implementación con aceptación completa. Si había una instancia abierta durante los cambios, detenerla y ejecutar de nuevo `dotnet run --launch-profile https`.
