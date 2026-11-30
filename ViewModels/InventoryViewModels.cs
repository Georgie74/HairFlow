using System.ComponentModel.DataAnnotations;

namespace HairFlow.ViewModels;

public sealed class InventarioIndexViewModel
{
    public bool PuedeRegistrarMovimientos { get; set; }
    public int? BarberiaId { get; set; }
    public int? SucursalId { get; set; }
    public string? SucursalNombre { get; set; }
    public List<InventarioBarberiaOption> Barberias { get; set; } = [];
    public List<InventarioSucursalOption> Sucursales { get; set; } = [];
    public List<InventarioProductoRow> Productos { get; set; } = [];
}

public sealed class InventarioBarberiaOption
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
}

public sealed class InventarioSucursalOption
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
}

public sealed class InventarioProductoRow
{
    public int IdProducto { get; set; }
    public string Nombre { get; set; } = "";
    public string Unidad { get; set; } = "";
    public bool Activo { get; set; }
    public int? Stock { get; set; }
}

public sealed class ProductoForm
{
    [Required, StringLength(100)]
    public string Nombre { get; set; } = "";

    [Required, StringLength(30)]
    public string Unidad { get; set; } = "";

    public int BarberiaId { get; set; }
    public string BarberiaNombre { get; set; } = "";
    public int? IdProducto { get; set; }
    public bool EsEdicion { get; set; }
}

public sealed class ConfirmarDesactivacionProducto
{
    public int IdProducto { get; set; }
    public int BarberiaId { get; set; }
    public string Nombre { get; set; } = "";
    public string BarberiaNombre { get; set; } = "";
}

public sealed class InventarioMovimientoForm
{
    [Required, RegularExpression("^(entrada|salida)$")]
    public string Tipo { get; set; } = "entrada";

    [Range(1, int.MaxValue)]
    public int Cantidad { get; set; } = 1;

    [StringLength(150)]
    public string? Motivo { get; set; }

    public int ProductoId { get; set; }
    public string ProductoNombre { get; set; } = "";
    public int SucursalId { get; set; }
    public string SucursalNombre { get; set; } = "";
    public int? StockActual { get; set; }
}

public sealed class InventarioMovimientosViewModel
{
    public int SucursalId { get; set; }
    public string SucursalNombre { get; set; } = "";
    public int? ProductoId { get; set; }
    public string? ProductoNombre { get; set; }
    public int Pagina { get; set; }
    public int Paginas { get; set; }
    public int Total { get; set; }
    public List<InventarioMovimientoRow> Movimientos { get; set; } = [];
}

public sealed class InventarioMovimientoRow
{
    public int IdMovimiento { get; set; }
    public int ProductoId { get; set; }
    public string ProductoNombre { get; set; } = "";
    public string Tipo { get; set; } = "";
    public int Cantidad { get; set; }
    public string? Motivo { get; set; }
    public DateTime Fecha { get; set; }
    public string Usuario { get; set; } = "";
}
