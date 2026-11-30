# Mapa interactivo Leaflet — diseño previo, 2026-11-22

Estado: no implementado. Decisión docente: utilizar Leaflet; no reemplaza MVC ni las vistas actuales. No requiere migraciones: sucursales.latitud y longitud ya existen como decimal(10,7) nullable y están mapeadas en Sucursal, SucursalConfiguration, SucursalForm y el formulario de sucursal.

## Datos y flujo
- Un marcador por sucursal activa de barbería activa, con ambas coordenadas válidas; sin coordenadas, mantener tarjeta/listado con aviso, nunca inventar punto cero ni geocodificar silenciosamente.
- Nombre de barbería/sucursal, dirección comercial, ofertas activas y promedio real con cantidad de calificaciones. Distinguir promedio de barbería actual (CatalogService) de promedio de sucursal futuro (agrupar por idSucursal). Sin valoraciones, mostrar esa ausencia.
- Reutilizar filtros de catálogo y aplicar todos al mismo conjunto de sucursales: servicio/ubicación no deben coincidir en sucursales diferentes del mismo negocio. DTO público limitado, sin usuarios, teléfonos personales de empleados ni entidades completas serializadas.
- Endpoint GET propuesto Catalog/MapData con límites de área, radio, resultados y filtros validados. Reutilizar alcance activo del catálogo; una lista accesible refleja los mismos resultados.
- Botón explícito «Usar mi ubicación»: pedir permiso del navegador solo tras pulsarlo, HTTPS; contemplar rechazo, timeout e inexactitud. Coordenadas del cliente transitorias, no escribirlas en BD ni registrar posición precisa en logs. Ofrecer búsqueda manual siempre.
- Proximidad por distancia geográfica (Haversine) con lat/lon existentes; filtrar área y limitar resultados antes de calcular. Explicar distancia en línea recta, no prometer ruta o tiempo de viaje. No se requiere tipo espacial ni índice nuevo para el primer volumen; medir rendimiento antes de otra decisión.
- Enlace al detalle de sucursal/servicios y disponibilidad existente. Enlace «Reservar» solo cuando exista la ruta MVC real de reservas; actualmente no existe y es dependencia pendiente.
- Propietario puede colocar/mover marcador en editor existente y guardar ambas coordenadas mediante el POST autorizado. Mantener entradas numéricas accesibles; validar ambas o ninguna y rangos [-90,90],[-180,180]. No ampliar permisos de encargado sin decisión explícita; hoy el formulario general también le permite editar coordenadas de sucursal asignada.

## Integración MVC y seguridad
Archivos futuros: CatalogController/servicio de consultas de mapa, MapBranchViewModel, Views/Catalog y Views/Sucursales/Edit, wwwroot/js/mapa.js, distribución local de Leaflet y estilos de mapa en site.css. Comprobar versión estable al instalar; no mezclar API 1.9.4 con guías beta 2.0. No instalar una beta por copiar el tutorial actual. [Versiones de API](https://leafletjs.com/reference-versions.html).

JS/CSS alojados localmente, versión fijada y licencia conservada. Popups con nodos DOM y textContent; no concatenar HTML con datos del usuario. IDs y enlaces generados/controlados por servidor. Todas las escrituras siguen antiforgery y propiedad; mover marcador no guarda automáticamente.

La CSP actual img-src self data bloquea teselas externas. Permitir únicamente el host seleccionado, sin comodín global. Mantener script-src self. Probar estilos/posicionamiento dinámico de Leaflet con CSP real; no añadir unsafe-inline global sin evidencia. La regla global img/svg de site.css y los botones globales pueden interferir con teselas/controles: overrides limitados al contenedor del mapa. Paleta HairFlow en paneles y controles; no oscurecer atribución ni deteriorar legibilidad del mapa.

## OpenStreetMap
Usar https://tile.openstreetmap.org/{z}/{x}/{y}.png con atribución visible «© OpenStreetMap contributors» enlazada a copyright. Respetar caché HTTP; sin descargas masivas, precarga ni modo offline contra el servidor público. Su disponibilidad no tiene SLA: mantener proveedor configurable y alternativa de listado.

La cabecera actual Referrer-Policy: same-origin elimina Referer en peticiones de teselas externas y contradice la política OSM. Evaluar strict-origin-when-cross-origin para esas páginas (envía origen, no ruta sensible) y verificar en red. No deshabilitar Referer. No añadir búsquedas Nominatim/autocompletado sin revisar por separado su política. Fuentes: [política de teselas](https://operations.osmfoundation.org/policies/tiles/) y [atribución](https://osmfoundation.org/wiki/Licence/Attribution_Guidelines).

## Aceptación pendiente
Marcadores correctos sin datos ficticios; filtros coincidentes mapa/lista; valoración real por nivel; permisos de escritura; payload seguro frente a HTML; permiso de ubicación denegado/aceptado; CSP y Referer; atribución visible; red lenta/fallo de proveedor; 320/375/768/1024/1440 px, teclado y zoom 200%; enlace a reserva real y regreso al mapa. Guardado de coordenadas solo se prueba en base aislada autorizada.
