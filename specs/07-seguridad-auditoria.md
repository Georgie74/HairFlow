# Seguridad y auditoría
Aplicar autorización por rol y por propiedad del recurso, antiforgery en escrituras, validación en servidor, consultas parametrizadas mediante ORM, HTTPS para despliegue, cookies seguras, errores no reveladores, hash de contraseñas y registro de eventos relevantes sin secretos.
Preparar pruebas autorizadas de acceso indebido, edición de IDs, inyección SQL, validación de formularios y solicitudes forjadas.
Criterios: usuarios no acceden a recursos de terceros; contraseñas no están en texto plano; operaciones sensibles generan auditoría; pruebas documentadas con evidencia.
**Pendiente:** confirmar detalle de pruebas del ingeniero en el chat pertinente.

## Evidencia del bloque inicial
2026-11-16: comprobadas compilación, metadatos y SQL filtrado, bcrypt positivo/negativo/formato PHP, rechazo de texto plano y límite UTF-8. En HTTPS local: protección anónima de rutas, antiforgery (400), limitación de intentos (429) y rechazo de retorno externo. Perfil registra auditoría en SaveChanges junto con sus campos permitidos; este guardado no se ha ejecutado contra MariaDB. Pendientes pruebas autenticadas reales, aislamiento entre cuentas y validación visual. No considerar RF15 completo.

## Indisponibilidad controlada
DatabaseErrors reconoce causas BD envueltas y el middleware responde 503 genérico sin secretos, con no-store/nosniff/CSP y Retry-After. No captura errores de programación sin causa de datos. Verificado mediante database_outage_http.py contra la caída real local; no demuestra disponibilidad del servidor.
