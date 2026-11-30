# Reglas obligatorias del proyecto HairFlow
1. HairFlow es UN sistema completo, no un MVP ni un prototipo. Los módulos de SPEC.md deben implementarse íntegros.
2. Stack: C#, ASP.NET Core MVC .NET 10, Razor, Entity Framework Core cuando se apruebe el mapeo y MySQL de XAMPP.
3. Antes de escribir código, leer SPEC.md, TASKS.md y la especificación del módulo afectado. Presentar un plan de archivos.
4. Separar Models, Views, Controllers, Data, Services, ViewModels, specs y prompts. Mantener código sencillo y claro.
5. NO renombrar, borrar ni recrear tablas/columnas de MySQL sin autorización y copia de seguridad. No ejecutar migraciones automáticas.
6. No inventar tablas, campos, valores de claves externas ni requisitos docentes. Señalar lo pendiente de confirmar.
7. Proteger endpoints con autenticación, autorización por rol y por propiedad del recurso, validación en servidor, antiforgery en escritura, consultas parametrizadas y contraseñas hasheadas usando componentes confiables.
8. No guardar credenciales en el repositorio. Usar secretos de desarrollo o variables de entorno.
9. Nunca afirmar que un módulo funciona sin compilar y probar sus criterios de aceptación. Informar las pruebas no ejecutadas.
10. Si un cambio afecta Base de Datos o Prob/Est, registrarlo en docs/impactos-entre-materias.md antes de implementarlo.
11. Mantener los roles, reservas, precios e indicadores coherentes entre materias.
12. Tras cada tarea: listar archivos modificados, ejecutar `dotnet build` donde sea posible, indicar pruebas realizadas y pendientes.
13. Identidad visual obligatoria «Elegante oscuro»: fondo #151515, acento #C6A667, texto #FFFFFF y superficies #303030. Leer specs/08-diseno-interfaz.md antes de cualquier trabajo de interfaz, incluidos todos los prompts posteriores.
14. Centralizar tokens en wwwroot/css/variables.css y componentes en wwwroot/css/site.css; cargarlos desde la plantilla MVC. No duplicar colores literales ni estilos inline en vistas. Los colores auxiliares requieren función semántica y contraste suficiente.
15. Reutilizar componentes entre todos los módulos y roles; extraer parciales Razor cuando exista marcado compartido. Botones principales dorados con texto oscuro, paneles oscuros y formularios legibles.
16. Diseñar desde móvil y validar escritorio, tablet y celular, sin recortes ni desbordamiento de página. Usar HTML semántico, etiquetas, teclado, foco visible y estados que no dependan solo del color.
17. Registrar implementación y validación visual por separado. No declarar interfaces inexistentes o verificaciones pendientes como terminadas. Conservar todas las especificaciones funcionales anteriores.
