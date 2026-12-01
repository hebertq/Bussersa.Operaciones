using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using MediatR;
using MudBlazor;
using BsOperaciones.Application.Features.Odoo.Command;
using BsOperaciones.Application.Features.Odoo.Queries;
using BsOperaciones.Component.DialogModal;
using Modelo.ClasesGenericas;
using Modelo.Entidades.Entradas.Odoo;
using Modelo.Entidades.Nomina;
using Modelo.Interfaces;
using Utilidades.Interfaces;
using HostService.Interfaces;

namespace BsOperaciones.Pages.Nomina.Reportes.Nomina_Pagar
{
    public partial class NominaxPagar : ComponentBase
    {
        [Inject] protected IJSRuntime JS { get; set; }
        [Inject] protected IUserInfo _Iuser { get; set; }
        [Inject] protected IMediator _mediator { get; set; }
        [Inject] protected IUtilidades _Util { get; set; }
        [Inject] protected IDialogService DialogService { get; set; }
        [Inject] protected ISnackbar Snackbar { get; set; }
        [Inject] protected IOdooService OdooService { get; set; }

        public List<nominatype> PayLoadList { get; set; } = new();
        public List<Combos> PayLoadNomina { get; set; } = new();
        public ModaComponentBS ErrorModal { get; set; } = new();
        public int operacion { set; get; } = 0;
        public bool isloaddata { set; get; } = false;
        public bool BotonEnabled { get; set; } = true;
        protected string _searchString = "";

        public bool EsNominaLiquidacion => PayLoadList.Any(x => x.es_liquidacion);

        protected override async Task OnInitializedAsync()
        {
            var regop = await _mediator.Send(new GetAllCombosQuery("Nominas"));
            PayLoadNomina = regop.Model;
        }

        protected async Task OnChangeNomina(int value)
        {
            operacion = value;
            if (operacion == 0) return;

            isloaddata = true;
            try
            {
                await GetAllNominaxPagar();
                BotonEnabled = !PayLoadList.Any();
                if (BotonEnabled) Snackbar.Add("No se encontraron registros para esta nómina", Severity.Info);
            }
            finally
            {
                isloaddata = false;
            }
        }

        private static string NormalizarTipoPago(string? valor)
        {
            var v = valor?.Trim().ToUpperInvariant();
            return (v == "CHEQUE" || v == "TRANSFERENCIA") ? v : "EFECTIVO";
        }

        private async Task GetAllNominaxPagar()
        {
            PayLoadList = new List<nominatype>();
            var registros = await _mediator.Send(new GetAllPagoNominaQuery(operacion));
            if (registros.Model != null && registros.Model.Count > 0)
            {
                PayLoadList = registros.Model;
                foreach (var row in PayLoadList.Where(r => r.es_liquidacion))
                {
                    row.tipo_pago = NormalizarTipoPago(row.tipo_pago);
                    if (row.tipo_pago == "EFECTIVO")
                        row.numero_cheque = string.Empty;
                }
            }
        }

        protected async Task OnCambiarTipoPagoFila(nominatype fila, string nuevoTipo)
        {
            fila.tipo_pago = NormalizarTipoPago(nuevoTipo);
            if (fila.tipo_pago == "EFECTIVO")
                fila.numero_cheque = string.Empty;

            RecalcularBilletesLocal(fila);
            await GuardarMetodoPagoFila(fila);
        }

        private static void RecalcularBilletesLocal(nominatype fila)
        {
            if (!fila.es_liquidacion) return;

            if (!string.Equals(fila.tipo_pago, "EFECTIVO", StringComparison.OrdinalIgnoreCase) || fila.neto <= 0)
            {
                fila.bi1000 = fila.bi500 = fila.bi200 = fila.bi100 = fila.bi50 = fila.bi20 = fila.bi10 = fila.bi5 = fila.bi1 = 0;
                return;
            }

            decimal rem = Math.Truncate(fila.neto);
            fila.bi1000 = Math.Truncate(rem / 1000m); rem -= fila.bi1000 * 1000m;
            fila.bi500 = Math.Truncate(rem / 500m); rem -= fila.bi500 * 500m;
            fila.bi200 = Math.Truncate(rem / 200m); rem -= fila.bi200 * 200m;
            fila.bi100 = Math.Truncate(rem / 100m); rem -= fila.bi100 * 100m;
            fila.bi50 = Math.Truncate(rem / 50m); rem -= fila.bi50 * 50m;
            fila.bi20 = Math.Truncate(rem / 20m); rem -= fila.bi20 * 20m;
            fila.bi10 = Math.Truncate(rem / 10m); rem -= fila.bi10 * 10m;
            fila.bi5 = Math.Truncate(rem / 5m); rem -= fila.bi5 * 5m;
            fila.bi1 = Math.Truncate(rem);
        }

        protected async Task GuardarMetodoPagoFila(nominatype fila)
        {
            if (!fila.es_liquidacion || fila.payslip_id <= 0) return;

            var tipoNorm = NormalizarTipoPago(fila.tipo_pago);
            var items = new List<PagoLiquidacionUpdateDto>
            {
                new PagoLiquidacionUpdateDto
                {
                    payslip_id = fila.payslip_id,
                    tipo_pago = tipoNorm,
                    numero_cheque = tipoNorm != "EFECTIVO"
                        ? (fila.numero_cheque?.Trim() ?? string.Empty)
                        : string.Empty
                }
            };

            var res = await _mediator.Send(new UpdatePagoLiquidacionCommand(items));
            if (res.Respuesta.ExisteError)
                Snackbar.Add("Error al guardar método de pago: " + res.Respuesta.MensajeError, Severity.Error);
        }

        protected async Task GuardarTodosMetodosPago()
        {
            if (!EsNominaLiquidacion) return;
            isloaddata = true;
            try
            {
                await PersistirPagosLiquidacionSilencioso();
                await GetAllNominaxPagar();
                Snackbar.Add("Métodos de pago y referencias guardados correctamente.", Severity.Success);
            }
            finally
            {
                isloaddata = false;
            }
        }

        private async Task PersistirPagosLiquidacionSilencioso()
        {
            if (!EsNominaLiquidacion) return;

            var items = PayLoadList
                .Where(x => x.es_liquidacion && x.payslip_id > 0)
                .Select(x =>
                {
                    var tipoNorm = NormalizarTipoPago(x.tipo_pago);
                    return new PagoLiquidacionUpdateDto
                    {
                        payslip_id = x.payslip_id,
                        tipo_pago = tipoNorm,
                        numero_cheque = tipoNorm != "EFECTIVO"
                            ? (x.numero_cheque?.Trim() ?? string.Empty)
                            : string.Empty
                    };
                })
                .ToList();

            if (items.Count > 0)
            {
                foreach (var fila in PayLoadList.Where(x => x.es_liquidacion))
                    RecalcularBilletesLocal(fila);

                await _mediator.Send(new UpdatePagoLiquidacionCommand(items));
            }
        }

        protected async Task ImprimirPdf()
        {
            isloaddata = true;
            try
            {
                await PersistirPagosLiquidacionSilencioso();
                await GeneraImpresion();
            }
            finally { isloaddata = false; }
        }

        protected async Task ExcelPrint()
        {
            isloaddata = true;
            StateHasChanged();
            await Task.Delay(50);
            try
            {
                await PersistirPagosLiquidacionSilencioso();
                await CrearLibroExcel();
            }
            finally { isloaddata = false; }
        }

        private async Task CrearLibroExcel()
        {
            var pagarnomina = GenerarAchivo();
            string nombre = PayLoadNomina.FirstOrDefault(x => x.id == operacion)?.nombre ?? "Nomina";

            var hojas = new List<ExcelRequest>();

            if (pagarnomina.es_liquidacion)
            {
                var detalleLiq = (pagarnomina.nominatotal ?? new List<nominaall>()).Select(n =>
                {
                    var tipoNorm = NormalizarTipoPago(n.tipo_pago);
                    return new
                    {
                        n.cedula,
                        n.empleado,
                        n.tipoempleado,
                        tipo_pago = tipoNorm,
                        referencia = tipoNorm != "EFECTIVO" ? (n.numero_cheque ?? "") : "",
                        n.salbasico,
                        n.dias,
                        n.basico,
                        n.transporte,
                        n.alimento,
                        n.bonocump,
                        n.he,
                        n.horaextra,
                        n.vacaciones,
                        n.otrosing,
                        n.totaldev,
                        n.inss,
                        n.ir,
                        n.otdeduc,
                        n.totalded,
                        n.neto
                    };
                }).ToList();

                hojas.Add(new ExcelRequest { Hoja = "Detalle Liquidación", Datos = Modelo.Validaciones.Util.ToDictionaryList(detalleLiq), IncludeHeader = true });
                hojas.Add(new ExcelRequest { Hoja = "Desglose Cheque y Transf", Datos = Modelo.Validaciones.Util.ToDictionaryList(pagarnomina.desglocecheque ?? new List<nominadesgcheque>()), IncludeHeader = true });
                hojas.Add(new ExcelRequest { Hoja = "Desglose Efectivo", Datos = Modelo.Validaciones.Util.ToDictionaryList(pagarnomina.desgloceefectivo ?? new List<nominadesgefectivo>()), IncludeHeader = true });
            }
            else
            {
                var detalleNormal = (pagarnomina.nominatotal ?? new List<nominaall>()).Select(n => new
                {
                    n.cedula,
                    n.empleado,
                    n.tipoempleado,
                    n.tarjeta,
                    n.salbasico,
                    n.dias,
                    n.basico,
                    n.transporte,
                    n.alimento,
                    n.bonocump,
                    n.he,
                    n.horaextra,
                    n.vacaciones,
                    n.otrosing,
                    n.totaldev,
                    n.inss,
                    n.ir,
                    n.otdeduc,
                    n.totalded,
                    n.neto,
                    n.pagina
                }).ToList();

                hojas.Add(new ExcelRequest { Hoja = "Detalle Nómina", Datos = Modelo.Validaciones.Util.ToDictionaryList(detalleNormal), IncludeHeader = true });
                hojas.Add(new ExcelRequest { Hoja = "Desglose Tarjeta", Datos = Modelo.Validaciones.Util.ToDictionaryList(pagarnomina.desglocetarjeta ?? new List<nominaalltarjeta>()), IncludeHeader = true });
                hojas.Add(new ExcelRequest { Hoja = "Desglose Efectivo", Datos = Modelo.Validaciones.Util.ToDictionaryList(pagarnomina.desgloceefectivo ?? new List<nominadesgefectivo>()), IncludeHeader = true });
            }

            var request = new MultiSheetExcelRequest { Hojas = hojas };

            var response = await OdooService.GenerateExcel(request);
            if (!response.Respuesta.ExisteError && response.Model != null)
            {
                string base64Data = response.Model.File;
                await JS.InvokeVoidAsync("downloadFile", "application/xlsx", base64Data, $"{nombre.Replace(" ", "")}.xlsx");
                Snackbar.Add("Excel generado con éxito", Severity.Success);
            }
            else
            {
                Snackbar.Add("Error al generar Excel: " + response.Respuesta.MensajeError, Severity.Error);
            }
        }

        public repnominapago GenerarAchivo()
        {
            string nombre = PayLoadNomina.FirstOrDefault(x => x.id == operacion)?.nombre ?? "";
            bool esLiq = EsNominaLiquidacion;

            var nomina = PayLoadList.Select(n =>
            {
                var tipoNorm = NormalizarTipoPago(n.tipo_pago);
                bool usaRef = n.es_liquidacion && tipoNorm != "EFECTIVO";
                return new nominaall
                {
                    cedula = n.cedula,
                    empleado = n.empleado,
                    tipoempleado = n.tipoempleado,
                    tarjeta = n.es_liquidacion ? usaRef : (n.bitotal > 0 ? false : true),
                    es_liquidacion = n.es_liquidacion,
                    tipo_pago = n.es_liquidacion ? tipoNorm : string.Empty,
                    numero_cheque = usaRef ? (n.numero_cheque?.Trim() ?? string.Empty) : string.Empty,
                    salbasico = n.salbasico,
                    dias = n.dias,
                    basico = n.basico,
                    transporte = n.transporte,
                    alimento = n.alimento,
                    bonocump = n.bonocump,
                    he = n.he,
                    horaextra = n.horaextra,
                    vacaciones = n.vacaciones,
                    otrosing = n.otrosing,
                    totaldev = n.totaldev,
                    inss = n.inss,
                    ir = n.ir,
                    otdeduc = n.otdeduc,
                    totalded = n.totalded,
                    neto = n.neto
                };
            }).ToList();

            var desglocetarj = esLiq
                ? new List<nominaalltarjeta>()
                : PayLoadList.Where(x => x.bitotal == 0)
                    .Select(n => new nominaalltarjeta { cedula = n.cedula, empleado = n.empleado, neto = n.neto }).ToList();

            var desgloceCheque = esLiq
                ? PayLoadList.Where(x => NormalizarTipoPago(x.tipo_pago) != "EFECTIVO")
                    .Select(n => new nominadesgcheque
                    {
                        cedula = n.cedula,
                        empleado = n.empleado,
                        tipo_pago = NormalizarTipoPago(n.tipo_pago),
                        numero_cheque = n.numero_cheque?.Trim() ?? string.Empty,
                        neto = n.neto
                    }).ToList()
                : new List<nominadesgcheque>();

            var desgolceefect = PayLoadList
                .Where(x => esLiq
                    ? string.Equals(NormalizarTipoPago(x.tipo_pago), "EFECTIVO", StringComparison.OrdinalIgnoreCase) && x.bitotal > 0
                    : x.bitotal > 0)
                .Select(n => new nominadesgefectivo
                {
                    cedula = n.cedula,
                    neto = n.neto,
                    empleado = n.empleado,
                    bi1 = n.bi1,
                    bi5 = n.bi5,
                    bi10 = n.bi10,
                    bi20 = n.bi20,
                    bi50 = n.bi50,
                    bi100 = n.bi100,
                    bi200 = n.bi200,
                    bi500 = n.bi500,
                    bi1000 = n.bi1000,
                    bitotal = n.bitotal
                }).ToList();

            return new repnominapago
            {
                es_liquidacion = esLiq,
                nominatotal = nomina,
                desgloceefectivo = desgolceefect,
                desglocetarjeta = desglocetarj,
                desglocecheque = desgloceCheque,
                titulo = nombre
            };
        }

        private async Task GeneraImpresion()
        {
            var pagarnomina = GenerarAchivo();
            string nombre = PayLoadNomina.FirstOrDefault(x => x.id == operacion)?.nombre ?? "";
            var response = await OdooService.PrintPayrollPdf(nombre, pagarnomina);

            if (response.Respuesta.ExisteError)
                await ErrorModal.setErrorInfo(response.Respuesta.MensajeError, DialogService);
            else
                await JS.InvokeVoidAsync("downloadFile", "application/pdf", response.Model.File, $"{nombre.Replace(" ", "")}.pdf");
        }

        protected Func<nominatype, bool> _quickFilter => x =>
        {
            if (string.IsNullOrWhiteSpace(_searchString)) return true;
            return (x.cedula?.Contains(_searchString, StringComparison.OrdinalIgnoreCase) ?? false) ||
                   (x.empleado?.Contains(_searchString, StringComparison.OrdinalIgnoreCase) ?? false) ||
                   (x.tipo_pago?.Contains(_searchString, StringComparison.OrdinalIgnoreCase) ?? false) ||
                   (x.numero_cheque?.Contains(_searchString, StringComparison.OrdinalIgnoreCase) ?? false);
        };
    }
}
