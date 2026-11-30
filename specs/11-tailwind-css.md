# Evaluación Tailwind CSS — 2026-11-22

Estado: compatible en principio con Razor/MVC, no instalado ni validado visualmente. No cambiar framework, no sustituir variables.css/site.css ni reescribir vistas funcionales. Node v24.15.0 y npm 11.12.1 presentes; actualmente no hay package.json ni pipeline frontend.

## Decisión propuesta
Adopción incremental solo si reduce trabajo y supera regresión visual. Compilación local mediante tailwindcss y @tailwindcss/cli, versiones compatibles exactas fijadas junto con package-lock.json, npm ci en CI y CSS generado en wwwroot/css/tailwind.css. No Play CDN en producción ni servidor Node requerido en ejecución. [CLI oficial](https://tailwindcss.com/docs/installation/tailwind-cli).

Con Tailwind 4, importar theme y utilities sin preflight y aplicar prefix(hf) a ambos imports. Clases con prefijo hf: para no colisionar con .container/.grid actuales. No introducir el reset global. Preservar los cuatro colores en variables.css y exponer tokens de tema referenciando var(--hf-bg), var(--hf-accent), var(--hf-text) y var(--hf-surface); no duplicar hexadecimales. [Preflight y prefijos](https://tailwindcss.com/docs/preflight).

Fuente CSS de compilación fuera de wwwroot; salida generada independiente. Orden a evaluar: variables, bibliotecas de componentes, Tailwind generado, site.css. El CSS actual sin capas tiene prioridad sobre reglas normales en capas incluso con utilities de mayor especificidad: probar y definir límites por componente. No resolverlo con !important global. Las utilidades no deben alterar accidentalmente botones/formularios o controles Leaflet.

Registrar Views/**/*.cshtml y JS propio como fuentes; usar clases completas en Razor y no concatenaciones de nombres que el escáner no detecta. Excluir bin/obj/tests/dumps de exploración. [Detección de clases](https://tailwindcss.com/docs/detecting-classes-in-source-files).

## Entregables futuros y pruebas
1. package.json/lock y entrada CSS con tokens/prefijo, script build:css/watch; fijar versión estable de Tailwind al implementarlo, no elegir latest automáticamente.
2. Compilar localmente y en CI antes de dotnet publish; verificar CSS emitido en artefacto de publicación sin node_modules, secretos ni dumps.
3. Ensayo en una vista nueva o acotada, comparar capturas con vista actual; conservar vías de reversión retirando solo su CSS generado.
4. Mantener accesibilidad, foco, contraste, errores, teclado, móviles y zoom; probar mapa Leaflet y formularios autenticados en entorno aislado.
5. Comprobar navegadores objetivo: Tailwind 4 requiere navegadores modernos, con referencias Chrome111/Safari16.4/Firefox128. Confirmar compatibilidad de los celulares usados en la presentación. [Compatibilidad oficial](https://tailwindcss.com/docs/compatibility).

No se considera incorporado por escribir esta especificación. Si la prueba acotada no mejora mantenibilidad o rompe compatibilidad, conservar los componentes CSS existentes y documentar el resultado para el docente.
