namespace Proyecto.Api.Models;

/// <summary>Pedido de visita e instalación para un día. Reglas en docs/dominio.md y Services/TurnoService.cs.</summary>
public class Turno
{
    public int Id { get; set; }

    /// <summary>8 caracteres sin guion (se muestra XXXX-XXXX). Único.</summary>
    public string Codigo { get; set; } = "";

    public string ClienteId { get; set; } = "";
    public Usuario? Cliente { get; set; }

    public DateOnly Fecha { get; set; }
    public string Direccion { get; set; } = "";
    public string Localidad { get; set; } = "";
    public string? Observaciones { get; set; }

    public EstadoTurno Estado { get; set; } = EstadoTurno.EnEspera;

    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
}
