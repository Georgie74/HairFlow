using System.Security.Claims;
using HairFlow.Data;
using HairFlow.Models;
using HairFlow.Services;
using HairFlow.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HairFlow.Controllers;

[Authorize]
public sealed class ReservasController(
    HairFlowContext db,
    ReservationService reservationService,
    AvailabilityService availability,
    ResourceAccessService access) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([Bind("Fecha,EmpleadoId,Estado,Page")] ReservationList filter, string? role, CancellationToken ct)
    {
        var roles = AccountService.Roles.Where(User.IsInRole).ToList();
        if (roles.Count == 0) return Forbid();
        role ??= roles.FirstOrDefault();
        if (role is null || !roles.Contains(role)) return Forbid();

        filter.Role = role;
        filter.Roles = roles;
        if (filter.Page < 1 || filter.Page > 10000) filter.Page = 1;

        IQueryable<Cita> query = access.HistoricalAppointments(User, role);

        if (filter.Fecha.HasValue)
        {
            query = query.Where(c => c.Fecha == filter.Fecha.Value);
        }
        if (filter.EmpleadoId.HasValue && filter.EmpleadoId.Value > 0)
        {
            query = query.Where(c => c.IdEmpleado == filter.EmpleadoId.Value);
        }
        if (!string.IsNullOrWhiteSpace(filter.Estado))
        {
            query = query.Where(c => c.Estado == filter.Estado);
        }

        query = query.OrderByDescending(c => c.Fecha)
                     .ThenByDescending(c => c.HoraInicio)
                     .ThenByDescending(c => c.IdCita);

        var rows = await query.Skip((filter.Page - 1) * 20).Take(21).ToListAsync(ct);
        filter.HasNext = rows.Count > 20;
        filter.Citas = rows.Take(20).ToList();

        var offerIds = filter.Citas.Select(c => c.IdSucursalServicio).Distinct().ToList();
        var empIds = filter.Citas.Select(c => c.IdEmpleado).Distinct().ToList();

        var offers = await (from o in db.Sucursalservicios
                            join s in db.Servicios on o.IdServicio equals s.IdServicio
                            where offerIds.Contains(o.IdSucursalServicio)
                            select new { o.IdSucursalServicio, s.Nombre }).ToListAsync(ct);
        filter.ServiciosNombres = offers.ToDictionary(o => o.IdSucursalServicio, o => o.Nombre);

        var branches = await (from o in db.Sucursalservicios
                              join b in db.Sucursales on o.IdSucursal equals b.IdSucursal
                              where offerIds.Contains(o.IdSucursalServicio)
                              select new { o.IdSucursalServicio, b.Nombre }).ToListAsync(ct);
        filter.SucursalesNombres = branches.ToDictionary(b => b.IdSucursalServicio, b => b.Nombre);

        var employees = await db.Empleados.AsNoTracking()
                                .Where(e => empIds.Contains(e.IdEmpleado))
                                .Select(e => new { e.IdEmpleado, Nombre = e.Nombre + " " + e.Apellido })
                                .ToListAsync(ct);
        filter.EmpleadosNombres = employees.ToDictionary(e => e.IdEmpleado, e => e.Nombre);

        if (role is "propietario" or "encargado")
        {
            var branchIds = await access.Branches(User, role).Select(b => b.IdSucursal).ToListAsync(ct);
            filter.EmpleadosFiltro = await db.Empleados.AsNoTracking()
                .Where(e => branchIds.Contains(e.IdSucursal) && e.Activo)
                .OrderBy(e => e.Nombre)
                .ToListAsync(ct);
        }

        return View(filter);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var cita = await reservationService.Visible(User).SingleOrDefaultAsync(c => c.IdCita == id, ct);
        if (cita is null) return NotFound();

        var sucursal = await (from o in db.Sucursalservicios
                              join b in db.Sucursales on o.IdSucursal equals b.IdSucursal
                              where o.IdSucursalServicio == cita.IdSucursalServicio
                              select b.Nombre).FirstOrDefaultAsync(ct) ?? "Sucursal";

        var servicio = await (from o in db.Sucursalservicios
                              join s in db.Servicios on o.IdServicio equals s.IdServicio
                              where o.IdSucursalServicio == cita.IdSucursalServicio
                              select s.Nombre).FirstOrDefaultAsync(ct) ?? "Servicio";

        var empleado = await db.Empleados.AsNoTracking()
                               .Where(e => e.IdEmpleado == cita.IdEmpleado)
                               .Select(e => e.Nombre + " " + e.Apellido)
                               .FirstOrDefaultAsync(ct) ?? "Empleado";

        var historial = await db.Historialestadoscita.AsNoTracking()
                                .Where(h => h.IdCita == id)
                                .OrderBy(h => h.FechaCambio).ThenBy(h => h.IdHistorial)
                                .ToListAsync(ct);

        var atenciones = await db.Atencionescita.AsNoTracking()
                                 .Where(a => a.IdCita == id)
                                 .OrderBy(a => a.InicioReal)
                                 .ToListAsync(ct);

        var solicitudes = await db.Solicitudesreserva.AsNoTracking()
                                  .Where(s => s.IdCita == id)
                                  .OrderBy(s => s.FechaSolicitud)
                                  .ToListAsync(ct);

        bool isClient = User.IsInRole("cliente") && cita.IdUsuario == AccountService.UserId(User);
        bool isManage = await reservationService.CanManage(User, id, ct);
        bool isWorker = await access.Appointments(User, "empleado").AnyAsync(c => c.IdCita == id, ct);

        var model = new ReservationDetail
        {
            Cita = cita,
            Servicio = servicio,
            Sucursal = sucursal,
            Empleado = empleado,
            Historial = historial,
            Atenciones = atenciones,
            Solicitudes = solicitudes,
            Cliente = isClient,
            Gestion = isManage,
            Trabajador = isWorker
        };

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(
        [FromQuery] int? sucursalId,
        [FromQuery] int? empleadoId,
        [FromQuery] int? ofertaId,
        [FromQuery] DateOnly? fecha,
        [FromQuery] TimeSpan? hora,
        CancellationToken ct)
    {
        if (!User.IsInRole("cliente") || !User.HasClaim("permission", "reservarCitas"))
            return Forbid();

        var vm = new ReservationCreateView();
        vm.Sucursales = await db.Sucursales.AsNoTracking()
            .Where(s => s.Activo && db.Barberias.Any(b => b.IdBarberia == s.IdBarberia && b.Activo))
            .OrderBy(s => s.Nombre).ToListAsync(ct);

        int selectedSucursal = sucursalId ?? (vm.Sucursales.Count == 1 ? vm.Sucursales[0].IdSucursal : 0);
        vm.Form.SucursalId = selectedSucursal;

        if (selectedSucursal > 0 && vm.Sucursales.Any(s => s.IdSucursal == selectedSucursal))
        {
            var branch = vm.Sucursales.First(s => s.IdSucursal == selectedSucursal);
            vm.SucursalNombre = branch.Nombre;

            vm.Empleados = await db.Empleados.AsNoTracking()
                .Where(e => e.IdSucursal == selectedSucursal && e.Activo)
                .OrderBy(e => e.Nombre).ToListAsync(ct);

            vm.Ofertas = await (from o in db.Sucursalservicios
                                join s in db.Servicios on o.IdServicio equals s.IdServicio
                                join b in db.Sucursales on o.IdSucursal equals b.IdSucursal
                                where o.IdSucursal == selectedSucursal && o.Activo && s.Activo && s.IdBarberia == b.IdBarberia
                                select new OfertaOpcion(o.IdSucursalServicio, $"{s.Nombre} (Bs. {o.Precio:0.00})", o.DuracionMinutos))
                                .ToListAsync(ct);

            if (empleadoId.HasValue && vm.Empleados.Any(e => e.IdEmpleado == empleadoId.Value))
            {
                vm.Form.EmpleadoId = empleadoId.Value;
                var emp = vm.Empleados.First(e => e.IdEmpleado == empleadoId.Value);
                vm.EmpleadoNombre = $"{emp.Nombre} {emp.Apellido}";
            }

            if (ofertaId.HasValue && vm.Ofertas.Any(o => o.Id == ofertaId.Value))
            {
                vm.Form.OfertaId = ofertaId.Value;
                var off = vm.Ofertas.First(o => o.Id == ofertaId.Value);
                vm.ServicioNombre = off.Nombre;
                vm.Duracion = off.Duracion;
            }

            var selectedFecha = fecha ?? DateOnly.FromDateTime(reservationService.LocalNow.AddDays(1));
            vm.Form.Fecha = selectedFecha;

            if (vm.Form.EmpleadoId > 0 && vm.Form.OfertaId > 0 && vm.Form.Fecha != default)
            {
                vm.HorasDisponibles = await availability.FindAsync(selectedSucursal, vm.Form.EmpleadoId, vm.Form.OfertaId, vm.Form.Fecha, ct);
                if (hora.HasValue && vm.HorasDisponibles.Contains(hora.Value))
                {
                    vm.Form.Hora = hora.Value;
                }
            }
        }

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ReservationForm form, CancellationToken ct)
    {
        if (!User.IsInRole("cliente") || !User.HasClaim("permission", "reservarCitas"))
            return Forbid();

        if (!ModelState.IsValid)
        {
            var vm = await BuildCreateViewAsync(form, ct);
            return View(vm);
        }

        var result = await reservationService.CreateAsync(User, form, ct);
        if (!result.Success)
        {
            ModelState.AddModelError("", result.Error ?? "Error al registrar la reserva.");
            var vm = await BuildCreateViewAsync(form, ct);
            return View(vm);
        }

        TempData["SuccessMessage"] = "Tu reserva ha sido registrada exitosamente en estado pendiente.";
        return RedirectToAction(nameof(Details), new { id = result.Id!.Value });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Action(int id, ReservationAction action, CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Datos de acción o motivo no válidos.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var result = await reservationService.ActAsync(User, id, action, ct);
        if (!result.Success)
        {
            TempData["ErrorMessage"] = result.Error ?? "No se pudo realizar la acción.";
        }
        else
        {
            TempData["SuccessMessage"] = $"Acción '{action.Accion}' procesada exitosamente.";
        }

        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task<ReservationCreateView> BuildCreateViewAsync(ReservationForm form, CancellationToken ct)
    {
        var vm = new ReservationCreateView { Form = form };
        vm.Sucursales = await db.Sucursales.AsNoTracking()
            .Where(s => s.Activo && db.Barberias.Any(b => b.IdBarberia == s.IdBarberia && b.Activo))
            .OrderBy(s => s.Nombre).ToListAsync(ct);

        if (form.SucursalId > 0 && vm.Sucursales.Any(s => s.IdSucursal == form.SucursalId))
        {
            var branch = vm.Sucursales.First(s => s.IdSucursal == form.SucursalId);
            vm.SucursalNombre = branch.Nombre;

            vm.Empleados = await db.Empleados.AsNoTracking()
                .Where(e => e.IdSucursal == form.SucursalId && e.Activo)
                .OrderBy(e => e.Nombre).ToListAsync(ct);

            vm.Ofertas = await (from o in db.Sucursalservicios
                                join s in db.Servicios on o.IdServicio equals s.IdServicio
                                join b in db.Sucursales on o.IdSucursal equals b.IdSucursal
                                where o.IdSucursal == form.SucursalId && o.Activo && s.Activo && s.IdBarberia == b.IdBarberia
                                select new OfertaOpcion(o.IdSucursalServicio, $"{s.Nombre} (Bs. {o.Precio:0.00})", o.DuracionMinutos))
                                .ToListAsync(ct);

            if (form.EmpleadoId > 0 && vm.Empleados.Any(e => e.IdEmpleado == form.EmpleadoId))
            {
                var emp = vm.Empleados.First(e => e.IdEmpleado == form.EmpleadoId);
                vm.EmpleadoNombre = $"{emp.Nombre} {emp.Apellido}";
            }

            if (form.OfertaId > 0 && vm.Ofertas.Any(o => o.Id == form.OfertaId))
            {
                var off = vm.Ofertas.First(o => o.Id == form.OfertaId);
                vm.ServicioNombre = off.Nombre;
                vm.Duracion = off.Duracion;
            }

            if (form.EmpleadoId > 0 && form.OfertaId > 0 && form.Fecha != default)
            {
                vm.HorasDisponibles = await availability.FindAsync(form.SucursalId, form.EmpleadoId, form.OfertaId, form.Fecha, ct);
            }
        }
        return vm;
    }
}
