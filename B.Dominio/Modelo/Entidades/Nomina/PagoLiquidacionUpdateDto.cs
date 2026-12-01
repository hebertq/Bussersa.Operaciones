namespace Modelo.Entidades.Nomina
{
    public class PagoLiquidacionUpdateDto
    {
        public int payslip_id { get; set; }
        public string tipo_pago { get; set; } = "EFECTIVO";
        public string numero_cheque { get; set; } = string.Empty;
    }
}
