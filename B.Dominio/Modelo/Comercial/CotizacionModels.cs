using System;
using System.Collections.Generic;

namespace Modelo.Comercial
{
    public class Cotizacion
    {
        public Guid Id { get; set; }
        public string ClienteNombre { get; set; }
        public DateTime FechaCreacion { get; set; }
        public string CreadoPor { get; set; }
        public string TipoCosteo { get; set; }
        public decimal UtilidadPorcentaje { get; set; }
        public decimal CostoTotal { get; set; }
        public decimal TarifaSugerida { get; set; }
        public decimal TarifaAcordada { get; set; }
        public string Estado { get; set; }
        public string? NumeroCotizacion { get; set; }
        public string Moneda { get; set; } = "NIO";
        public decimal TipoCambio { get; set; } = 37.0000m;

        public bool EsDolares => string.Equals(Moneda, "USD", StringComparison.OrdinalIgnoreCase);
        public string MonedaSimbolo => EsDolares ? "USD $" : "C$";
        public string MonedaSimboloCorto => EsDolares ? "$" : "C$";
        public string MonedaNombre => EsDolares ? "Dólar Estadounidense (USD)" : "Córdoba (C$)";
        
        public CotizacionPersonalDetalle PersonalDetalle { get; set; }
        public CotizacionProduccionDetalle ProduccionDetalle { get; set; }
        public List<CotizacionProduccionDetalle> ProduccionDetalles { get; set; } = new List<CotizacionProduccionDetalle>();
        
        public List<CotizacionEppDetalle> EppDetalles { get; set; } = new List<CotizacionEppDetalle>();
        public List<CotizacionViaticoDetalle> ViaticoDetalles { get; set; } = new List<CotizacionViaticoDetalle>();
        public List<CotizacionMaterialDetalle> MaterialDetalles { get; set; } = new List<CotizacionMaterialDetalle>();
        public List<CotizacionMaquinariaDetalle> MaquinariaDetalles { get; set; } = new List<CotizacionMaquinariaDetalle>();
    }

    public class CotizacionPersonalDetalle
    {
        public Guid CotizacionId { get; set; }
        public decimal SalarioBase { get; set; }
        public decimal PrestacionesFactor { get; set; }
        public decimal ViaticosTotales { get; set; }
        public decimal EppTotales { get; set; }
        public decimal Supervision { get; set; }
        public decimal Cargos { get; set; }
        public decimal Seguros { get; set; }
        public decimal GastosOperativos { get; set; }
        public string Turno { get; set; } = "";
        public decimal HorasTurno { get; set; } = 8m;
        public decimal TarifaExtra { get; set; }
        public decimal TarifaFeriado { get; set; }
        public decimal TarifaDomingo { get; set; }
        public int DiasFeriados { get; set; } = 15;
        public bool RecargoDoble { get; set; }
        public decimal MontoAdicionalHoraExtra { get; set; } = 15.0m;
        public decimal HorasSemanales { get; set; } = 48.0m;

        public string HorasTurnoTexto => HorasTurno % 1m == 0m
            ? ((int)HorasTurno).ToString()
            : HorasTurno.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);

        public static decimal GetDefaultHorasPorTurno(string? turnoNombre)
        {
            if (string.IsNullOrWhiteSpace(turnoNombre)) return 8m;
            var t = turnoNombre.Trim().ToLowerInvariant();
            if (t.Contains("noct") || t.Contains("noche")) return 7m;
            if (t.Contains("mixt")) return 7.5m;
            return 8m;
        }

        public decimal GetDiasTrabajoMes(decimal domingosAnio = 52m)
        {
            if (HorasSemanales > 0m && HorasSemanales < 48m)
            {
                decimal hrsDia = HorasTurno > 0m ? HorasTurno : GetDefaultHorasPorTurno(Turno);
                if (hrsDia <= 0m) hrsDia = 8m;
                return Math.Round((HorasSemanales / hrsDia) * (52m / 12m), 4);
            }
            return (360m - domingosAnio - (decimal)DiasFeriados) / 12m;
        }
    }

    public class CotizacionProduccionDetalle
    {
        public long Id { get; set; }
        public Guid CotizacionId { get; set; }
        public string SkuNombre { get; set; }
        public string Turno { get; set; } = "Diurno";
        public int ProduccionDiaria { get; set; }
        public decimal ManoObraUnitaria { get; set; }
        public decimal MaterialesTotales { get; set; }
        public decimal MermaPorcentaje { get; set; }
        public decimal UtilidadPorcentaje { get; set; } = 35.00m;
        public decimal DiasOperativosMes { get; set; } = 26.00m;
        public decimal TurnosAsignadosMes { get; set; } = 26.00m;
        public decimal AmortizacionUnitaria { get; set; }
        public decimal BodegaUnitaria { get; set; }
        public Guid? PersonalCotizacionId { get; set; }
        public int CantidadTrabajadores { get; set; } = 1;
        public decimal TarifaSugerida { get; set; }
        public decimal TarifaAcordada { get; set; }
    }

    public class CotizacionEppDetalle
    {
        public Guid CotizacionId { get; set; }
        public int? EppId { get; set; }
        public string Nombre { get; set; }
        public decimal Cantidad { get; set; }
        public decimal MesesProrrateo { get; set; }
        public decimal CostoUnitario { get; set; }
        public decimal CostoMensual { get; set; }
    }

    public class CotizacionViaticoDetalle
    {
        public Guid CotizacionId { get; set; }
        public int? ViaticoId { get; set; }
        public string Nombre { get; set; }
        public decimal CostoMensual { get; set; }
    }

    public class CotizacionMaterialDetalle
    {
        public Guid CotizacionId { get; set; }
        public int? MaterialId { get; set; }
        public string Nombre { get; set; }
        public decimal Cantidad { get; set; } = 1.0m;
        public decimal CostoUnitario { get; set; }
        public string? SkuNombre { get; set; }
        public decimal MesesProrrateo { get; set; } = 1.0m;
        public decimal PorcentajeDesembolso { get; set; } = 0.0m;
        public string TipoFinanciamiento { get; set; } = "PRORRATEO"; // "PRORRATEO" o "DESEMBOLSO"

        public decimal CostoTotalItem => Cantidad * CostoUnitario;
        public decimal MontoDesembolso => PorcentajeDesembolso > 0 ? CostoTotalItem * (PorcentajeDesembolso / 100.0m) : 0.0m;
        
        public decimal CostoCalculado => TipoFinanciamiento == "DESEMBOLSO"
            ? (CostoTotalItem + MontoDesembolso)
            : (MesesProrrateo > 0 ? CostoTotalItem / MesesProrrateo : CostoTotalItem);

        public decimal CostoMensual => CostoCalculado;
    }

    public class CotizacionMaquinariaDetalle
    {
        public Guid CotizacionId { get; set; }
        public int? MaquinariaId { get; set; }
        public string Nombre { get; set; }
        public decimal Precio { get; set; }
        public int Cantidad { get; set; }
        public int MesesProyeccion { get; set; }
        public int Personas { get; set; } = 1;
        public decimal PorcentajeRepuestos { get; set; } = 0m;
        public string TipoConcepto { get; set; } = "Maquinaria";
        public decimal ProyeccionMensual { get; set; }
        public string? SkuNombre { get; set; }
    }

    public class SaveCotizacionRequest
    {
        public string ClienteNombre { get; set; }
        public string TipoCosteo { get; set; }
        public decimal UtilidadPorcentaje { get; set; }
        public decimal CostoTotal { get; set; }
        public decimal TarifaSugerida { get; set; }
        public decimal TarifaAcordada { get; set; }
        
        public CotizacionPersonalDetalle PersonalDetalle { get; set; }
        public CotizacionProduccionDetalle ProduccionDetalle { get; set; }
        public List<CotizacionProduccionDetalle> ProduccionDetalles { get; set; } = new List<CotizacionProduccionDetalle>();
        
        public List<CotizacionEppDetalle> EppDetalles { get; set; } = new List<CotizacionEppDetalle>();
        public List<CotizacionViaticoDetalle> ViaticoDetalles { get; set; } = new List<CotizacionViaticoDetalle>();
        public List<CotizacionMaterialDetalle> MaterialDetalles { get; set; } = new List<CotizacionMaterialDetalle>();
        public List<CotizacionMaquinariaDetalle> MaquinariaDetalles { get; set; } = new List<CotizacionMaquinariaDetalle>();
    }
}
