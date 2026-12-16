using BsOperaciones.Application.Features.Odoo.Commands;
using BsOperaciones.Application.Features.Odoo.Queries;
using HostService.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.JSInterop;
using Modelo.ClasesGenericas;
using Modelo.Entidades.Entradas.Odoo;
using Modelo.Entidades.Operaciones;
using MudBlazor;
using NPOI.SS.UserModel;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace BsOperaciones.Pages.Operaciones.ProduccionDiaria
{
    public partial class ProduccionDiaria : ComponentBase
    {
        [Inject] private IMediator _mediator { get; set; } = null!;
        [Inject] private ISnackbar _snackbar { get; set; } = null!;
        [Inject] private IJSRuntime _jsRuntime { get; set; } = null!;
        [Inject] private IDialogService _dialogService { get; set; } = null!;
        [Inject] private IOdooService OdooService { get; set; } = null!;

        // Formato prellenado state
        protected GenerarFormatoRequest formatoRequest = new();
        protected bool estaDescargando;

        // Carga de Excel state
        protected IBrowserFile? archivoExcel;
        protected bool estaImportando;
        protected List<Combos> operacionesList = new();
        protected int operacionCargaId;

        // Historial / Filtros
        protected DateRange dateRange = new(DateTime.Today.AddDays(-30), DateTime.Today);
        protected int? filtroOperacionId;
        protected string filtroEstado = "Todos";
        protected bool estaCargando;
        protected bool estaExportando;
        protected List<ProduccionDiariaDto> produccionDiariaList = new();
        protected Dictionary<int, string> asociacionesOrigenDestino = new();

        // Filtro de Áreas
        protected List<string> listaAreasDisponibles = new();
        protected IEnumerable<string> areasSeleccionadas { get; set; } = new HashSet<string>();

        protected IEnumerable<ProduccionDiariaDto> ProduccionFiltrada
        {
            get
            {
                if (produccionDiariaList == null) return Enumerable.Empty<ProduccionDiariaDto>();
                if (areasSeleccionadas == null || !areasSeleccionadas.Any())
                    return produccionDiariaList;

                var set = new HashSet<string>(areasSeleccionadas, StringComparer.OrdinalIgnoreCase);
                bool matchSinArea = set.Contains("(Sin Área)");

                return produccionDiariaList.Where(p =>
                    (string.IsNullOrWhiteSpace(p.area_cliente) && matchSinArea) ||
                    (!string.IsNullOrWhiteSpace(p.area_cliente) && set.Contains(p.area_cliente.Trim()))
                );
            }
        }

        protected decimal TotalCantidadFiltrada => ProduccionFiltrada.Where(x => !x.cancelada || filtroEstado == "Cancelada").Sum(x => x.cantidad_producto);
        protected decimal TotalMontoFiltrado => ProduccionFiltrada.Where(x => !x.cancelada || filtroEstado == "Cancelada").Sum(x => x.cantidad_producto * x.costo_producto);

        protected string GetMultiSelectionText(List<string> selectedValues)
        {
            if (selectedValues == null || !selectedValues.Any())
                return "Todas las áreas";
            if (selectedValues.Count == 1)
                return selectedValues.First();
            if (selectedValues.Count == listaAreasDisponibles.Count)
                return "Todas las áreas seleccionadas";
            return $"{selectedValues.Count} áreas seleccionadas";
        }

        // Consolidación
        protected HashSet<ProduccionDiariaDto> selectedItems = new();
        protected string noProformaConsolidada = string.Empty;
        protected string noFacturaConsolidada = string.Empty;
        protected bool estaConsolidando;

        protected override async Task OnInitializedAsync()
        {
            try
            {
                var regop = await _mediator.Send(new GetAllCombosQuery("Operaciones"));
                operacionesList = regop.Model ?? new();
            }
            catch (Exception ex)
            {
                _snackbar.Add($"Error al cargar operaciones: {ex.Message}", Severity.Error);
            }
            // NO se realiza consulta automática global al abrir la pantalla para evitar lentitud.
            // El usuario seleccionará un cliente de la lista para cargar su producción de inmediato.
        }

        protected async Task CargarProduccion()
        {
            if (!filtroOperacionId.HasValue || filtroOperacionId.Value == 0)
            {
                _snackbar.Add("Seleccione una operación o cliente para consultar la producción.", Severity.Info);
                produccionDiariaList = new();
                listaAreasDisponibles = new();
                areasSeleccionadas = new HashSet<string>();
                estaCargando = false;
                StateHasChanged();
                return;
            }

            estaCargando = true;
            StateHasChanged();
            try
            {
                List<AsociacionOperacionDto> asociaciones = new();
                try
                {
                    string? json = await _jsRuntime.InvokeAsync<string>("localStorage.getItem", "asociaciones_clientes_produccion");
                    if (!string.IsNullOrEmpty(json))
                    {
                        asociaciones = System.Text.Json.JsonSerializer.Deserialize<List<AsociacionOperacionDto>>(json)?.Where(a => a.Activo).ToList() ?? new();
                    }
                    else
                    {
                        var lasCondesCombo = operacionesList.FirstOrDefault(c => c.id == 5 || c.nombre.Contains("Condes", StringComparison.OrdinalIgnoreCase));
                        var walmartCombo = operacionesList.FirstOrDefault(c => c.id == 4 || c.nombre.Contains("WalMart", StringComparison.OrdinalIgnoreCase) || c.nombre.Contains("Walmart", StringComparison.OrdinalIgnoreCase));

                        asociaciones = new List<AsociacionOperacionDto>
                        {
                            new AsociacionOperacionDto
                            {
                                Id = 1,
                                OperacionOrigenId = lasCondesCombo?.id ?? 5,
                                OperacionOrigenNombre = lasCondesCombo?.nombre ?? "Las Condes",
                                OperacionDestinoId = walmartCombo?.id ?? 4,
                                OperacionDestinoNombre = walmartCombo?.nombre ?? "WalMart",
                                Activo = true
                            }
                        };
                    }
                }
                catch
                {
                    asociaciones = new List<AsociacionOperacionDto>
                    {
                        new AsociacionOperacionDto { OperacionOrigenId = 5, OperacionOrigenNombre = "Las Condes", OperacionDestinoId = 4, OperacionDestinoNombre = "WalMart", Activo = true }
                    };
                }

                asociacionesOrigenDestino = asociaciones.ToDictionary(
                    a => a.OperacionOrigenId, 
                    a => a.OperacionDestinoNombre ?? $"Operación #{a.OperacionDestinoId}"
                );

                HashSet<int> targetOpIds = new();
                if (filtroOperacionId.HasValue && filtroOperacionId.Value > 0)
                {
                    int primaryId = filtroOperacionId.Value;
                    targetOpIds.Add(primaryId);

                    var secundarias = asociaciones
                        .Where(a => a.OperacionDestinoId == primaryId)
                        .Select(a => a.OperacionOrigenId);

                    foreach (var secId in secundarias)
                    {
                        targetOpIds.Add(secId);
                    }
                }

                int? opIdQueryParam = (targetOpIds.Count > 1 || filtroOperacionId == -1) ? null : filtroOperacionId;

                var response = await _mediator.Send(new GetProduccionDiariaQuery(
                    dateRange.Start, 
                    dateRange.End, 
                    opIdQueryParam, 
                    filtroEstado == "Todos" ? null : filtroEstado
                ));

                if (response.Respuesta.ExisteError)
                {
                    _snackbar.Add($"Error al cargar historial: {response.Respuesta.MensajeError}", Severity.Error);
                }
                else
                {
                    var rawList = response.Model?.ToList() ?? new List<ProduccionDiariaDto>();

                    // A partir del 9 de noviembre de 2026, en la pantalla de Producción Diaria SOLO deben aparecer registros sellados
                    var fechaCorteSellado = new DateTime(2026, 11, 9);
                    rawList = rawList.Where(x =>
                        x.cancelada ||
                        x.fecha_inicio == null ||
                        x.fecha_inicio.Value.Date < fechaCorteSellado ||
                        !string.IsNullOrWhiteSpace(x.no_lote) ||
                        !string.IsNullOrWhiteSpace(x.no_proforma) ||
                        !string.IsNullOrWhiteSpace(x.no_factura) ||
                        x.facturada
                    ).ToList();

                    // Filtros específicos adicionales en memoria si se seleccionó Selladas o Pendientes
                    if (filtroEstado == "Selladas")
                    {
                        rawList = rawList.Where(x => !x.cancelada && !string.IsNullOrWhiteSpace(x.no_lote) && string.IsNullOrWhiteSpace(x.no_proforma) && string.IsNullOrWhiteSpace(x.no_factura) && !x.facturada).ToList();
                    }
                    else if (filtroEstado == "Pendientes")
                    {
                        rawList = rawList.Where(x => !x.cancelada && string.IsNullOrWhiteSpace(x.no_lote) && string.IsNullOrWhiteSpace(x.no_proforma) && string.IsNullOrWhiteSpace(x.no_factura) && !x.facturada).ToList();
                    }

                    if (targetOpIds.Any())
                    {
                        produccionDiariaList = rawList.Where(x => targetOpIds.Contains(x.operacion_id ?? 0)).ToList();
                    }
                    else
                    {
                        produccionDiariaList = rawList;
                    }

                    // Extraer áreas disponibles para el filtro multi-área
                    var distinctAreas = produccionDiariaList
                        .Where(x => !string.IsNullOrWhiteSpace(x.area_cliente))
                        .Select(x => x.area_cliente.Trim())
                        .Distinct(StringComparer.OrdinalIgnoreCase)
                        .OrderBy(x => x)
                        .ToList();

                    if (produccionDiariaList.Any(x => string.IsNullOrWhiteSpace(x.area_cliente)))
                    {
                        distinctAreas.Add("(Sin Área)");
                    }

                    listaAreasDisponibles = distinctAreas;
                }
            }
            catch (Exception ex)
            {
                _snackbar.Add($"Error al cargar historial: {ex.Message}", Severity.Error);
            }
            finally
            {
                estaCargando = false;
                StateHasChanged();
            }
        }

        protected async Task OnOperacionFilterChanged(int? newOpId)
        {
            filtroOperacionId = newOpId;
            areasSeleccionadas = new HashSet<string>();
            listaAreasDisponibles = new();
            selectedItems.Clear();

            if (newOpId.HasValue && newOpId.Value != 0)
            {
                await CargarProduccion();
            }
            else
            {
                produccionDiariaList = new();
                StateHasChanged();
            }
        }

        protected string ObtenerClaseFila(ProduccionDiariaDto item, int rowNumber)
        {
            return item != null && item.cancelada ? "fila-cancelada" : string.Empty;
        }

        protected string ObtenerEstiloFila(ProduccionDiariaDto item, int rowNumber)
        {
            if (item != null && item.cancelada)
                return "background-color: #fef2f2; border-left: 5px solid #dc2626;";
            return string.Empty;
        }

        protected async Task OnEstadoFilterChanged(string newEstado)
        {
            filtroEstado = newEstado;
            if (filtroOperacionId.HasValue && filtroOperacionId.Value != 0)
            {
                await CargarProduccion();
            }
        }

        protected void LimpiarFiltros()
        {
            dateRange = new DateRange(DateTime.Today.AddDays(-30), DateTime.Today);
            filtroOperacionId = null;
            filtroEstado = "Todos";
            areasSeleccionadas = new HashSet<string>();
            listaAreasDisponibles = new();
            produccionDiariaList = new();
            selectedItems.Clear();
            StateHasChanged();
        }

        protected async Task<IEnumerable<Combos>> BuscarPlantillas(string value, System.Threading.CancellationToken token)
        {
            try
            {
                var response = await _mediator.Send(new GetAllCombosQuery("Plantillas"));
                if (response.Respuesta.ExisteError || response.Model == null) return Array.Empty<Combos>();

                if (string.IsNullOrEmpty(value))
                    return response.Model.Take(15);

                return response.Model
                    .Where(x => x.nombre.Contains(value, StringComparison.InvariantCultureIgnoreCase))
                    .Take(15);
            }
            catch
            {
                return Array.Empty<Combos>();
            }
        }

        protected async Task DescargarPlantillaExcel()
        {
            if (operacionCargaId == 0)
            {
                _snackbar.Add("Por favor seleccione la operación/cliente antes de descargar.", Severity.Warning);
                return;
            }

            var selectedOp = operacionesList.FirstOrDefault(x => x.id == operacionCargaId);
            if (selectedOp == null)
            {
                _snackbar.Add("Operación/cliente no válida.", Severity.Warning);
                return;
            }

            estaDescargando = true;
            StateHasChanged();
            try
            {
                formatoRequest.templateId = operacionCargaId;
                var query = new GenerarFormatoExcelQuery(formatoRequest);
                var response = await _mediator.Send(query);

                if (response.Respuesta.ExisteError || response.Model == null || string.IsNullOrEmpty(response.Model.Base64Data))
                {
                    _snackbar.Add($"Error al generar formato: {response.Respuesta.MensajeError}", Severity.Error);
                }
                else
                {
                    string cleanName = selectedOp.nombre.Replace(" ", "_").Replace("/", "_").Replace("-", "_").Replace(":", "_");
                    string fileName = $"{cleanName}.xlsx";
                    await _jsRuntime.InvokeVoidAsync(
                        "downloadFile", 
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", 
                        response.Model.Base64Data, 
                        fileName
                    );
                    _snackbar.Add("Formato Excel descargado correctamente.", Severity.Success);
                }
            }
            catch (Exception ex)
            {
                _snackbar.Add($"Error al descargar: {ex.Message}", Severity.Error);
            }
            finally
            {
                estaDescargando = false;
                StateHasChanged();
            }
        }

        protected void OnExcelFileSelected(InputFileChangeEventArgs e)
        {
            archivoExcel = e.File;
            if (archivoExcel != null)
            {
                AutoDetectarOperacion(archivoExcel.Name);
            }
        }

        private void AutoDetectarOperacion(string fileName)
        {
            if (operacionesList == null || !operacionesList.Any()) return;

            string normalized = fileName.Replace("_", " ").Replace("-", " ").ToLowerInvariant();
            var match = operacionesList.FirstOrDefault(op => 
                !string.IsNullOrWhiteSpace(op.nombre) && 
                normalized.Contains(op.nombre.Trim().ToLowerInvariant())
            );

            if (match == null)
            {
                var words = normalized.Split(new[] { ' ', '.', '(', ')', '[', ']' }, StringSplitOptions.RemoveEmptyEntries);
                match = operacionesList.FirstOrDefault(op =>
                    words.Any(w => w.Length >= 4 && op.nombre.ToLowerInvariant().Contains(w))
                );
            }

            if (match != null)
            {
                operacionCargaId = match.id;
                _snackbar.Add($"Operación detectada automáticamente: {match.nombre}", Severity.Info);
                StateHasChanged();
            }
        }

        protected async Task EliminarRegistro(ProduccionDiariaDto item)
        {
            if (!string.IsNullOrEmpty(item.no_proforma) || !string.IsNullOrEmpty(item.no_factura) || item.facturada)
            {
                _snackbar.Add("No se puede eliminar un registro que ya tiene proforma o factura asignada.", Severity.Warning);
                return;
            }

            bool? result = await _dialogService.ShowMessageBox(
                "⚠️ Confirmar Eliminación en Base de Datos",
                $"ATENCIÓN: ¿Está seguro de eliminar PERMANENTEMENTE de la BASE DE DATOS el registro de '{item.servicio_descripcion}' del cliente '{item.cliente}'?\n\nEsta acción borrará el registro de la Base de Datos física (no solo de la tabla en pantalla) y no se puede deshacer.",
                yesText: "Eliminar de Base de Datos", cancelText: "Cancelar");

            if (result == true)
            {
                estaCargando = true;
                StateHasChanged();
                try
                {
                    var response = await _mediator.Send(new BsOperaciones.Application.Features.Odoo.Command.DeleteProduccionDiariaCommand { Id = item.id });
                    if (response.Respuesta.ExisteError)
                    {
                        _snackbar.Add($"Error al eliminar: {response.Respuesta.MensajeError}", Severity.Error);
                    }
                    else
                    {
                        _snackbar.Add("Registro eliminado exitosamente.", Severity.Success);
                        await CargarProduccion();
                    }
                }
                catch (Exception ex)
                {
                    _snackbar.Add($"Excepción al eliminar: {ex.Message}", Severity.Error);
                }
                finally
                {
                    estaCargando = false;
                    StateHasChanged();
                }
            }
        }

        protected async Task EliminarSeleccionados()
        {
            if (selectedItems == null || !selectedItems.Any()) return;

            var deletable = selectedItems.Where(x => string.IsNullOrEmpty(x.no_proforma) && string.IsNullOrEmpty(x.no_factura) && !x.facturada).ToList();
            if (!deletable.Any())
            {
                _snackbar.Add("No se pueden eliminar los registros seleccionados porque todos tienen proforma o factura asignada.", Severity.Warning);
                return;
            }

            bool? result = await _dialogService.ShowMessageBox(
                "⚠️ Confirmar Eliminación en Base de Datos",
                $"ATENCIÓN: ¿Está seguro de eliminar PERMANENTEMENTE de la BASE DE DATOS los {deletable.Count} registros seleccionados?\n\nEsta acción borrará los registros de la Base de Datos física (no solo de la tabla en pantalla) y no se puede deshacer.",
                yesText: "Eliminar de Base de Datos", cancelText: "Cancelar");

            if (result == true)
            {
                estaCargando = true;
                StateHasChanged();
                try
                {
                    var ids = deletable.Select(x => x.id).ToList();
                    var response = await _mediator.Send(new BsOperaciones.Application.Features.Odoo.Command.DeleteBulkProduccionDiariaCommand { Ids = ids });
                    if (response.Respuesta.ExisteError)
                    {
                        _snackbar.Add($"Error al eliminar: {response.Respuesta.MensajeError}", Severity.Error);
                    }
                    else
                    {
                        _snackbar.Add($"{deletable.Count} registros eliminados exitosamente.", Severity.Success);
                        selectedItems.Clear();
                        await CargarProduccion();
                    }
                }
                catch (Exception ex)
                {
                    _snackbar.Add($"Excepción al eliminar: {ex.Message}", Severity.Error);
                }
                finally
                {
                    estaCargando = false;
                    StateHasChanged();
                }
            }
        }

        protected async Task ImportarArchivoProduccion()
        {
            if (operacionCargaId == 0)
            {
                _snackbar.Add("Por favor seleccione la operación/cliente antes de importar.", Severity.Warning);
                return;
            }
            if (archivoExcel == null)
            {
                _snackbar.Add("Por favor seleccione un archivo Excel para importar.", Severity.Warning);
                return;
            }
            estaImportando = true;
            StateHasChanged();

            try
            {
                var items = new List<ProduccionDiariaDto>();

                using (var ms = new MemoryStream())
                {
                    await archivoExcel.OpenReadStream(maxAllowedSize: 10 * 1024 * 1024).CopyToAsync(ms);
                    ms.Position = 0;

                    IWorkbook workbook = WorkbookFactory.Create(ms);
                    IFormulaEvaluator evaluator = workbook.GetCreationHelper().CreateFormulaEvaluator();
                    ISheet sheet = workbook.GetSheetAt(0);

                    IRow headerRow = sheet.GetRow(0);
                    if (headerRow == null)
                    {
                        _snackbar.Add("El archivo Excel está vacío.", Severity.Error);
                        estaImportando = false;
                        return;
                    }

                    var colIndices = new Dictionary<string, int>();
                    for (int i = 0; i < headerRow.LastCellNum; i++)
                    {
                        var cellValue = headerRow.GetCell(i)?.ToString()?.Trim()?.ToLower();
                        if (string.IsNullOrEmpty(cellValue)) continue;

                        if (cellValue.Contains("fecha inicio") || cellValue.Contains("fecha_inicio") || cellValue.Contains("fecha de inicio") || cellValue.Contains("fecha desde") || cellValue == "inicio") colIndices["fecha_inicio"] = i;
                        else if (cellValue.Contains("fecha fin") || cellValue.Contains("fecha_fin") || cellValue.Contains("fecha de fin") || cellValue.Contains("fecha final") || cellValue.Contains("fecha hasta") || cellValue == "fin") colIndices["fecha_fin"] = i;
                        else if (cellValue == "fecha" || cellValue.StartsWith("fecha (") || cellValue == "fecha de registro") colIndices["fecha"] = i;
                        else if (cellValue.Contains("hoja")) colIndices["hoja_servicio"] = i;
                        else if (cellValue.Contains("cliente") && !cellValue.Contains("área") && !cellValue.Contains("area")) colIndices["cliente"] = i;
                        else if (cellValue.Contains("área") || cellValue.Contains("area")) colIndices["area_cliente"] = i;
                        else if (cellValue.Contains("hora inicio") || cellValue.Contains("hora_inicio")) colIndices["hora_inicio"] = i;
                        else if (cellValue.Contains("hora fin") || cellValue.Contains("hora_fin")) colIndices["hora_fin"] = i;
                        else if (cellValue.Contains("actividad")) colIndices["actividad"] = i;
                        else if (cellValue.Contains("sku") || cellValue.Contains("código") || cellValue.Contains("codigo")) colIndices["servicio_codigo"] = i;
                        else if (cellValue.Contains("descripción") || cellValue.Contains("descripcion")) colIndices["servicio_descripcion"] = i;
                        else if (cellValue.Contains("lote")) colIndices["no_lote"] = i;
                        else if (cellValue.Contains("oc")) colIndices["oc"] = i;
                        else if (cellValue.Contains("marchamo")) colIndices["no_marchamo"] = i;
                        else if (cellValue.Contains("peso")) colIndices["peso"] = i;
                        else if (cellValue.Contains("cantidad")) colIndices["cantidad"] = i;
                        else if (cellValue.Contains("costo") || cellValue.Contains("tarifa") || cellValue.Contains("precio")) colIndices["costo_producto"] = i;
                        else if (cellValue.Contains("asignado") || cellValue.Contains("operador")) colIndices["asignado_a"] = i;
                    }

                    if (!colIndices.ContainsKey("servicio_codigo"))
                    {
                        _snackbar.Add("El archivo no tiene la columna obligatoria: 'Código Servicio (SKU)'.", Severity.Error);
                        estaImportando = false;
                        return;
                    }

                    var selectedOp = operacionesList?.FirstOrDefault(x => x.id == operacionCargaId);
                    string defaultClientName = selectedOp?.nombre ?? string.Empty;

                    for (int r = 1; r <= sheet.LastRowNum; r++)
                    {
                        IRow row = sheet.GetRow(r);
                        if (row == null) continue;

                        var hs = GetStringVal(row, colIndices, "hoja_servicio", evaluator) ?? string.Empty;
                        var sc = GetStringVal(row, colIndices, "servicio_codigo", evaluator);
                        
                        if (string.IsNullOrEmpty(sc)) continue;

                        var fInicio = GetDateVal(row, colIndices, "fecha_inicio", evaluator) ?? GetDateVal(row, colIndices, "fecha", evaluator);
                        var fFin = GetDateVal(row, colIndices, "fecha_fin", evaluator);
                        if (!fFin.HasValue)
                        {
                            fFin = fInicio;
                        }

                        var clientVal = GetStringVal(row, colIndices, "cliente", evaluator);
                        var descVal = GetStringVal(row, colIndices, "servicio_descripcion", evaluator);
                        if (string.IsNullOrWhiteSpace(clientVal))
                        {
                            clientVal = defaultClientName;
                        }
                        if (string.IsNullOrWhiteSpace(clientVal) && !string.IsNullOrWhiteSpace(descVal))
                        {
                            var matchDesc = System.Text.RegularExpressions.Regex.Match(descVal, @"Cliente:\s*([^,;]+)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                            if (matchDesc.Success)
                            {
                                clientVal = matchDesc.Groups[1].Value.Trim();
                            }
                        }

                        var dto = new ProduccionDiariaDto
                        {
                            hoja_servicio = hs,
                            servicio_codigo = sc,
                            actividad = GetStringVal(row, colIndices, "actividad", evaluator),
                            cliente = clientVal,
                            area_cliente = GetStringVal(row, colIndices, "area_cliente", evaluator),
                            fecha_inicio = fInicio,
                            fecha_fin = fFin,
                            hora_inicio = GetStringVal(row, colIndices, "hora_inicio", evaluator),
                            hora_fin = GetStringVal(row, colIndices, "hora_fin", evaluator),
                            nombre_producto = descVal,
                            servicio_descripcion = descVal,
                            no_lote = GetStringVal(row, colIndices, "no_lote", evaluator),
                            oc = GetStringVal(row, colIndices, "oc", evaluator),
                            no_marchamo = GetStringVal(row, colIndices, "no_marchamo", evaluator),
                            peso = GetDecimalVal(row, colIndices, "peso", evaluator),
                            cantidad_producto = GetDecimalVal(row, colIndices, "cantidad", evaluator),
                            costo_producto = GetDecimalVal(row, colIndices, "costo_producto", evaluator),
                            asignado_a = GetStringVal(row, colIndices, "asignado_a", evaluator),
                            operacion_id = operacionCargaId
                        };
                        // Regla de Semana Encajonada: Si el rango cruza el límite de mes, dividir en dos registros mensuales
                        if (fInicio.HasValue && fFin.HasValue && (fInicio.Value.Year != fFin.Value.Year || fInicio.Value.Month != fFin.Value.Month))
                        {
                            var finMes1 = new DateTime(fInicio.Value.Year, fInicio.Value.Month, DateTime.DaysInMonth(fInicio.Value.Year, fInicio.Value.Month));
                            var iniMes2 = new DateTime(fFin.Value.Year, fFin.Value.Month, 1);

                            int diasTotales = (int)(fFin.Value.Date - fInicio.Value.Date).TotalDays + 1;
                            int diasMes1 = (int)(finMes1.Date - fInicio.Value.Date).TotalDays + 1;

                            decimal totalQty = dto.cantidad_producto;
                            decimal qtyMes1 = diasTotales > 0 ? Math.Round(totalQty * diasMes1 / diasTotales, 2) : totalQty;
                            decimal qtyMes2 = totalQty - qtyMes1;

                            var dto1 = new ProduccionDiariaDto
                            {
                                hoja_servicio = dto.hoja_servicio,
                                servicio_codigo = dto.servicio_codigo,
                                actividad = dto.actividad,
                                cliente = clientVal,
                                area_cliente = dto.area_cliente,
                                fecha_inicio = fInicio,
                                fecha_fin = finMes1,
                                hora_inicio = dto.hora_inicio,
                                hora_fin = dto.hora_fin,
                                nombre_producto = dto.nombre_producto,
                                servicio_descripcion = dto.servicio_descripcion,
                                no_lote = !string.IsNullOrEmpty(dto.no_lote) ? $"{dto.no_lote}-{fInicio.Value:MMM.ToUpper()}" : dto.no_lote,
                                oc = dto.oc,
                                no_marchamo = dto.no_marchamo,
                                peso = dto.peso,
                                cantidad_producto = qtyMes1,
                                costo_producto = dto.costo_producto,
                                asignado_a = dto.asignado_a,
                                operacion_id = operacionCargaId
                            };

                            var dto2 = new ProduccionDiariaDto
                            {
                                hoja_servicio = dto.hoja_servicio,
                                servicio_codigo = dto.servicio_codigo,
                                actividad = dto.actividad,
                                cliente = clientVal,
                                area_cliente = dto.area_cliente,
                                fecha_inicio = iniMes2,
                                fecha_fin = fFin,
                                hora_inicio = dto.hora_inicio,
                                hora_fin = dto.hora_fin,
                                nombre_producto = dto.nombre_producto,
                                servicio_descripcion = dto.servicio_descripcion,
                                no_lote = !string.IsNullOrEmpty(dto.no_lote) ? $"{dto.no_lote}-{fFin.Value:MMM.ToUpper()}" : dto.no_lote,
                                oc = dto.oc,
                                no_marchamo = dto.no_marchamo,
                                peso = dto.peso,
                                cantidad_producto = qtyMes2,
                                costo_producto = dto.costo_producto,
                                asignado_a = dto.asignado_a,
                                operacion_id = operacionCargaId
                            };

                            items.Add(dto1);
                            items.Add(dto2);
                        }
                        else
                        {
                            items.Add(dto);
                        }
                    }
                }

                if (!items.Any())
                {
                    _snackbar.Add("El archivo no contiene registros válidos para importar.", Severity.Warning);
                    estaImportando = false;
                    return;
                }

                var response = await _mediator.Send(new ImportarProduccionDiariaCommand(items));
                if (response.Respuesta.ExisteError)
                {
                    _snackbar.Add($"Error al importar: {response.Respuesta.MensajeError}", Severity.Error);
                }
                else
                {
                    _snackbar.Add($"Se procesaron {items.Count} registros correctamente.", Severity.Success);
                    archivoExcel = null;

                    var minDate = items.Where(x => x.fecha_inicio.HasValue).Min(x => x.fecha_inicio);
                    var maxDate = items.Where(x => x.fecha_fin.HasValue).Max(x => x.fecha_fin) ?? minDate;
                    if (minDate.HasValue && maxDate.HasValue)
                    {
                        dateRange = new DateRange(
                            !dateRange.Start.HasValue || minDate.Value < dateRange.Start.Value ? minDate.Value : dateRange.Start.Value,
                            !dateRange.End.HasValue || maxDate.Value > dateRange.End.Value ? maxDate.Value : dateRange.End.Value
                        );
                    }
                    if (operacionCargaId > 0)
                    {
                        filtroOperacionId = operacionCargaId;
                    }

                    await CargarProduccion();
                }
            }
            catch (Exception ex)
            {
                _snackbar.Add($"Error al procesar archivo: {ex.Message}", Severity.Error);
            }
            finally
            {
                estaImportando = false;
                StateHasChanged();
            }
        }

        protected void OnSelectedItemsChanged(HashSet<ProduccionDiariaDto> items)
        {
            selectedItems = items;
            if (selectedItems != null && selectedItems.Any())
            {
                var firstWithProforma = selectedItems.FirstOrDefault(x => !string.IsNullOrEmpty(x.no_proforma));
                if (firstWithProforma != null && string.IsNullOrEmpty(noProformaConsolidada))
                {
                    noProformaConsolidada = firstWithProforma.no_proforma ?? string.Empty;
                }

                var firstWithFactura = selectedItems.FirstOrDefault(x => !string.IsNullOrEmpty(x.no_factura));
                if (firstWithFactura != null && string.IsNullOrEmpty(noFacturaConsolidada))
                {
                    noFacturaConsolidada = firstWithFactura.no_factura ?? string.Empty;
                }
            }
        }

        protected async Task ConsolidarSeleccion()
        {
            if (selectedItems == null || !selectedItems.Any() || (string.IsNullOrEmpty(noProformaConsolidada) && string.IsNullOrEmpty(noFacturaConsolidada)))
            {
                _snackbar.Add("Seleccione ítems e ingrese el número de proforma o factura.", Severity.Warning);
                return;
            }

            // REGLA: A partir del 9 de noviembre de 2026, solo se puede crear/asociar proforma a actividades que estén selladas
            var fechaCorte = new DateTime(2026, 11, 9);
            if (!string.IsNullOrWhiteSpace(noProformaConsolidada))
            {
                var noSelladosPostCorte = selectedItems
                    .Where(x => x.fecha_inicio.HasValue && x.fecha_inicio.Value.Date >= fechaCorte && string.IsNullOrWhiteSpace(x.no_lote))
                    .ToList();

                if (noSelladosPostCorte.Any())
                {
                    _snackbar.Add($"⚠️ No se puede crear o asociar proforma a {noSelladosPostCorte.Count} actividad(es) con fecha igual o posterior al 09/11/2026 porque NO están selladas. Primero debe sellarlas en 'Sellar Actividades' para asignarles lote.", Severity.Error);
                    return;
                }
            }

            estaConsolidando = true;
            StateHasChanged();
            try
            {
                var req = new ConsolidarProformaRequest
                {
                    ids = selectedItems.Select(x => x.id).ToList(),
                    no_proforma = noProformaConsolidada,
                    no_factura = noFacturaConsolidada
                };

                var response = await _mediator.Send(new ConsolidarProformaCommand(req));
                if (response.Respuesta.ExisteError)
                {
                    _snackbar.Add($"Error al consolidar / asociar: {response.Respuesta.MensajeError}", Severity.Error);
                }
                else
                {
                    _snackbar.Add($"Se asociaron {req.ids.Count} registros correctamente.", Severity.Success);
                    selectedItems.Clear();
                    noProformaConsolidada = string.Empty;
                    noFacturaConsolidada = string.Empty;
                    await CargarProduccion();
                }
            }
            catch (Exception ex)
            {
                _snackbar.Add($"Error al asociar: {ex.Message}", Severity.Error);
            }
            finally
            {
                estaConsolidando = false;
                StateHasChanged();
            }
        }

        protected async Task DesasociarSeleccionados()
        {
            if (selectedItems == null || !selectedItems.Any()) return;

            bool? result = await _dialogService.ShowMessageBox(
                "Confirmar Desasociación",
                $"¿Está seguro de quitar el número de proforma y factura asignado a los {selectedItems.Count} registros seleccionados?",
                yesText: "Quitar Proforma / Factura", cancelText: "Cancelar");

            if (result == true)
            {
                estaConsolidando = true;
                StateHasChanged();
                try
                {
                    var req = new ConsolidarProformaRequest
                    {
                        ids = selectedItems.Select(x => x.id).ToList(),
                        no_proforma = "__CLEAR__",
                        no_factura = "__CLEAR__"
                    };

                    var response = await _mediator.Send(new ConsolidarProformaCommand(req));
                    if (response.Respuesta.ExisteError)
                    {
                        _snackbar.Add($"Error al desasociar: {response.Respuesta.MensajeError}", Severity.Error);
                    }
                    else
                    {
                        _snackbar.Add($"Se desasociaron {req.ids.Count} registros correctamente.", Severity.Success);
                        selectedItems.Clear();
                        noProformaConsolidada = string.Empty;
                        noFacturaConsolidada = string.Empty;
                        await CargarProduccion();
                    }
                }
                catch (Exception ex)
                {
                    _snackbar.Add($"Error al desasociar: {ex.Message}", Severity.Error);
                }
                finally
                {
                    estaConsolidando = false;
                    StateHasChanged();
                }
            }
        }

        protected async Task OnOrderChanged(ProduccionDiariaDto item, int? newOrder)
        {
            if (!newOrder.HasValue) return;
            item.proforma_orden = newOrder.Value;

            try
            {
                var response = await _mediator.Send(new ActualizarOrdenItemProformaCommand(item.id, newOrder.Value));
                if (response.Respuesta.ExisteError)
                {
                    _snackbar.Add($"Error al actualizar orden: {response.Respuesta.MensajeError}", Severity.Error);
                }
            }
            catch (Exception ex)
            {
                _snackbar.Add($"Error al actualizar orden: {ex.Message}", Severity.Error);
            }
        }

        #region Helper Excel parsers
        private string? GetStringVal(IRow row, Dictionary<string, int> indices, string key, IFormulaEvaluator evaluator)
        {
            if (!indices.ContainsKey(key)) return null;
            var cell = row.GetCell(indices[key]);
            if (cell == null) return null;

            if (cell.CellType == CellType.Formula)
            {
                if (cell.CachedFormulaResultType == CellType.String) return cell.StringCellValue?.Trim();
                if (cell.CachedFormulaResultType == CellType.Numeric) return cell.NumericCellValue.ToString()?.Trim();
                if (cell.CachedFormulaResultType == CellType.Boolean) return cell.BooleanCellValue.ToString()?.Trim();
                return string.Empty;
            }

            return cell.ToString()?.Trim();
        }

        private static bool TryParseAnyDate(string? text, out DateTime result)
        {
            result = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            text = text.Trim();

            string[] formats = new[]
            {
                "yyyy-MM-dd", "yyyy/MM/dd",
                "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy",
                "yyyyMMdd", "MM/dd/yyyy", "M/d/yyyy"
            };

            if (DateTime.TryParseExact(text, formats, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out result))
                return true;

            if (DateTime.TryParse(text, System.Globalization.CultureInfo.GetCultureInfo("es-NI"), System.Globalization.DateTimeStyles.None, out result))
                return true;

            if (DateTime.TryParse(text, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out result))
                return true;

            return false;
        }

        private DateTime? GetDateVal(IRow row, Dictionary<string, int> indices, string key, IFormulaEvaluator evaluator)
        {
            if (!indices.ContainsKey(key)) return null;
            var cell = row.GetCell(indices[key]);
            if (cell == null) return null;

            if (cell.CellType == CellType.Numeric && DateUtil.IsCellDateFormatted(cell))
            {
                return cell.DateCellValue;
            }
            
            if (cell.CellType == CellType.Formula)
            {
                if (cell.CachedFormulaResultType == CellType.Numeric && DateUtil.IsCellDateFormatted(cell))
                {
                    return cell.DateCellValue;
                }
                
                string? sVal = cell.CachedFormulaResultType == CellType.String ? cell.StringCellValue : cell.ToString();
                if (TryParseAnyDate(sVal, out DateTime d)) return d;
                return null;
            }

            if (cell.CellType == CellType.String)
            {
                if (TryParseAnyDate(cell.StringCellValue, out DateTime dStr)) return dStr;
            }

            if (TryParseAnyDate(cell.ToString(), out DateTime date))
            {
                return date;
            }

            return null;
        }

        private decimal GetDecimalVal(IRow row, Dictionary<string, int> indices, string key, IFormulaEvaluator evaluator)
        {
            if (!indices.ContainsKey(key)) return 0;
            var cell = row.GetCell(indices[key]);
            if (cell == null) return 0;

            if (cell.CellType == CellType.Numeric)
            {
                return (decimal)cell.NumericCellValue;
            }
            if (cell.CellType == CellType.Formula)
            {
                if (cell.CachedFormulaResultType == CellType.Numeric)
                    return (decimal)cell.NumericCellValue;
                if (cell.CachedFormulaResultType == CellType.String && decimal.TryParse(cell.StringCellValue, out decimal v))
                    return v;
                return 0;
            }

            if (decimal.TryParse(cell.ToString(), out decimal val))
            {
                return val;
            }

            return 0;
        }
        #endregion

        protected async Task ExportarExcelAnalisis()
        {
            var datosAExportar = ProduccionFiltrada.Where(x => !x.cancelada || filtroEstado == "Cancelada").ToList();
            if (!datosAExportar.Any())
            {
                _snackbar.Add("No hay datos cargados para exportar con los filtros seleccionados.", Severity.Warning);
                return;
            }

            estaExportando = true;
            StateHasChanged();
            try
            {
                // 1. Group items for the Consolidado sheet
                var consolidatedGroups = datosAExportar
                    .GroupBy(x => new { 
                        Cliente = x.cliente ?? "", 
                        Area = x.area_cliente ?? "", 
                        SKU = x.servicio_codigo ?? "", 
                        Tarifa = x.costo_producto 
                    })
                    .Select(g => new
                    {
                        g.Key.Cliente,
                        g.Key.Area,
                        g.Key.SKU,
                        Descripcion = g.Select(x => !string.IsNullOrWhiteSpace(x.asignado_a) ? x.asignado_a.Trim() : (!string.IsNullOrWhiteSpace(x.nombre_producto) ? x.nombre_producto : x.servicio_descripcion))
                                       .FirstOrDefault(d => !string.IsNullOrWhiteSpace(d)) ?? g.Key.SKU,
                        FechaInicio = g.Min(x => x.fecha_inicio),
                        FechaFin = g.Max(x => x.fecha_fin ?? x.fecha_inicio),
                        g.Key.Tarifa,
                        Cantidad = g.Sum(x => x.cantidad_producto),
                        Peso = g.Sum(x => x.peso),
                        Total = g.Sum(x => x.cantidad_producto * x.costo_producto),
                        Ids = string.Join(",", g.Select(x => x.id).Distinct())
                    })
                    .OrderBy(x => x.Cliente)
                    .ThenBy(x => x.Area)
                    .ThenBy(x => x.SKU)
                    .ThenBy(x => x.Tarifa)
                    .ToList();

                var consolidatedData = new List<Dictionary<string, object>>();
                foreach (var x in consolidatedGroups)
                {
                    string rangoFechas = "";
                    if (x.FechaInicio.HasValue && x.FechaFin.HasValue)
                    {
                        rangoFechas = x.FechaInicio.Value.Date == x.FechaFin.Value.Date 
                            ? x.FechaInicio.Value.ToString("dd/MM/yyyy") 
                            : $"Del {x.FechaInicio.Value:dd/MM/yyyy} al {x.FechaFin.Value:dd/MM/yyyy}";
                    }
                    else if (x.FechaInicio.HasValue)
                    {
                        rangoFechas = x.FechaInicio.Value.ToString("dd/MM/yyyy");
                    }

                    string descCompleta = x.Descripcion;
                    if (!string.IsNullOrEmpty(rangoFechas) && !descCompleta.Contains("Del ") && !descCompleta.Contains("del ") && !descCompleta.Contains(rangoFechas))
                    {
                        descCompleta = $"{descCompleta} ({rangoFechas})";
                    }

                    var dict = new Dictionary<string, object>
                    {
                        { "Cliente", x.Cliente },
                        { "Área / Cadena", x.Area },
                        { "Código SKU", x.SKU },
                        { "Descripción", descCompleta },
                        { "Rango de Fechas", rangoFechas },
                        { "Fecha Inicio", x.FechaInicio?.ToString("yyyy-MM-dd") ?? "" },
                        { "Fecha Fin", x.FechaFin?.ToString("yyyy-MM-dd") ?? "" },
                        { "Tarifa Unitario", x.Tarifa },
                        { "Cantidad Total", x.Cantidad },
                        { "Peso Total (kg)", x.Peso },
                        { "Total Facturado (C$)", x.Total },
                        { "Agrupación", "" },
                        { "IDs Detalle", x.Ids }
                    };
                    consolidatedData.Add(dict);
                }

                // 2. Map items for the Detalle sheet
                var detailData = new List<Dictionary<string, object>>();
                var detailSorted = datosAExportar
                    .OrderByDescending(x => x.fecha_inicio)
                    .ThenBy(x => x.cliente)
                    .ToList();

                foreach (var x in detailSorted)
                {
                    string rangoFechas = "";
                    if (x.fecha_inicio.HasValue && x.fecha_fin.HasValue)
                    {
                        rangoFechas = x.fecha_inicio.Value.Date == x.fecha_fin.Value.Date 
                            ? x.fecha_inicio.Value.ToString("dd/MM/yyyy") 
                            : $"Del {x.fecha_inicio.Value:dd/MM/yyyy} al {x.fecha_fin.Value:dd/MM/yyyy}";
                    }
                    else if (x.fecha_inicio.HasValue)
                    {
                        rangoFechas = x.fecha_inicio.Value.ToString("dd/MM/yyyy");
                    }

                    // En la columna Actividad del Excel, colocar la Observación (asignado_a) si existe; si no, dejar la actividad original.
                    string actividadAMostrar = !string.IsNullOrWhiteSpace(x.asignado_a)
                        ? x.asignado_a.Trim()
                        : (!string.IsNullOrWhiteSpace(x.actividad) ? x.actividad.Trim() : "");

                    var dict = new Dictionary<string, object>
                    {
                        { "ID", x.id },
                        { "Fecha Inicio", x.fecha_inicio?.ToString("yyyy-MM-dd") ?? "" },
                        { "Fecha Fin", x.fecha_fin?.ToString("yyyy-MM-dd") ?? x.fecha_inicio?.ToString("yyyy-MM-dd") ?? "" },
                        { "Rango de Fechas", rangoFechas },
                        { "Hoja Servicio", x.hoja_servicio ?? "" },
                        { "Cliente", x.cliente ?? "" },
                        { "Área / Cadena", x.area_cliente ?? "" },
                        { "Actividad", actividadAMostrar },
                        { "Observaciones", x.asignado_a ?? "" },
                        { "Código SKU", x.servicio_codigo ?? "" },
                        { "Descripción", x.servicio_descripcion ?? "" },
                        { "No. Lote", x.no_lote ?? "" },
                        { "OC", x.oc ?? "" },
                        { "No. Marchamo", x.no_marchamo ?? "" },
                        { "Peso (kg)", x.peso },
                        { "Cantidad", x.cantidad_producto },
                        { "Tarifa / Costo", x.costo_producto },
                        { "Total Facturado (C$)", x.cantidad_producto * x.costo_producto },
                        { "No. Proforma", x.no_proforma ?? "Sin Proforma" },
                        { "No. Factura", x.no_factura ?? "Sin Factura" },
                        { "Asignado A", x.asignado_a ?? "" },
                        { "Agrupación", "" }
                    };
                    detailData.Add(dict);
                }

                // 3. Construct the request for GenerateExcel
                var request = new MultiSheetExcelRequest
                {
                    Hojas = new List<ExcelRequest>
                    {
                        new ExcelRequest { Hoja = "Consolidado", Datos = consolidatedData, IncludeHeader = true },
                        new ExcelRequest { Hoja = "Detalle", Datos = detailData, IncludeHeader = true }
                    }
                };

                // 4. Generate the Excel from OdooService
                var response = await OdooService.GenerateExcel(request);

                if (response == null || response.Model == null || string.IsNullOrEmpty(response.Model.File))
                {
                    _snackbar.Add("Error al generar el archivo Excel consolidado.", Severity.Error);
                }
                else
                {
                    string dateRangeStr = "";
                    if (dateRange.Start.HasValue && dateRange.End.HasValue)
                    {
                        dateRangeStr = $"_{dateRange.Start.Value:yyyyMMdd}_al_{dateRange.End.Value:yyyyMMdd}";
                    }
                    string fileName = $"Consolidado_Produccion{dateRangeStr}.xlsx";
                    await _jsRuntime.InvokeVoidAsync(
                        "downloadFile",
                        "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                        response.Model.File,
                        fileName
                    );
                    _snackbar.Add("Excel de producción exportado correctamente.", Severity.Success);
                }
            }
            catch (Exception ex)
            {
                _snackbar.Add($"Error al exportar reporte Excel: {ex.Message}", Severity.Error);
            }
            finally
            {
                estaExportando = false;
                StateHasChanged();
            }
        }

        protected async Task EditarRegistro(ProduccionDiariaDto item)
        {
            if (!string.IsNullOrEmpty(item.no_proforma) || !string.IsNullOrEmpty(item.no_factura) || item.facturada)
            {
                _snackbar.Add("No se puede editar un registro que ya tiene proforma o factura asignada.", Severity.Warning);
                return;
            }

            var parameters = new DialogParameters
            {
                { "Item", item },
                { "OperacionesList", operacionesList }
            };

            var options = new DialogOptions { CloseButton = true, MaxWidth = MaxWidth.Medium, FullWidth = true };
            var dialog = _dialogService.Show<EditarProduccionDialog>("Editar Registro de Producción", parameters, options);
            var result = await dialog.Result;

            if (!result.Canceled && result.Data is ProduccionDiariaDto updatedItem)
            {
                estaCargando = true;
                StateHasChanged();
                try
                {
                    var response = await _mediator.Send(new UpdateProduccionDiariaCommand(updatedItem));
                    if (response.Respuesta.ExisteError)
                    {
                        _snackbar.Add($"Error al actualizar: {response.Respuesta.MensajeError}", Severity.Error);
                    }
                    else
                    {
                        _snackbar.Add("Registro actualizado exitosamente.", Severity.Success);
                        await CargarProduccion();
                    }
                }
                catch (Exception ex)
                {
                    _snackbar.Add($"Excepción al actualizar: {ex.Message}", Severity.Error);
                }
                finally
                {
                    estaCargando = false;
                    StateHasChanged();
                }
            }
        }
    
        private static bool EsCodigoHorasLaborales(string? codigo)
        {
            return ProduccionDiariaDto.EsCodigoHorasLaborales(codigo);
        }
    }
}
