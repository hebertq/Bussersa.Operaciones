using Blazored.LocalStorage;
using HostService.ClasesGenericas;
using HostService.Interfaces;
using Modelo.ClasesGenericas;
using Modelo.Entidades.Entradas.Odoo;
using Modelo.Entidades.Nomina;
using Modelo.Interfaces;
using Modelo.Report;
using Modelo.Admin;
using Modelo.Comercial;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using System.Threading.Tasks;
using Utilidades.Interfaces;

namespace HostService.Clases
{
    public partial class OdooService : ServiceHost, IOdooService
    {
        public OdooService(IUtilidades _Util, ILocalStorageService ls) : base(_Util, ls) { }

        public async Task<IListResponse<PayrollMonthRecord>> GetAllNominaMensualCierre(int AnioMes)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<PayrollMonthRecord> response = new ListResponse<PayrollMonthRecord>();
            try
            {
                var requestUrl = CreateRequestUri($"OdQuery/GetAllNominaCierreMensual/{AnioMes}");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<PayrollMonthRecord>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IListResponse<SettlementReportRecord>> GetReporteLiquidaciones(int anio, int mes, int clienteId)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<SettlementReportRecord> response = new ListResponse<SettlementReportRecord>();
            try
            {
                var requestUrl = CreateRequestUri($"OdQuery/GetReporteLiquidaciones/{anio}/{mes}/{clienteId}");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<SettlementReportRecord>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetError(ex.Message, ErrorType.Servicio, metodo);
            }

            return response;
        }
        public async Task<IListResponse<Combos>> GetAllCombosHost(string combo)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Combos> response = new ListResponse<Combos>();
            try
            {
                var requestUrl = CreateRequestUri($"OdQuery/GetAllCombos/{combo}");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Combos>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }
        public async Task<IListResponse<ReporteCierreMarcadas>> GetCierreGlobal(int Anio, int Mes)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<ReporteCierreMarcadas> response = new ListResponse<ReporteCierreMarcadas>();
            try
            {
                var requestUrl = CreateRequestUri($"OdQuery/GetCierreGlobal/Anio/{Anio}/Mes/{Mes}");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<ReporteCierreMarcadas>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IListResponse<ReporteCierreMarcadas>> GetCierreFacturaMes(int Anio, int Mes, int Operacion)
        {
            var inicioMes = new DateTime(Anio, Mes, 1);
            var finMes = inicioMes.AddMonths(1).AddDays(-1);
            return await GetCierreFacturaRango(Operacion, inicioMes, finMes);
        }

        public async Task<IListResponse<ReporteCierreMarcadas>> GetCierreFacturaRango(int Operacion, DateTime Inicio, DateTime Fin)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<ReporteCierreMarcadas> response = new ListResponse<ReporteCierreMarcadas>();

            try
            {
                // Si el rango es mayor a 15 días, dividimos en bloques de máximo 15 días
                // para evitar exceder el límite de 1 MB de payload en AWS ALB / Lambda
                if ((Fin.Date - Inicio.Date).TotalDays > 15)
                {
                    var chunks = new List<(DateTime start, DateTime end)>();
                    var curStart = Inicio.Date;
                    while (curStart <= Fin.Date)
                    {
                        var curEnd = curStart.AddDays(14);
                        if (curEnd > Fin.Date) curEnd = Fin.Date;
                        chunks.Add((curStart, curEnd));
                        curStart = curEnd.AddDays(1);
                    }

                    var tasks = chunks.Select(c => GetCierreFacturaRangoDirecto(Operacion, c.start, c.end)).ToList();
                    var results = await Task.WhenAll(tasks);

                    var firstError = results.FirstOrDefault(r => r.Respuesta != null && r.Respuesta.ExisteError);
                    if (firstError != null)
                    {
                        response.Respuesta = firstError.Respuesta;
                        return response;
                    }

                    var allItems = results
                        .Where(r => r.Model != null)
                        .SelectMany(r => r.Model)
                        .OrderBy(x => x.fecha_asistencia)
                        .ThenBy(x => x.nombre_empleado)
                        .ToList();

                    response.Model = allItems;
                    return response;
                }

                return await GetCierreFacturaRangoDirecto(Operacion, Inicio, Fin);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
                return response;
            }
        }

        private async Task<IListResponse<ReporteCierreMarcadas>> GetCierreFacturaRangoDirecto(int Operacion, DateTime Inicio, DateTime Fin)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<ReporteCierreMarcadas> response = new ListResponse<ReporteCierreMarcadas>();
            try
            {
                // Formateamos las fechas a yyyy-MM-dd para evitar los slashes '/'
                string fchaInicio = Inicio.ToString("yyyy-MM-dd");
                string fchaFin = Fin.ToString("yyyy-MM-dd");

                // Construimos la URL con las fechas ya formateadas
                var requestUrl = CreateRequestUri($"OdQuery/GetCierreFacturaRango/Cliente/{Operacion}/Inicio/{fchaInicio}/Fin/{fchaFin}");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<ReporteCierreMarcadas>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IListResponse<EmpleadosActivos>> GetAllEmpleadosActivos()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<EmpleadosActivos> response = new ListResponse<EmpleadosActivos>();
            try
            {
                var requestUrl = CreateRequestUri($"OdQuery/GetAllEmpleadosActivos");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<EmpleadosActivos>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }


        public async Task<IListResponse<DiaFeriado>> GetAllDiasFeriados()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<DiaFeriado>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllDiasFeriados");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<DiaFeriado>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<SeveranceDetail>> GetAllPendingSeverance()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<SeveranceDetail>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetPendingSeverance");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<SeveranceDetail>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> Crudferiado(DiaFeriado model, int op)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/Crudferiado/{op}");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IResponse> CreateSettlementPayroll(DateTime Inicio, DateTime Fin, string Nombre, List<SeveranceDetail> Param)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var model = new LiquidacionRequest
                {
                    Inicio = Inicio,
                    Fin = Fin,
                    Nombre = Nombre,
                    Param = Param
                };

                var requestUrl = CreateRequestUri($"OCommand/CreateSettlementPayroll");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }
        
        public async Task<IResponse> ActualizarMetodoPagoLiquidacion(List<PagoLiquidacionUpdateDto> items)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/ActualizarMetodoPagoLiquidacion");
                var registro = await PostAsync(requestUrl, items);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<ISingleResponse<DiasTrabajados>> AddMarcadasId(DiasTrabajados param, int operacion)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            ISingleResponse<DiasTrabajados> response = new SingleResponse<DiasTrabajados>();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/AddMarcadasId/{operacion}");
                var registro = await PostAsync(requestUrl, param);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess && reg.detail != null)
                        response.Model = _Util.ObtenerRegistro<DiasTrabajados>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }
        public async Task<IResponse> AddAllMarcadas(List<HoraEntrada> model, int operacion, string opname, string fecha)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/AddAllMarcadas/{operacion}", $"opname={Uri.EscapeDataString(opname)}&fecha={Uri.EscapeDataString(fecha)}");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IResponse> AddCierreMarcadaFacturar(List<DiasTrabajadosAreas> model, int operacion)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/CierreMarcadasXFacturar/{operacion}");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<ISingleResponse<DiasTrabajados>> GetMarcadaId(int idmarcada)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<DiasTrabajados>();
            try
            {
                var requestUrl = CreateRequestUri($"OdQuery/GetMarcadaId/{idmarcada}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<DiasTrabajados>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> CerrarNominaActivas(int model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/CerrarNominaActivas");
                var registro = await PostAsync<int>(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Respuesta.SetErrHost(reg);
                    }                      
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IResponse> CrearNomina(SolicitarNomina model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/CrearNomina");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> CrearNominaMasiva(List<SolicitarNomina> model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/CrearNominaMasiva");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                {
                    // Fallback para entornos donde el endpoint masivo de la API aún no está en IIS/AWS
                    int exitosos = 0;
                    var errores = new List<string>();

                    foreach (var nom in model)
                    {
                        var resSingle = await CrearNomina(nom);
                        if (resSingle.Respuesta.ExisteError)
                        {
                            errores.Add($"{nom.cliente}: {resSingle.Respuesta.MensajeError}");
                        }
                        else
                        {
                            exitosos++;
                        }
                    }

                    if (errores.Count > 0 && exitosos == 0)
                    {
                        response.Respuesta.ExisteError = true;
                        response.Respuesta.MensajeError = string.Join(" | ", errores);
                    }
                    else
                    {
                        response.Respuesta.ExisteError = false;
                        response.Respuesta.MensajeError = $"¡Éxito! Se crearon {exitosos} de {model.Count} nómina(s) correctamente en Odoo." + (errores.Count > 0 ? " (Errores: " + string.Join(" | ", errores) + ")" : "");
                    }
                }
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IResponse> ActualizarEmpleadosInss(List<EmpleadosActivos> model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/ActualizarEmpleadosInss");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<NominaMensualReportar>> AddCerrarMesNomina(int Anio, int Mes)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<NominaMensualReportar>();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/CerrarMesNomina/{Anio}/{Mes}");
                var registro = await PostAsync(requestUrl, new { });
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<NominaMensualReportar>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<NominaMensualReportar>> GetNominaMensualInss(int Anio, int Mes)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<NominaMensualReportar>();
            try
            {
                var requestUrl = CreateRequestUri($"OdQuery/GetNominaMensualInss/{Anio}/{Mes}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<NominaMensualReportar>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }
        public async Task<IListResponse<DiasTrabajados>> GetAllDiasTrabajados(typeeinout rango)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<DiasTrabajados>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllDiasTrabajados");
                var registro = await GetAsync(requestUrl, rango);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<DiasTrabajados>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IListResponse<DiasxempleadosOpera>> GetAllDiasTrabajadosOperacion(typeeinout rango)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<DiasxempleadosOpera>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllDiasTrabajadosOperacion");
                var registro = await GetAsync(requestUrl, rango);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<DiasxempleadosOpera>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }
      
        public async Task<IListResponse<DiasTrabajadosAreas>> GetAllMarcadasFacturar(typeeinout rango)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<DiasTrabajadosAreas>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllMarcadasFacturar");
                var registro = await GetAsync(requestUrl, rango);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<DiasTrabajadosAreas>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IListResponse<diasxpagarperiodo>> GetAllDiasxPagar(typeeinout rango)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<diasxpagarperiodo>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllDiasxPagar");
                var registro = await GetAsync(requestUrl, rango);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<diasxpagarperiodo>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IListResponse<nominatype>> GetAllPagoNomina(int idnomina)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<nominatype>();
            try
            {
                var requestUrl = CreateRequestUri($"OdQuery/GetAllPagoNomina/{idnomina}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<nominatype>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");

                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<ISingleResponse<FileNameString>> PrintPayrollPdf(string nombre, repnominapago modelo)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<FileNameString>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GeneratePayrollPdf", $"nombre={Uri.EscapeDataString(nombre)}");
                var registro = await PostAsync(requestUrl, modelo);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<FileNameString>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<FileNameString>> PrintCotizacionPdf(List<Guid> ids, List<string>? selectedSkus = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<FileNameString>();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/GenerateCotizacionPdf");
                var payload = new { Ids = ids, SelectedSkus = selectedSkus };
                var registro = await PostAsync(requestUrl, payload);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<FileNameString>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<FileNameString>> PrintCotizacionDesglosePdf(List<Guid> ids, List<string>? selectedSkus = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<FileNameString>();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/GenerateCotizacionDesglosePdf");
                var payload = new { Ids = ids, SelectedSkus = selectedSkus };
                var registro = await PostAsync(requestUrl, payload);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<FileNameString>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<FileNameString>> PrintDescriptorPdf(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<FileNameString>();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/GenerateDescriptorPdf", $"id={id}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<FileNameString>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<FileNameString>> PrintMatrizDescriptoresPdf(object matrixData)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<FileNameString>();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/GenerateMatrizDescriptoresPdf");
                var registro = await PostAsync(requestUrl, matrixData);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<FileNameString>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<FileNameString>> GenerateExcel(MultiSheetExcelRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<FileNameString>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GenerateExcel");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerRegistro<FileNameString>(reg.detail.ToString());
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Entidades.Operaciones.ProgramacionTurnoDto>> GetProgramacionTurnos(DateTime fechaInicio, int operacionId)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.Entidades.Operaciones.ProgramacionTurnoDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetProgramacionTurnos", $"fechaInicio={fechaInicio:yyyy-MM-dd}&operacionId={operacionId}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.ProgramacionTurnoDto>(reg.detail.ToString());
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<OdooEmployeeDto>> GetEmployeesForRotation(int operacionId)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<OdooEmployeeDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetEmployeesForRotation", $"operacionId={operacionId}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<OdooEmployeeDto>(reg.detail.ToString());
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<OdooEmployeeDto>> GetAllActiveEmployeesForRotation()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<OdooEmployeeDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetAllActiveEmployeesForRotation");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<OdooEmployeeDto>(reg.detail.ToString());
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveProgramacionTurnos(List<Modelo.Entidades.Operaciones.ProgramacionTurnoDto> turnos)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SaveProgramacionTurnos");
                var registro = await PostAsync(requestUrl, turnos);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (!reg.sucess)
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> AutoRotarTurnos(DateTime fechaInicioActual, DateTime fechaInicioSiguiente, int operacionId)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/AutoRotarTurnos", $"fechaInicioActual={fechaInicioActual:yyyy-MM-dd}&fechaInicioSiguiente={fechaInicioSiguiente:yyyy-MM-dd}&operacionId={operacionId}");
                var registro = await PostAsync(requestUrl, new object());
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (!reg.sucess)
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<User>> GetUsers()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<User>();
            try
            {
                var requestUrl = CreateRequestUri("Admin/GetUsers");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<User>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> AddUser(User user)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/AddUser");
                var registro = await PostAsync(requestUrl, user);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> UpdateUser(User user)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/UpdateUser");
                var registro = await PostAsync(requestUrl, user);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteUser(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Admin/DeleteUser/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<AdmonGroup>> GetGroups()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<AdmonGroup>();
            try
            {
                var requestUrl = CreateRequestUri("Admin/GetGroups");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<AdmonGroup>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> AddGroup(AdmonGroup group)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/AddGroup");
                var registro = await PostAsync(requestUrl, group);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> UpdateGroup(AdmonGroup group)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/UpdateGroup");
                var registro = await PostAsync(requestUrl, group);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteGroup(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Admin/DeleteGroup/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<AdmonRole>> GetGroupRoles(int groupId)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<AdmonRole>();
            try
            {
                var requestUrl = CreateRequestUri($"Admin/GetGroupRoles/{groupId}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<AdmonRole>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveGroupRoles(Modelo.Admin.GroupRolesRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/SaveGroupRoles");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<AdmonRole>> GetRoles()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<AdmonRole>();
            try
            {
                var requestUrl = CreateRequestUri("Admin/GetRoles");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<AdmonRole>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> AddRole(AdmonRole role)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/AddRole");
                var registro = await PostAsync(requestUrl, role);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> UpdateRole(AdmonRole role)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/UpdateRole");
                var registro = await PostAsync(requestUrl, role);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteRole(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Admin/DeleteRole/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<AdmonMenu>> GetRoleMenus(int roleId)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<AdmonMenu>();
            try
            {
                var requestUrl = CreateRequestUri($"Admin/GetRoleMenus/{roleId}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<AdmonMenu>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveRoleMenus(Modelo.Admin.RoleMenusRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/SaveRoleMenus");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<AdmonMenu>> GetMenus()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<AdmonMenu>();
            try
            {
                var requestUrl = CreateRequestUri("Admin/GetMenus");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<AdmonMenu>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> AddMenu(AdmonMenu menu)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/AddMenu");
                var registro = await PostAsync(requestUrl, menu);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> UpdateMenu(AdmonMenu menu)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/UpdateMenu");
                var registro = await PostAsync(requestUrl, menu);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteMenu(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Admin/DeleteMenu/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        // --- MÓDULO COMERCIAL Y COTIZADOR ---
        public async Task<IListResponse<Modelo.Comercial.CatalogoResponse>> GetCatalogosComercial()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Comercial.CatalogoResponse> response = new ListResponse<Modelo.Comercial.CatalogoResponse>();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/GetCatalogos");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Comercial.CatalogoResponse>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveCatalogoEpp(Modelo.Comercial.CatalogoEpp epp)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/SaveEpp");
                var registro = await PostAsync(requestUrl, epp);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteCatalogoEpp(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Comercial/DeleteEpp/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveCatalogoViatico(Modelo.Comercial.CatalogoViatico viatico)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/SaveViatico");
                var registro = await PostAsync(requestUrl, viatico);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteCatalogoViatico(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Comercial/DeleteViatico/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveCatalogoMaquinaria(Modelo.Comercial.CatalogoMaquinaria machinery)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/SaveMaquinaria");
                var registro = await PostAsync(requestUrl, machinery);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteCatalogoMaquinaria(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Comercial/DeleteMaquinaria/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveCatalogoMaterial(Modelo.Comercial.CatalogoMaterial material)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/SaveMaterial");
                var registro = await PostAsync(requestUrl, material);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteCatalogoMaterial(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Comercial/DeleteMaterial/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveCargosSocialesConfig(Modelo.Comercial.CargosSocialesConfig config)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/SaveCargosSocialesConfig");
                var registro = await PostAsync(requestUrl, config);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveCotizacion(Modelo.Comercial.Cotizacion cotizacion)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/SaveCotizacion");
                var registro = await PostAsync(requestUrl, cotizacion);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Comercial.Cotizacion>> GetCotizaciones()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Comercial.Cotizacion> response = new ListResponse<Modelo.Comercial.Cotizacion>();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/GetCotizaciones");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Comercial.Cotizacion>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteCotizacion(Guid id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Comercial/DeleteCotizacion/{id}");
                var registro = await DeleteAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        // --- DASHBOARD DE RENTABILIDAD ---
        public async Task<IListResponse<Modelo.Comercial.DashboardResponse>> GetDashboardData(string mes, string turno)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Comercial.DashboardResponse> response = new ListResponse<Modelo.Comercial.DashboardResponse>();
            try
            {
                var requestUrl = CreateRequestUri($"Comercial/GetDashboard/{mes}/{turno}");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Comercial.DashboardResponse>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<string>> GetDashboardMonths()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<string> response = new ListResponse<string>();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/GetDashboardMonths");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<string>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> UploadDashboardExcel(byte[] fileBytes, string fileName, string mes)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/ImportDashboard");
                using (var content = new System.Net.Http.MultipartFormDataContent())
                {
                    var fileContent = new System.Net.Http.ByteArrayContent(fileBytes);
                    fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
                    content.Add(fileContent, "file", fileName);
                    content.Add(new System.Net.Http.StringContent(mes), "mes");

                    var registro = await PostMultipartAsync(requestUrl, content);
                    if (registro.IsSuccess)
                    {
                        var reg = registro.Data;
                        if (reg.sucess)
                            response.Respuesta.ExisteError = false;
                        else
                            response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                    }
                    else
                        response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
                }
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<SingleResponse<List<string>>> ParseProductsExcel(byte[] fileBytes, string fileName)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            SingleResponse<List<string>> response = new SingleResponse<List<string>>();
            try
            {
                var requestUrl = CreateRequestUri("Comercial/ParseProductsExcel");
                using (var content = new System.Net.Http.MultipartFormDataContent())
                {
                    var fileContent = new System.Net.Http.ByteArrayContent(fileBytes);
                    fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
                    content.Add(fileContent, "file", fileName);

                    var registro = await PostMultipartAsync(requestUrl, content);
                    if (registro.IsSuccess)
                    {
                        var reg = registro.Data;
                        if (reg.sucess)
                            response.Model = _Util.ObtenerDato<string>(reg.detail.ToString());
                        else
                            response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                    }
                    else
                        response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
                }
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Comercial.JobDescription>> GetJobDescriptions()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.Comercial.JobDescription>();
            try
            {
                var requestUrl = CreateRequestUri("Admin/GetJobDescriptions");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Comercial.JobDescription>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveJobDescription(Modelo.Comercial.JobDescription job)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/SaveJobDescription");
                var registro = await PostAsync(requestUrl, job);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteJobDescription(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Admin/DeleteJobDescription/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Comercial.JobFunction>> GetJobFunctions()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.Comercial.JobFunction>();
            try
            {
                var requestUrl = CreateRequestUri("Admin/GetJobFunctions");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Comercial.JobFunction>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveJobFunction(Modelo.Comercial.JobFunction function)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/SaveJobFunction");
                var registro = await PostAsync(requestUrl, function);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteJobFunction(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Admin/DeleteJobFunction/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Comercial.RaciAssignment>> GetRaciAssignments()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.Comercial.RaciAssignment>();
            try
            {
                var requestUrl = CreateRequestUri("Admin/GetRaciAssignments");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Comercial.RaciAssignment>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveRaciAssignments(List<Modelo.Comercial.RaciAssignment> assignments)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/SaveRaciAssignments");
                var registro = await PostAsync(requestUrl, assignments);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Comercial.JobMatrix>> GetJobMatrices()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.Comercial.JobMatrix>();
            try
            {
                var requestUrl = CreateRequestUri("Admin/GetJobMatrices");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Comercial.JobMatrix>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveJobMatrix(Modelo.Comercial.JobMatrix matrix)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Admin/SaveJobMatrix");
                var registro = await PostAsync(requestUrl, matrix);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteJobMatrix(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Admin/DeleteJobMatrix/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.ExisteError = false;
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> ImportarVariantes(List<ImportarVarianteItem> model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/ImportarVariantes");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<OdooVariantDto>> GetProductVariants(int templateId)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<OdooVariantDto> response = new ListResponse<OdooVariantDto>();
            try
            {
                var requestUrl = CreateRequestUri($"OdQuery/GetProductVariants/{templateId}");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<OdooVariantDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }

            return response;
        }

        public async Task<IResponse> ActualizarPreciosVariantes(List<OdooVariantDto> model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/ActualizarPreciosVariantes");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> ImportarProduccionDiaria(List<ProduccionDiariaDto> items)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/ImportarProduccion");
                var registro = await PostAsync(requestUrl, items);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<ProduccionDiariaDto>> GetProduccionDiaria(DateTime? inicio, DateTime? fin, int? operacionId, string? estadoFactura, string? tipoPlantilla = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<ProduccionDiariaDto> response = new ListResponse<ProduccionDiariaDto>();
            try
            {
                var queryParams = new List<string>();
                if (inicio.HasValue) queryParams.Add($"inicio={inicio.Value:yyyy-MM-dd}");
                if (fin.HasValue) queryParams.Add($"fin={fin.Value:yyyy-MM-dd}");
                if (operacionId.HasValue && operacionId.Value > 0) queryParams.Add($"operacionId={operacionId.Value}");
                if (!string.IsNullOrEmpty(estadoFactura)) queryParams.Add($"estadoFactura={estadoFactura}");
                if (!string.IsNullOrEmpty(tipoPlantilla)) queryParams.Add($"tipoPlantilla={Uri.EscapeDataString(tipoPlantilla)}");

                string queryStr = queryParams.Any() ? "?" + string.Join("&", queryParams) : "";
                var requestUrl = CreateRequestUri($"Operaciones/GetProduccion{queryStr}");
                
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<ProduccionDiariaDto>(reg.detail.ToString());
                        response.Respuesta.SetErrHost(reg);
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> UpdateProduccionDiaria(ProduccionDiariaDto item)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/UpdateProduccion");
                var registro = await PostAsync(requestUrl, item);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> ConsolidarProforma(ConsolidarProformaRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/ConsolidarProforma");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> ActualizarOrdenItemProforma(int itemId, int orden)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/ActualizarOrden?itemId={itemId}&orden={orden}");
                var registro = await PostAsync(requestUrl, new { });
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<FileResponseDto>> GenerarFormatoExcel(GenerarFormatoRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            ISingleResponse<FileResponseDto> response = new SingleResponse<FileResponseDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GenerarFormatoExcel");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerRegistro<FileResponseDto>(reg.detail.ToString());
                        response.Respuesta.SetErrHost(reg);
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteProduccionDiaria(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/produccion-diaria/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteBulkProduccionDiaria(List<int> ids)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/produccion-diaria/bulk-delete");
                var registro = await PostAsync(requestUrl, ids);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> GenerarProformasOdoo(GenerarProformasOdooRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GenerarProformasOdoo");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<JornadaConfiguracion>> GetAllJornadaConfiguraciones()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<JornadaConfiguracion> response = new ListResponse<JornadaConfiguracion>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllJornadaConfiguraciones");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<JornadaConfiguracion>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Combos>> GetAllEstructurasSalariales()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Combos> response = new ListResponse<Combos>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllEstructurasSalariales");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Combos>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveJornadaConfiguracion(JornadaConfiguracion model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/SaveJornadaConfiguracion");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteJornadaConfiguracion(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/DeleteJornadaConfiguracion/{id}");
                var registro = await PostAsync(requestUrl, id);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<ReglaJornada>> GetAllReglasJornadas()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<ReglaJornada>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllReglasJornadas");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<ReglaJornada>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveReglaJornada(ReglaJornada model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/SaveReglaJornada");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteReglaJornada(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/DeleteReglaJornada/{id}");
                var registro = await PostAsync(requestUrl, id);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<AsignacionJornadaCliente>> GetAllAsignacionesJornada()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<AsignacionJornadaCliente>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllAsignacionesJornada");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<AsignacionJornadaCliente>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveAsignacionJornada(AsignacionJornadaCliente model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/SaveAsignacionJornada");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteAsignacionJornada(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/DeleteAsignacionJornada/{id}");
                var registro = await PostAsync(requestUrl, id);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<ReglaAtomica>> GetAllReglasAtomicas()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<ReglaAtomica>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllReglasAtomicas");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<ReglaAtomica>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveReglaAtomica(ReglaAtomica model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/SaveReglaAtomica");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteReglaAtomica(string codigoRegla)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/DeleteReglaAtomica/{codigoRegla}");
                var registro = await PostAsync(requestUrl, codigoRegla);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Combos>> GetProductTemplates()
        {
            return await GetAllCombosHost("Plantillas");
        }

        public async Task<IListResponse<OdooVariantDto>> GetAllProductVariants()



        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<OdooVariantDto>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllProductVariants");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<OdooVariantDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Entidades.Operaciones.ProductoAdicionalConfig>> GetAllProductosAdicionalesConfig()

        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.Entidades.Operaciones.ProductoAdicionalConfig>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllProductosAdicionalesConfig");
                var registro = await GetAsync(requestUrl);

                if (registro.IsSuccess)

                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.ProductoAdicionalConfig>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveProductoAdicionalConfig(Modelo.Entidades.Operaciones.ProductoAdicionalConfig model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/SaveProductoAdicionalConfig");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteProductoAdicionalConfig(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/DeleteProductoAdicionalConfig/{id}");
                var registro = await PostAsync(requestUrl, id);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<CostoNominaMensualClienteDto>> GetCostoNominaMensualCliente(int periodo)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<CostoNominaMensualClienteDto> response = new ListResponse<CostoNominaMensualClienteDto>();
            try
            {
                var requestUrl = CreateRequestUri($"OdQuery/GetCostoNominaMensualCliente/{periodo}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<CostoNominaMensualClienteDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Entidades.Operaciones.AsociacionOperacionDto>> GetAllAsociacionesOperacion()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Entidades.Operaciones.AsociacionOperacionDto> response = new ListResponse<Modelo.Entidades.Operaciones.AsociacionOperacionDto>();
            try
            {
                var requestUrl = CreateRequestUri("OdQuery/GetAllAsociacionesOperacion");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.AsociacionOperacionDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveAsociacionOperacion(Modelo.Entidades.Operaciones.AsociacionOperacionDto model)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/SaveAsociacionOperacion");
                var registro = await PostAsync(requestUrl, model);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteAsociacionOperacion(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"OCommand/DeleteAsociacionOperacion/{id}");
                var registro = await PostAsync(requestUrl, id);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<Modelo.Comercial.RentabilidadPrecisionConsolidadoDto>> GetRentabilidadPrecision(int periodo, int? operacionId = null, decimal margenObjetivo = 0.20m)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            ISingleResponse<Modelo.Comercial.RentabilidadPrecisionConsolidadoDto> response = new SingleResponse<Modelo.Comercial.RentabilidadPrecisionConsolidadoDto>();
            try
            {
                string queryString = $"periodo={periodo}&margenObjetivo={margenObjetivo.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
                if (operacionId.HasValue && operacionId.Value > 0)
                {
                    queryString += $"&operacionId={operacionId.Value}";
                }

                var requestUrl = CreateRequestUri($"OdQuery/GetRentabilidadPrecision/{periodo}", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<Modelo.Comercial.RentabilidadPrecisionConsolidadoDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Comercial.RentabilidadCargoConsolidadoDto>> GetRentabilidadCargos(int periodo, int? operacionId = null, decimal margenObjetivo = 0.20m)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Comercial.RentabilidadCargoConsolidadoDto> response = new ListResponse<Modelo.Comercial.RentabilidadCargoConsolidadoDto>();
            try
            {
                string queryString = $"periodo={periodo}&margenObjetivo={margenObjetivo.ToString(System.Globalization.CultureInfo.InvariantCulture)}";
                if (operacionId.HasValue && operacionId.Value > 0)
                {
                    queryString += $"&operacionId={operacionId.Value}";
                }

                var requestUrl = CreateRequestUri($"OdQuery/GetRentabilidadCargos/{periodo}", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Comercial.RentabilidadCargoConsolidadoDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Comercial.AuditoriaIncidenciasOperacionDto>> GetAuditoriaIncidencias(DateTime inicio, DateTime fin, int? operacionId = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Comercial.AuditoriaIncidenciasOperacionDto> response = new ListResponse<Modelo.Comercial.AuditoriaIncidenciasOperacionDto>();
            try
            {
                string queryString = $"inicio={inicio:yyyy-MM-dd}&fin={fin:yyyy-MM-dd}";
                if (operacionId.HasValue && operacionId.Value > 0)
                {
                    queryString += $"&operacionId={operacionId.Value}";
                }

                var requestUrl = CreateRequestUri("OdQuery/GetAuditoriaIncidencias", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Comercial.AuditoriaIncidenciasOperacionDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (CoreException ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Entidades.Operaciones.ReglaCobroClienteDto>> GetReglasCobroCliente(int operacionId)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Entidades.Operaciones.ReglaCobroClienteDto> response = new ListResponse<Modelo.Entidades.Operaciones.ReglaCobroClienteDto>();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/GetReglasCobroCliente/{operacionId}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.ReglaCobroClienteDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveReglasCobroCliente(int operacionId, List<Modelo.Entidades.Operaciones.ReglaCobroClienteDto> reglas)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/SaveReglasCobroCliente/{operacionId}");
                var registro = await PostAsync(requestUrl, reglas);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteReglaCobroCliente(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/DeleteReglaCobroCliente/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Combos>> GetHrJobs()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Combos> response = new ListResponse<Combos>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetHrJobs");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Combos>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionMovimientosDto>> CrearMovimientosPersonalMasivo(Modelo.ClasesGenericas.CrearMovimientosPersonalRequestDto request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionMovimientosDto> response = new SingleResponse<Modelo.ClasesGenericas.ResultadoCreacionMovimientosDto>();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/CrearMovimientosPersonalMasivo");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<Modelo.ClasesGenericas.ResultadoCreacionMovimientosDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.ClasesGenericas.GastoOperativoDto>> GetGastosOperativosMensuales(int? anio = null, int? mes = null, int? periodo = null, int? operacionId = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.GastoOperativoDto> response = new ListResponse<Modelo.ClasesGenericas.GastoOperativoDto>();
            try
            {
                var queryParams = new List<string>();
                if (anio.HasValue) queryParams.Add($"anio={anio.Value}");
                if (mes.HasValue) queryParams.Add($"mes={mes.Value}");
                if (periodo.HasValue) queryParams.Add($"periodo={periodo.Value}");
                if (operacionId.HasValue && operacionId.Value > 0) queryParams.Add($"operacionId={operacionId.Value}");

                string queryString = string.Join("&", queryParams);
                var requestUrl = CreateRequestUri("OdQuery/GetGastosOperativosMensuales", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.GastoOperativoDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<Modelo.ClasesGenericas.SincronizarGastosOperativosResponseDto>> SincronizarGastosOperativosRedmine(int? anio = null, int? mes = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            ISingleResponse<Modelo.ClasesGenericas.SincronizarGastosOperativosResponseDto> response = new SingleResponse<Modelo.ClasesGenericas.SincronizarGastosOperativosResponseDto>();
            try
            {
                var queryParams = new List<string>();
                if (anio.HasValue) queryParams.Add($"anio={anio.Value}");
                if (mes.HasValue) queryParams.Add($"mes={mes.Value}");

                string queryString = string.Join("&", queryParams);
                var requestUrl = CreateRequestUri("OCommand/SincronizarGastosOperativosRedmine", queryString);
                var registro = await PostAsync(requestUrl, new { });
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<Modelo.ClasesGenericas.SincronizarGastosOperativosResponseDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Comercial.TarifaClientePuestoDto>> GetTarifasClientePuesto(int? operacionId = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Comercial.TarifaClientePuestoDto> response = new ListResponse<Modelo.Comercial.TarifaClientePuestoDto>();
            try
            {
                string queryString = operacionId.HasValue && operacionId.Value > 0 ? $"operacionId={operacionId.Value}" : "";
                var requestUrl = CreateRequestUri("Operaciones/GetTarifasClientePuesto", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Comercial.TarifaClientePuestoDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveTarifaClientePuesto(Modelo.Comercial.TarifaClientePuestoDto dto)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SaveTarifaClientePuesto");
                var registro = await PostAsync(requestUrl, dto);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteTarifaClientePuesto(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/DeleteTarifaClientePuesto/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        #region Asignacion de Asistencia a Produccion y Catalogo de Variantes

        public async Task<IListResponse<Modelo.Entidades.Operaciones.CatalogoServicioPuestoAreaDto>> GetCatalogoServicioPuestoArea(int operacionId)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Entidades.Operaciones.CatalogoServicioPuestoAreaDto> response = new ListResponse<Modelo.Entidades.Operaciones.CatalogoServicioPuestoAreaDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetCatalogoServicioPuestoArea", $"operacionId={operacionId}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.CatalogoServicioPuestoAreaDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveCatalogoServicioPuestoArea(Modelo.Entidades.Operaciones.CatalogoServicioPuestoAreaDto dto)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SaveCatalogoServicioPuestoArea");
                var registro = await PostAsync(requestUrl, dto);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteCatalogoServicioPuestoArea(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/DeleteCatalogoServicioPuestoArea/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Entidades.Operaciones.MarcadaAsistenciaProduccionDto>> GetMarcadasSemanalesAsignacion(int operacionId, DateTime inicio, DateTime fin, bool soloPendientes = false, bool excluirSupervisores = true, string? supervisoresExcluidos = null, bool aplicarReglas = true)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Entidades.Operaciones.MarcadaAsistenciaProduccionDto> response = new ListResponse<Modelo.Entidades.Operaciones.MarcadaAsistenciaProduccionDto>();
            try
            {
                string queryString = $"operacionId={operacionId}&inicio={inicio:yyyy-MM-dd}&fin={fin:yyyy-MM-dd}&soloPendientes={soloPendientes}&excluirSupervisores={excluirSupervisores}&supervisoresExcluidos={Uri.EscapeDataString(supervisoresExcluidos ?? string.Empty)}&aplicarReglas={aplicarReglas}";
                var requestUrl = CreateRequestUri("Operaciones/GetMarcadasSemanalesAsignacion", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.MarcadaAsistenciaProduccionDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Entidades.Operaciones.GrillaProduccionSemanalDto>> GetGrillaProduccionSemanal(int operacionId, DateTime inicio, DateTime fin, bool soloPendientes = false, bool excluirSupervisores = true, string? supervisoresExcluidos = null, bool aplicarReglas = true)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Entidades.Operaciones.GrillaProduccionSemanalDto> response = new ListResponse<Modelo.Entidades.Operaciones.GrillaProduccionSemanalDto>();
            try
            {
                string queryString = $"operacionId={operacionId}&inicio={inicio:yyyy-MM-dd}&fin={fin:yyyy-MM-dd}&soloPendientes={soloPendientes}&excluirSupervisores={excluirSupervisores}&supervisoresExcluidos={Uri.EscapeDataString(supervisoresExcluidos ?? string.Empty)}&aplicarReglas={aplicarReglas}";
                var requestUrl = CreateRequestUri("Operaciones/GetGrillaProduccionSemanal", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.GrillaProduccionSemanalDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> AsignarMarcadasProduccion(Modelo.Entidades.Operaciones.AsignarMarcadasProduccionRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/AsignarMarcadasProduccion");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DesasignarMarcadasProduccion(string numeroAsignacion)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/DesasignarMarcadasProduccion", $"numeroAsignacion={Uri.EscapeDataString(numeroAsignacion ?? "")}");
                var registro = await PostAsync(requestUrl, new { });
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Entidades.Operaciones.HistoricoAsignacionProduccionDto>> GetHistoricoAsignacionesProduccion(int operacionId, int anio)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Entidades.Operaciones.HistoricoAsignacionProduccionDto> response = new ListResponse<Modelo.Entidades.Operaciones.HistoricoAsignacionProduccionDto>();
            try
            {
                string queryString = $"operacionId={operacionId}&anio={anio}";
                var requestUrl = CreateRequestUri("Operaciones/GetHistoricoAsignacionesProduccion", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.HistoricoAsignacionProduccionDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SellarLoteActividades(Modelo.Entidades.Operaciones.SellarLoteActividadesRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SellarLoteActividades");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DesellarLoteActividades(string numeroLote)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/DesellarLoteActividades", $"numeroLote={Uri.EscapeDataString(numeroLote ?? "")}");
                var registro = await PostAsync(requestUrl, new { });
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Entidades.Operaciones.HistoricoLoteActividadesDto>> GetHistoricoLotesActividades(int operacionId, int anio)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.Entidades.Operaciones.HistoricoLoteActividadesDto> response = new ListResponse<Modelo.Entidades.Operaciones.HistoricoLoteActividadesDto>();
            try
            {
                string queryString = $"operacionId={operacionId}&anio={anio}";
                var requestUrl = CreateRequestUri("Operaciones/GetHistoricoLotesActividades", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.HistoricoLoteActividadesDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<string>> GetAreasOperacion(int operacionId)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<string> response = new ListResponse<string>();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/GetAreasOperacion/{operacionId}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<string>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        
        
        public async Task<ISingleResponse<Modelo.Entidades.Operaciones.CatalogoActividadesTabletDto>> GetCatalogoActividadesTablet(string? supervisorUsuario = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<Modelo.Entidades.Operaciones.CatalogoActividadesTabletDto>();
            try
            {
                var queryParams = string.IsNullOrWhiteSpace(supervisorUsuario) ? "" : $"supervisorUsuario={Uri.EscapeDataString(supervisorUsuario)}";
                var requestUrl = CreateRequestUri("Operaciones/GetCatalogoActividadesTablet", queryParams);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerRegistro<Modelo.Entidades.Operaciones.CatalogoActividadesTabletDto>(reg.detail.ToString());
                    }
                    else
                    {
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                    }
                }
                else
                {
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
                }
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Entidades.Operaciones.ClienteActividadConfigDto>> GetClienteActividadesConfig(int operacionId, string? areaNombre = null, string? supervisorUsuario = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.Entidades.Operaciones.ClienteActividadConfigDto>();
            try
            {
                var queryParams = $"operacionId={operacionId}";
                if (!string.IsNullOrWhiteSpace(areaNombre)) queryParams += $"&areaNombre={Uri.EscapeDataString(areaNombre)}";
                if (!string.IsNullOrWhiteSpace(supervisorUsuario)) queryParams += $"&supervisorUsuario={Uri.EscapeDataString(supervisorUsuario)}";

                var requestUrl = CreateRequestUri("Operaciones/GetClienteActividadesConfig", queryParams);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.ClienteActividadConfigDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> GuardarClienteActividadConfig(Modelo.Entidades.Operaciones.ClienteActividadConfigDto dto)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GuardarClienteActividadConfig");
                var registro = await PostAsync(requestUrl, dto);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> EliminarClienteActividadConfig(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/EliminarClienteActividadConfig/{id}");
                var registro = await PostAsync(requestUrl, new { });
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>> GetMovimientosPersonalDiario(DateTime fecha, int operacionId = 0, string usuario = "")
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto> response = new ListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>();
            try
            {
                var queryParams = $"fecha={fecha:yyyy-MM-dd}&operacionId={operacionId}";
                if (!string.IsNullOrWhiteSpace(usuario))
                    queryParams += $"&usuario={Uri.EscapeDataString(usuario)}";

                var requestUrl = CreateRequestUri("Operaciones/GetMovimientosPersonalDiario", queryParams);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>> GetTurnosOcupadosFecha(DateTime fecha)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto> response = new ListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetTurnosOcupadosFecha", $"fecha={fecha:yyyy-MM-dd}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>> ConsultarMovimientosAuditoria(DateTime fechaDesde, DateTime fechaHasta, string? cliente = null, string? area = null, string? usuario = null, string? condicion = null, string? busqueda = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto> response = new ListResponse<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>();
            try
            {
                var queryParams = $"fechaDesde={fechaDesde:yyyy-MM-dd}&fechaHasta={fechaHasta:yyyy-MM-dd}";
                if (!string.IsNullOrWhiteSpace(cliente))
                    queryParams += $"&cliente={Uri.EscapeDataString(cliente)}";
                if (!string.IsNullOrWhiteSpace(area))
                    queryParams += $"&area={Uri.EscapeDataString(area)}";
                if (!string.IsNullOrWhiteSpace(usuario))
                    queryParams += $"&usuario={Uri.EscapeDataString(usuario)}";
                if (!string.IsNullOrWhiteSpace(condicion))
                    queryParams += $"&condicion={Uri.EscapeDataString(condicion)}";
                if (!string.IsNullOrWhiteSpace(busqueda))
                    queryParams += $"&busqueda={Uri.EscapeDataString(busqueda)}";

                var requestUrl = CreateRequestUri("Operaciones/ConsultarMovimientosAuditoria", queryParams);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.MovimientoPersonalDiarioDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveMovimientosPersonalDiario(Modelo.ClasesGenericas.GuardarMovimientosPersonalDiarioRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SaveMovimientosPersonalDiario");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteMovimientoPersonalDiario(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/DeleteMovimientoPersonalDiario/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> ClonarMovimientosDiaAnterior(Modelo.ClasesGenericas.ClonarMovimientosDiaAnteriorRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/ClonarMovimientosDiaAnterior");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> UpdateSyncHelpdeskMovimientos(Modelo.ClasesGenericas.ActualizarSyncHelpdeskRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/UpdateSyncHelpdeskMovimientos");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.ClasesGenericas.SupervisorPlantillaItemDto>> GetSupervisorPlantilla(string usuario = "")
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.SupervisorPlantillaItemDto> response = new ListResponse<Modelo.ClasesGenericas.SupervisorPlantillaItemDto>();
            try
            {
                string queryString = !string.IsNullOrWhiteSpace(usuario) ? $"usuario={Uri.EscapeDataString(usuario)}" : "";
                var requestUrl = CreateRequestUri("Operaciones/GetSupervisorPlantilla", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.SupervisorPlantillaItemDto>(reg.detail.ToString());
                        response.Respuesta.SetErrHost(reg);
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveSupervisorPlantillaItem(Modelo.ClasesGenericas.SupervisorPlantillaItemDto item)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SaveSupervisorPlantillaItem");
                var registro = await PostAsync(requestUrl, item);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveSupervisorPlantillaMasivo(Modelo.ClasesGenericas.GuardarSupervisorPlantillaRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SaveSupervisorPlantillaMasivo");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteSupervisorPlantillaItem(int id, string usuario = "")
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                string queryString = !string.IsNullOrWhiteSpace(usuario) ? $"usuario={Uri.EscapeDataString(usuario)}" : "";
                var requestUrl = CreateRequestUri($"Operaciones/DeleteSupervisorPlantillaItem/{id}", queryString);
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.ClasesGenericas.Combos>> GetOdooAreasAtributo()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.Combos> response = new ListResponse<Modelo.ClasesGenericas.Combos>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetOdooAreasAtributo");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.Combos>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.ClasesGenericas.ClienteAreaDto>> GetAllClienteAreas()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.ClienteAreaDto> response = new ListResponse<Modelo.ClasesGenericas.ClienteAreaDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetAllClienteAreas");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.ClienteAreaDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> GuardarClienteArea(Modelo.ClasesGenericas.GuardarClienteAreaRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GuardarClienteArea");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> EliminarClienteArea(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/EliminarClienteArea/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        // --- PERSONAL POR CLIENTE (ADMINISTRACIÃ“N DE SUPERVISIÃ“N) ---

        public async Task<IListResponse<Modelo.ClasesGenericas.PersonalClienteItemDto>> GetPersonalCliente(string cliente = "", string usuario = "")
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.PersonalClienteItemDto> response = new ListResponse<Modelo.ClasesGenericas.PersonalClienteItemDto>();
            try
            {
                var queryParams = new List<string>();
                if (!string.IsNullOrWhiteSpace(cliente)) queryParams.Add($"cliente={Uri.EscapeDataString(cliente)}");
                if (!string.IsNullOrWhiteSpace(usuario)) queryParams.Add($"usuario={Uri.EscapeDataString(usuario)}");
                string queryString = string.Join("&", queryParams);

                var requestUrl = CreateRequestUri("Operaciones/GetPersonalCliente", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.PersonalClienteItemDto>(reg.detail.ToString());
                        response.Respuesta.SetErrHost(reg);
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SavePersonalClienteItem(Modelo.ClasesGenericas.PersonalClienteItemDto item)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SavePersonalClienteItem");
                var registro = await PostAsync(requestUrl, item);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SavePersonalClienteMasivo(Modelo.ClasesGenericas.GuardarPersonalClienteRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SavePersonalClienteMasivo");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeletePersonalClienteItem(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/DeletePersonalClienteItem/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.ClasesGenericas.PersonalClienteItemDto>> PrecargarPersonalClienteDesdeOperacion(Modelo.ClasesGenericas.PrecargarPersonalClienteRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.PersonalClienteItemDto> response = new ListResponse<Modelo.ClasesGenericas.PersonalClienteItemDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/PrecargarPersonalClienteDesdeOperacion");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.PersonalClienteItemDto>(reg.detail.ToString());
                        response.Respuesta.SetErrHost(reg);
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.ClasesGenericas.SupervisorClienteDto>> GetSupervisorClientes(string usuario = "", string cliente = "")
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.SupervisorClienteDto> response = new ListResponse<Modelo.ClasesGenericas.SupervisorClienteDto>();
            try
            {
                var queryParams = new List<string>();
                if (!string.IsNullOrWhiteSpace(usuario)) queryParams.Add($"usuario={Uri.EscapeDataString(usuario)}");
                if (!string.IsNullOrWhiteSpace(cliente)) queryParams.Add($"cliente={Uri.EscapeDataString(cliente)}");
                string queryString = string.Join("&", queryParams);

                var requestUrl = CreateRequestUri("Operaciones/GetSupervisorClientes", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.SupervisorClienteDto>(reg.detail.ToString());
                        response.Respuesta.SetErrHost(reg);
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveSupervisorCliente(Modelo.ClasesGenericas.GuardarSupervisorClienteRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SaveSupervisorCliente");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeleteSupervisorCliente(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/DeleteSupervisorCliente/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> UpdateSupervisorClienteModulos(int id, bool aplicaHoras, bool aplicaActividades, bool? aplicaHorasExtras = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var request = new Modelo.ClasesGenericas.UpdateSupervisorClienteModulosRequest
                {
                    Id = id,
                    AplicaHoras = aplicaHoras,
                    AplicaActividades = aplicaActividades,
                    AplicaHorasExtras = aplicaHorasExtras
                };
                var requestUrl = CreateRequestUri("Operaciones/UpdateSupervisorClienteModulos");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                {
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
                }
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }


        public async Task<IListResponse<Modelo.ClasesGenericas.PlantillaClienteTurnoDto>> GetPlantillaClienteTurnos(string cliente = "")
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.PlantillaClienteTurnoDto> response = new ListResponse<Modelo.ClasesGenericas.PlantillaClienteTurnoDto>();
            try
            {
                var queryParams = new List<string>();
                if (!string.IsNullOrWhiteSpace(cliente)) queryParams.Add($"cliente={Uri.EscapeDataString(cliente)}");
                string queryString = string.Join("&", queryParams);

                var requestUrl = CreateRequestUri("Operaciones/GetPlantillaClienteTurnos", queryString);
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.PlantillaClienteTurnoDto>(reg.detail.ToString());
                        response.Respuesta.SetErrHost(reg);
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SavePlantillaClienteTurno(Modelo.ClasesGenericas.GuardarPlantillaClienteTurnoRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SavePlantillaClienteTurno");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SavePlantillaClienteTurnosBloque(Modelo.ClasesGenericas.GuardarPlantillaClienteTurnosBloqueRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SavePlantillaClienteTurnosBloque");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> DeletePlantillaClienteTurno(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/DeletePlantillaClienteTurno/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }
        public async Task<IListResponse<Combos>> GetTiposAusencias()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Combos> response = new ListResponse<Combos>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetTiposAusencias");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<Combos>(reg.detail.ToString());
                        response.Respuesta.SetErrHost(reg);
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionAusenciasDto>> CrearAusenciasPersonalMasivo(Modelo.ClasesGenericas.CrearAusenciasPersonalRequestDto request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionAusenciasDto> response = new SingleResponse<Modelo.ClasesGenericas.ResultadoCreacionAusenciasDto>();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/CrearAusenciasPersonalMasivo");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerRegistro<Modelo.ClasesGenericas.ResultadoCreacionAusenciasDto>(reg.detail.ToString());
                        response.Respuesta.SetErrHost(reg);
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }
        public async Task<ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionBonosDto>> CrearBonosPersonalMasivo(Modelo.ClasesGenericas.CrearBonosPersonalRequestDto request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionBonosDto> response = new SingleResponse<Modelo.ClasesGenericas.ResultadoCreacionBonosDto>();
            try
            {
                var requestUrl = CreateRequestUri("OCommand/CrearBonosPersonalMasivo");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerRegistro<Modelo.ClasesGenericas.ResultadoCreacionBonosDto>(reg.detail.ToString());
                        response.Respuesta.SetErrHost(reg);
                    }
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        #region Reglas de Viáticos por Cliente y Área
        public async Task<IListResponse<Modelo.ClasesGenericas.ReglaViaticoDto>> GetAllReglasViaticos(string cliente = "", string area = "")
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IListResponse<Modelo.ClasesGenericas.ReglaViaticoDto> response = new ListResponse<Modelo.ClasesGenericas.ReglaViaticoDto>();
            try
            {
                var queryParams = new List<string>();
                if (!string.IsNullOrWhiteSpace(cliente)) queryParams.Add($"cliente={Uri.EscapeDataString(cliente)}");
                if (!string.IsNullOrWhiteSpace(area)) queryParams.Add($"area={Uri.EscapeDataString(area)}");
                string queryStr = queryParams.Any() ? $"?{string.Join("&", queryParams)}" : "";

                var requestUrl = CreateRequestUri($"Operaciones/GetAllReglasViaticos{queryStr}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.ReglaViaticoDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> GuardarReglaViatico(Modelo.ClasesGenericas.ReglaViaticoDto request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GuardarReglaViatico");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> EliminarReglaViatico(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/EliminarReglaViatico/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }
        #endregion
        #endregion
    
        public async Task<IListResponse<Modelo.Entidades.Operaciones.EppCatalogoItemDto>> GetCatalogoEpp()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.Entidades.Operaciones.EppCatalogoItemDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetCatalogoEpp");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.EppCatalogoItemDto>(reg.detail.ToString());
                    }
                    else
                    {
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                    }
                }
                else
                {
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
                }
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.Entidades.Operaciones.EppEntregaDto>> GetHistorialEntregasEpp(int? empleadoId = null, DateTime? fechaInicio = null, DateTime? fechaFin = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.Entidades.Operaciones.EppEntregaDto>();
            try
            {
                var queryParams = new List<string>();
                if (empleadoId.HasValue) queryParams.Add($"empleadoId={empleadoId.Value}");
                if (fechaInicio.HasValue) queryParams.Add($"fechaInicio={fechaInicio.Value:yyyy-MM-dd}");
                if (fechaFin.HasValue) queryParams.Add($"fechaFin={fechaFin.Value:yyyy-MM-dd}");

                string query = queryParams.Count > 0 ? "?" + string.Join("&", queryParams) : "";
                var requestUrl = CreateRequestUri($"Operaciones/GetHistorialEntregasEpp{query}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                    {
                        response.Model = _Util.ObtenerDato<Modelo.Entidades.Operaciones.EppEntregaDto>(reg.detail.ToString());
                    }
                    else
                    {
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                    }
                }
                else
                {
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
                }
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> RegistrarEntregaEpp(Modelo.Entidades.Operaciones.EppEntregaDto entrega)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/RegistrarEntregaEpp");
                var registro = await PostAsync(requestUrl, entrega);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (!reg.sucess)
                    {
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                    }
                }
                else
                {
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
                }
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<UserProfileDto>> GetMyProfile()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<UserProfileDto>();
            try
            {
                var requestUrl = CreateRequestUri("Auth/MyProfile");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<UserProfileDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> UpdateMyProfile(UpdateMyProfileRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Auth/UpdateMyProfile");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> ChangeMyPassword(ChangeMyPasswordRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Auth/ChangeMyPassword");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<UserLinkCatalogsDto>> GetUserLinkCatalogs()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<UserLinkCatalogsDto>();
            try
            {
                var requestUrl = CreateRequestUri("Admin/GetUserLinkCatalogs");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<UserLinkCatalogsDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<ToggleUserStatusResultDto>> ToggleUserStatus(ToggleUserStatusRequest request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<ToggleUserStatusResultDto>();
            try
            {
                var requestUrl = CreateRequestUri("Admin/ToggleUserStatus");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<ToggleUserStatusResultDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        // --- AUTORIZACIÓN DE HORAS EXTRAS CON FIRMA DIGITAL, HELPDESK Y RECIBOS ---
        public async Task<IListResponse<Modelo.ClasesGenericas.ClienteConfigHorasExtrasDto>> GetConfigClientesHorasExtras()
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.ClasesGenericas.ClienteConfigHorasExtrasDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/GetConfigClientesHorasExtras");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.ClienteConfigHorasExtrasDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> SaveConfigClienteHorasExtras(Modelo.ClasesGenericas.ClienteConfigHorasExtrasDto request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/SaveConfigClienteHorasExtras");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<Modelo.ClasesGenericas.ResultadoCreacionAutorizacionHeDto>> CrearAutorizacionHorasExtras(Modelo.ClasesGenericas.CrearAutorizacionHorasExtrasRequestDto request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<Modelo.ClasesGenericas.ResultadoCreacionAutorizacionHeDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/CrearAutorizacionHorasExtras");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<Modelo.ClasesGenericas.ResultadoCreacionAutorizacionHeDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>> AgregarFirmaAutorizacionHorasExtras(Modelo.ClasesGenericas.AgregarFirmaAutorizacionRequestDto request)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>();
            try
            {
                var requestUrl = CreateRequestUri("Operaciones/AgregarFirmaAutorizacionHorasExtras");
                var registro = await PostAsync(requestUrl, request);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IListResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>> GetAutorizacionesHorasExtras(
            DateTime? fechaDesde = null,
            DateTime? fechaHasta = null,
            int? operacionId = null,
            string? cliente = null,
            int? codigoEmpleado = null,
            string? estado = null,
            bool incluirFirmas = true)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new ListResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>();
            try
            {
                var qs = new List<string> { $"incluirFirmas={(incluirFirmas ? "true" : "false")}" };
                if (fechaDesde.HasValue) qs.Add($"fechaDesde={fechaDesde.Value:yyyy-MM-dd}");
                if (fechaHasta.HasValue) qs.Add($"fechaHasta={fechaHasta.Value:yyyy-MM-dd}");
                if (operacionId.HasValue && operacionId.Value > 0) qs.Add($"operacionId={operacionId.Value}");
                if (!string.IsNullOrWhiteSpace(cliente)) qs.Add($"cliente={Uri.EscapeDataString(cliente)}");
                if (codigoEmpleado.HasValue && codigoEmpleado.Value > 0) qs.Add($"codigoEmpleado={codigoEmpleado.Value}");
                if (!string.IsNullOrWhiteSpace(estado)) qs.Add($"estado={Uri.EscapeDataString(estado)}");

                var requestUrl = CreateRequestUri("Operaciones/GetAutorizacionesHorasExtras", string.Join("&", qs));
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerDato<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>> GetReciboAutorizacionPorToken(string token)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/GetReciboAutorizacionPorToken/{Uri.EscapeDataString(token)}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>> GetReciboAutorizacionPorId(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/GetReciboAutorizacionPorId/{id}");
                var registro = await GetAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<Modelo.ClasesGenericas.AutorizacionHorasExtrasDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<IResponse> AnularAutorizacionHorasExtras(int id)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            IResponse response = new ErrorResponse();
            try
            {
                var requestUrl = CreateRequestUri($"Operaciones/AnularAutorizacionHorasExtras/{id}");
                var registro = await DeleteAsync(requestUrl);
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Respuesta.SetErrHost(reg);
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }

        public async Task<ISingleResponse<Modelo.ClasesGenericas.SincronizarAutorizacionesHeResultDto>> SincronizarAutorizacionesRedmine(DateTime? fechaDesde = null, DateTime? fechaHasta = null, int? operacionId = null)
        {
            string metodo = $"OdooService_{MethodBase.GetCurrentMethod().Name}";
            var response = new SingleResponse<Modelo.ClasesGenericas.SincronizarAutorizacionesHeResultDto>();
            try
            {
                var qs = new List<string>();
                if (fechaDesde.HasValue) qs.Add($"fechaDesde={fechaDesde.Value:yyyy-MM-dd}");
                if (fechaHasta.HasValue) qs.Add($"fechaHasta={fechaHasta.Value:yyyy-MM-dd}");
                if (operacionId.HasValue && operacionId.Value > 0) qs.Add($"operacionId={operacionId.Value}");

                var requestUrl = CreateRequestUri("Operaciones/SincronizarAutorizacionesRedmine", string.Join("&", qs));
                var registro = await PostAsync(requestUrl, new { });
                if (registro.IsSuccess)
                {
                    var reg = registro.Data;
                    if (reg.sucess)
                        response.Model = _Util.ObtenerRegistro<Modelo.ClasesGenericas.SincronizarAutorizacionesHeResultDto>(reg.detail.ToString());
                    else
                        response.Respuesta.SetError(reg.errors.ToString(), ErrorType.Servicio, "");
                }
                else
                    response.Respuesta.SetErrorApi(registro.ReturnMessage, metodo);
            }
            catch (Exception ex)
            {
                response.Respuesta.SetErrorExep(ErrorType.Datos, ex, metodo);
            }
            return response;
        }
    }
}
