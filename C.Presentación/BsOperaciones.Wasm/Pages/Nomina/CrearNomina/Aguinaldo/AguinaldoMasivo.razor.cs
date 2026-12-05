using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MediatR;
using MudBlazor;
using BsOperaciones.Application.Features.Odoo.Command;
using BsOperaciones.Application.Features.Odoo.Queries;
using Modelo.Entidades.Nomina;
using OfficeOpenXml;
using OfficeOpenXml.Style;

namespace BsOperaciones.Pages.Nomina.CrearNomina.Aguinaldo
{
    public partial class AguinaldoMasivo : ComponentBase
    {
        [Inject] protected IMediator _mediator { get; set; } = default!;
        [Inject] protected ISnackbar Snackbar { get; set; } = default!;
        [Inject] protected IJSRuntime JS { get; set; } = default!;
        [Inject] protected IDialogService DialogService { get; set; } = default!;

        protected List<AguinaldoPreviewItem> ListaAguinaldo = new();
        protected DateTime? fechaInicio = new DateTime(DateTime.Now.Year - 1, 12, 1);
        protected DateTime? fechaFin = new DateTime(DateTime.Now.Year, 11, 30);
        protected string nombreLote = $"Aguinaldo {DateTime.Now.Year}";
        protected string modoCompensatorio = "PROPORCIONAL";
        protected string filtroArea = "TODOS";
        protected string filtroCategoria = "TODOS";
        protected string textoBusqueda = string.Empty;
        protected bool agruparPorCliente = true;
        protected bool isProcessing = false;
        protected string processingText = "Calculando nómina de aguinaldos...";

        protected List<string> AreasDisponibles => ListaAguinaldo
            .Select(x => x.cliente_area)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct()
            .OrderBy(x => x)
            .ToList();

        protected List<AguinaldoPreviewItem> ElementosFiltrados => ListaAguinaldo
            .Where(x => filtroArea == "TODOS" || string.Equals(x.cliente_area, filtroArea, StringComparison.OrdinalIgnoreCase))
            .Where(x =>
                filtroCategoria == "TODOS" ||
                (filtroCategoria == "ADMIN_SUP" && x.asume_salario_completo) ||
                (filtroCategoria == "SUBSIDIO" && x.en_subsidio) ||
                string.Equals(x.categoria_aguinaldo, filtroCategoria, StringComparison.OrdinalIgnoreCase))
            .Where(x => string.IsNullOrWhiteSpace(textoBusqueda)
                || x.nombre.Contains(textoBusqueda, StringComparison.OrdinalIgnoreCase)
                || x.identificacion.Contains(textoBusqueda, StringComparison.OrdinalIgnoreCase)
                || x.codigo_empleado.ToString().Contains(textoBusqueda.Trim()))
            .ToList();

        protected List<AguinaldoPreviewItem> SeleccionadosVista => ElementosFiltrados.Where(x => x.seleccionado).ToList();
        protected List<AguinaldoPreviewItem> SeleccionadosParaProcesar => ElementosFiltrados.Where(x => x.seleccionado && x.total_neto > 0m).ToList();
        protected bool TodosVistaSeleccionados => ElementosFiltrados.Any() && ElementosFiltrados.All(x => x.seleccionado);

        protected override async Task OnInitializedAsync()
        {
            await CargarPreviaAguinaldo();
        }

        protected async Task OnFechaCorteChanged(DateTime? nuevaFecha)
        {
            if (!nuevaFecha.HasValue) return;
            fechaFin = nuevaFecha.Value.Date;
            fechaInicio = new DateTime(fechaFin.Value.Year - 1, 12, 1);
            nombreLote = $"Aguinaldo {fechaFin.Value.Year}";
            await CargarPreviaAguinaldo();
        }

        protected async Task CargarPreviaAguinaldo()
        {
            isProcessing = true;
            processingText = "Cargando días de aguinaldo desde contratos...";
            StateHasChanged();

            try
            {
                var corte = fechaFin ?? new DateTime(DateTime.Now.Year, 11, 30);
                var result = await _mediator.Send(new GetAguinaldoPreviewQuery(corte, 0));
                if (result.Respuesta != null && result.Respuesta.ExisteError)
                {
                    Snackbar.Add("Error al cargar previa de aguinaldo: " + result.Respuesta.MensajeError, Severity.Error);
                    return;
                }

                ListaAguinaldo = result.Model?.ToList() ?? new List<AguinaldoPreviewItem>();
                AplicarModoCompensatorioATodos();
            }
            finally
            {
                isProcessing = false;
                StateHasChanged();
            }
        }

        private void RecalcularItem(AguinaldoPreviewItem item)
        {
            item.monto_aguinaldo_base = Math.Round((item.salario_base / 30m) * item.dias_aguinaldo, 2);

            if (!item.asume_salario_completo || item.compensatorio_mensual <= 0m)
            {
                if (!item.editado_manual)
                    item.otros_ingresos_compensatorio = 0m;
                return;
            }

            if (item.editado_manual) return;

            decimal totalProporcionalSalarioCompleto = Math.Round((item.salario_total_mensual / 30m) * item.dias_aguinaldo, 2);
            item.otros_ingresos_compensatorio = Math.Max(0m, Math.Round(totalProporcionalSalarioCompleto - item.monto_aguinaldo_base, 2));
        }

        private void AplicarModoCompensatorioATodos()
        {
            foreach (var item in ListaAguinaldo)
            {
                RecalcularItem(item);
                item.seleccionado = item.total_neto > 0m;
            }
        }

        protected void ToggleSeleccionarTodosVista(bool seleccionar)
        {
            foreach (var item in ElementosFiltrados)
            {
                item.seleccionado = seleccionar;
            }
        }

        protected void OnToggleFilaSalarioCompleto(AguinaldoPreviewItem item, bool valor)
        {
            item.asume_salario_completo = valor;
            item.editado_manual = false;
            RecalcularItem(item);
        }

        protected void OnDiasFilaChanged(AguinaldoPreviewItem item, decimal dias)
        {
            item.dias_aguinaldo = Math.Clamp(dias, 0m, 30m);
            RecalcularItem(item);
        }

        protected void OnOtrosIngresosFilaChanged(AguinaldoPreviewItem item, decimal monto)
        {
            item.otros_ingresos_compensatorio = Math.Max(0m, monto);
            item.editado_manual = true;
        }

        protected void OnTipoPagoFilaChanged(AguinaldoPreviewItem item, string tipo)
        {
            item.tipo_pago = string.IsNullOrWhiteSpace(tipo) ? "TRANSFERENCIA" : tipo.Trim().ToUpperInvariant();
            if (item.tipo_pago == "EFECTIVO")
                item.numero_cheque = string.Empty;
        }

        protected void QuitarColaborador(AguinaldoPreviewItem item)
        {
            ListaAguinaldo.Remove(item);
        }

        protected async Task AbrirDialogoEdicion(AguinaldoPreviewItem item)
        {
            var clon = JsonSerializer.Deserialize<AguinaldoPreviewItem>(JsonSerializer.Serialize(item)) ?? new AguinaldoPreviewItem();
            var parameters = new DialogParameters
            {
                ["Item"] = clon,
                ["ModoCompensatorio"] = modoCompensatorio
            };
            var options = new DialogOptions
            {
                CloseButton = true,
                MaxWidth = MaxWidth.Small,
                FullWidth = true,
                BackdropClick = false
            };

            var dialog = await DialogService.ShowAsync<DialogEditarAguinaldo>("Detalle de Aguinaldo", parameters, options);
            var res = await dialog.Result;
            if (!res.Canceled && res.Data is AguinaldoPreviewItem actualizado)
            {
                int idx = ListaAguinaldo.FindIndex(x => x.employee_id == item.employee_id && x.contrato == item.contrato);
                if (idx >= 0)
                {
                    ListaAguinaldo[idx] = actualizado;
                    StateHasChanged();
                    Snackbar.Add($"Aguinaldo actualizado para {actualizado.nombre}.", Severity.Info);
                }
            }
        }

        protected async Task ExportarExcelPrevia()
        {
            var datos = SeleccionadosVista.Any() ? SeleccionadosVista : ElementosFiltrados;
            if (!datos.Any())
            {
                Snackbar.Add("No hay registros cargados para exportar.", Severity.Warning);
                return;
            }

            isProcessing = true;
            processingText = "Generando archivo Excel de revisión...";
            StateHasChanged();
            await Task.Delay(30);

            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using var pack = new ExcelPackage();
                var ws = pack.Workbook.Worksheets.Add("Previa_Aguinaldo");

                string[] headers = new[]
                {
                    "Código", "Colaborador", "Cédula", "Cliente / Área", "Cargo",
                    "Categoría", "Asume Salario Completo", "Salario Base (C$)",
                    "Compensatorio Mes (C$)", "Salario Total Mes (C$)", "Días Aguinaldo",
                    "Aguinaldo Base i0206 (C$)", "Otros Ingresos oin (C$)",
                    "Bonos (C$)", "Préstamos (C$)", "Otras Deducciones (C$)",
                    "Total Neto a Pagar (C$)", "Método de Pago", "Referencia"
                };

                ws.Cells["A1:H1"].Merge = true;
                ws.Cells["A1"].Value = $"BUSSERSA - PREVIA DE NÓMINA DE AGUINALDOS ({nombreLote})";
                ws.Cells["A1"].Style.Font.Size = 13;
                ws.Cells["A1"].Style.Font.Bold = true;

                ws.Cells["A2:H2"].Merge = true;
                ws.Cells["A2"].Value = $"Corte: {(fechaFin ?? DateTime.Today):dd/MM/yyyy} | Generado: {DateTime.Now:dd/MM/yyyy HH:mm}";
                ws.Cells["A2"].Style.Font.Size = 10;
                ws.Cells["A2"].Style.Font.Italic = true;

                for (int c = 0; c < headers.Length; c++)
                {
                    var cell = ws.Cells[4, c + 1];
                    cell.Value = headers[c];
                    cell.Style.Font.Bold = true;
                    cell.Style.Fill.PatternType = ExcelFillStyle.Solid;
                    cell.Style.Fill.BackgroundColor.SetColor(System.Drawing.Color.FromArgb(15, 23, 42));
                    cell.Style.Font.Color.SetColor(System.Drawing.Color.White);
                    cell.Style.HorizontalAlignment = ExcelHorizontalAlignment.Center;
                }

                int row = 5;
                foreach (var x in datos)
                {
                    ws.Cells[row, 1].Value = x.codigo_empleado;
                    ws.Cells[row, 2].Value = x.nombre;
                    ws.Cells[row, 3].Value = x.identificacion;
                    ws.Cells[row, 4].Value = x.cliente_area;
                    ws.Cells[row, 5].Value = x.cargo;
                    ws.Cells[row, 6].Value = x.categoria_aguinaldo;
                    ws.Cells[row, 7].Value = x.asume_salario_completo ? "SÍ" : "NO";
                    ws.Cells[row, 8].Value = x.salario_base;
                    ws.Cells[row, 9].Value = x.compensatorio_mensual;
                    ws.Cells[row, 10].Value = x.salario_total_mensual;
                    ws.Cells[row, 11].Value = x.dias_aguinaldo;
                    ws.Cells[row, 12].Value = x.monto_aguinaldo_base;
                    ws.Cells[row, 13].Value = x.otros_ingresos_compensatorio;
                    ws.Cells[row, 14].Value = x.bonos;
                    ws.Cells[row, 15].Value = x.prestamos;
                    ws.Cells[row, 16].Value = x.otras_deducciones;
                    ws.Cells[row, 17].Value = x.total_neto;
                    ws.Cells[row, 18].Value = x.tipo_pago;
                    ws.Cells[row, 19].Value = x.numero_cheque;
                    row++;
                }

                ws.Cells[row, 2].Value = $"TOTAL ({datos.Count} colaboradores)";
                ws.Cells[row, 2].Style.Font.Bold = true;
                ws.Cells[row, 8].Value = datos.Sum(x => x.salario_base);
                ws.Cells[row, 9].Value = datos.Sum(x => x.compensatorio_mensual);
                ws.Cells[row, 10].Value = datos.Sum(x => x.salario_total_mensual);
                ws.Cells[row, 12].Value = datos.Sum(x => x.monto_aguinaldo_base);
                ws.Cells[row, 13].Value = datos.Sum(x => x.otros_ingresos_compensatorio);
                ws.Cells[row, 14].Value = datos.Sum(x => x.bonos);
                ws.Cells[row, 15].Value = datos.Sum(x => x.prestamos);
                ws.Cells[row, 16].Value = datos.Sum(x => x.otras_deducciones);
                ws.Cells[row, 17].Value = datos.Sum(x => x.total_neto);
                ws.Cells[row, 1, row, headers.Length].Style.Font.Bold = true;

                ws.Cells[5, 8, row, 17].Style.Numberformat.Format = "#,##0.00";

                double[] widths = { 10, 34, 18, 24, 24, 16, 14, 16, 18, 18, 14, 19, 19, 14, 14, 16, 19, 16, 16 };
                for (int i = 0; i < widths.Length; i++)
                {
                    ws.Column(i + 1).Width = widths[i];
                }

                byte[] excelBytes = pack.GetAsByteArray();
                string base64Data = Convert.ToBase64String(excelBytes);
                await JS.InvokeVoidAsync(
                    "downloadFile",
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    base64Data,
                    $"Previa_Nomina_Aguinaldo_{DateTime.Now:yyyyMMdd_HHmm}.xlsx");
            }
            catch (Exception ex)
            {
                Snackbar.Add("Error al exportar Excel: " + ex.Message, Severity.Error);
            }
            finally
            {
                isProcessing = false;
                StateHasChanged();
            }
        }

        protected async Task ExportarFormatoDiasPorPagar()
        {
            var baseDatos = SeleccionadosVista.Any() ? SeleccionadosVista : ElementosFiltrados;
            var datos = baseDatos
                .Where(x => x.dias_aguinaldo > 0m || x.otros_ingresos_compensatorio > 0m)
                .OrderBy(x => x.cliente_area)
                .ThenBy(x => x.codigo_empleado)
                .ToList();

            if (!datos.Any())
            {
                Snackbar.Add("No hay colaboradores con días de aguinaldo u otros ingresos mayores a 0 para exportar.", Severity.Warning);
                return;
            }

            isProcessing = true;
            processingText = "Generando plantilla Nomina_Consolidada para Odoo...";
            StateHasChanged();
            await Task.Delay(30);

            try
            {
                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
                using var pack = new ExcelPackage();

                // Hoja 1: Desglose (estructura idéntica a Días por Pagar / Nomina_Consolidada)
                var ws = pack.Workbook.Worksheets.Add("Desglose");

                string[] headers = new[]
                {
                    "area", "tipoempleado", "id", "nombre",
                    "dias habiles", "diastrabajados", "diasferiados", "aguinaldo",
                    "vacdes", "vacpag", "subsidios", "justificados", "injustificados",
                    "cuarentena", "suspension", "septimo", "totaldias",
                    "hexpagar", "bono", "otros ingresos", "otras deducciones"
                };

                for (int c = 0; c < headers.Length; c++)
                {
                    ws.Cells[1, c + 1].Value = headers[c];
                }

                int row = 2;
                foreach (var x in datos)
                {
                    ws.Cells[row, 1].Value = string.IsNullOrWhiteSpace(x.cliente_area) ? "General" : x.cliente_area.Trim();
                    ws.Cells[row, 2].Value = string.IsNullOrWhiteSpace(x.tipo_empleado) ? "Permanente" : x.tipo_empleado.Trim();
                    ws.Cells[row, 3].Value = x.codigo_empleado;
                    ws.Cells[row, 4].Value = x.nombre;
                    ws.Cells[row, 5].Value = 0m;
                    ws.Cells[row, 6].Value = 0m;
                    ws.Cells[row, 7].Value = 0m;
                    ws.Cells[row, 8].Value = Math.Round(x.dias_aguinaldo, 2);
                    ws.Cells[row, 9].Value = 0m;
                    ws.Cells[row, 10].Value = 0m;
                    ws.Cells[row, 11].Value = 0m;
                    ws.Cells[row, 12].Value = 0m;
                    ws.Cells[row, 13].Value = 0m;
                    ws.Cells[row, 14].Value = 0m;
                    ws.Cells[row, 15].Value = 0m;
                    ws.Cells[row, 16].Value = 0m;
                    ws.Cells[row, 17].Value = 0m;
                    ws.Cells[row, 18].Value = 0m;
                    ws.Cells[row, 19].Value = 0m;
                    ws.Cells[row, 20].Value = Math.Round(x.otros_ingresos_compensatorio, 2);
                    ws.Cells[row, 21].Value = 0m;
                    row++;
                }

                if (row > 2)
                {
                    var tbl = ws.Tables.Add(ws.Cells[1, 1, row - 1, headers.Length], "TablaDesgloseAguinaldo");
                    tbl.TableStyle = OfficeOpenXml.Table.TableStyles.Light2;
                }

                double[] widths = { 18, 16, 10, 36, 13, 15, 13, 13, 10, 10, 11, 13, 14, 12, 12, 10, 11, 11, 10, 16, 18 };
                for (int i = 0; i < widths.Length; i++)
                {
                    ws.Column(i + 1).Width = widths[i];
                }

                // Hoja 2: Detalle Marcaciones (vacía con encabezados estándar de Nomina_Consolidada)
                var wsDet = pack.Workbook.Worksheets.Add("Detalle Marcaciones");
                string[] detHeaders = new[]
                {
                    "Cliente", "Empleado_ID", "Nombre", "Semana", "Fecha",
                    "Entrada", "Salida", "Comida", "HorasDia", "Dias",
                    "HorasExtras", "Bono", "Observacion"
                };
                for (int c = 0; c < detHeaders.Length; c++)
                {
                    wsDet.Cells[1, c + 1].Value = detHeaders[c];
                    wsDet.Column(c + 1).Width = 15;
                }

                byte[] excelBytes = pack.GetAsByteArray();
                string base64Data = Convert.ToBase64String(excelBytes);
                string nombreArchivo = $"Nomina_Consolidada_Aguinaldo_{DateTime.Now:ddMMyy}.xlsx";

                await JS.InvokeVoidAsync(
                    "downloadFile",
                    "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                    base64Data,
                    nombreArchivo);

                Snackbar.Add($"Plantilla {nombreArchivo} descargada ({datos.Count} colaboradores).", Severity.Success);
            }
            catch (Exception ex)
            {
                Snackbar.Add("Error al generar plantilla Días por Pagar: " + ex.Message, Severity.Error);
            }
            finally
            {
                isProcessing = false;
                StateHasChanged();
            }
        }

        protected async Task ProcesarNominaAguinaldo()
        {
            var seleccionados = SeleccionadosParaProcesar;
            if (!seleccionados.Any())
            {
                Snackbar.Add("Seleccione al menos un colaborador con monto mayor a cero para generar la nómina.", Severity.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(nombreLote))
            {
                Snackbar.Add("Ingrese el nombre o prefijo del lote de aguinaldo.", Severity.Warning);
                return;
            }

            isProcessing = true;
            processingText = $"Generando nómina de aguinaldo para {seleccionados.Count} colaboradores en Odoo...";
            StateHasChanged();

            try
            {
                var cmd = new CreateAguinaldoPayrollCommand
                {
                    Inicio = fechaInicio ?? new DateTime(DateTime.Now.Year - 1, 12, 1),
                    Fin = fechaFin ?? new DateTime(DateTime.Now.Year, 11, 30),
                    Nombre = nombreLote.Trim(),
                    AgruparPorCliente = agruparPorCliente,
                    Model = seleccionados
                };

                var response = await _mediator.Send(cmd);
                if (response.Respuesta != null && response.Respuesta.ExisteError)
                {
                    Snackbar.Add("Error al generar aguinaldo: " + response.Respuesta.MensajeError, Severity.Error);
                }
                else
                {
                    Snackbar.Add(
                        string.IsNullOrWhiteSpace(response.Respuesta?.MensajeError)
                            ? "Nómina(s) de Aguinaldo creadas exitosamente en Odoo."
                            : response.Respuesta!.MensajeError,
                        Severity.Success);
                }
            }
            finally
            {
                isProcessing = false;
                StateHasChanged();
            }
        }
    }
}
