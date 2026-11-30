using System.Security.Claims;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using HairFlow.Data;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Services;

public sealed class StatisticsService(HairFlowContext db, AccountService accounts, ManagementAccess access, TimeProvider clock)
{
    public async Task<StatisticsViewModel?> QueryAsync(
        ClaimsPrincipal caller, StatisticsFilter filter, CancellationToken ct, int? n = null, int? k = null)
    {
        if(caller.Identity?.IsAuthenticated != true) return null;
        var id=AccountService.UserId(caller);
        var stored=await db.Usuarios.AsNoTracking().SingleOrDefaultAsync(u=>u.IdUsuario==id && u.Activo,ct);
        var user=stored is null ? null : await accounts.PrincipalAsync(stored,ct);
        if(user is null || !user.IsInRole("propietario") || !user.HasClaim("permission","administrarBarberias")) return null;
        var shops=access.Businesses(user).AsNoTracking();
        var branches=db.Sucursales.AsNoTracking().Where(b=>shops.Select(s=>s.IdBarberia).Contains(b.IdBarberia));
        if(filter.BarberiaId is int shop && !await shops.AnyAsync(s=>s.IdBarberia==shop,ct))return null;
        if(filter.BarberiaId is int selected)branches=branches.Where(b=>b.IdBarberia==selected);
        if(filter.SucursalId is int branch && !await branches.AnyAsync(b=>b.IdSucursal==branch,ct))return null;
        var yesterday=DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(clock.GetUtcNow(),"America/La_Paz").DateTime).AddDays(-1);
        filter.Hasta ??= yesterday; filter.Desde ??= DateOnly.FromDayNumber(Math.Max(0, filter.Hasta.Value.DayNumber - 29));
        var model=new StatisticsViewModel {
            Filtro=filter,
            N=n,
            K=k,
            Barberias=await shops.OrderBy(b=>b.Nombre).Select(b=>new StatisticsChoice(b.IdBarberia,b.Nombre)).ToListAsync(ct),
            Sucursales=await branches.OrderBy(b=>b.Nombre).Select(b=>new StatisticsChoice(b.IdSucursal,b.Nombre)).ToListAsync(ct)
        };
        if(!Validator.TryValidateObject(filter,new(filter),[],true) || filter.Desde>filter.Hasta ||
            filter.Hasta>yesterday || filter.Hasta.Value.DayNumber-filter.Desde.Value.DayNumber>365)
        { model.Error="Selecciona un período de 1 a 366 días cerrados, hasta ayer (Bolivia)."; return model; }
        if(filter.SucursalId is int scope) branches=branches.Where(b=>b.IdSucursal==scope);
        var rows=await (from c in db.Citas.AsNoTracking()
                        join offer in db.Sucursalservicios on c.IdSucursalServicio equals offer.IdSucursalServicio
                        join service in db.Servicios on offer.IdServicio equals service.IdServicio
                        where branches.Select(b=>b.IdSucursal).Contains(offer.IdSucursal) &&
                              c.Fecha>=filter.Desde.Value && c.Fecha<=filter.Hasta.Value
                        select new { service.IdServicio, service.Nombre, c.HoraInicio, c.Estado, c.PrecioReservado }).ToListAsync(ct);
        model.Reporte=Calculate(rows.Select(r=>new AppointmentFact(r.IdServicio,r.Nombre,r.HoraInicio.Hours,r.Estado,r.PrecioReservado)).ToArray());
        if (n.HasValue || k.HasValue)
        {
            if (!n.HasValue || !k.HasValue)
                model.ErrorBinomial = "Introduce ambos valores: n y k.";
            else if (n is < 1 or > 1000 || k < 0 || k > n)
                model.ErrorBinomial = "n debe estar entre 1 y 1000, y k entre 0 y n.";
            else
                model.Binomial = CalculateBinomial(n.Value, k.Value, model.Reporte.Resueltas, model.Reporte.Canceladas);
        }
        return model;
    }

    public static DescriptiveStats Describe(IReadOnlyList<decimal> data)
    {
        var x=data.Order().ToArray(); var n=x.Length;
        if(n==0)return new(0,null,null,[],null,null,[]);
        decimal sum=x.Sum(), mean=sum/n, median=n%2==1?x[n/2]:(x[n/2-1]+x[n/2])/2;
        var groups=x.GroupBy(v=>v).ToArray(); int max=groups.Max(g=>g.Count());
        var modes=max==1?Array.Empty<decimal>():groups.Where(g=>g.Count()==max).Select(g=>g.Key).ToArray();
        var squares=x.Sum(v=>(v-mean)*(v-mean)); var variance=squares/n; var deviation=Math.Sqrt((double)variance);
        string F(decimal v)=>v.ToString("0.####");
        var medianSub=n%2==1?$"x[{n/2+1}] = {F(x[n/2])}":$"(x[{n/2}] + x[{n/2+1}])/2 = ({F(x[n/2-1])} + {F(x[n/2])})/2";
        Procedure[] procedures=[
            new("Media","μ = Σxi / N",$"{F(sum)} / {n}",F(mean)+" Bs.","Valor reservado promedio por cita completada; no ingreso cobrado ni gasto por cliente."),
            new("Mediana","Valor central ordenado; si N es par, promedio de los dos centrales",medianSub,F(median)+" Bs.","Divide la población ordenada de precios en dos mitades."),
            new("Moda","Valores con frecuencia máxima mayor que 1",$"Frecuencia máxima = {max}",modes.Length==0?"Sin moda":string.Join(", ",modes.Select(F))+" Bs.","Se muestran todos los empates; sin repeticiones no se asigna moda."),
            new("Varianza poblacional","σ² = Σ(xi − μ)² / N",$"{F(squares)} / {n}",F(variance)+" Bs.²","Dispersión de toda la población filtrada, dividida entre N; no estimador muestral N−1."),
            new("Desviación estándar","σ = √σ²",$"√{F(variance)}",deviation.ToString("0.####")+" Bs.","Dispersión en unidades del precio, no intervalo de confianza.")
        ];
        return new(n,mean,median,modes,variance,deviation,procedures);
    }

    public static StatisticsReport Calculate(IReadOnlyList<AppointmentFact> data)
    {
        var rows=data.Where(r=>r.Estado is "pendiente" or "confirmada" or "completada" or "cancelada").ToArray();
        var resolvedRows=rows.Where(r=>r.Estado is "cancelada" or "completada").ToArray();
        int total=rows.Length, cancelled=resolvedRows.Count(r=>r.Estado=="cancelada"), resolved=resolvedRows.Length;
        var prices=Describe(rows.Where(r=>r.Estado=="completada" && r.Precio>=0).Select(r=>r.Precio).ToArray());
        FrequencyRow Row(string label,int count)=>new(label,count,total==0?0:100m*count/total);
        var services=rows.GroupBy(r=>r.ServicioId).Select(g=>Row(g.First().Servicio+" (#"+g.Key+")",g.Count())).OrderByDescending(r=>r.Frecuencia).ThenBy(r=>r.Etiqueta).ToArray();
        var hours=rows.GroupBy(r=>r.Hora).OrderBy(g=>g.Key).Select(g=>Row($"{g.Key:00}:00–{g.Key+1:00}:00",g.Count())).ToArray();
        decimal? probability=resolved==0?null:(decimal)cancelled/resolved;
        var serviceProbabilities=resolvedRows.GroupBy(r=>r.ServicioId).OrderBy(g=>g.Key).Select(g=>
        {
            int serviceResolved=g.Count(), serviceCancelled=g.Count(r=>r.Estado=="cancelada");
            string serviceName=g.First().Servicio, serviceLabel=$"{serviceName} (#{g.Key})";
            decimal conditional=(decimal)serviceCancelled/serviceResolved;
            decimal prior=(decimal)serviceResolved/resolved;
            decimal? posterior=cancelled==0?null:conditional*prior/probability!.Value;
            var conditionalProcedure=new Procedure(
                $"Cancelación dado el servicio {serviceLabel}",
                "P(A | Bⱼ) = canceladas del servicio / citas resueltas del servicio",
                $"{serviceCancelled} / {serviceResolved}",
                conditional.ToString("P2",CultureInfo.InvariantCulture),
                $"Entre {serviceResolved} citas resueltas de {serviceLabel}, {serviceCancelled} terminaron canceladas.");
            var bayesProcedure=new Procedure(
                $"Servicio dado que hubo cancelación: {serviceLabel}",
                "P(Bⱼ | A) = [P(A | Bⱼ) × P(Bⱼ)] / P(A)",
                cancelled==0
                    ? $"P(A) = {cancelled} / {resolved} = 0; denominador nulo."
                    : $"({serviceCancelled}/{serviceResolved}) × ({serviceResolved}/{resolved}) / ({cancelled}/{resolved})",
                posterior?.ToString("P2",CultureInfo.InvariantCulture) ?? "No calculable: no hubo cancelaciones.",
                posterior is null
                    ? "El teorema requiere al menos una cancelación en la población resuelta."
                    : $"De las {cancelled} citas resueltas canceladas, {serviceCancelled} corresponden a {serviceLabel}.");
            return new ServiceCancellationProbability(
                g.Key,serviceName,serviceResolved,serviceCancelled,conditional,prior,posterior,
                conditionalProcedure,bayesProcedure);
        }).ToArray();
        Procedure[] procedures=[
            new("Frecuencias","fi = número de citas del grupo; hi = fi / N; porcentaje = 100 × hi",$"N = {total}; sustituir fi por la frecuencia de cada fila","Ver frecuencia y porcentaje de cada tabla","Demanda reservada, incluidos todos los estados. No cuenta intentos sin cita ni clientes únicos."),
            new("Cancelación","P(cancelada | resuelta) = canceladas / (canceladas + completadas)",$"{cancelled} / {resolved}",probability is null?"No calculable":(100*probability.Value).ToString("0.##")+" %",$"{total-resolved} pendientes/confirmadas excluidas. Frecuencia histórica condicionada, no pronóstico; incluye rechazos registrados como cancelada."),
            new("Inasistencia del cliente","P(ausencia) requiere un registro explícito de asistencia y población observable","Numerador y denominador no identificables con el esquema actual","No calculable","Cancelación, ausencia laboral y cita vencida no equivalen a inasistencia del cliente.")
        ];
        return new(total,resolved,cancelled,total-resolved,rows.Count(r=>r.Estado=="completada"&&r.Precio<0),probability,prices,services,hours,procedures,serviceProbabilities);
    }

    public static BinomialResult CalculateBinomial(int n, int k, int resolved, int cancelled)
    {
        if (n is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(n));
        if (k < 0 || k > n) throw new ArgumentOutOfRangeException(nameof(k));
        if (resolved < 0 || cancelled < 0 || cancelled > resolved)
            throw new ArgumentOutOfRangeException(nameof(resolved));

        decimal? p=resolved==0?null:(decimal)cancelled/resolved;
        double? value=p.HasValue?BinomialProbability(n,k,p.Value):null;
        string result;
        if (p is null)
            result="No calculable: no hay citas resueltas para estimar p.";
        else if (value==0 && p is > 0m and < 1m)
            result=$"Menor que la precisión doble (log₁₀ P ≈ {BinomialLogProbability(n,k,p.Value)/Math.Log(10):0.##}).";
        else if (value is > 0d and < 0.00000001d)
            result=value.Value.ToString("0.######E+0",CultureInfo.InvariantCulture);
        else
            result=$"{value!.Value.ToString("0.##########",CultureInfo.InvariantCulture)} ({value.Value.ToString("P4",CultureInfo.InvariantCulture)})";

        string substitution=p is null
            ? $"n = {n}; k = {k}; p = canceladas / resueltas = {cancelled} / {resolved}"
            : $"C({n},{k}) × {Format(p.Value)}^{k} × {Format(1m-p.Value)}^{n-k} = {result}";
        var procedure=new Procedure(
            "Distribución binomial: cancelaciones en n reservas",
            "P(X = k) = C(n,k) × pᵏ × (1 − p)ⁿ⁻ᵏ; p = canceladas / citas resueltas",
            substitution,
            result,
            p is null
                ? "No se puede estimar p porque el denominador de citas resueltas es cero."
                : $"p = {cancelled}/{resolved} = {Format(p.Value)}. El modelo supone que las {n} reservas son independientes y que p permanece constante; es un escenario, no una garantía.");
        return new(n,k,resolved,cancelled,p,value,procedure);
    }

    public static double BinomialProbability(int n, int k, decimal p)
    {
        if (n is < 1 or > 1000) throw new ArgumentOutOfRangeException(nameof(n));
        if (k < 0 || k > n) throw new ArgumentOutOfRangeException(nameof(k));
        if (p is < 0m or > 1m) throw new ArgumentOutOfRangeException(nameof(p));
        if (p==0m) return k==0?1d:0d;
        if (p==1m) return k==n?1d:0d;
        return Math.Exp(Math.Min(0d,BinomialLogProbability(n,k,p)));
    }

    private static double BinomialLogProbability(int n, int k, decimal p)
    {
        int terms=Math.Min(k,n-k);
        double logCombination=0;
        for(int i=1;i<=terms;i++)
            logCombination+=Math.Log(n-terms+i)-Math.Log(i);
        return logCombination+k*Math.Log((double)p)+(n-k)*Math.Log((double)(1m-p));
    }

    private static string Format(decimal value)=>value.ToString("0.##########",CultureInfo.InvariantCulture);
}
