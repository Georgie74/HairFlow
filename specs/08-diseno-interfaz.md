# Diseño de interfaz — Elegante oscuro

## Alcance y metodología
Identidad definitiva de HairFlow. Leer esta especificación en todos los futuros trabajos SDD de interfaz, presentar archivos antes de cambios y registrar evidencias. Complementa las specs 01–07 sin alterar funciones, permisos, datos ni fórmulas.

Aplica a inicio, acceso, registro, recuperación, perfiles, cliente, propietario, encargado, empleado, administrador, barberías, sucursales, empleados, horarios, reservas, servicios, pagos, inventario, calificaciones, favoritos, estadísticas y auditoría. Los permisos de encargado requieren definición funcional antes de implementarse.

## Paleta oficial y arquitectura
| Variable | Valor | Uso |
|---|---|---|
| `--hf-bg` | #151515 | Fondo principal y texto sobre dorado |
| `--hf-accent` | #C6A667 | Acciones principales, enlaces, foco y selección |
| `--hf-text` | #FFFFFF | Texto principal |
| `--hf-surface` | #303030 | Tarjetas, paneles y formularios |

Declarar valores de color exclusivamente en `wwwroot/css/variables.css`. Los auxiliares se limitan a bordes, texto secundario, error, éxito y advertencia. `site.css` consume variables y define componentes compartidos. Cargar variables antes de site.css desde `_Layout.cshtml`, con versionado. No estilos inline ni temas por módulo; extraer parciales Razor al aparecer marcado repetido.

## Tipografía y espaciado
Fuente de sistema: system-ui, -apple-system, Segoe UI, sans-serif, sin descarga externa obligatoria. Base 1rem, interlineado 1.6 y auxiliares de al menos 0.875rem. Títulos escalables con clamp, un h1 por página y jerarquía coherente. Ancho máximo de 75rem; tokens de espacios y radios compartidos. Textos largos deben ajustarse sin perder información.

## Botones y enlaces
`.btn`/`.btn-primary`: dorado con texto oscuro. `.btn-secondary`: superficie oscura con borde visible. `.btn-danger`: estado semántico de peligro con texto explícito. Incluir hover, active, focus-visible y disabled; mínimo de interacción de 44 × 44 CSS px. Botones para acciones y enlaces para navegación, subrayados dentro de texto. Usar disabled nativo; aria-disabled en enlaces exige lógica adicional que impida navegar. Confirmaciones destructivas según reglas funcionales; no iconos sin nombre accesible.

## Formularios
Convenciones: `.form-panel`, `.form-grid`, `.form-field`, `.form-control`, `.form-hint`, `.form-actions` y `.choice-label`. Etiqueta visible con for/id; ayuda y errores vinculados mediante aria-describedby; obligatoriedad textual y autocomplete adecuado. Placeholder no sustituye etiqueta. Fondo oscuro, borde visible, foco dorado; contemplar readonly, disabled, checked y error. Usar aria-invalid tras validar y clases de validación MVC, sin marcar campos vacíos como erróneos antes de interacción. Mostrar resumen y errores por campo en español, conservando valores permitidos. La presentación complementa validación de servidor y antiforgery.

## Menús
Cabecera y `.site-nav` compartidas, con aria-current="page" para página actual; `.side-nav` para paneles. Mostrar destinos existentes y autorizados. Ajustar enlaces en móvil; si se requiere menú plegable, usar botón con aria-expanded y soporte completo de teclado. Incluir enlace «Saltar al contenido» y regiones header/nav/main/footer. El foco nunca debe quedar oculto.

## Tablas y tarjetas
`.table-responsive` limita desplazamiento horizontal a la tabla. Tabla semántica con caption, thead y th scope; contenedor con nombre accesible y tabindex cuando necesite desplazamiento por teclado. Ordenación con botones y aria-sort, importes con `.text-number`. Acciones disponibles sin depender de hover. `.card`, `.panel`, `.stat-card` y `.grid` comparten superficie, bordes y separación; no convertir tarjetas en controles sin semántica.

## Dashboards
`.dashboard-grid` y `.stat-card` reutilizan los componentes globales. Indicadores con título, valor, unidad, período y contexto del filtro. No inventar datos ni mostrar éxitos simulados. Gráficos con etiquetas, patrones o leyendas y alternativa textual/tabular; no distinguir series solo por color. Mantener fórmulas y permisos definidos en la spec 06.

## Mensajes y estados
`.alert-error`, `.alert-success` y `.alert-warning` combinan color semántico con texto explícito. Usar role="alert" para errores dinámicos urgentes y role="status" para confirmaciones no urgentes. No revelar excepciones, SQL ni secretos; ofrecer recuperación existente y confirmar éxito solo tras respuesta real.

`.empty-state` explica ausencia de datos y acción disponible. `.loading-state` y `.spinner` acompañan texto «Cargando…»; región aria-busy durante la operación e icono decorativo con aria-hidden. Restaurar controles y aria-busy tanto en éxito como en error. CSS no ejecuta solicitudes ni evita por sí solo envíos duplicados.

## Responsive y accesibilidad
Diseño desde móvil con rejillas adaptables, acciones que ajustan líneas y campos sin anchos fijos. Validar 320, 375, 768, 1024 y 1440 CSS px, orientación horizontal y zoom 200 %. Solo las tablas pueden requerir desplazamiento horizontal localizado.

Objetivo de aceptación: WCAG 2.2 AA. Contraste mínimo 4.5:1 para texto normal y 3:1 para texto grande e indicadores esenciales de controles. Comprobar los pares reales, incluidos auxiliares. Todo operable por teclado, con foco visible, nombres accesibles y errores asociados. No depender solo del color; respetar prefers-reduced-motion y colores forzados del sistema.

## Criterios de aceptación y verificación
1. Cuatro variables oficiales exactas, sin colores literales en componentes ni estilos inline. Hojas globales cargadas desde todas las vistas mediante plantilla común.
2. Inicio y error adoptan identidad; cada futuro módulo utiliza y valida los componentes aplicables sin sustituir sus criterios funcionales.
3. Revisar en navegador tamaños, zoom, teclado, foco, contraste y estados hover/active/disabled/readonly/loading/error/success de componentes presentes.
4. Comprobar etiquetas, anuncios, movimiento reducido, colores forzados y desplazamiento de tablas con tecnologías de asistencia.
5. Ejecutar dotnet build y registrar resultado. Compilar no acredita responsive, accesibilidad ni módulos inexistentes.
6. Registrar verificaciones ejecutadas y pendientes en TASKS.md; no cerrar validación visual sin evidencia de navegador.

## Estado de implantación
Además de Home/Index y Home/Error, el bloque del 2026-11-16 incorpora acceso, acceso denegado, perfil y paneles por rol con detalles de sucursal/cita. Comparten plantilla y estilos globales. Compilación y controles HTTP verificados; las pantallas con datos reales, responsive y accesibilidad en navegador siguen pendientes. Las interfaces restantes deben conservar la identidad y completar sus criterios funcionales.


El bloque funcional incorpora registro, activación de propietario, formularios de gestión, equipo de sucursal, catálogo público y parciales de panel para los cuatro roles. Todos reutilizan la plantilla y tokens oficiales. Pruebas HTTP y compilación verificadas; revisión visual/autenticada pendiente.

## Decisiones docentes — 2026-11-22
Leaflet y Tailwind se preparan en specs/10 y specs/11. Preservar tokens y layout; Leaflet requiere revisar CSP, Referer y alcance de estilos globales. Tailwind solo se adoptará con prefijo, sin Preflight y tras pruebas visuales. Sin cambios CSS durante auditoría. No existe quinto rol administrador: sus menciones anteriores no crean un panel requerido por el esquema actual.
