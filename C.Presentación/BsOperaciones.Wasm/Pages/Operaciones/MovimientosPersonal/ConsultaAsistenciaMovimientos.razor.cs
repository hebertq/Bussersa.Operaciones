using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using HostService.Interfaces;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using Modelo.Admin;
using Modelo.ClasesGenericas;
using Modelo.Interfaces;
using MudBlazor;
using NPOI.SS.UserModel;
using NPOI.XSSF.UserModel;

namespace BsOperaciones.Pages.Operaciones.MovimientosPersonal
{
    public partial class ConsultaAsistenciaMovimientos : ComponentBase
    {
        [Inject] private IOdooService _odooService { get; set; } = null!;
        [Inject] private ISnackbar _snackbar { get; set; } = null!;
        [Inject] private IJSRuntime _js { get; set; } = null!;
        [Inject] private AuthenticationStateProvider _authStateProvider { get; set; } = null!;
        [Inject] private IUserInfo _userInfo { get; set; } = null!;
        [Inject] private NavigationManager _navigation { get; set; } = null!;

        // --- PARÁMETROS Y ESTADO DE FILTROS ---
        protected DateTime? fechaDesde = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        protected DateTime? fechaHasta = DateTime.Today;
        protected string clienteSeleccionado = "TODOS";
        protected string areaSeleccionada = "TODAS";
        protected string supervisorSeleccionado = "TODOS";
        protected string filtroAsistencia = "TODOS";
        protected string textoBusqueda = string.Empty;
        protected bool estaCargando = false;

        // --- DATOS Y CATÁLOGOS ---
        protected List<MovimientoPersonalDiarioDto> todosMovimientos = new();
        protected List<MovimientoPersonalDiarioDto> movimientosFiltrados => todosMovimientos;
        private Dictionary<MovimientoPersonalDiarioDto, int> _indicePorFila = new(ReferenceEqualityComparer.Instance);
        protected List<string> listaClientes = new();
        protected List<string> listaAreas = new();
        protected List<string> listaSupervisores = new();

        protected bool TieneFiltroActivo =>
            clienteSeleccionado != "TODOS" ||
            areaSeleccionada != "TODAS" ||
            supervisorSeleccionado != "TODOS" ||
            filtroAsistencia != "TODOS" ||
            !string.IsNullOrWhiteSpace(textoBusqueda);

        protected int ObtenerIndiceFila(MovimientoPersonalDiarioDto item) =>
            _indicePorFila.TryGetValue(item, out var idx) ? idx : 0;

        // --- MÉTRICAS Y KPIS DE AUDITORÍA (PRECALCULADAS EN O(N) UNA SOLA VEZ POR CONSULTA) ---
        protected int TotalColaboradoresUnicos { get; private set; }
        protected int TotalAsistieron { get; private set; }
        protected int TotalAusencias { get; private set; }
        protected double PorcentajeAsistencia { get; private set; }
        protected decimal TotalHorasEfectivas { get; private set; }
        protected decimal TotalHorasExtras { get; private set; }
        protected int TotalRegistrosConHe { get; private set; }
        protected decimal TotalViaticosTrasp { get; private set; }
        protected decimal TotalViaticosAlim { get; private set; }
        protected decimal TotalViaticosBnc { get; private set; }
        protected decimal TotalViaticosGlobal { get; private set; }
        protected int TotalTicketsCreados { get; private set; }

        private void RecalcularMetricasYIndices()
        {
            var indices = new Dictionary<MovimientoPersonalDiarioDto, int>(todosMovimientos.Count, ReferenceEqualityComparer.Instance);
            var colaboradores = new HashSet<int>();
            int asistieron = 0, ausencias = 0, conHe = 0, tickets = 0;
            double horasEfectivas = 0;
            decimal horasExtras = 0, trasp = 0, alim = 0, bnc = 0;

            for (int i = 0; i < todosMovimientos.Count; i++)
            {
                var m = todosMovimientos[i];
                indices[m] = i + 1;
                colaboradores.Add(m.CodigoEmpleado);

                if (m.Asistio)
                {
                    asistieron++;
                    horasEfectivas += CalcularHorasEfectivas(m.HoraEntrada, m.HoraSalida, m.TiempoComida);
                    horasExtras += m.HorasExtras;
                    if (m.HorasExtras > 0) conHe++;
                }
                else
                {
                    ausencias++;
                }

                trasp += m.VtcoTrasp;
                alim += m.VtcoAlim;
                if (decimal.TryParse(m.Bnc, out var bVal)) bnc += bVal;

                if ((m.TicketRedmineId.HasValue && m.TicketRedmineId > 0) ||
                    (m.TicketViaticoId.HasValue && m.TicketViaticoId > 0) ||
                    (m.TicketBonoId.HasValue && m.TicketBonoId > 0) ||
                    (m.TicketAusenciaId.HasValue && m.TicketAusenciaId > 0) ||
                    (m.TicketHorasExtrasId.HasValue && m.TicketHorasExtrasId > 0))
                {
                    tickets++;
                }
            }

            _indicePorFila = indices;
            TotalColaboradoresUnicos = colaboradores.Count;
            TotalAsistieron = asistieron;
            TotalAusencias = ausencias;
            PorcentajeAsistencia = todosMovimientos.Count > 0 ? (asistieron * 100.0 / todosMovimientos.Count) : 0;
            TotalHorasEfectivas = (decimal)horasEfectivas;
            TotalHorasExtras = horasExtras;
            TotalRegistrosConHe = conHe;
            TotalViaticosTrasp = trasp;
            TotalViaticosAlim = alim;
            TotalViaticosBnc = bnc;
            TotalViaticosGlobal = trasp + alim + bnc;
            TotalTicketsCreados = tickets;
        }

        // --- CICLO DE VIDA ---
        protected override async Task OnInitializedAsync()
        {
            await CargarCatalogosIniciales();
            await ConsultarMovimientos();
        }

        private async Task CargarCatalogosIniciales()
        {
            try
            {
                var respOper = await _odooService.GetAllCombosHost("Operaciones");
                if (respOper?.Model != null && respOper.Model.Any())
                {
                    listaClientes = respOper.Model.Select(o => o.nombre.Trim()).Distinct().OrderBy(x => x).ToList();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al cargar operaciones: {ex.Message}");
            }
        }

        // --- CONSULTA PRINCIPAL AL BACKEND ---
        protected async Task ConsultarMovimientos()
        {
            if (!fechaDesde.HasValue || !fechaHasta.HasValue)
            {
                _snackbar.Add("Debe seleccionar un rango de fechas válido.", Severity.Warning);
                return;
            }

            if (fechaDesde.Value > fechaHasta.Value)
            {
                _snackbar.Add("La fecha de inicio no puede ser posterior a la fecha final.", Severity.Warning);
                return;
            }

            estaCargando = true;
            try
            {
                string? cParam = clienteSeleccionado != "TODOS" ? clienteSeleccionado : null;
                string? aParam = areaSeleccionada != "TODAS" ? areaSeleccionada : null;
                string? uParam = supervisorSeleccionado != "TODOS" ? supervisorSeleccionado : null;
                string? condParam = filtroAsistencia != "TODOS" ? filtroAsistencia : null;
                string? busqParam = !string.IsNullOrWhiteSpace(textoBusqueda) ? textoBusqueda.Trim() : null;

                var resp = await _odooService.ConsultarMovimientosAuditoria(
                    fechaDesde.Value, fechaHasta.Value, cParam, aParam, uParam, condParam, busqParam);

                if (resp?.Model != null)
                {
                    todosMovimientos = resp.Model.ToList();
                    RecalcularMetricasYIndices();

                    // Alimentar catálogos dinámicamente sin encogerlos cuando hay filtros secundarios activos
                    var clientesEncontrados = todosMovimientos.Select(m => m.Cliente).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct();
                    foreach (var c in clientesEncontrados)
                    {
                        if (!listaClientes.Contains(c)) listaClientes.Add(c);
                    }
                    listaClientes.Sort();

                    if ((uParam == null && condParam == null && busqParam == null) || !listaSupervisores.Any())
                    {
                        listaSupervisores = todosMovimientos
                            .Select(m => m.UsuarioRegistro)
                            .Where(u => !string.IsNullOrWhiteSpace(u))
                            .Distinct()
                            .OrderBy(x => x)
                            .ToList();
                    }
                    else if (uParam != null && !listaSupervisores.Contains(uParam))
                    {
                        listaSupervisores.Add(uParam);
                        listaSupervisores.Sort();
                    }

                    if ((aParam == null && uParam == null && condParam == null && busqParam == null) || !listaAreas.Any())
                    {
                        ActualizarCatalogoAreas();
                    }
                    else if (aParam != null && !listaAreas.Contains(aParam))
                    {
                        listaAreas.Add(aParam);
                        listaAreas.Sort();
                    }

                    if (todosMovimientos.Count == 0 && TieneFiltroActivo)
                    {
                        _snackbar.Add("No se encontraron registros para los filtros seleccionados.", Severity.Warning);
                    }
                    else
                    {
                        _snackbar.Add($"✅ Se encontraron {todosMovimientos.Count} movimientos.", Severity.Info);
                    }
                }
                else
                {
                    todosMovimientos.Clear();
                    RecalcularMetricasYIndices();
                    _snackbar.Add("No se encontraron registros para los filtros seleccionados.", Severity.Warning);
                }
            }
            catch (Exception ex)
            {
                _snackbar.Add($"Error al consultar movimientos: {ex.Message}", Severity.Error);
            }
            finally
            {
                estaCargando = false;
            }
        }

        protected async Task OnClienteChanged(string nuevoCliente)
        {
            clienteSeleccionado = nuevoCliente;
            areaSeleccionada = "TODAS";
            listaAreas.Clear();
            await ConsultarMovimientos();
        }

        protected async Task OnAreaChanged(string nuevaArea)
        {
            areaSeleccionada = nuevaArea;
            await ConsultarMovimientos();
        }

        protected async Task OnSupervisorChanged(string nuevoSupervisor)
        {
            supervisorSeleccionado = nuevoSupervisor;
            await ConsultarMovimientos();
        }

        protected async Task OnCondicionChanged(string nuevaCondicion)
        {
            filtroAsistencia = nuevaCondicion;
            await ConsultarMovimientos();
        }

        protected async Task OnBusquedaDebounced(string? texto)
        {
            textoBusqueda = texto ?? string.Empty;
            await ConsultarMovimientos();
        }

        private void ActualizarCatalogoAreas()
        {
            if (clienteSeleccionado == "TODOS")
            {
                listaAreas = todosMovimientos
                    .Select(m => m.Area)
                    .Where(a => !string.IsNullOrWhiteSpace(a))
                    .Distinct()
                    .OrderBy(x => x)
                    .ToList();
            }
            else
            {
                listaAreas = todosMovimientos
                    .Where(m => string.Equals(m.Cliente, clienteSeleccionado, StringComparison.OrdinalIgnoreCase))
                    .Select(m => m.Area)
                    .Where(a => !string.IsNullOrWhiteSpace(a))
                    .Distinct()
                    .OrderBy(x => x)
                    .ToList();
            }

            if (areaSeleccionada != "TODAS" && !listaAreas.Contains(areaSeleccionada))
            {
                areaSeleccionada = "TODAS";
            }
        }

        // --- RANGOS RÁPIDOS DE FECHA ---
        protected async Task SetRangoRapido(string tipo)
        {
            DateTime hoy = DateTime.Today;
            switch (tipo)
            {
                case "HOY":
                    fechaDesde = hoy;
                    fechaHasta = hoy;
                    break;
                case "AYER":
                    fechaDesde = hoy.AddDays(-1);
                    fechaHasta = hoy.AddDays(-1);
                    break;
                case "SEMANA":
                    int diff = (7 + (hoy.DayOfWeek - DayOfWeek.Monday)) % 7;
                    fechaDesde = hoy.AddDays(-1 * diff);
                    fechaHasta = hoy;
                    break;
                case "QUINCENA":
                    if (hoy.Day <= 15)
                    {
                        fechaDesde = new DateTime(hoy.Year, hoy.Month, 1);
                        fechaHasta = new DateTime(hoy.Year, hoy.Month, 15);
                    }
                    else
                    {
                        fechaDesde = new DateTime(hoy.Year, hoy.Month, 16);
                        fechaHasta = new DateTime(hoy.Year, hoy.Month, DateTime.DaysInMonth(hoy.Year, hoy.Month));
                    }
                    break;
                case "MES":
                    fechaDesde = new DateTime(hoy.Year, hoy.Month, 1);
                    fechaHasta = new DateTime(hoy.Year, hoy.Month, DateTime.DaysInMonth(hoy.Year, hoy.Month));
                    break;
                case "MES_ANTERIOR":
                    var mesAnt = hoy.AddMonths(-1);
                    fechaDesde = new DateTime(mesAnt.Year, mesAnt.Month, 1);
                    fechaHasta = new DateTime(mesAnt.Year, mesAnt.Month, DateTime.DaysInMonth(mesAnt.Year, mesAnt.Month));
                    break;
            }

            await ConsultarMovimientos();
        }

        protected async Task LimpiarFiltros()
        {
            fechaDesde = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
            fechaHasta = DateTime.Today;
            clienteSeleccionado = "TODOS";
            areaSeleccionada = "TODAS";
            supervisorSeleccionado = "TODOS";
            filtroAsistencia = "TODOS";
            textoBusqueda = string.Empty;
            await ConsultarMovimientos();
        }

        // --- CÁLCULO DE HORAS EFECTIVAS ---
        protected double CalcularHorasEfectivas(string horaEntrada, string horaSalida, string? tiempoComida)
        {
            if (string.IsNullOrWhiteSpace(horaEntrada) || string.IsNullOrWhiteSpace(horaSalida))
                return 0;

            if (!TimeSpan.TryParse(horaEntrada, out var entrada) || !TimeSpan.TryParse(horaSalida, out var salida))
                return 0;

            double diffHoras = (salida >= entrada)
                ? (salida - entrada).TotalHours
                : (salida.Add(TimeSpan.FromHours(24)) - entrada).TotalHours;

            double comida = 1.0;
            if (!string.IsNullOrWhiteSpace(tiempoComida) && double.TryParse(tiempoComida, out var cVal))
            {
                comida = cVal;
            }

            double efectivas = diffHoras - comida;
            return efectivas > 0 ? efectivas : 0;
        }

        // --- EXPORTACIÓN ROBUSTA A EXCEL (NPOI) ---
        protected async Task ExportarAExcel()
        {
            if (!movimientosFiltrados.Any())
            {
                _snackbar.Add("No hay movimientos para exportar.", Severity.Warning);
                return;
            }

            try
            {
                var workbook = new XSSFWorkbook();
                var sheet = workbook.CreateSheet("Auditoría Asistencia");

                // 1. Estilos
                var headerFont = workbook.CreateFont();
                headerFont.IsBold = true;
                headerFont.Color = NPOI.HSSF.Util.HSSFColor.White.Index;
                headerFont.FontHeightInPoints = 10;

                var headerStyle = workbook.CreateCellStyle();
                headerStyle.SetFont(headerFont);
                headerStyle.FillForegroundColor = NPOI.HSSF.Util.HSSFColor.RoyalBlue.Index;
                headerStyle.FillPattern = FillPattern.SolidForeground;
                headerStyle.Alignment = NPOI.SS.UserModel.HorizontalAlignment.Center;
                headerStyle.VerticalAlignment = VerticalAlignment.Center;

                var titleFont = workbook.CreateFont();
                titleFont.IsBold = true;
                titleFont.FontHeightInPoints = 14;
                titleFont.Color = NPOI.HSSF.Util.HSSFColor.DarkBlue.Index;

                var titleStyle = workbook.CreateCellStyle();
                titleStyle.SetFont(titleFont);

                var currencyFormat = workbook.CreateDataFormat().GetFormat("C$ #,##0.00");
                var currencyStyle = workbook.CreateCellStyle();
                currencyStyle.DataFormat = currencyFormat;

                // Verde claro (Aplica a Nómina, > 0) y Rojo claro (No Aplica a Nómina, > 0)
                var lightGreenColor = new XSSFColor(new byte[] { 198, 239, 206 }); // #C6EFCE
                var lightRedColor = new XSSFColor(new byte[] { 255, 199, 206 });   // #FFC7CE

                var currencyGreenStyle = (XSSFCellStyle)workbook.CreateCellStyle();
                currencyGreenStyle.DataFormat = currencyFormat;
                currencyGreenStyle.FillPattern = FillPattern.SolidForeground;
                currencyGreenStyle.SetFillForegroundColor(lightGreenColor);

                var currencyRedStyle = (XSSFCellStyle)workbook.CreateCellStyle();
                currencyRedStyle.DataFormat = currencyFormat;
                currencyRedStyle.FillPattern = FillPattern.SolidForeground;
                currencyRedStyle.SetFillForegroundColor(lightRedColor);

                var numberFormat = workbook.CreateDataFormat().GetFormat("#,##0.00");
                var numberStyle = workbook.CreateCellStyle();
                numberStyle.DataFormat = numberFormat;

                var boldFont = workbook.CreateFont();
                boldFont.IsBold = true;
                var totalStyle = workbook.CreateCellStyle();
                totalStyle.SetFont(boldFont);

                var totalCurrencyStyle = workbook.CreateCellStyle();
                totalCurrencyStyle.SetFont(boldFont);
                totalCurrencyStyle.DataFormat = currencyFormat;

                var totalGreenCurrencyStyle = (XSSFCellStyle)workbook.CreateCellStyle();
                totalGreenCurrencyStyle.SetFont(boldFont);
                totalGreenCurrencyStyle.DataFormat = currencyFormat;
                totalGreenCurrencyStyle.FillPattern = FillPattern.SolidForeground;
                totalGreenCurrencyStyle.SetFillForegroundColor(lightGreenColor);

                var totalRedCurrencyStyle = (XSSFCellStyle)workbook.CreateCellStyle();
                totalRedCurrencyStyle.SetFont(boldFont);
                totalRedCurrencyStyle.DataFormat = currencyFormat;
                totalRedCurrencyStyle.FillPattern = FillPattern.SolidForeground;
                totalRedCurrencyStyle.SetFillForegroundColor(lightRedColor);

                // 2. Título y Metadatos de Auditoría
                var rowTitle = sheet.CreateRow(0);
                var cellTitle = rowTitle.CreateCell(0);
                cellTitle.SetCellValue("BUSSERSA - REPORTE DE AUDITORÍA Y CONSULTA DE ASISTENCIA");
                cellTitle.CellStyle = titleStyle;

                var rowMeta = sheet.CreateRow(1);
                rowMeta.CreateCell(0).SetCellValue($"Rango: {fechaDesde:dd/MM/yyyy} al {fechaHasta:dd/MM/yyyy} | Cliente: {clienteSeleccionado} | Área: {areaSeleccionada} | Supervisor: {supervisorSeleccionado} | Generado el: {DateTime.Now:dd/MM/yyyy HH:mm}");

                // 3. Fila de Encabezados (Sin ID BD a petición del usuario, incluye todas las columnas operativas)
                string[] headers = new[]
                {
                    "#", "Fecha", "Cliente (Operación)", "Cliente Nómina (Préstamo)", "Área", "Carnet / Código", "Nombre del Colaborador",
                    "Puesto", "Turno", "Asistió", "Entrada", "Salida", "Comida (hrs)", "Horas Efectivas", "Horas Extras (hrs)", "Rango H.E.",
                    "Viático Transporte (C$)", "Viático Alimentación (C$)", "Bono / Nómina (C$)", "Total Viáticos / Bonos (C$)",
                    "Tipo Ausencia", "Días Ausencia", "Ticket Movimiento", "Ticket Viático", "Ticket Bono",
                    "Ticket Ausencia", "Ticket Horas Extras", "Estado H.E.", "Estado", "Registrado Por (Supervisor)", "Fecha Creación", "Observaciones"
                };

                var headerRow = sheet.CreateRow(3);
                headerRow.HeightInPoints = 25;
                for (int i = 0; i < headers.Length; i++)
                {
                    var cell = headerRow.CreateCell(i);
                    cell.SetCellValue(headers[i]);
                    cell.CellStyle = headerStyle;
                }

                // 4. Filas de Datos
                int rowIdx = 4;
                foreach (var m in movimientosFiltrados)
                {
                    var row = sheet.CreateRow(rowIdx);
                    row.CreateCell(0).SetCellValue(rowIdx - 3);
                    row.CreateCell(1).SetCellValue(m.Fecha.ToString("yyyy-MM-dd"));
                    row.CreateCell(2).SetCellValue(m.Cliente);
                    // En cliente nómina solo deben aparecer los que en asistencia estén marcados como préstamos
                    row.CreateCell(3).SetCellValue(m.EsPrestamo ? (m.ClienteOrigenNomina ?? string.Empty) : string.Empty);
                    row.CreateCell(4).SetCellValue(m.Area);
                    row.CreateCell(5).SetCellValue(m.CodigoEmpleado);
                    row.CreateCell(6).SetCellValue(m.NombreEmpleado);
                    row.CreateCell(7).SetCellValue(m.Puesto);
                    row.CreateCell(8).SetCellValue(m.TurnoNombre);
                    row.CreateCell(9).SetCellValue(m.Asistio ? "PRESENTE" : "AUSENTE");
                    row.CreateCell(10).SetCellValue(m.Asistio ? m.HoraEntrada : "--:--");
                    row.CreateCell(11).SetCellValue(m.Asistio ? m.HoraSalida : "--:--");
                    row.CreateCell(12).SetCellValue(m.Asistio ? m.TiempoComida : "0");

                    double horas = m.Asistio ? CalcularHorasEfectivas(m.HoraEntrada, m.HoraSalida, m.TiempoComida) : 0;
                    var cHoras = row.CreateCell(13);
                    cHoras.SetCellValue(horas);
                    cHoras.CellStyle = numberStyle;

                    var cHe = row.CreateCell(14);
                    cHe.SetCellValue(m.Asistio ? (double)m.HorasExtras : 0);
                    cHe.CellStyle = numberStyle;

                    row.CreateCell(15).SetCellValue(m.Asistio && m.HorasExtras > 0 && !string.IsNullOrWhiteSpace(m.HoraInicioExtra)
                        ? $"{m.HoraInicioExtra}-{m.HoraFinExtra}"
                        : "");

                    var cTrasp = row.CreateCell(16);
                    cTrasp.SetCellValue((double)m.VtcoTrasp);
                    cTrasp.CellStyle = m.VtcoTrasp > 0
                        ? (m.TraspAplicaNomina ? currencyGreenStyle : currencyRedStyle)
                        : currencyStyle;

                    var cAlim = row.CreateCell(17);
                    cAlim.SetCellValue((double)m.VtcoAlim);
                    cAlim.CellStyle = m.VtcoAlim > 0
                        ? (m.AlimAplicaNomina ? currencyGreenStyle : currencyRedStyle)
                        : currencyStyle;

                    double bnc = double.TryParse(m.Bnc, out var bVal) ? bVal : 0;
                    var cBnc = row.CreateCell(18);
                    cBnc.SetCellValue(bnc);
                    cBnc.CellStyle = currencyStyle;

                    var cTotV = row.CreateCell(19);
                    cTotV.SetCellValue((double)m.VtcoTrasp + (double)m.VtcoAlim + bnc);
                    cTotV.CellStyle = currencyStyle;

                    row.CreateCell(20).SetCellValue(!m.Asistio ? m.TipoAusencia : "");
                    row.CreateCell(21).SetCellValue(!m.Asistio ? (double)(m.DiasAusencia ?? 1.0m) : 0);
                    row.CreateCell(22).SetCellValue(m.TicketRedmineId.HasValue && m.TicketRedmineId > 0 ? m.TicketRedmineId.Value.ToString() : "");
                    row.CreateCell(23).SetCellValue(m.TicketViaticoId.HasValue && m.TicketViaticoId > 0 ? m.TicketViaticoId.Value.ToString() : "");
                    row.CreateCell(24).SetCellValue(m.TicketBonoId.HasValue && m.TicketBonoId > 0 ? m.TicketBonoId.Value.ToString() : "");
                    row.CreateCell(25).SetCellValue(m.TicketAusenciaId.HasValue && m.TicketAusenciaId > 0 ? m.TicketAusenciaId.Value.ToString() : "");
                    row.CreateCell(26).SetCellValue(m.TicketHorasExtrasId.HasValue && m.TicketHorasExtrasId > 0 ? m.TicketHorasExtrasId.Value.ToString() : "");
                    row.CreateCell(27).SetCellValue(m.EstadoTicketHorasExtras ?? "");
                    row.CreateCell(28).SetCellValue(m.Estado);
                    row.CreateCell(29).SetCellValue(m.UsuarioRegistro ?? "");
                    row.CreateCell(30).SetCellValue(m.FechaCreacion?.ToString("yyyy-MM-dd HH:mm") ?? "");
                    row.CreateCell(31).SetCellValue(m.Observaciones ?? "");

                    rowIdx++;
                }

                // 5. Fila de Totales
                var totalRow = sheet.CreateRow(rowIdx);
                var totalLbl = totalRow.CreateCell(6);
                totalLbl.SetCellValue("TOTALES ACUMULADOS:");
                totalLbl.CellStyle = totalStyle;

                var totalHorasCell = totalRow.CreateCell(13);
                totalHorasCell.SetCellValue((double)TotalHorasEfectivas);
                totalHorasCell.CellStyle = numberStyle;

                var totalHeCell = totalRow.CreateCell(14);
                totalHeCell.SetCellValue((double)TotalHorasExtras);
                totalHeCell.CellStyle = numberStyle;

                var totalTraspCell = totalRow.CreateCell(16);
                totalTraspCell.SetCellValue((double)TotalViaticosTrasp);
                totalTraspCell.CellStyle = totalCurrencyStyle;

                var totalAlimCell = totalRow.CreateCell(17);
                totalAlimCell.SetCellValue((double)TotalViaticosAlim);
                totalAlimCell.CellStyle = totalCurrencyStyle;

                var totalBncCell = totalRow.CreateCell(18);
                totalBncCell.SetCellValue((double)TotalViaticosBnc);
                totalBncCell.CellStyle = totalCurrencyStyle;

                var totalGlobalCell = totalRow.CreateCell(19);
                totalGlobalCell.SetCellValue((double)TotalViaticosGlobal);
                totalGlobalCell.CellStyle = totalCurrencyStyle;

                if (rowIdx > 4)
                {
                    sheet.SetAutoFilter(new NPOI.SS.Util.CellRangeAddress(3, rowIdx - 1, 0, headers.Length - 1));
                }

                // Subtotales estadísticos de Viáticos (Aplica vs No Aplica a Nómina)
                decimal traspNomina = movimientosFiltrados.Where(m => m.VtcoTrasp > 0 && m.TraspAplicaNomina).Sum(m => m.VtcoTrasp);
                decimal traspNoNomina = movimientosFiltrados.Where(m => m.VtcoTrasp > 0 && !m.TraspAplicaNomina).Sum(m => m.VtcoTrasp);
                decimal alimNomina = movimientosFiltrados.Where(m => m.VtcoAlim > 0 && m.AlimAplicaNomina).Sum(m => m.VtcoAlim);
                decimal alimNoNomina = movimientosFiltrados.Where(m => m.VtcoAlim > 0 && !m.AlimAplicaNomina).Sum(m => m.VtcoAlim);

                int countTraspNomina = movimientosFiltrados.Count(m => m.VtcoTrasp > 0 && m.TraspAplicaNomina);
                int countTraspNoNomina = movimientosFiltrados.Count(m => m.VtcoTrasp > 0 && !m.TraspAplicaNomina);
                int countAlimNomina = movimientosFiltrados.Count(m => m.VtcoAlim > 0 && m.AlimAplicaNomina);
                int countAlimNoNomina = movimientosFiltrados.Count(m => m.VtcoAlim > 0 && !m.AlimAplicaNomina);

                var rowAplica = sheet.CreateRow(rowIdx + 1);
                var lblAplica = rowAplica.CreateCell(6);
                lblAplica.SetCellValue($"APLICA A NÓMINA — VERDE CLARO (Transp: {countTraspNomina} | Alim: {countAlimNomina}):");
                lblAplica.CellStyle = totalStyle;

                var cTraspNomina = rowAplica.CreateCell(16);
                cTraspNomina.SetCellValue((double)traspNomina);
                cTraspNomina.CellStyle = totalGreenCurrencyStyle;

                var cAlimNomina = rowAplica.CreateCell(17);
                cAlimNomina.SetCellValue((double)alimNomina);
                cAlimNomina.CellStyle = totalGreenCurrencyStyle;

                var rowNoAplica = sheet.CreateRow(rowIdx + 2);
                var lblNoAplica = rowNoAplica.CreateCell(6);
                lblNoAplica.SetCellValue($"NO APLICA A NÓMINA — ROJO CLARO (Transp: {countTraspNoNomina} | Alim: {countAlimNoNomina}):");
                lblNoAplica.CellStyle = totalStyle;

                var cTraspNoNomina = rowNoAplica.CreateCell(16);
                cTraspNoNomina.SetCellValue((double)traspNoNomina);
                cTraspNoNomina.CellStyle = totalRedCurrencyStyle;

                var cAlimNoNomina = rowNoAplica.CreateCell(17);
                cAlimNoNomina.SetCellValue((double)alimNoNomina);
                cAlimNoNomina.CellStyle = totalRedCurrencyStyle;

                // 6. Anchos Fijos de Columna Seguros para WebAssembly
                int[] colWidths = new[]
                {
                    6,  // 0: #
                    13, // 1: Fecha
                    18, // 2: Cliente (Operación)
                    24, // 3: Cliente Nómina (Préstamo)
                    22, // 4: Área
                    15, // 5: Carnet / Código
                    32, // 6: Nombre del Colaborador
                    22, // 7: Puesto
                    12, // 8: Turno
                    12, // 9: Asistió
                    10, // 10: Entrada
                    10, // 11: Salida
                    12, // 12: Comida (hrs)
                    14, // 13: Horas Efectivas
                    16, // 14: Horas Extras (hrs)
                    14, // 15: Rango H.E.
                    20, // 16: Viático Transporte (C$)
                    20, // 17: Viático Alimentación (C$)
                    16, // 18: Bono / Nómina (C$)
                    20, // 19: Total Viáticos / Bonos (C$)
                    22, // 20: Tipo Ausencia
                    14, // 21: Días Ausencia
                    18, // 22: Ticket Movimiento
                    18, // 23: Ticket Viático
                    18, // 24: Ticket Bono
                    18, // 25: Ticket Ausencia
                    18, // 26: Ticket Horas Extras
                    16, // 27: Estado H.E.
                    14, // 28: Estado
                    26, // 29: Registrado Por
                    18, // 30: Fecha Creación
                    30  // 31: Observaciones
                };

                for (int i = 0; i < headers.Length; i++)
                {
                    int width = (i < colWidths.Length) ? colWidths[i] : 20;
                    sheet.SetColumnWidth(i, width * 256);
                }

                // 7. Generación de Archivo y Descarga en el Navegador
                using var ms = new MemoryStream();
                workbook.Write(ms);
                byte[] bytes = ms.ToArray();
                string base64 = Convert.ToBase64String(bytes);
                string fileName = $"Auditoria_Asistencia_{fechaDesde:yyyyMMdd}_{fechaHasta:yyyyMMdd}_{clienteSeleccionado.Replace(" ", "_")}.xlsx";

                await _js.InvokeVoidAsync("downloadFile", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", base64, fileName);
                _snackbar.Add($"✅ Archivo '{fileName}' generado exitosamente con {movimientosFiltrados.Count} registros.", Severity.Success);
            }
            catch (Exception ex)
            {
                _snackbar.Add($"Error al exportar a Excel: {ex.Message}", Severity.Error);
            }
        }
    }
}
