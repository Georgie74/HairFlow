# Integración Probabilidad/Estadística
Calcular sobre datos reales de HairFlow: conteos de reservas y estados, porcentajes, medias y gráficos; incluir distribuciones/modelos acordados con el chat Prob/Est y explicar hipótesis de cada modelo.
No presentar probabilidades estimadas como valores exactos sin muestra suficiente; distinguir datos de prueba y reales.
Criterios: resultados reproducibles mediante consultas; filtros por sucursal/fecha respetan permisos; fórmulas documentadas.
**Pendiente:** confirmar última lista aprobada por el ingeniero de Prob/Est.

## Estadística descriptiva del propietario
Implementación solo lectura. Unidad: una cita, nunca pago ni cliente único. Período por fecha programada, extremos inclusivos, días cerrados hasta ayer en America/La_Paz; máximo 366 días por consulta. Propietario activo con rol/permiso persistido y propiedad actual; incluye negocios/sucursales inactivos para no perder historia, sin inferir propiedad histórica.
Variable: precioReservado (Bs.) de citas completadas, excluyendo precios negativos como dato inválido. Población finita: todas las citas completadas válidas del filtro, no una muestra de clientes. Media, mediana, todas las modas repetidas (sin moda si no hay repetición), varianza poblacional /N y desviación. N=0 no calculable; N=1 varianza descriptiva 0, sin capacidad de inferencia. No se aplican umbrales arbitrarios de significación.
Frecuencias: citas de los cuatro estados reales, por ID de servicio (nombres actuales) y hora de inicio [HH:00, HH+1:00), con proporción fi/N. Canceladas incluidas como demanda originalmente reservada. No son búsquedas, intentos sinCupo ni clientes distintos. Cada cita aparece una vez.
Cancelación: canceladas/(canceladas+completadas), probabilidad empírica condicionada a resultado resuelto; pendientes/confirmadas excluidas y contabilizadas aparte. No predicción ni tasa de inasistencia; el estado cancelada puede incluir rechazo administrativo.
Inasistencia de clientes: no calculable. No existe estado/registro explícito de no presentación. AusenciasEmpleado son ausencias laborales y no sustituyen la asistencia del cliente. No interpretar citas vencidas, falta de atención ni motivos libres como ausencias; requiere decisión funcional y captura fiable futura, sin cambiar esquema en este bloque.
Ver procedimiento expone población, fórmula, sustitución numérica, resultado e interpretación; tablas permiten reproducir las frecuencias.

## Probabilidad condicional, Bayes y binomial
Universo: las citas resueltas del filtro previamente autorizado (canceladas o completadas). A = cita cancelada; Bⱼ = cita del servicio identificado por `IdServicio`. Los servicios observados forman una partición excluyente y exhaustiva del universo; las citas pendientes y confirmadas no entran en los denominadores.

Para cada servicio se calcula P(A|Bⱼ) = canceladas del servicio / citas resueltas del servicio. La probabilidad previa P(Bⱼ) es la proporción de citas resueltas de ese servicio sobre todas las resueltas. Bayes calcula P(Bⱼ|A) = P(A|Bⱼ) × P(Bⱼ) / P(A), donde P(A) = canceladas / resueltas. Si no hay observaciones para un denominador, el resultado correspondiente es «No calculable»; no se sustituye por cero ni se crea una categoría sintética.

La distribución binomial calcula P(X=k) = C(n,k) pᵏ (1-p)ⁿ⁻ᵏ, con p igual a la proporción empírica canceladas/resueltas y entradas validadas 1 ≤ n ≤ 1000, 0 ≤ k ≤ n. Requiere al menos una cita resuelta para estimar p. Es un escenario teórico que supone independencia entre reservas y una probabilidad de cancelación constante; no es una predicción individual ni causal.

El procedimiento muestra datos y denominadores, fórmula, sustitución, resultado e interpretación. La implementación es de solo lectura y no cambia el esquema. La validación funcional/docente y la inspección visual autenticada siguen pendientes.
