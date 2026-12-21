using System;
using Newtonsoft.Json;

namespace Modelo.Report
{
    public class ReporteCierreMarcadas
    {
        [JsonIgnore]
        public string? nombre_cliente { get; set; }
        public DateTime fecha_asistencia { get; set; }
        public int id_empleado { get; set; }
        [JsonIgnore]
        public int tarea_id { get; set; }
        public string? nombre_empleado { get; set; }
        public string? tipo_empleado { get; set; }
        public string? area_nombre { get; set; }
        public string? entrada_movimiento { get; set; }
        public string? salida_movimiento { get; set; }
        public decimal horas_totales { get; set; }
        public decimal horas_extras { get; set; }
        [JsonIgnore]
        public DateTime fecha_registro { get; set; }
        [JsonIgnore]
        public DateTime? fecha_actualizacion { get; set; }
        public string? cargo { get; set; }
        public decimal horas_normales_cobrables { get; set; }
        public decimal horas_extras_cobrables { get; set; }
        public string? regla_aplicada { get; set; }
        public decimal horas_extras_autorizadas { get; set; }
        public string? autorizado_por { get; set; }
        public int? ticket_autorizacion_id { get; set; }
        public string? tareas_he_autorizadas { get; set; }
        public string? estado_autorizacion_he { get; set; }
        public string? token_recibo_he { get; set; }
    }
}
