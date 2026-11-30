# Preparar pruebas aisladas sin datos personales
1. Preparar una instancia MariaDB local separada o un esquema nuevo denominado bddtproy_test; nunca seleccionar bddtproy como destino. Verificar previamente que el destino no existe: si existe, detenerse y revisarlo, no borrarlo ni reemplazarlo.
2. Exportar exclusivamente estructura mediante la opción «solo estructura» de la herramienta de administración, incluyendo índices, FKs y triggers. No exportar filas, usuarios, empleados, auditoría, citas ni hashes. Revisar el archivo antes de importarlo: no debe contener INSERT de datos personales, USE bddtproy ni nombres de esquema real calificados en triggers.
3. Crear el destino vacío e importar allí la estructura revisada. Este procedimiento de preparación es externo a la aplicación; no usar migraciones, EnsureCreated ni EnsureDeleted. Confirmar las 32 tablas y 10 triggers y la sensibilidad a mayúsculas de nombres.
4. Incorporar únicamente los catálogos técnicos roles, permisos y rolpermisos desde las definiciones del SQL del proyecto; estos no contienen datos personales. Crear una cuenta de BD restringida exclusivamente al esquema de prueba.
5. Guardar localmente ConnectionStrings:HairFlowTests mediante User Secrets, sin escribir ni imprimir la contraseña. El esquema debe terminar en _test/_tests y ser distinto del configurado como HairFlow.
6. Ejecutar dotnet run --project tests/HairFlow.Checks -- --crud. El runner genera cuentas nuevas con contraseñas aleatorias y conserva sus registros identificados por un prefijo de ejecución. No copia cuentas reales.
7. Para pruebas HTTP levantar una instancia separada cuyos secretos HairFlow apunten SOLO al esquema de prueba. No sustituir la conexión de la instancia habitual. Verificar nombre de base antes de enviar cualquier formulario válido.
8. El runner prepara una cita histórica sintética y otra futura, modifica agenda y oferta, y compara todos los campos de la cita histórica. Estas pruebas están escritas, pero NO ejecutadas hasta configurar el destino aislado.

Este documento prepara el procedimiento; no crea ni importa esquemas automáticamente.


## Revisión 2026-11-22 y comandos preparados (no ejecutados)

El usuario indicó «Solo preparar; no crear ni importar». Esa restricción sigue vigente. HairFlow está configurado en User Secrets; HairFlowTests no, tampoco en variables de entorno. El servidor real no respondió hoy, por lo que no se puede afirmar si existe algún esquema de pruebas. La ausencia de esquemas candidatos registrada el 16 de noviembre no se extrapola a hoy.

El archivo docs/hairflow-tests-estructura.sql contiene 32 tablas, 43 FKs, 10 triggers y únicamente semillas de roles/permisos/rolpermisos. Los INSERT dentro de los cuerpos de triggers son definiciones, no copias de datos. No contiene CREATE DATABASE ni USE: el destino lo selecciona el cliente. No importar docs/bddtproyMod2.sql, que contiene registros identificativos y hashes. El generador Preparar-Sql-Pruebas.py no conecta al servidor, pero usa extracción por patrones: revisar nuevamente si cambia el dump.

### Pasos previos a cualquier importación futura
1. Obtener autorización explícita nueva. Comprobar ruta real del cliente MariaDB/XAMPP: mysql no está en PATH y C:\xampp\mysql\bin\mysql.exe no existe en el entorno inspeccionado. No instalar ni arrancar servicios automáticamente.
2. Administrador consulta versión, default_storage_engine, collation, lower_case_table_names y nombre del esquema destino. Exigir InnoDB: hay CREATE TABLE sin ENGINE. Si falla una condición, detener; no corregir esquema real ni continuar una importación parcial.
3. Elegir nombre nuevo bddtproy_test. Si ya existe, detenerse y revisar; nunca DROP, TRUNCATE, reemplazo ni IF NOT EXISTS que oculte el conflicto.
4. Aislar privilegios: cuenta de ejecución únicamente sobre el destino de pruebas (SELECT/INSERT/UPDATE/DELETE); cuenta de preparación aparte para DDL y triggers. No usar cuenta administrativa en la aplicación publicada. Credenciales solo en prompt/secretos locales.
5. Revisar nombres de tablas usados por triggers para plataforma destino. No modificar automáticamente el SQL para Linux. Comprobar definiciones después de importar, no solo el conteo.

Comandos de cliente preparados para uso humano **solo después de autorización**; sustituir la ruta real y el usuario administrativo, contraseña solicitada por consola:

```powershell
$mysqlClient = 'RUTA_REAL_DEL_CLIENTE/mysql.exe'
& $mysqlClient --host=localhost --port=3306 --user=USUARIO_ADMIN --password
```

Dentro del cliente, revisar primero con consultas de lectura:

```sql
SELECT VERSION(), @@default_storage_engine, @@lower_case_table_names;
SELECT SCHEMA_NAME FROM information_schema.SCHEMATA
WHERE SCHEMA_NAME = 'bddtproy_test';
```

Solo si no existe, se verificó InnoDB y está autorizado, ejecutar manualmente:

```sql
CREATE DATABASE bddtproy_test CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
USE bddtproy_test;
SELECT DATABASE();
-- Verificar que muestra exclusivamente bddtproy_test antes del siguiente paso.
SOURCE C:/Users/PC/Documents/HairFlowProyecto/HairFlow/docs/hairflow-tests-estructura.sql;
```

Detenerse ante cualquier error: DDL no ofrece rollback integral de una importación. No borrar el destino para reintentar. Comparar 32 tablas, 43 FK, 10 triggers, motor/collation y catálogo técnico; usuarios/citas/empleados inicialmente vacíos. Esta fase no ejecutó ninguno de estos comandos.

### Configuración de secretos en Windows PowerShell 5.1

Para un esquema aislado ya preparado y autorizado:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\scripts\Configurar-Conexion.ps1 -ConnectionName HairFlowTests
```

Introducir bddtproy_test explícitamente (el valor predeterminado bddtproy se rechaza para HairFlowTests), servidor/puerto y usuario restringido. La contraseña se solicita con SecureString y puede estar vacía en el entorno local autorizado. El script manda JSON por stdin a dotnet user-secrets; no imprime ni pasa la cadena como argumento. No usar dotnet user-secrets list para compartir resultados. La configuración no verifica conectividad ni crea la base.

Las 38 pruebas del script pasan, pero el caso específico HairFlowTests y su comparación con un HairFlow personalizado deben ampliarse. El runner rechaza un destino igual al nombre real o bddtproy y exige sufijo _test/_tests; eso no prueba que un esquema no contenga copias personales. Revisar destino y privilegios antes de escribir.

### Pruebas después de autorización separada

```powershell
dotnet build tests/HairFlow.Checks -o "$env:TEMP/HairFlow-isolated-checks"
# Ejecutar lo siguiente solo con autorización de escrituras en ese destino:
dotnet "$env:TEMP/HairFlow-isolated-checks/HairFlow.Checks.dll" --crud
```

El runner conserva registros sintéticos con prefijo de ejecución; no debe apuntar al esquema real. Incluye CRUD/roles/agenda y comparación de cita histórica sintética. Aún no incluye pruebas directas de ReservationService, dos reservas simultáneas ni tiempo real de atención: hay que implementarlas antes de certificar reservas. El runner es aplicación de consola, no suite xUnit/MSTest; dotnet test por sí solo no ejecuta esas comprobaciones.

Para HTTP autenticado futuro, una instancia separada debe recibir HairFlow apuntando al esquema aislado mediante entorno privado del proceso, manteniendo intacto el secreto habitual. Primero verificar el destino efectivo sin imprimir la cadena y después enviar formularios válidos. No hacer esos ensayos sobre la instancia real.


## Operación concreta propuesta tras recuperar MariaDB
Ruta confirmada del cliente: D:/XAMPP/mysql/bin/mysql.exe. La configuración de pruebas continúa ausente. No ejecutar mientras persista el fallo de replicación ni sin autorización nueva.
1. Comprobar mediante SELECT que bddtproy_test no existe y que el motor predeterminado es InnoDB; ante existencia/error, detener sin borrar ni reutilizar.
2. CREATE DATABASE bddtproy_test CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci.
3. Importar únicamente docs/hairflow-tests-estructura.sql en una conexión cuyo destino explícito sea bddtproy_test; SHA256 59ecea8495dc6f903dfd910b92915f57628a6bbc81b07b65ddc7a9004f230456. Archivo sin USE, referencia a bddtproy, DROP/TRUNCATE, GRANT ni carga externa; todas las tablas de sus triggers son locales al esquema de creación. Aun así, pasarlo al cliente seleccionado sobre bddtproy sería inseguro: verificar DATABASE() y no confiar solo en el nombre del archivo.
4. Comprobar 32 tablas/43 FKs/10 triggers, catálogo técnico y ausencia de filas personales; preparar cuenta limitada al esquema de prueba, credencial generada localmente, y guardar HairFlowTests por stdin/User Secrets. Nunca copiar usuarios/hashes de bddtproy.
5. Solo con autorización para escrituras de prueba, --crud genera usuarios sintéticos y claves aleatorias diferentes de las reales. ReservationChecks ahora está incorporado al runner: dos clientes/contextos concurrentes, confirmación bloqueada por descanso/ausencia, precio/duración conservados, atención e historial. Compilado, NO ejecutado todavía.


## Respuesta del usuario y estado posterior — 2026-11-22
El usuario confirmó instalación local sin replicación y mantuvo «Solo preparar; autorización pendiente» para crear/importar/configurar y probar la base aislada. MariaDB posteriormente ya estaba iniciado; se verificaron lecturas de bddtproy y HTTP sin intervención sobre sus archivos. HairFlowTests sigue ausente; el runner de lectura no encontró esquemas candidatos bddtproy%test%. Esta búsqueda no descarta otras bases con nombres diferentes y no autoriza reutilizarlas. No se ejecutó ningún comando de creación/importación ni --crud. Los comandos anteriores son propuesta, no operaciones realizadas.


## Ensayo de bajas autorizado — 2026-11-23
Se crearon y conservaron, tras verificar inexistencia, `hairflow_bajas_test_20261123` y `hairflow_bajas_restore_20261123`. El primero recibió solo el esquema sanitizado y datos sintéticos; el segundo recibió un volcado del primero. Producción y bddtproy_test no se migraron. No copiar el respaldo real con datos personales a estos destinos.

Ejecutor específico: `BajasMigrationChecks`, compilación aislada con el proyecto de comprobaciones. `--bajas-migration --authorized-isolated` exige ambos destinos inexistentes; ahora debe DETENERSE porque ya existen. No borrarlos ni cambiar sus nombres para repetir. Las opciones de continuación usadas en esta sesión retoman únicamente la importación/fixture controlada y vuelven a comprobar metadatos/conteos; no autorizan reutilizar datos ajenos ni omitir una validación fallida.

Verificador posterior disponible:
```powershell
dotnet build tests/HairFlow.Checks -o "$env:TEMP/HairFlow-bajas-migration" --no-restore
dotnet "$env:TEMP/HairFlow-bajas-migration/HairFlow.Checks.dll" --verify-bajas
python tests/logical_deletion_sql_static.py
```
`--verify-bajas` no crea/importa ni ejecuta DDL. Compara esquemas/datos y prueba AvailabilityService con UPDATE e intento de reserva sintéticos dentro de transacciones revertidas, exclusivamente en el ensayo autorizado. Exige autorización de pruebas de escritura, ya concedida para estas dos bases. Las lecturas a bddtproy son solo metadatos; bddtproy_test se consulta para compatibilidad con esquema anterior. No inicia la aplicación normal con otra conexión ni altera User Secrets.

Estado/evidencia: docs/plan-bajas-logicas-2026-11-23.md y docs/resultado-ensayo-bajas-2026-11-23.json. No afirmar restauración completa de bddtproy-after-demo.sql: se verificó el respaldo por comparación, pero se restauró únicamente un volcado sintético.
