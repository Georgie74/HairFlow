using HairFlow.Data;
using HairFlow.ViewModels;
using Microsoft.EntityFrameworkCore;
namespace HairFlow.Services;
public sealed class CatalogService(HairFlowContext db)
{
    private readonly LogicalDeletionSchema schema = new(db);
    private IQueryable<HairFlow.Models.Calificacion> VisibleRatings() => schema.VisibleRatings();
    private const string CutServicePrefix = "Corte ";

    public IQueryable<SearchRow> Query(SearchForm form)
    {
        var businesses = db.Barberias.AsNoTracking().Where(b => b.Activo);
        if (!string.IsNullOrWhiteSpace(form.Texto)) { var text = form.Texto.Trim(); businesses = businesses.Where(b => b.Nombre.Contains(text)); }
        if (!string.IsNullOrWhiteSpace(form.Ubicacion)) { var location = form.Ubicacion.Trim(); businesses = businesses.Where(b => db.Sucursales.Any(s => s.IdBarberia == b.IdBarberia && s.Activo && (s.Ciudad.Contains(location) || (s.Zona != null && s.Zona.Contains(location)) || s.Direccion.Contains(location)))); }
        if (!string.IsNullOrWhiteSpace(form.Servicio))
        {
            var service = form.Servicio.Trim();
            businesses = businesses.Where(b => (from s in db.Sucursales join ss in db.Sucursalservicios on s.IdSucursal equals ss.IdSucursal join sv in db.Servicios on ss.IdServicio equals sv.IdServicio where s.IdBarberia == b.IdBarberia && sv.IdBarberia == b.IdBarberia && s.Activo && ss.Activo && sv.Activo && sv.Nombre.Contains(service) select ss.IdSucursalServicio).Any());
        }
        if (form.ServicioId is int servicioId)
        {
            businesses = businesses.Where(b =>
                db.Servicios.Any(s => s.IdServicio == servicioId && s.IdBarberia == b.IdBarberia &&
                    s.Activo && s.Nombre.StartsWith(CutServicePrefix)) &&
                db.Sucursalservicios.Any(ss => ss.IdServicio == servicioId && ss.Activo &&
                    db.Sucursales.Any(branch => branch.IdSucursal == ss.IdSucursal &&
                        branch.IdBarberia == b.IdBarberia && branch.Activo)));
        }
        var ratings = from rating in VisibleRatings() join c in db.Citas on rating.IdCita equals c.IdCita join ss in db.Sucursalservicios on c.IdSucursalServicio equals ss.IdSucursalServicio join s in db.Sucursales on ss.IdSucursal equals s.IdSucursal where c.Estado == "completada" group rating by s.IdBarberia into g select new { Id = (int?)g.Key, Score = (double?)g.Average(r => (double)r.Puntuacion), Count = (int?)g.Count() };
        var query = from b in businesses join rating in ratings on (int?)b.IdBarberia equals rating.Id into rg from rating in rg.DefaultIfEmpty() select new SearchRow { Id = b.IdBarberia, Nombre = b.Nombre, Descripcion = b.Descripcion, Calificacion = rating == null ? null : rating.Score, Opiniones = rating == null ? 0 : rating.Count ?? 0 };
        if (form.Minima is double min) query = query.Where(b => b.Calificacion >= min);
        return query;
    }
    public async Task<PublicBusiness?> DetailsAsync(int id, CancellationToken ct)
    {
        var business = await Query(new SearchForm()).SingleOrDefaultAsync(b => b.Id == id, ct);
        if (business is null) return null;
        var branches = await db.Sucursales.AsNoTracking().Where(s => s.IdBarberia == id && s.Activo).OrderBy(s => s.Nombre).ToListAsync(ct);
        var offers = await (from ss in db.Sucursalservicios join s in db.Servicios on ss.IdServicio equals s.IdServicio join b in db.Sucursales on ss.IdSucursal equals b.IdSucursal where b.IdBarberia == id && b.Activo && s.IdBarberia == id && s.Activo && ss.Activo select new { BranchId = b.IdSucursal, Row = new OfferRow { Id = ss.IdSucursalServicio, Nombre = s.Nombre, Precio = ss.Precio, Duracion = ss.DuracionMinutos, Activo = true } }).ToListAsync(ct);
        return new PublicBusiness { Business = business, Sucursales = branches.Select(b => new PublicBranch { Sucursal = b, Ofertas = offers.Where(o => o.BranchId == b.IdSucursal).Select(o => o.Row).ToList() }).ToList() };
    }

    public async Task<List<CutServiceOption>> GetAvailableCutServicesAsync(CancellationToken ct)
    {
        return await (from service in db.Servicios.AsNoTracking()
                      join business in db.Barberias.AsNoTracking() on service.IdBarberia equals business.IdBarberia
                      where service.Activo && business.Activo && service.Nombre.StartsWith(CutServicePrefix) &&
                            db.Sucursalservicios.Any(offer => offer.IdServicio == service.IdServicio && offer.Activo &&
                                db.Sucursales.Any(branch => branch.IdSucursal == offer.IdSucursal &&
                                    branch.IdBarberia == business.IdBarberia && branch.Activo))
                      orderby service.Nombre, business.Nombre
                      select new CutServiceOption
                      {
                          ServicioId = service.IdServicio,
                          Nombre = service.Nombre,
                          BarberiaNombre = business.Nombre,
                          Descripcion = service.Descripcion
                      })
            .ToListAsync(ct);
    }

    public async Task<List<SearchBranchRow>> GetActiveBranchesAsync(
        IReadOnlyCollection<int> businessIds,
        int? servicioId,
        CancellationToken ct)
    {
        if (businessIds.Count == 0) return [];

        var branches = db.Sucursales.AsNoTracking()
            .Where(s => s.Activo && businessIds.Contains(s.IdBarberia) &&
                        db.Barberias.Any(b => b.IdBarberia == s.IdBarberia && b.Activo))
            .Where(s => !servicioId.HasValue || db.Sucursalservicios.Any(offer =>
                offer.IdSucursal == s.IdSucursal && offer.IdServicio == servicioId.Value && offer.Activo &&
                db.Servicios.Any(service => service.IdServicio == offer.IdServicio &&
                    service.IdBarberia == s.IdBarberia && service.Activo &&
                    service.Nombre.StartsWith(CutServicePrefix))));

        return await branches
            .OrderBy(s => s.IdBarberia)
            .ThenBy(s => s.Nombre)
            .Select(s => new SearchBranchRow
            {
                Id = s.IdSucursal,
                IdBarberia = s.IdBarberia,
                IdSucursalServicio = servicioId.HasValue
                    ? db.Sucursalservicios
                        .Where(offer => offer.IdSucursal == s.IdSucursal &&
                                        offer.IdServicio == servicioId.Value && offer.Activo)
                        .Select(offer => (int?)offer.IdSucursalServicio)
                        .FirstOrDefault()
                    : null,
                Nombre = s.Nombre,
                Direccion = s.Direccion,
                Zona = s.Zona,
                Ciudad = s.Ciudad
            })
            .ToListAsync(ct);
    }

    public static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371.0;
        var dLat = (lat2 - lat1) * Math.PI / 180.0;
        var dLon = (lon2 - lon1) * Math.PI / 180.0;
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(lat1 * Math.PI / 180.0) * Math.Cos(lat2 * Math.PI / 180.0) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return R * c;
    }

    public async Task<List<string>> GetActiveServiceNamesAsync(CancellationToken ct)
    {
        return await db.Servicios.AsNoTracking()
            .Where(s => s.Activo && db.Barberias.Any(b =>
                b.IdBarberia == s.IdBarberia && b.Activo &&
                db.Sucursalservicios.Any(offer =>
                    offer.IdServicio == s.IdServicio && offer.Activo &&
                    db.Sucursales.Any(branch =>
                        branch.IdSucursal == offer.IdSucursal &&
                        branch.IdBarberia == b.IdBarberia &&
                        branch.Activo))))
            .Select(s => s.Nombre)
            .Distinct()
            .OrderBy(n => n)
            .ToListAsync(ct);
    }

    public async Task<List<MapBranchDto>> GetMapBranchesAsync(MapFilterForm filter, CancellationToken ct)
    {
        var branchesQuery = from s in db.Sucursales.AsNoTracking()
                            join b in db.Barberias.AsNoTracking() on s.IdBarberia equals b.IdBarberia
                            where s.Activo && b.Activo
                            select new { s, b };

        if (!string.IsNullOrWhiteSpace(filter.Texto))
        {
            var text = filter.Texto.Trim();
            branchesQuery = branchesQuery.Where(x => x.b.Nombre.Contains(text) || x.s.Nombre.Contains(text) || x.s.Direccion.Contains(text) || (x.s.Zona != null && x.s.Zona.Contains(text)) || x.s.Ciudad.Contains(text));
        }

        if (!string.IsNullOrWhiteSpace(filter.Servicio))
        {
            var service = filter.Servicio.Trim();
            branchesQuery = branchesQuery.Where(x => (from ss in db.Sucursalservicios
                                                     join sv in db.Servicios on ss.IdServicio equals sv.IdServicio
                                                     where ss.IdSucursal == x.s.IdSucursal && ss.Activo &&
                                                           sv.IdBarberia == x.b.IdBarberia &&
                                                           sv.Activo && sv.Nombre.Contains(service)
                                                     select ss.IdSucursalServicio).Any());
        }

        var branches = await branchesQuery.ToListAsync(ct);
        if (branches.Count == 0) return [];

        var branchIds = branches.Select(x => x.s.IdSucursal).ToList();

        var ratings = await (from rating in VisibleRatings().AsNoTracking()
                             join c in db.Citas.AsNoTracking() on rating.IdCita equals c.IdCita
                             join ss in db.Sucursalservicios.AsNoTracking() on c.IdSucursalServicio equals ss.IdSucursalServicio
                             where c.Estado == "completada" && branchIds.Contains(ss.IdSucursal)
                             group rating by ss.IdSucursal into g
                             select new { BranchId = g.Key, Score = g.Average(r => (double)r.Puntuacion), Count = g.Count() })
                             .ToDictionaryAsync(r => r.BranchId, r => (Score: r.Score, Count: r.Count), ct);

        var branchServices = await (from ss in db.Sucursalservicios.AsNoTracking()
                                    join sv in db.Servicios.AsNoTracking() on ss.IdServicio equals sv.IdServicio
                                    join branch in db.Sucursales.AsNoTracking() on ss.IdSucursal equals branch.IdSucursal
                                    join business in db.Barberias.AsNoTracking() on branch.IdBarberia equals business.IdBarberia
                                    where branchIds.Contains(ss.IdSucursal) && ss.Activo && sv.Activo &&
                                          sv.IdBarberia == business.IdBarberia
                                    select new { ss.IdSucursal, sv.Nombre })
                                    .ToListAsync(ct);

        var servicesLookup = branchServices
            .GroupBy(x => x.IdSucursal)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Nombre).Distinct().ToList());

        var result = new List<MapBranchDto>(branches.Count);
        foreach (var item in branches)
        {
            var s = item.s;
            var b = item.b;
            var dto = new MapBranchDto
            {
                IdSucursal = s.IdSucursal,
                IdBarberia = b.IdBarberia,
                BarberiaNombre = b.Nombre,
                SucursalNombre = s.Nombre,
                Direccion = s.Direccion,
                Zona = s.Zona,
                Ciudad = s.Ciudad,
                Telefono = s.Telefono,
                Latitud = s.Latitud,
                Longitud = s.Longitud,
                Servicios = servicesLookup.GetValueOrDefault(s.IdSucursal, [])
            };

            if (ratings.TryGetValue(s.IdSucursal, out var r))
            {
                dto.Calificacion = r.Score;
                dto.Opiniones = r.Count;
            }

            if (filter.Lat.HasValue && filter.Lon.HasValue && dto.TieneCoordenadas)
            {
                dto.DistanciaKm = Math.Round(HaversineKm(filter.Lat.Value, filter.Lon.Value, (double)dto.Latitud!.Value, (double)dto.Longitud!.Value), 2);
            }

            if (filter.RadioKm.HasValue && dto.DistanciaKm.HasValue && dto.DistanciaKm.Value > filter.RadioKm.Value)
            {
                continue;
            }

            result.Add(dto);
        }

        return result;
    }
}
