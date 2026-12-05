using System;
using System.Collections.Generic;

namespace Modelo.Entidades.Nomina
{
    public class AguinaldoPreviewItem
    {
        public int employee_id { get; set; }
        public int codigo_empleado { get; set; }
        public int contrato { get; set; }
        public string nombre { get; set; } = string.Empty;
        public string identificacion { get; set; } = string.Empty;
        public int department_id { get; set; }
        public string cliente_area { get; set; } = string.Empty;
        public string tipo_empleado { get; set; } = "Permanente";
        public string cargo { get; set; } = string.Empty;
        public string estructura_nombre { get; set; } = string.Empty;
        public string categoria_aguinaldo { get; set; } = "OPERATIVO"; // ADMINISTRATIVO | SUPERVISOR | OPERATIVO
        public bool asume_salario_completo { get; set; }
        public bool en_subsidio { get; set; }
        public DateTime? fecha_ingreso { get; set; }
        public decimal salario_base { get; set; }
        public decimal compensatorio_mensual { get; set; }
        public decimal dias_aguinaldo { get; set; }
        public decimal monto_aguinaldo_base { get; set; }
        public decimal otros_ingresos_compensatorio { get; set; }
        public decimal bonos { get; set; }
        public decimal prestamos { get; set; }
        public decimal otras_deducciones { get; set; }
        public string tipo_pago { get; set; } = "TRANSFERENCIA";
        public string numero_cheque { get; set; } = string.Empty;
        public bool seleccionado { get; set; } = true;
        public bool editado_manual { get; set; } = false;

        public decimal salario_total_mensual => Math.Round(salario_base + compensatorio_mensual, 2);
        public decimal total_devengado => Math.Round(monto_aguinaldo_base + otros_ingresos_compensatorio + bonos, 2);
        public decimal total_deducciones => Math.Round(prestamos + otras_deducciones, 2);
        public decimal total_neto => Math.Round(total_devengado - total_deducciones, 2);
    }

    public class CreateAguinaldoPayrollRequest
    {
        public DateTime Inicio { get; set; }
        public DateTime Fin { get; set; }
        public string Nombre { get; set; } = string.Empty;
        public bool AgruparPorCliente { get; set; } = true;
        public List<AguinaldoPreviewItem> Param { get; set; } = new();
    }
}
